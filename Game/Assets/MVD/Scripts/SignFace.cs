using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 只渲染可正读的一面。运行时的世界文字材质使用深度测试，让墙壁和门板挡住其背后的刻字。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SignFace : MonoBehaviour
    {
        public Transform View;
        static readonly Dictionary<Font, Material> WorldMaterials = new Dictionary<Font, Material>();
        Renderer[] faces;
        TextMesh lettering;

        void Awake()
        {
            faces = GetComponentsInChildren<Renderer>(true);
            lettering = GetComponent<TextMesh>();
        }

        void LateUpdate()
        {
            var view = View != null ? View : Camera.main != null ? Camera.main.transform : null;
            if (view != null) Orient(view);
        }

        /// <summary>按给定视点开关字面。编辑期工具（巡检截图）在渲染前直接调用，
        /// 否则它们拍到的仍是上一次 Play 留下的状态。
        /// 判据是「视点是否在字面的可读侧」：TextMesh 的可读面朝自身 -Z，即 forward 的反向。
        /// 站在 -Z 一侧时 Dot(forward, 视点方向) &lt; 0，这一面才正读。</summary>
        public void Orient(Transform view)
        {
            if (view == null) return;
            if (faces == null || faces.Length == 0) faces = GetComponentsInChildren<Renderer>(true);
            bool readable = Vector3.Dot(transform.forward, view.position - transform.position) < 0f;
            if (readable && Application.IsPlaying(gameObject) && lettering != null && lettering.font != null)
                ApplyWorldMaterial();
            for (int i = 0; i < faces.Length; i++)
                if (faces[i] != null && faces[i].enabled != readable) faces[i].enabled = readable;
        }

        void ApplyWorldMaterial()
        {
            var font = lettering.font;
            if (!WorldMaterials.TryGetValue(font, out var material) || material == null)
            {
                var shader = Resources.Load<Shader>("WorldSignText");
                if (shader == null) throw new System.InvalidOperationException("缺少世界文字着色器 WorldSignText。");
                material = new Material(shader) { name = "World text · " + font.name, hideFlags = HideFlags.DontSave };
                WorldMaterials[font] = material;
            }
            var atlas = font.material.mainTexture;
            if (material.mainTexture != atlas) material.mainTexture = atlas;
            if (faces[0].sharedMaterial != material) faces[0].sharedMaterial = material;
        }
    }
}
