using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// NPC 步态同步层。唯一职责：把"根节点真实水平位移"换算成 Animator 播放倍率，
    /// 并在行走期间用脚底 IK 锁定支撑脚、按两脚误差补偿骨盆高度。
    /// 根节点位移由演出控制器管理，静立时保留原始动画姿态。
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class NpcLocomotion : MonoBehaviour
    {
        public AlphaStoryNpc Npc;
        [Tooltip("步态片段的自然速度（m/s）：Mixamo Walking 1.632m / 1.033s。")]
        public float NaturalWalkSpeed = InnerRoomTableau.WalkSpeed;
        [Range(.2f, 1.4f)] public float MinPlayback = .22f;
        [Range(1f, 2f)] public float MaxPlayback = 1.3f;
        public float PlaybackSmooth = 9f;
        [Header("脚底锁定")]
        public float RayUp = .28f;
        public float RayDown = .48f;
        public float ContactHeight = .13f;
        public float ReleaseHeight = .19f;
        public float MaxCorrection = .14f;
        public float WeightSpeed = 11f;
        public float PelvisCompensation = .55f;
        public float MaxPelvis = .045f;

        Animator anim;
        Vector3 lastPosition;
        bool sampled, walking, cached;
        float currentPlayback;
        readonly Foot left = new Foot(), right = new Foot();

        sealed class Foot
        {
            public bool locked;
            public Vector3 point;
            public float weight;
        }

        public bool Walking => walking;
        public float Playback => currentPlayback;
        /// <summary>支撑脚锁定单独开关：原地转身/起步停步时可只锁脚不改播放倍率。</summary>
        public bool FootLockEnabled;
        [Tooltip("锁脚目标沿角色前方平移的地面距离；用于纠正站姿里脚落在重心太后的情况。")]
        public float StandForwardShift;

        void Awake() { Cache(); }

        void Cache()
        {
            if (cached) return;
            anim = GetComponent<Animator>();
            cached = anim != null && anim.isHuman;
        }

        void OnEnable() { sampled = false; }

        void OnDisable() { ResetAll(); }

        public void ResetAll()
        {
            sampled = false;
            walking = false;
            currentPlayback = 1f;
            if (anim == null) return;
            anim.speed = 1f;
            left.locked = right.locked = false;
            left.weight = right.weight = 0f;
        }

        /// <summary>演出/移动控制器在进出步行态时调用；切换时清空接触采样，避免跨段拉扯。</summary>
        public void SetWalking(bool value)
        {
            if (walking == value) return;
            walking = value;
            left.locked = right.locked = false;
            left.weight = right.weight = 0f;
            sampled = false;
            // 不在这里硬写 anim.speed=1：LateUpdate 会把播放倍率平滑回 1，避免停步瞬间脚步跳相位。
        }

        void LateUpdate()
        {
            if (!cached) Cache();
            if (!cached || anim == null || !anim.isInitialized) return;
            Vector3 now = transform.position;
            if (walking && sampled && Time.deltaTime > 1e-5f)
            {
                Vector3 delta = now - lastPosition;
                delta.y = 0f;
                float actual = delta.magnitude / Time.deltaTime;
                float wanted = Mathf.Clamp(actual / Mathf.Max(.1f, NaturalWalkSpeed), MinPlayback, MaxPlayback);
                currentPlayback = Mathf.MoveTowards(currentPlayback, wanted, PlaybackSmooth * Time.deltaTime);
                anim.speed = currentPlayback;
            }
            else if (!walking)
            {
                currentPlayback = Mathf.MoveTowards(currentPlayback, 1f, PlaybackSmooth * Time.deltaTime);
                anim.speed = currentPlayback;
            }
            lastPosition = now;
            sampled = true;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0) return;
            bool lockFeet = walking || FootLockEnabled;
            if (!lockFeet) return;
            if (!cached) Cache();
            if (!cached || anim == null || !anim.isInitialized) return;

            Solve(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftFoot, anim.leftFeetBottomHeight, left);
            Solve(AvatarIKGoal.RightFoot, HumanBodyBones.RightFoot, anim.rightFeetBottomHeight, right);

            // 骨盆补偿：两脚锁定点相对当前脚骨的高差取交集，限制在 MaxPelvis，避免抬骨盆造成本来没离地的脚悬空。
            float error = 0f;
            int locked = 0;
            if (left.locked && left.weight > .5f)
            {
                Transform foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                // point 已是期望的脚踝骨世界位置（地面 + 鞋底高度），与脚踝骨当前高度比较。
                if (foot != null) { error = left.point.y - foot.position.y; locked++; }
            }
            if (right.locked && right.weight > .5f)
            {
                Transform foot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (foot != null)
                {
                    float e = right.point.y - foot.position.y;
                    error = locked == 0 ? e : Mathf.Min(error, e);
                    locked++;
                }
            }
            if (locked > 0 && Mathf.Abs(error) > 1e-4f)
            {
                Vector3 body = anim.bodyPosition;
                body.y += Mathf.Clamp(error * PelvisCompensation, -MaxPelvis, MaxPelvis);
                anim.bodyPosition = body;
            }
        }

        void Solve(AvatarIKGoal goal, HumanBodyBones bone, float sole, Foot state)
        {
            Transform foot = anim.GetBoneTransform(bone);
            if (foot == null) return;
            Vector3 origin = foot.position + Vector3.up * RayUp;
            bool hitGround = Physics.Raycast(origin, Vector3.down, out var hit, RayUp + RayDown,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float gap = hitGround ? foot.position.y - sole - hit.point.y : float.MaxValue;
            if (!hitGround || gap > ReleaseHeight) state.locked = false;
            if (!state.locked && hitGround && gap < ContactHeight)
            {
                state.point = hit.point + Vector3.up * sole + transform.forward * StandForwardShift;
                state.locked = true;
            }
            if (state.locked && Vector3.Distance(foot.position, state.point) > MaxCorrection) state.locked = false;
            float wanted = state.locked ? Mathf.Clamp01((ReleaseHeight - gap) / (ReleaseHeight - ContactHeight + .001f)) : 0f;
            state.weight = Mathf.MoveTowards(state.weight, wanted, WeightSpeed * Time.deltaTime);
            anim.SetIKPositionWeight(goal, state.weight);
            if (state.weight > .001f) anim.SetIKPosition(goal, state.point);
        }
    }
}
