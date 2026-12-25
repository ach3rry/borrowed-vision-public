using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 眼球共用一块网格。分别限制左右眼视线相对头部的偏移。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterEyeIris : MonoBehaviour
    {
        public AlphaStoryNpc Npc;
        public Animator Animator;
        public Material EyeMaterial;

        SkinnedMeshRenderer[] eyes;
        Material instance;
        MaterialPropertyBlock block;
        Transform head, left, right;
        Vector3 headForwardLocal;
        static readonly int ForwardId = Shader.PropertyToID("_EyeForward");
        static readonly int RestId = Shader.PropertyToID("_RestForward");
        static readonly int RightForwardId = Shader.PropertyToID("_RightEyeForward");
        static readonly int EyeMidpointId = Shader.PropertyToID("_EyeMidpoint");
        static readonly int EyeAxisId = Shader.PropertyToID("_EyeAxis");
        static readonly int IrisColorId = Shader.PropertyToID("_IrisColor");

        void Awake() => Apply();

        public void Apply()
        {
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            if (Animator != null && Animator.isHuman)
            {
                head = Animator.GetBoneTransform(HumanBodyBones.Head);
                left = Animator.GetBoneTransform(HumanBodyBones.LeftEye);
                right = Animator.GetBoneTransform(HumanBodyBones.RightEye);
                if (head != null) headForwardLocal = head.InverseTransformDirection(transform.forward);
            }
            if (EyeMaterial == null) EyeMaterial = Resources.Load<Material>("CharacterEye");
            if (EyeMaterial == null || EyeMaterial.mainTexture == null)
                throw new System.InvalidOperationException("CharacterEye 缺少眼球贴图");
            if (instance == null) instance = new Material(EyeMaterial) { name = EyeMaterial.name + " (instance)" };
            instance.SetColor(IrisColorId, IrisFor(Npc != null ? Npc.PersonId : ""));
            eyes = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in eyes)
            {
                if (smr.name.Contains("high-poly")) smr.sharedMaterial = instance;
            }
            block = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (instance == null) return;
            if (Application.isPlaying) Destroy(instance);
            else DestroyImmediate(instance);
        }

        static Color IrisFor(string person) => person switch
        {
            "anthony" => new Color(.34f, .15f, .06f),
            "ivan" => new Color(.22f, .10f, .04f),
            "bishop" => new Color(.28f, .24f, .18f),
            "ferryman" => new Color(.42f, .46f, .48f),
            "repairwoman" => new Color(.26f, .20f, .10f),
            _ => new Color(.32f, .14f, .06f)
        };

        void LateUpdate()
        {
            if (instance == null || eyes == null) return;
            var forward = head != null ? head.TransformDirection(headForwardLocal) : transform.forward;
            var midpoint = head != null ? head.position : transform.position;
            var axis = transform.right;
            var leftForward = forward;
            var rightForward = forward;
            if (left != null && right != null)
            {
                midpoint = (left.position + right.position) * .5f;
                axis = (right.position - left.position).normalized;
                var view = Npc != null && Npc.LookWeight > 0f && Npc.Game != null && Npc.Game.Player != null
                    ? Npc.Game.Player.View : null;
                if (view != null)
                {
                    float angle = Npc.LookWeight * 19f * Mathf.Deg2Rad;
                    leftForward = Vector3.RotateTowards(forward, (view.transform.position - left.position).normalized, angle, 0f);
                    rightForward = Vector3.RotateTowards(forward, (view.transform.position - right.position).normalized, angle, 0f);
                }
            }
            block.SetVector(RestId, forward);
            block.SetVector(ForwardId, leftForward);
            block.SetVector(RightForwardId, rightForward);
            block.SetVector(EyeMidpointId, midpoint);
            block.SetVector(EyeAxisId, axis);
            foreach (var eye in eyes)
                if (eye != null && eye.sharedMaterial == instance) eye.SetPropertyBlock(block);
        }
    }
}
