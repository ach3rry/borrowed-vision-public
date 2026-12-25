using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 酒馆 3dassets 的角色材质库（T02）。原 GLB 只有 dark/surface/accent/soft/metal/floor/glass
    /// 这类语义槽；这里按部件角色给独立 URP Lit 材质，不再用名字后缀猜木材/皮革。
    /// 公共库只被酒馆使用，不修改其他场景的共享材质。
    /// </summary>
    public static class TavernMaterialRoles
    {
        public const string Root = "Assets/MVD/Materials/Tavern/Roles/";
        const string Wood = "Assets/Art/Environment/Residences/RepairmanResidence/Textures/dark_wood/";
        const string Leather = "Assets/Art/Props/RoomKit/Tavern/TavernLeather.mat";

        public static Dictionary<string, Material> Ensure()
        {
            if (!AssetDatabase.IsValidFolder(Root.TrimEnd('/')))
            {
                Directory.CreateDirectory(Path.GetFullPath(Root));
                AssetDatabase.Refresh();
            }
            Configure(Wood + "Color.jpg", false, false);
            Configure(Wood + "NormalGL.jpg", true, true);
            Configure(Wood + "MetallicSmoothness.png", false, true);
            var roles = new Dictionary<string, Material>
            {
                ["WoodTop"] = WoodMat("T_WoodTop", new Color(.78f, .70f, .58f), .42f, 1.1f),
                ["WoodFrame"] = WoodMat("T_WoodFrame", new Color(.52f, .47f, .40f), .36f, 1.2f),
                ["WoodPanel"] = WoodMat("T_WoodPanel", new Color(.66f, .58f, .47f), .40f, 1.1f),
                ["DarkIron"] = Plain("T_DarkIron", "#22262A", .85f, .30f),
                ["Brass"] = Plain("T_Brass", "#B08A4A", 1f, .45f),
                ["Steel"] = Plain("T_Steel", "#A9AEB1", 1f, .55f),
                ["Stone"] = Plain("T_Stone", "#6E685C", 0f, .16f),
            };
            var leather = AssetDatabase.LoadAssetAtPath<Material>(Leather);
            roles["Leather"] = leather ? leather : Plain("T_Leather", "#5A2B25", 0f, .35f);
            return roles;
        }

        static void Configure(string path, bool normal, bool linear)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) return;
            if (importer.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default) ||
                importer.sRGBTexture == (normal || linear))
            {
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !linear;
                importer.SaveAndReimport();
            }
        }

        static Texture2D Tex(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Wood + file);

        static Material WoodMat(string name, Color tint, float smoothness, float tiling)
        {
            var material = Find(name);
            material.SetFloat("_Metallic", 0f);      // 木材是电介质
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 1f);
            material.SetTexture("_BaseMap", Tex("Color.jpg"));
            material.SetTexture("_BumpMap", Tex("NormalGL.jpg"));
            material.SetTexture("_MetallicGlossMap", Tex("MetallicSmoothness.png"));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.SetFloat("_BumpScale", .55f);
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Plain(string name, string hex, float metallic, float smoothness)
        {
            var material = Find(name);
            material.SetColor("_BaseColor", Hex(hex));
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Find(string name)
        {
            string path = Root + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out var color);
            return color;
        }
    }
}
