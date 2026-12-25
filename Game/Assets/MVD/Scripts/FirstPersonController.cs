using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 第一人称角色（#24 手感整改）。保留 CharacterController，不引入刚体：
    /// - 走 1.8–2.4 m/s、跑 3.6–4.5 m/s，加速快、制动更快，反向输入按刹车处理，不做惯性模拟；
    /// - 空格短跳：按重力反算初速，带输入缓冲与离地宽容，头顶碰撞清竖直速度，落地给一次性反馈；
    /// - 相机眼高只在初始化时设一次，之后只叠加「按真实位移驱动」的步态与落地下沉；
    /// - 转向直接响应，没有转向惯性；速度、灵敏度、FOV 由 AlphaPlayerSettings 统一施加。
    /// MoveInput(Vector2,float) 保持为「推进一个时间步」的公开接口：既有 PlayMode 测试直接调它走路。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public Camera View;

        [Header("步速（m/s）")]
        [Tooltip("正常走路。候选区间 1.8–2.4；室内偏慢、街面偏快，由生成器按区域覆盖。")]
        public float Speed = 2.8f;
        public float SprintSpeed = 4.6f;

        [Header("响应")]
        [Tooltip("开启后走加速度/制动；关闭则瞬时到目标速度（旧灰盒测试用的就是这条路径）。")]
        public bool SmoothMovement;
        public float GroundAcceleration = 34f;
        public float GroundBraking = 46f;
        public float ReverseBraking = 60f;
        public float AirAcceleration = 7f;
        [Tooltip("松开方向键后最多再滑多久；超过这个时间强制清零，避免溜冰。")]
        public float MaxCoastTime = .06f;

        [Header("视角")]
        public float Sensitivity = .10f;
        [Tooltip("脚底到眼睛的高度。只在 Init 时写入相机局部位置，之后不再逐帧硬写。")]
        public float EyeHeight = 1.65f;
        public float PitchLimit = 85f;

        [Header("跳跃")]
        public bool AllowJump = true;
        [Tooltip("起跳高度（米）。用 sqrt(2gh) 反算初速，改重力不会改跳高。")]
        public float JumpHeight = .46f;
        public float Gravity = -20f;
        [Tooltip("落地前提前按跳的缓冲时间。")]
        public float JumpBuffer = .12f;
        [Tooltip("刚离开地面仍可按跳的宽容时间。")]
        public float CoyoteTime = .10f;

        [Header("步态与镜头")]
        [Tooltip("走路起伏强度 0–1；0 完全关闭。驱动量是真实位移，不是输入速度。")]
        public float HeadBob = .15f;
        public float StrideLength = .78f;
        [Tooltip("落地时镜头下沉的最大幅度（米）。")]
        public float LandingDip = .045f;

        public float Pitch => pitch;
        public CharacterController Body { get; private set; }
        public bool Sprinting { get; private set; }
        public bool IsGrounded => Body != null && Body.isGrounded;
        public float GaitPhase { get; private set; }
        /// <summary>水平速度 / 走速，脚步与 HUD 可据此判断快慢。</summary>
        public float SpeedNormalized { get; private set; }
        /// <summary>坐着时屏蔽移动，但保留环顾（酒馆卡座等非任务交互）。</summary>
        public bool Seated { get; set; }

        /// <summary>落地回调：参数是下落速度的绝对值（m/s），脚步/镜头/音效据此分级。</summary>
        public event Action<float> Landed;
        /// <summary>起跳回调：只在真的离地那一刻发一次。</summary>
        public event Action Jumped;

        float pitch, vertical, lastGroundedAt = -99f, jumpQueuedAt = -99f;
        float coasting, dip, dipVelocity;
        Vector3 planarVelocity;
        bool initialized;

        /// <summary>退出近景时镜头从近景位姿滑回头部所用的时间。</summary>
        public const float ViewBlendDuration = .28f;
        Vector3 blendPosition;
        Quaternion blendRotation;
        float blendFov, blendTargetFov, blendTime = ViewBlendDuration;
        public bool ViewBlending => blendTime < ViewBlendDuration;

        void Awake()
        {
            Body = GetComponent<CharacterController>();
            // 逐帧位移可能小于一毫米，不能随帧率升高而被控制器丢弃。
            Body.minMoveDistance = 0;
            Init();
        }

        void Init()
        {
            if (initialized) return;
            initialized = true;
            if (View == null) View = GetComponentInChildren<Camera>();
            if (View != null) View.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            AlphaPlayerSettings.Apply(this);
        }

        void Update()
        {
            if (Game == null || Game.Mode != GameplayMode.Explore) return;
            Init();
            var k = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = mouse.delta.ReadValue() * LookSensitivity;
                transform.Rotate(0, look.x, 0);
                pitch = Mathf.Clamp(pitch - look.y, -PitchLimit, PitchLimit);
                View.transform.localEulerAngles = new Vector3(pitch, 0, 0);
            }
            Vector2 input = Vector2.zero;
            Sprinting = false;
            if (k != null)
            {
                Sprinting = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                input = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                    (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                if (input.sqrMagnitude > 1f) input.Normalize();   // 斜走不再比直走快
                if (AllowJump && k.spaceKey.wasPressedThisFrame) QueueJump();
            }
            if (Seated) input = Vector2.zero;
            MoveInput(input, Time.deltaTime);
            ApplyCamera(Time.deltaTime);
        }

        /// <summary>灵敏度倍率来自设置页，不覆盖控制器自身的基准值。</summary>
        public float LookSensitivity => Sensitivity * AlphaPlayerSettings.Sensitivity;

        /// <summary>记下一次跳跃请求；长按不会连跳（只在按下那一帧入队）。</summary>
        public void QueueJump() { jumpQueuedAt = Time.time; }

        /// <summary>推进一个时间步：水平加减速 + 重力/跳跃 + 落地判定。模式不是探索时不动。</summary>
        public void MoveInput(Vector2 input, float delta)
        {
            if (Game == null || Game.Mode != GameplayMode.Explore) return;
            if (delta <= 0f) return;
            if (Body == null) Body = GetComponent<CharacterController>();
            Init();
            if (Seated) input = Vector2.zero;

            float target = (Sprinting ? SprintSpeed : Speed) * Mathf.Clamp01(input.magnitude);
            Vector3 wish = input.sqrMagnitude > .0001f
                ? (transform.right * input.x + transform.forward * input.y).normalized * target
                : Vector3.zero;

            if (SmoothMovement) planarVelocity = Ramp(planarVelocity, wish, delta);
            else planarVelocity = wish;
            planarVelocity.y = 0f;
            SpeedNormalized = planarVelocity.magnitude / Mathf.Max(.01f, Speed);

            bool grounded = Body.isGrounded;
            if (grounded && vertical <= 0f)
            {
                vertical = -2f;   // 贴地压力，保证 stepOffset 与斜坡吸附稳定
                lastGroundedAt = Time.time;
            }

            bool buffered = Time.time - jumpQueuedAt <= JumpBuffer;
            bool coyote = Time.time - lastGroundedAt <= CoyoteTime;
            if (AllowJump && buffered && coyote && CanStandUp())
            {
                vertical = Mathf.Sqrt(2f * Mathf.Abs(Gravity) * Mathf.Max(.05f, JumpHeight));
                jumpQueuedAt = -99f;
                lastGroundedAt = -99f;
                grounded = false;
                Jumped?.Invoke();
            }

            if (!grounded || vertical > 0f) vertical = Mathf.Max(vertical + Gravity * delta, -32f);

            float fallSpeed = vertical;
            var flags = Body.Move((planarVelocity + Vector3.up * vertical) * delta);
            if ((flags & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f;   // 撞头：立刻停上升

            if (!grounded && Body.isGrounded) Land(fallSpeed);
        }

        /// <summary>加速/制动分开取值：起步快、松键更快，反向输入优先当刹车。</summary>
        Vector3 Ramp(Vector3 current, Vector3 wish, float delta)
        {
            float rate;
            if (wish.sqrMagnitude < .0001f)
            {
                rate = GroundBraking;
                coasting += delta;
                if (coasting > MaxCoastTime) return Vector3.zero;
            }
            else
            {
                coasting = 0f;
                bool reversing = current.sqrMagnitude > .04f && Vector3.Dot(current, wish) < 0f;
                rate = reversing ? ReverseBraking : (Body.isGrounded ? GroundAcceleration : AirAcceleration);
            }
            return Vector3.MoveTowards(current, wish, rate * delta);
        }

        void Land(float fallSpeed)
        {
            float impact = Mathf.Abs(fallSpeed);
            if (impact < 2.2f) { dip = 0f; return; }
            float strength = Mathf.Clamp01((impact - 2.2f) / 8f);
            dip = Mathf.Min(LandingDip, LandingDip * (.4f + strength));
            dipVelocity = 0f;
            Landed?.Invoke(impact);
        }

        /// <summary>相机只叠加步态与落地下沉：眼高本身不动，所以停下就停，不会持续晃。</summary>
        void ApplyCamera(float delta)
        {
            if (View == null) return;
            // 步态用真实水平速度：贴墙推、被门挡住时速度为零，镜头自然不晃。
            Vector3 velocity = Body != null ? Body.velocity : Vector3.zero;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (Body != null && Body.isGrounded && speed > .05f)
                GaitPhase += speed / Mathf.Max(.3f, StrideLength) * Mathf.PI * delta;
            else
                GaitPhase = Mathf.MoveTowards(GaitPhase % (Mathf.PI * 2f), 0f, delta * 6f);

            dip = Mathf.SmoothDamp(dip, 0f, ref dipVelocity, .12f);
            float intensity = Mathf.Clamp01(HeadBob) * Mathf.Clamp01(speed / Mathf.Max(.01f, Speed));
            float bobY = Mathf.Sin(GaitPhase * 2f) * .011f * intensity;
            float bobX = Mathf.Sin(GaitPhase) * .007f * intensity;
            var position = new Vector3(bobX, EyeHeight + bobY - dip, 0f);
            if (blendTime >= ViewBlendDuration)
            {
                View.transform.localPosition = position;
                return;
            }
            // 近景位姿按头部局部坐标记：期间照常转身、抬头，镜头只是多带一段渐消的偏移。
            blendTime = Mathf.Min(blendTime + delta, ViewBlendDuration);
            float weight = 1f - Mathf.SmoothStep(0f, 1f, blendTime / ViewBlendDuration);
            View.transform.SetLocalPositionAndRotation(Vector3.Lerp(position, blendPosition, weight),
                Quaternion.Slerp(Quaternion.Euler(pitch, 0f, 0f), blendRotation, weight));
            View.fieldOfView = Mathf.Lerp(blendTargetFov, blendFov, weight);
        }

        /// <summary>
        /// 退出近景后调用：此刻相机已放回头部，镜头再从给定的近景位姿（头部局部坐标）平滑滑回来，
        /// 而不是从谜题机位硬切回第一人称。关闭步态（减少动态）时直接回位。
        /// </summary>
        public void BlendViewFrom(Vector3 localPosition, Quaternion localRotation, float fov)
        {
            if (HeadBob <= 0f || View == null) return;
            blendPosition = localPosition;
            blendRotation = localRotation;
            blendFov = fov;
            blendTargetFov = View.fieldOfView;
            blendTime = 0f;
        }

        /// <summary>传送、读档前用：镜头立刻回到头部，不再带着近景的偏移。</summary>
        public void SettleView()
        {
            if (ViewBlending && View != null)
            {
                View.fieldOfView = blendTargetFov;
                View.transform.SetLocalPositionAndRotation(Vector3.up * EyeHeight, Quaternion.Euler(pitch, 0, 0));
            }
            blendTime = ViewBlendDuration;
        }

        /// <summary>头顶有没有空间。低顶、门楣下不给起跳，避免把人顶进几何体。</summary>
        bool CanStandUp()
        {
            if (Body == null) return false;
            float radius = Mathf.Max(.05f, Body.radius - .04f);
            var origin = Body.bounds.center;
            float cast = Body.height * .5f + .12f;
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, cast,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>关卡重置/读档：清空动量与步态，避免落地瞬间的残余速度带进新位置。</summary>
        public void Place(Vector3 position, float yaw)
        {
            if (Body == null) Body = GetComponent<CharacterController>();
            Init();
            Body.enabled = false;
            SettleView();
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            pitch = 0;
            if (View != null)
            {
                View.transform.localRotation = Quaternion.identity;
                View.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            }
            vertical = 0f;
            planarVelocity = Vector3.zero;
            GaitPhase = 0f;
            dip = dipVelocity = 0f;
            lastGroundedAt = jumpQueuedAt = -99f;
            Seated = false;
            Body.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>退出近景/摄影/暂停后调用：不让上一段输入的速度在下一次推进里继续滑。</summary>
        public void StopMomentum()
        {
            planarVelocity = Vector3.zero;
            vertical = Mathf.Min(vertical, -2f);
            coasting = 0f;
            if (Body != null && Body.isGrounded) vertical = -2f;
        }

        public void RestoreLook(float value)
        {
            SettleView();
            pitch = Mathf.Clamp(value, -PitchLimit, PitchLimit);
            if (View != null) View.transform.localEulerAngles = new Vector3(pitch, 0, 0);
        }

        /// <summary>坐下/起身用：只改视点高度与移动开关，不改朝向，退出时能原样回来。</summary>
        public void SetEyeHeight(float height)
        {
            EyeHeight = Mathf.Max(.4f, height);
            if (View != null) View.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
        }
    }
}
