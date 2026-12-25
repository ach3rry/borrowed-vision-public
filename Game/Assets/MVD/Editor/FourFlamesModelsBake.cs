using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 四焰开发包的六个正式 Prefab（P01/CH01/BK02/CR01/BR01 + 炭床）：
    /// 从 Assets/BorrowedVision/FourFlames/Models 的 FBX 生成材质与 Prefab，根在底部中心、旋转归零、Y-up、-Z 朝玩家。
    /// 贴图导入设置（sRGB / Normal / 线性通道）也在这里统一设好，避免粉材质或法线发灰。
    /// </summary>
    public static class FourFlamesModelsBake
    {
        const string Root = "Assets/BorrowedVision/FourFlames/";
        const string Models = Root + "Models/";
        const string Textures = Root + "Textures/";
        const string Materials = Root + "Materials/";
        const string Prefabs = Models;

        [MenuItem("Tools/Group 9/Fire/Build Four Flames Model Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Materials);
            ConfigureTextures();
            var stone = Stone();
            Pedestal(stone);
            Chalice();
            Bible();
            Cross();
            Brazier();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FourFlamesModels] PREFABS_SAVED");
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                bool normal = path.Contains("Normal") || path.Contains("M01_Rock_Normal");
                bool linear = normal || path.Contains("ARM") || path.Contains("Metallic") ||
                              path.Contains("Roughness") || path.Contains("AO");
                var settings = importer.textureType != TextureImporterType.Default ||
                               importer.sRGBTexture != !linear || importer.maxTextureSize != 2048 ||
                               (normal && importer.textureType != TextureImporterType.NormalMap);
                if (!settings) continue;
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !linear;
                importer.alphaIsTransparency = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        static Texture2D Tex(string name)
        {
            foreach (string ext in new[] { ".png", ".jpg" })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ext);
                if (texture) return texture;
            }
            throw new FileNotFoundException("缺少贴图：" + name);
        }

        static Material Lit(string name, string baseTex, string normal = null, string metal = null,
            string occlusion = null, Color? tint = null, float metallic = 0f, float smoothness = .35f)
        {
            string path = Materials + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            material.SetTexture("_BaseMap", baseTex != null ? Tex(baseTex) : null);
            material.SetColor("_BaseColor", tint ?? Color.white);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (normal != null) { material.SetTexture("_BumpMap", Tex(normal)); material.EnableKeyword("_NORMALMAP"); }
            else material.DisableKeyword("_NORMALMAP");
            if (metal != null)
            {
                material.SetTexture("_MetallicGlossMap", Tex(metal));
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (occlusion != null) { material.SetTexture("_OcclusionMap", Tex(occlusion)); material.EnableKeyword("_OCCLUSIONMAP"); }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Stone() =>
            Lit("M01_Stone", "M01_Rock_BaseColor", "M01_Rock_Normal", "M01_Rock_ARM", "M01_Rock_ARM",
                metallic: .02f, smoothness: .22f);

        static GameObject Instance(string fbx)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + fbx + ".fbx");
            if (!model) throw new FileNotFoundException("缺少模型：" + Models + fbx + ".fbx");
            var root = new GameObject(fbx);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Model";
            return root;
        }

        /// <summary>把模型子物体按包围盒缩放到目标真实尺寸，底面落地、水平居中；外壳根保持单位缩放。</summary>
        static Bounds Fit(GameObject root, float height = 0f, float width = 0f)
        {
            var model = root.transform.Find("Model");
            Physics.SyncTransforms();
            var bounds = Bounds(model);
            float size = height > 0f ? bounds.size.y : bounds.size.x;
            float factor = (height > 0f ? height : width) / Mathf.Max(.0001f, size);
            model.localScale *= factor;
            Physics.SyncTransforms();
            bounds = Bounds(model);
            model.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            Physics.SyncTransforms();
            return Bounds(model);
        }

        static Bounds Bounds(Transform model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("模型没有渲染器：" + model.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static GameObject Save(GameObject root)
        {
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            string path = Prefabs + root.name + ".prefab";
            AssetDatabase.DeleteAsset(path);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (!prefab) throw new IOException("Prefab 保存失败：" + path);
            Debug.Log("[FourFlamesModels] " + path);
            return prefab;
        }

        static void Pedestal(Material stone)
        {
            var root = Instance("P01");
            root.name = "Pedestal_P01";
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = stone;
            var bounds = Fit(root, height: 1.15f);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
            Save(root);
        }

        static void Chalice()
        {
            var root = Instance("CH01");
            root.name = "Chalice_CH01";
            Fit(root, height: .27f);
            string[] parts = { "MZM_D_S_63_Kielich_czasza_edit08w", "MZM_D_S_63_Kielich_podstawa_edit10w",
                "MZM_D_S_63_Kielich_uchwyt_edit08w", "MZM_D_S_63_Kielich_sruba_edit08w" };
            string[] textures = { "CH01_czasza_edit09w", "CH01_podstawa_edit10w", "CH01_uchwyt_edit08w", "CH01_sruba_edit08w" };
            for (int i = 0; i < parts.Length; i++)
            {
                var part = root.GetComponentsInChildren<Transform>(true);
                Material material = Lit("CH01_" + textures[i], textures[i], metallic: .92f, smoothness: .52f);
                foreach (var node in part)
                    if (node.name.StartsWith(parts[i]) && node.TryGetComponent<MeshRenderer>(out var renderer))
                        renderer.sharedMaterial = material;
            }
            Save(root);
        }

        static void Bible()
        {
            var root = Instance("BK02");
            root.name = "Bible_BK02";
            Fit(root, width: .34f);
            var gold = Lit("BK02_Gold", "BK02_Gold_BaseColor", metal: null, metallic: .95f, smoothness: .42f);
            gold.SetTexture("_MetallicGlossMap", Tex("BK02_Gold_Metallic"));
            gold.SetFloat("_Smoothness", .42f);
            gold.EnableKeyword("_METALLICSPECGLOSSMAP");
            var leather = Lit("BK02_Leather", null, tint: new Color(.09f, .055f, .04f), smoothness: .25f);
            var paper = Lit("BK02_Paper", null, tint: new Color(.78f, .71f, .56f), smoothness: .12f);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var name = renderer.sharedMaterial ? renderer.sharedMaterial.name : "";
                Material pick = name.Contains("gold") ? gold : name.Contains("text") ? paper : leather;
                renderer.sharedMaterial = pick;
            }
            Save(root);
        }

        static void Cross()
        {
            var root = Instance("CR01");
            root.name = "Cross_CR01";
            // 十字架直接立在柱顶，总高 .43 m；开发包的外置底座尺寸与 P01 柱冠不匹配，不用它。
            Fit(root, height: .43f);
            var body = Lit("CR01_Cross", "CR01_BaseColor", "CR01_Normal", "CR01_Metallic", metallic: 1f, smoothness: .55f);
            body.SetTexture("_MetallicGlossMap", Tex("CR01_Metallic"));
            body.EnableKeyword("_METALLICSPECGLOSSMAP");
            var gem = Lit("CR01_Gem", null, tint: new Color(.45f, .05f, .06f), metallic: .2f, smoothness: .9f);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var name = renderer.sharedMaterial ? renderer.sharedMaterial.name : "";
                renderer.sharedMaterial = name.Contains("Gem") || name.Contains("Crystal") ? gem : body;
            }
            Save(root);
        }

        static void Brazier()
        {
            var root = Instance("BR01");
            root.name = "Brazier_BR01";
            Fit(root, width: .32f);
            var body = Lit("BR01_Brazier", "BR01_BaseColor", "BR01_Normal", "BR01_Metallic", "BR01_AO",
                metallic: .8f, smoothness: .38f);
            body.SetTexture("_MetallicGlossMap", Tex("BR01_Metallic"));
            body.EnableKeyword("_METALLICSPECGLOSSMAP");
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = body;
            Save(root);
        }
    }
}
