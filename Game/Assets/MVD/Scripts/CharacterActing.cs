using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>人物表演状态。动画片段仍由 Animator 播，这里是表演层自己的状态。</summary>
    public enum PerformanceState { Idle, LookAround, Notice, Listen, Talk, Walk, Pray, Turn, Recover, Drowsy }

    /// <summary>面部表情通道。模型没有表情 blendshape，先保留接口；实现方挂 ICharacterFace 即可接入。</summary>
    public enum FaceExpression { Neutral, Warm, Worried, Stern, Grief }

    public interface ICharacterFace
    {
        void SetExpression(FaceExpression expression, float weight);
    }

    /// <summary>
    /// 对话表演层：在 Animator 写好的姿势上叠小角度增量。
    ///   · 状态机：Idle / LookAround / Notice / Listen / Talk / Walk / Pray
    ///   · 下颌按音节开合；说话点头、手臂强调；呼吸
    ///   · 手指放松/说话时右手打拍子，手腕小幅摆动
    ///   · 眼神接口（默认关闭，眼骨轴向待确认）
    ///   · 面部表情接口（无 morph 时默认无操作）
    /// 所有增量在 LateUpdate 里叠加；下颌/手指用静止旋转做绝对基准，避免骨骼没有关键帧时逐帧累积。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterActing : MonoBehaviour
    {
        public AlphaStoryNpc Npc;
        public Animator Animator;
        [Tooltip("有面部 morph 时由它驱动下颌/口型，本脚本不再转 Jaw 骨。")]
        public CharacterFaceMorphs Face;
        [Tooltip("看向的目标；一般留空，运行时取玩家相机。")]
        public Transform View;

        [Header("幅度（度）")]
        public float JawAngle = 15f;
        public float HeadNod = 2.6f;
        public float ArmBeat = 3.4f;
        public float EyeYaw = 0f;
        public float EyePitch = 0f;
        public float FingerCurl = 16f;
        public float FingerBeat = 22f;
        [Tooltip("未逐指校准前默认关闭：程序化手指会覆盖动画曲线，容易反关节。")]
        public bool ProceduralHands = false;

        public PerformanceState State { get; private set; } = PerformanceState.Idle;
        public FaceExpression Expression { get; private set; } = FaceExpression.Neutral;

        Transform jaw, head, neck, chest, spine, leftEye, rightEye, leftUpper, leftLower, rightUpper, rightLower;
        Transform leftHand, rightHand;
        Finger[] leftFingers, rightFingers;
        ICharacterFace[] faces;
        float seed;
        float jawNow;
        float speakUntil;
        float stateSince;
        float gazeYaw, gazePitch;
        // 每人不同的张望节奏：主教沉稳、摆渡人近乎静止、安东尼/伊万更活。
        float glanceAmplitude = 8f, glanceRate = 1.2f, nodRate = 1f;
        bool cached;

        struct Finger
        {
            public Transform bone;
            public Quaternion rest;
            public float phase;
        }

        // 下颌/眼球在 Mixamo 片段里多半没有关键帧。用静止旋转做基准（绝对赋值）。
        Quaternion jawRest, leftEyeRest, rightEyeRest;
        bool restCaptured;

        // 取证/测试用：固定时间与说话状态，不依赖 PlayMode 的 Time.time。
        float captureTime = -1f;
        bool captureSpeaking;

        void Awake()
        {
            seed = Random.value * 37f;
            Cache();
        }

        public bool Speaking => captureTime >= 0f ? captureSpeaking : (Npc != null && Npc.VoicingLine) || Time.time < speakUntil;

        /// <summary>测试或剧情演出里手动说一小段。</summary>
        public void SpeakFor(float seconds) => speakUntil = Mathf.Max(speakUntil, Time.time + Mathf.Max(.1f, seconds));

        /// <summary>面部表情入口。没有实现 ICharacterFace 时只记录状态。</summary>
        public void SetExpression(FaceExpression expression, float weight = 1f)
        {
            Expression = expression;
            if (faces == null)
            {
                var list = new List<ICharacterFace>();
                foreach (var behaviour in GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour is ICharacterFace face) list.Add(face);
                faces = list.ToArray();
            }
            foreach (var face in faces) face.SetExpression(expression, weight);
        }

        /// <summary>取证用：按给定时间和说话状态摆一帧。</summary>
        public void CapturePose(float time, bool speaking)
        {
            captureTime = time;
            captureSpeaking = speaking;
            Cache();
            ApplyPose(time);
        }

        void Cache()
        {
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (Animator == null || !Animator.avatar || !Animator.avatar.isValid || !Animator.isHuman) return;
            if (View == null && Npc != null && Npc.Game != null && Npc.Game.Player != null && Npc.Game.Player.View != null)
                View = Npc.Game.Player.View.transform;
            if (cached) return;
            jaw = Animator.GetBoneTransform(HumanBodyBones.Jaw);
            head = Animator.GetBoneTransform(HumanBodyBones.Head);
            neck = Animator.GetBoneTransform(HumanBodyBones.Neck);
            spine = Animator.GetBoneTransform(HumanBodyBones.Spine);
            leftEye = Animator.GetBoneTransform(HumanBodyBones.LeftEye);
            rightEye = Animator.GetBoneTransform(HumanBodyBones.RightEye);
            leftUpper = Animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpper = Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftLower = Animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            rightLower = Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            leftHand = Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = Animator.GetBoneTransform(HumanBodyBones.RightHand);
            chest = Animator.GetBoneTransform(HumanBodyBones.Chest);
            leftFingers = CollectFingers(leftHand);
            rightFingers = CollectFingers(rightHand);
            ApplyPersonality();
            if (GetComponent<CharacterEyeIris>() == null && HasEyeMesh())
            {
                var eye = gameObject.AddComponent<CharacterEyeIris>();
                eye.Npc = Npc; eye.Animator = Animator; eye.Apply();
            }
            if (Face == null) Face = GetComponent<CharacterFaceMorphs>();
            if (Face == null && HasFaceMorphs())
            {
                Face = gameObject.AddComponent<CharacterFaceMorphs>();
                Face.Npc = Npc;
                Face.Animator = Animator;
                Face.Acting = this;
            }
            // 12-19 用户：不要任何走动/移动动作系统。不再自动挂 NpcLocomotion 或 PrayerHandIK；
            // 人物由 AlphaStoryNpc 冻在第一帧站姿，只保留说话口型与轻微头颈表情。
            // 12-20：下巴 rest 必须在 Animator 还没摆出 Idle 首帧前取，否则会把 Idle 的张口当成 rest。
            if (!restCaptured)
            {
                if (jaw) jawRest = jaw.localRotation;
                if (leftEye != null) leftEyeRest = leftEye.localRotation;
                if (rightEye != null) rightEyeRest = rightEye.localRotation;
                restCaptured = true;
            }
            cached = head != null;
        }

        static Finger[] CollectFingers(Transform hand)
        {
            if (hand == null) return System.Array.Empty<Finger>();
            var list = new List<Finger>();
            int index = 0;
            foreach (var bone in hand.GetComponentsInChildren<Transform>())
            {
                if (bone == hand) continue;
                var n = bone.name;
                if (!(n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring")
                      || n.Contains("Pinky") || n.Contains("Thumb"))) continue;
                list.Add(new Finger { bone = bone, rest = bone.localRotation, phase = index++ * .7f });
            }
            return list.ToArray();
        }

        void LateUpdate()
        {
            if (captureTime >= 0f) { ApplyPose(captureTime); return; }
            if (!cached || !View) Cache();
            if (!cached || !Animator || !Animator.isActiveAndEnabled || !Animator.isInitialized || !Animator.hasTransformHierarchy) return;
            // 根位置由移动/演出控制器独占；这里不再用脚骨高度平移整个模型（旧做法造成逐帧漂移和脚底抖动）。
            ApplyPose(Time.time);
        }

        PerformanceState DetermineState()
        {
            if (captureTime >= 0f) return captureSpeaking ? PerformanceState.Talk : PerformanceState.Idle;
            if (Speaking) return PerformanceState.Talk;
            if (Npc == null) return PerformanceState.Idle;
            if (Npc.Activity == "walking") return PerformanceState.Walk;
            if (Npc.ActionState == "Turn") return PerformanceState.Turn;
            if (Npc.Talking) return PerformanceState.Listen;
            if (Npc.LookWeight > .06f)
                return PerformanceState.Notice;
            if (Npc.ActionState == "Recover") return PerformanceState.Recover;
            if (Npc.ActionState == "Drowsy") return PerformanceState.Drowsy;
            if (Npc.ActionState == "LookAround") return PerformanceState.LookAround;
            return PerformanceState.Idle;
        }

        void ApplyPose(float time)
        {
            if (!cached) return;
            if (!restCaptured)
            {
                if (jaw) jawRest = jaw.localRotation;
                if (leftEye != null) leftEyeRest = leftEye.localRotation;
                if (rightEye != null) rightEyeRest = rightEye.localRotation;
                restCaptured = true;
            }

            var next = DetermineState();
            if (next != State) { State = next; stateSince = time; }
            bool talking = State == PerformanceState.Talk;
            bool listening = State == PerformanceState.Listen;

            // 口型：音节包络，开合有快有慢，不是匀速。
            float openness = talking ? Syllable(time) : 0f;
            jawNow = captureTime >= 0f ? openness : Mathf.MoveTowards(jawNow, openness, Time.deltaTime * 18f);
            // 有 ARKit/viseme morph 时由 CharacterFaceMorphs 驱动嘴部，避免骨骼 + morph 双重张开。
            bool morphJaw = Face != null && Face.HasMorphs;
            if (jaw) jaw.localRotation = morphJaw ? jawRest : jawRest * Quaternion.Euler(jawNow * JawAngle, 0f, 0f);

            // 说话时点头/侧倾；倾听时更轻的回应点头。
            float nod = talking
                ? Mathf.Sin(time * 2.3f * nodRate + seed) * .7f + Mathf.Sin(time * 5.1f * nodRate + seed * .7f) * .3f
                : listening ? Mathf.Sin(time * 1.7f * nodRate + seed) * .35f
                : Mathf.Sin(time * .6f * nodRate + seed) * .35f;
            float tilt = talking
                ? Mathf.Sin(time * 1.1f * nodRate + seed * 1.3f) * .5f
                : Mathf.Sin(time * .43f * nodRate + seed) * .25f;
            nod *= .55f; tilt *= .55f;
            Multiply(head, Quaternion.Euler(nod * HeadNod, 0f, tilt * HeadNod));
            Multiply(neck, Quaternion.Euler(nod * HeadNod * .25f, 0f, tilt * HeadNod * .25f));

            // 呼吸。
            Multiply(spine, Quaternion.Euler(Mathf.Sin(time * 1.55f + seed) * .22f, 0f, 0f));

            // 在动画写完骨骼后按角色根的朝向分配视线，避免依赖各模型不同的头骨轴。
            if (Npc && View && head && captureTime < 0f)
            {
                Vector3 toEye = transform.InverseTransformDirection(View.position - head.position);
                float weight = State == PerformanceState.Pray || State == PerformanceState.Walk || Npc.ActionState == "Pray" ? 0 : Npc.LookWeight;
                float yaw = Mathf.Clamp(Mathf.Atan2(toEye.x, toEye.z) * Mathf.Rad2Deg, -25, 25);
                float pitch = Mathf.Clamp(-Mathf.Atan2(toEye.y, new Vector2(toEye.x, toEye.z).magnitude) * Mathf.Rad2Deg, -16, 12);
                float follow = 1 - Mathf.Exp(-7f * Time.deltaTime);
                gazePitch = Mathf.Lerp(gazePitch, pitch * weight, follow);
                float glance = State == PerformanceState.LookAround
                    ? glanceAmplitude * Mathf.Sin(time * glanceRate + seed) : 0f;
                gazeYaw = Mathf.Lerp(gazeYaw, yaw * weight + glance, follow);
                var turn = Quaternion.AngleAxis(gazeYaw, transform.up) * Quaternion.AngleAxis(gazePitch, transform.right);
                if (chest) chest.rotation = Quaternion.Slerp(Quaternion.identity, turn, .05f) * chest.rotation;
                if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, .20f) * neck.rotation;
                head.rotation = Quaternion.Slerp(Quaternion.identity, turn, neck ? .72f : 1f) * head.rotation;
            }

            // 手臂/手指的手势与朝向由 Animator 动画片段独占（真实动捕 TalkGesture / Talk 等）。
            // 旧版每帧把手臂与手指 Slerp 回建模 rest，等于把全部动画手势抹掉；已删除。
            // 只在显式打开 ProceduralHands 的调试/缺动画环境下才允许程序手指。
            if (ProceduralHands && State != PerformanceState.Walk && State != PerformanceState.Pray)
                ApplyHands(time, talking);

            // 双眼看向玩家（按头部局部坐标算，再夹在小角度里）。
            if (head != null && (EyeYaw > 0f || EyePitch > 0f))
            {
                float weight = View != null && Npc != null ? Npc.LookWeight : 0f;
                var local = weight > 0f ? head.InverseTransformPoint(View.position) : Vector3.forward;
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(.01f, local.z)) * Mathf.Rad2Deg, -EyeYaw, EyeYaw);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, Mathf.Max(.01f, new Vector2(local.x, local.z).magnitude)) * Mathf.Rad2Deg,
                    -EyePitch, EyePitch);
                var aim = Quaternion.Euler(pitch * weight, yaw * weight, 0f);
                if (leftEye != null) leftEye.localRotation = leftEyeRest * aim;
                if (rightEye != null) rightEye.localRotation = rightEyeRest * aim;
            }

            // 12-19 起主教不做合十手势（不挂 PrayerHandIK），只保留动画片段自带的站姿与说话动作。
        }

        void ApplyHands(float time, bool talking)
        {
            float baseCurl = talking ? FingerCurl * .8f : FingerCurl * .55f;
            for (int i = 0; i < leftFingers.Length; i++)
                leftFingers[i].bone.localRotation = leftFingers[i].rest * Quaternion.Euler(0f, 0f, baseCurl);
            for (int i = 0; i < rightFingers.Length; i++)
            {
                float beat = talking ? Mathf.Max(0f, Mathf.Sin(time * 3.4f + rightFingers[i].phase)) : 0f;
                float curl = baseCurl + FingerBeat * beat;
                rightFingers[i].bone.localRotation = rightFingers[i].rest * Quaternion.Euler(0f, 0f, curl);
            }
            if (talking)
            {
                Multiply(rightHand, Quaternion.Euler(0f, 0f, Mathf.Sin(time * 2.1f + seed) * 3f));
                Multiply(leftHand, Quaternion.Euler(0f, 0f, Mathf.Sin(time * 1.6f + seed) * 2f));
            }
        }

        float Syllable(float time)
        {
            float syllable = Mathf.Abs(Mathf.Sin(time * 10.4f + seed + Mathf.PerlinNoise(time * 2.1f, seed) * 5f));
            float phrase = .45f + .55f * Mathf.PerlinNoise(time * 1.6f, seed + 9f);
            return Mathf.Clamp01(syllable * phrase);
        }

        /// <summary>按人物区分幅度；人物身份来自 AlphaStoryNpc.PersonId。</summary>
        void ApplyPersonality()
        {
            string person = Npc != null ? Npc.PersonId : "";
            switch (person)
            {
                // 头/手幅度之外，再区分张望节奏：同一段片段不会被五个人用同一种频率摆头。
                case "anthony": HeadNod = 2.6f; ArmBeat = 3.4f; FingerCurl = 16f; glanceAmplitude = 9f; glanceRate = 1.35f; nodRate = 1.15f; break;
                case "ivan": HeadNod = 3.2f; ArmBeat = 4.2f; FingerCurl = 18f; glanceAmplitude = 11f; glanceRate = 1.5f; nodRate = 1.25f; break;
                case "bishop": HeadNod = 1.6f; ArmBeat = 2.0f; FingerCurl = 12f; glanceAmplitude = 4f; glanceRate = .65f; nodRate = .7f; break;
                case "ferryman": HeadNod = 1.2f; ArmBeat = 1.4f; FingerCurl = 8f; glanceAmplitude = 0f; glanceRate = 0f; nodRate = .45f; break;
                case "repairwoman": HeadNod = 2.4f; ArmBeat = 3.0f; FingerCurl = 15f; glanceAmplitude = 8f; glanceRate = 1.2f; nodRate = 1f; break;
            }
        }

        bool HasEyeMesh()
        {
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.name.Contains("high-poly")) return true;
            return false;
        }

        bool HasFaceMorphs()
        {
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null) continue;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                    if (mesh.GetBlendShapeName(i) == "jawOpen") return true;
            }
            return false;
        }

        static void Multiply(Transform bone, Quaternion delta)
        {
            if (bone != null) bone.localRotation *= delta;
        }
    }
}
