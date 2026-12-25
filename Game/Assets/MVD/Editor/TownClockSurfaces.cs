using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 巨钟专用 URP 材质库（V2）：GT01 绿锈漆、GT02 涂装金属、GT03 青铜。
    /// 纹理已由开发包资源转成 2K 并于 URP 通道打包；这里只做导入设置与材质接线。
    /// 不修改共享街道材质，也不复制原始下载大包。
    /// </summary>
    public static class TownClockSurfaces
    {
        public const string Folder = "Assets/Art/Environment/Architecture/TownClock/";
        public const string Textures = Folder + "Textures/";

        public static Dictionary<string, Material> Ensure()
        {
            Configure(Textures + "GT01_Paint_Base.png", normal: false, data: false);
            Configure(Textures + "GT01_Paint_Normal.png", normal: true, data: true);
            Configure(Textures + "GT01_Paint_MS.png", normal: false, data: true);
            Configure(Textures + "GT02_Iron_Base.png", normal: false, data: false);
            Configure(Textures + "GT02_Iron_Normal.png", normal: true, data: true);
            Configure(Textures + "GT02_Iron_MS.png", normal: false, data: true);
            Configure(Textures + "GT02_Iron_AO.png", normal: false, data: true);
            Configure(Textures + "GT03_Bronze_Base.png", normal: false, data: false);
            Configure(Textures + "GT03_Bronze_Normal.png", normal: true, data: true);
            Configure(Textures + "GT03_Bronze_MS.png", normal: false, data: true);

            var surfaces = new Dictionary<string, Material>
            {
                ["Paint"] = Textured("ClockPaintRust", "GT01_Paint", 1.6f, null, 1f,
                    new Color(.82f, .88f, .84f)),
                ["Iron"] = Textured("ClockPaintedIron", "GT02_Iron", 1.4f, "GT02_Iron_AO", 1f,
                    new Color(.13f, .14f, .145f), metallic: .5f, smoothness: .55f),
                ["Bronze"] = Textured("ClockBronze", "GT03_Bronze", 1.2f, null, 1f,
                    new Color(.75f, .62f, .45f)),
                ["Brass"] = Brass(),
                ["Dial"] = Existing("ClockIvoryEnamel"),
                ["Ink"] = Existing("ClockBlackHands"),
                ["Glass"] = Glass(),
                ["OilerGlass"] = Existing("ClockOilerGlass"),
                ["Stone"] = Existing("ClockStone"),
                ["Brick"] = Existing("ClockBrick"),
            };
            surfaces["Paint"].SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(surfaces["Paint"]);
            return surfaces;
        }

        static void Configure(string path, bool normal, bool data)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new FileNotFoundException("缺少时钟贴图：" + path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal && !data;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static Texture2D Tex(string file) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + file) ??
            throw new FileNotFoundException(Textures + file);

        static Material Textured(string name, string prefix, float tiling, string ao, float occlusion,
            Color? tint = null, float metallic = 1f, float smoothness = 1f)
        {
            string path = Folder + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new MissingReferenceException("URP Lit shader missing");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            material.SetFloat("_WorkflowMode", 1f);
            material.SetTexture("_BaseMap", Tex(prefix + "_Base.png"));
            material.SetColor("_BaseColor", tint ?? Color.white);
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetTexture("_BumpMap", Tex(prefix + "_Normal.png"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_BumpScale", 1f);
            material.SetTexture("_MetallicGlossMap", Tex(prefix + "_MS.png"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 1f);
            if (ao != null)
            {
                material.SetTexture("_OcclusionMap", Tex(ao + ".png"));
                material.EnableKeyword("_OCCLUSIONMAP");
                material.SetFloat("_OcclusionStrength", occlusion);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Brass()
        {
            var material = Existing("ClockBrass");
            material.SetFloat("_WorkflowMode", 1f);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", .52f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Existing(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat") ??
            throw new FileNotFoundException(Folder + name + ".mat");

        static Material Glass()
        {
            string path = Folder + "ClockWindowGlass.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(path))
                AssetDatabase.CopyAsset(Folder + "ClockOilerGlass.mat", path);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            material.SetColor("_BaseColor", new Color(.44f, .54f, .52f, .16f));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", .88f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
