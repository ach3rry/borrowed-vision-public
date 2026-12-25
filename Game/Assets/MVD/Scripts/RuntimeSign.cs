using UnityEngine;

namespace Group9.MVD
{
    [RequireComponent(typeof(TextMesh))]
    public sealed class RuntimeSign : MonoBehaviour
    {
        Material material;
        void Awake()
        {
            var text = GetComponent<TextMesh>();
            text.font = MVDHUD.GetFont();
            material = new Material(GetComponent<MeshRenderer>().sharedMaterial);
            GetComponent<MeshRenderer>().sharedMaterial = material;
            Refresh(text.font);
            Font.textureRebuilt += Refresh;
        }

        public void UpdateFontAtlas()
        {
            var text = GetComponent<TextMesh>();
            text.font = MVDHUD.GetFont();
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            var renderer = GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetTexture("_MainTex", text.font.material.mainTexture);
            renderer.SetPropertyBlock(properties);
        }
        void Refresh(Font font)
        {
            if (font == MVDHUD.GetFont()) material.mainTexture = font.material.mainTexture;
        }
        void OnDestroy()
        {
            Font.textureRebuilt -= Refresh;
            if (material != null) Destroy(material);
        }
    }
}
