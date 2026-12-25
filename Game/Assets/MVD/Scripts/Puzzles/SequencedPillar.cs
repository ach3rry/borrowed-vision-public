using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 单根可推动的石柱。负责自己的下沉动画、刻纹亮灭和碰撞同步；
    /// 顺序判定在 PillarSequencePuzzle，柱子本身不保存答案。
    ///
    /// 碰撞：碰撞体挂在会移动的节点下，动画跑完调一次 Physics.SyncTransforms()，
    /// 保证下沉后的可交互高度与射线检测立刻一致（#77 明确要求「动画后更新碰撞」）。
    /// </summary>
    public sealed class SequencedPillar : MonoBehaviour, IInteractable
    {
        public PillarSequencePuzzle Controller;
        [Tooltip("稳定 ID，答案里用的就是它（如 I / II / III / IV）")]
        public string PillarId = "I";
        public string Label = "推动石柱";
        [Tooltip("会移动的节点（碰撞体、网格都挂在它下面）")]
        public Transform Sink;
        [Tooltip("刻纹材质所在的渲染器，按下时亮起")]
        public Renderer Seal;
        public float SinkDepth = .075f;
        public float Speed = .32f;
        public Color Dormant = new Color(.16f, .17f, .17f);
        public Color PressedTint = new Color(.85f, .62f, .28f);

        public string Prompt => $"{Label} · {PillarId}";
        public bool Pressed { get; private set; }

        Vector3 restPosition;
        bool settled = true;
        MaterialPropertyBlock block;

        void Awake()
        {
            if (Sink == null) Sink = transform;
            restPosition = Sink.localPosition;
            if (Controller == null) Controller = GetComponentInParent<PillarSequencePuzzle>();
        }

        public void Interact()
        {
            if (Controller == null) { Debug.LogWarning($"{name} 没有接 PillarSequencePuzzle。", this); return; }
            Controller.Click(this);
        }

        public void SetPressed(bool pressed)
        {
            if (Pressed == pressed) return;
            Pressed = pressed;
            settled = false;
            Tint(pressed ? PressedTint : Dormant);
        }

        public void SnapPressed(bool pressed)
        {
            Pressed = pressed;
            Tint(pressed ? PressedTint : Dormant);
            Sink.localPosition = restPosition + (pressed ? Vector3.down * SinkDepth : Vector3.zero);
            settled = true;
            Physics.SyncTransforms();
        }

        void Update()
        {
            if (Sink == null) return;
            var target = restPosition + (Pressed ? Vector3.down * SinkDepth : Vector3.zero);
            if ((Sink.localPosition - target).sqrMagnitude < 1e-8f)
            {
                if (!settled) { settled = true; Physics.SyncTransforms(); }
                return;
            }
            Sink.localPosition = Vector3.MoveTowards(Sink.localPosition, target, Speed * Time.deltaTime);
        }

        void Tint(Color color)
        {
            if (Seal == null) return;
            // 用属性块改颜色，不动共享材质（工程规矩：不就地改共享材质）。
            block ??= new MaterialPropertyBlock();
            Seal.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            block.SetColor("_EmissionColor", color * (Pressed ? .55f : .05f));
            Seal.SetPropertyBlock(block);
        }
    }
}
