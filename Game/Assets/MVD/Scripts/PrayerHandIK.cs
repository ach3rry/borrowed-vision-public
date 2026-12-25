using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 合十祷告的双臂 IK。掌面接触点由主教本人当前姿势的掌面几何求得（手指根、掌骨），
    /// 不写死任何世界坐标偏移回建模 rest：手骨朝向由当前掌面几何求（OnAnimatorIK），
    /// IK 求解后再在 LateUpdate 把指节世界方向 aim 到同一上举方向（不还原 rest，不穿模）。
    /// 祷告结束（ActionState 离开 Pray）时权重按 FadeOutSeconds 平滑退回 0，双手随 Idle 片段自然放下。
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class PrayerHandIK : MonoBehaviour
    {
        public AlphaStoryNpc Npc;
        [Tooltip("掌面贴合的跟随强度。1 = 完全贴合；降低可保留更多原片段的腕部朝向。")]
        [Range(0f, 1f)] public float PositionWeight = 1f;
        [Tooltip("淡入秒数：从普通站姿进入合十。")]
        public float FadeInSeconds = .38f;
        [Tooltip("淡出秒数：祷告结束后双手随动画自然放下，不再由 IK 牵引。")]
        public float FadeOutSeconds = .9f;
        [Tooltip("肘提示外扩距离，按肩宽比例计算后乘此系数。")]
        public float ElbowOut = .34f;
        [Tooltip("把重定向后仍张开的四指向上对齐的强度。0 = 完全沿用片段；1 = 完全对齐到手指上举。")]
        [Range(0f, 1f)] public float FingerAlignWeight = .55f;
        [Tooltip("拇指朝掌心内侧交叠的强度；保持双手合十时不向外支开。")]
        [Range(0f, 1f)] public float ThumbAlignWeight = .55f;

        Animator anim;
        Transform leftHand, rightHand, leftMiddle, rightMiddle, leftIndex, rightIndex, leftPinky, rightPinky;
        Transform leftUpper, rightUpper, chest;
        FingerChain[] leftFingers, rightFingers, leftThumbs, rightThumbs;
        float weight;
        bool cached;
        Vector3 leftElbowHint, rightElbowHint;
        Quaternion leftTargetRot, rightTargetRot;
        bool hasTargetRot;

        struct FingerChain
        {
            public HumanBodyBones ProximalBone;
            public HumanBodyBones MiddleBone;
            public HumanBodyBones DistalBone;
            public Transform Proximal;
            public Transform Middle;
            public Transform Distal;
        }

        public float Weight => weight;

        // 验收诊断：最后一次解算的接触点与左右手 IK 目标。
        public Vector3 LastContact { get; private set; }
        public Vector3 LastLeftGoal { get; private set; }
        public Vector3 LastRightGoal { get; private set; }

        void Awake() { Cache(); }

        void Cache()
        {
            if (cached) return;
            anim = GetComponent<Animator>();
            if (anim == null || !anim.isHuman) return;
            leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            leftMiddle = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            rightMiddle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            leftIndex = anim.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            rightIndex = anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            leftPinky = anim.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            rightPinky = anim.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            leftUpper = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            leftFingers = BuildFingers(true);
            rightFingers = BuildFingers(false);
            leftThumbs = BuildThumb(true);
            rightThumbs = BuildThumb(false);
            cached = leftHand != null && rightHand != null && chest != null;
        }

        void OnDisable()
        {
            // Unity 每帧 OnAnimatorIK 之前会把 IK 权重清零；组件禁用后自然归零，
            // 这里不再在回调外写 IK（会触发 "should only be done in OnAnimatorIK" 警告）。
            weight = 0f;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0) return;
            if (!cached) Cache();
            if (!cached || anim == null || !anim.isInitialized) return;

            bool praying = Npc != null && Npc.ActionState == "Pray";
            float target = praying ? 1f : 0f;
            float seconds = praying ? Mathf.Max(.05f, FadeInSeconds) : Mathf.Max(.05f, FadeOutSeconds);
            weight = Mathf.MoveTowards(weight, target, Time.deltaTime / seconds);
            if (weight <= .001f)
            {
                SetWeights(0f);
                return;
            }

            // 掌面几何全部由当前骨骼实测：掌心中点、掌宽（食指根→小指根）、手指方向与掌面法线。
            Vector3 lp = PalmPoint(leftHand, leftMiddle, leftIndex, leftPinky,
                out Vector3 ln, out float leftWidth, out Vector3 leftAlong);
            Vector3 rp = PalmPoint(rightHand, rightMiddle, rightIndex, rightPinky,
                out Vector3 rn, out float rightWidth, out Vector3 rightAlong);

            // Mixamo 的祷告片段让两手手指横向交叉、掌心朝向前后，单靠平移只会把交叉的手堆在一起。
            // 实测该骨架在 T pose 下两手的 cross(index-pinky, middle-wrist) 同向：把两侧都对齐 +right，
            // 左手的 raw normal 是掌心→朝内，右手的 raw normal 是手背→掌心朝内，于是掌面相对。
            Vector3 targetFinger = (transform.up + transform.forward * .12f).normalized;
            Vector3 targetNormal = transform.right;
            Quaternion leftCorrection = AlignHand(leftAlong, ln, targetFinger, targetNormal);
            Quaternion rightCorrection = AlignHand(rightAlong, rn, targetFinger, targetNormal);
            Quaternion leftRot = leftCorrection * leftHand.rotation;
            Quaternion rightRot = rightCorrection * rightHand.rotation;

            // 目标位置在校正后的朝向下重新求解：掌心按自身掌宽留出厚度，掌面在 contact 处相接。
            Vector3 contact = (lp + rp) * .5f;
            Vector3 leftLocalPalm = Quaternion.Inverse(leftHand.rotation) * (lp - leftHand.position);
            Vector3 rightLocalPalm = Quaternion.Inverse(rightHand.rotation) * (rp - rightHand.position);
            Vector3 leftPalmCenter = contact - transform.right * (leftWidth * .20f);
            Vector3 rightPalmCenter = contact + transform.right * (rightWidth * .20f);
            Vector3 leftGoal = leftPalmCenter - (leftRot * leftLocalPalm);
            Vector3 rightGoal = rightPalmCenter - (rightRot * rightLocalPalm);
            LastContact = contact; LastLeftGoal = leftGoal; LastRightGoal = rightGoal;

            // 肘提示按肩宽与肩腕距离求得，向外并略低，避免 IK 把肘夹到躯干或反折。
            float shoulderSpan = leftUpper != null && rightUpper != null
                ? Vector3.Distance(leftUpper.position, rightUpper.position) : .36f;
            leftElbowHint = ElbowHint(leftUpper, leftHand.position, -transform.right, shoulderSpan);
            rightElbowHint = ElbowHint(rightUpper, rightHand.position, transform.right, shoulderSpan);

            float w = weight;
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, leftElbowHint);
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, rightElbowHint);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, w);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, leftGoal);
            anim.SetIKPosition(AvatarIKGoal.RightHand, rightGoal);
            // 人物缩放后 IK 手臂行程变大，pre-IK 的 SetBoneLocalRotation / SetIKRotation 都会把掌面朝向带偏。
            // 这里只让 IK 摆腕位置，目标世界朝向存到 LateUpdate（IK 之后）再写手骨并 aim 指节。
            leftTargetRot = leftRot; rightTargetRot = rightRot; hasTargetRot = true;
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w * PositionWeight);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w * PositionWeight);
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        }

        /// <summary>
        /// IK 求解完成后（LateUpdate）再做指节 aim：直接把每节指骨的世界朝向旋到同一上举方向。
        /// 不用 IK 前的父骨旋转做变换，避免重定向后的拇指/末节被扭成爪；这里不恢复建模 rest。
        /// </summary>
        void LateUpdate()
        {
            if (!cached || weight <= .001f) return;
            if (hasTargetRot)
            {
                float rw = Mathf.Clamp01(weight);
                leftHand.rotation = Quaternion.Slerp(leftHand.rotation, leftTargetRot, rw);
                rightHand.rotation = Quaternion.Slerp(rightHand.rotation, rightTargetRot, rw);
            }
            Vector3 target = (transform.up + transform.forward * .12f).normalized;
            AimFingerChains(leftFingers, target, Mathf.Clamp01(weight * FingerAlignWeight));
            AimFingerChains(rightFingers, target, Mathf.Clamp01(weight * FingerAlignWeight));
            AimFingerChains(leftThumbs, target, Mathf.Clamp01(weight * ThumbAlignWeight));
            AimFingerChains(rightThumbs, target, Mathf.Clamp01(weight * ThumbAlignWeight));
        }

        void AimFingerChains(FingerChain[] chains, Vector3 target, float blend)
        {
            if (chains == null || blend <= .001f) return;
            foreach (var chain in chains)
            {
                AimSegment(chain.Proximal, chain.Middle, target, blend);
                AimSegment(chain.Middle, chain.Distal, target, blend);
                if (chain.Distal != null && chain.Distal.childCount > 0)
                    AimSegment(chain.Distal, chain.Distal.GetChild(0), target, blend);
            }
        }

        void AimSegment(Transform segment, Transform next, Vector3 target, float blend)
        {
            if (segment == null || next == null) return;
            Vector3 current = next.position - segment.position;
            if (current.sqrMagnitude < 1e-6f) return;
            current.Normalize();
            Quaternion delta = Quaternion.FromToRotation(current, target);
            segment.rotation = Quaternion.Slerp(segment.rotation, delta * segment.rotation, blend);
        }

        void SetWeights(float w)
        {
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
        }

        FingerChain[] BuildFingers(bool left)
        {
            var defs = left
                ? new[]
                {
                    (HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal),
                    (HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal),
                    (HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal),
                    (HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal)
                }
                : new[]
                {
                    (HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal),
                    (HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal),
                    (HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal),
                    (HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal)
                };
            var chains = new FingerChain[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var proximal = anim.GetBoneTransform(defs[i].Item1);
                if (proximal == null) continue;
                chains[i] = new FingerChain
                {
                    ProximalBone = defs[i].Item1,
                    MiddleBone = defs[i].Item2,
                    DistalBone = defs[i].Item3,
                    Proximal = proximal,
                    Middle = anim.GetBoneTransform(defs[i].Item2),
                    Distal = anim.GetBoneTransform(defs[i].Item3)
                };
            }
            return chains;
        }

        FingerChain[] BuildThumb(bool left)
        {
            var chain = new FingerChain[1];
            var proximal = anim.GetBoneTransform(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
            if (proximal != null)
            {
                chain[0] = new FingerChain
                {
                    ProximalBone = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal,
                    MiddleBone = left ? HumanBodyBones.LeftThumbIntermediate : HumanBodyBones.RightThumbIntermediate,
                    DistalBone = left ? HumanBodyBones.LeftThumbDistal : HumanBodyBones.RightThumbDistal,
                    Proximal = proximal,
                    Middle = anim.GetBoneTransform(left ? HumanBodyBones.LeftThumbIntermediate : HumanBodyBones.RightThumbIntermediate),
                    Distal = anim.GetBoneTransform(left ? HumanBodyBones.LeftThumbDistal : HumanBodyBones.RightThumbDistal)
                };
            }
            return chain;
        }

        static Vector3 PalmPoint(Transform hand, Transform middle, Transform index, Transform pinky,
            out Vector3 normal, out float width, out Vector3 along)
        {
            if (hand == null) { normal = Vector3.forward; width = .08f; along = Vector3.up; return Vector3.zero; }
            Vector3 raw = middle != null ? middle.position - hand.position : hand.forward;
            if (raw.sqrMagnitude < 1e-6f) raw = hand.forward;
            along = raw.normalized;
            Vector3 across = index != null && pinky != null ? index.position - pinky.position : hand.right;
            width = across.magnitude;
            if (width < 1e-4f) width = .08f;
            normal = Vector3.Cross(across.normalized, along).normalized;
            return hand.position + raw * .45f;
        }

        /// <summary>求一个纯旋转：把当前手指方向转到 targetFinger，同时把当前叉积法线转到 targetNormal。</summary>
        static Quaternion AlignHand(Vector3 along, Vector3 normal, Vector3 targetFinger, Vector3 targetNormal)
        {
            Vector3 fromUp = Vector3.ProjectOnPlane(normal, along);
            Vector3 toUp = Vector3.ProjectOnPlane(targetNormal, targetFinger);
            if (fromUp.sqrMagnitude < 1e-6f) fromUp = Vector3.up;
            if (toUp.sqrMagnitude < 1e-6f) toUp = Vector3.up;
            Quaternion from = Quaternion.LookRotation(along.normalized, fromUp.normalized);
            Quaternion to = Quaternion.LookRotation(targetFinger.normalized, toUp.normalized);
            return to * Quaternion.Inverse(from);
        }

        Vector3 ElbowHint(Transform shoulder, Vector3 hand, Vector3 outward, float shoulderSpan)
        {
            if (shoulder == null) return hand;
            Vector3 basePoint = Vector3.Lerp(shoulder.position, hand, .42f);
            float span = Mathf.Max(.2f, shoulderSpan);
            return basePoint + outward * (span * ElbowOut) + Vector3.down * (span * .12f);
        }
    }
}
