using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    static class P1BookshopAssets
    {
        const string Prefabs = BlockGeometry.ArtPath + "Prefabs/";
        const string Folder = Prefabs + "Bookshop/";
        const string Fabric = "Assets/Art/PBR/ambientCG/Fabric001/Fabric001_1K-JPG_";
        const string Timber = TownMVDGenerator.Root + "Art/Materials/P1_Night_FacadeTimber.mat";
        const string LegacyAwning = "Assets/Art/Props/Grab3D/StreetParts/StreetAwning.fbx";
        const string AwningModel = "Assets/Art/Props/StreetKit/bookshop_cloth_awning.fbx";

        internal static void PlaceAwning(Transform parent, Vector3 localPosition)
        {
            var prefab = Prefab("BookshopAwning", ConfigureAwning);
            if (FindLegacyAwning(prefab.transform) != null)
            {
                // 旧 FBX 单次迁移，保留 Prefab 的 GUID、根对象和手工添加的节点。
                string path = AssetDatabase.GetAssetPath(prefab);
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var legacy = FindLegacyAwning(contents.transform);
                    ConfigureAwning(contents);
                    Object.DestroyImmediate(legacy.gameObject);
                    prefab = PrefabUtility.SaveAsPrefabAsset(contents, path);
                    if (prefab == null) throw new IOException("更新书店雨棚 Prefab 失败 " + path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = "StreetAwning";
            instance.transform.localPosition = localPosition;
        }

        static Transform FindLegacyAwning(Transform root)
        {
            foreach (Transform child in root)
            {
                var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(child.gameObject);
                if (source != null && AssetDatabase.GetAssetPath(source) == LegacyAwning) return child;
            }
            return null;
        }

        static void ConfigureAwning(GameObject root)
        {
            var model = Nest(root, AwningModel);
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (ModelBounds(renderers).center.z > 0)
                model.localRotation = Quaternion.Euler(0, 180, 0) * model.localRotation;

            var normal = AssetImporter.GetAtPath(Fabric + "NormalGL.jpg") as TextureImporter;
            if (normal == null) throw new FileNotFoundException(Fabric + "NormalGL.jpg");
            if (normal.textureType != TextureImporterType.NormalMap)
            {
                normal.textureType = TextureImporterType.NormalMap;
                normal.SaveAndReimport();
            }
            var colorMap = Asset<Texture2D>(Fabric + "Color.jpg");
            var normalMap = Asset<Texture2D>(Fabric + "NormalGL.jpg");
            var cloth = ClothMaterial("AwningCloth", "#433D34", colorMap, normalMap);
            var stripe = ClothMaterial("AwningStripe", "#3A4241", colorMap, normalMap);
            var iron = MaterialAsset("AwningIron", "#2F3435", .34f);
            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = slots[i].name switch
                    {
                        "AwningCloth" => cloth,
                        "AwningStripe" => stripe,
                        "AwningIron" => iron,
                        _ => throw new InvalidOperationException("未识别的雨棚材质槽 " + slots[i].name)
                    };
                renderer.sharedMaterials = slots;
            }
        }

        internal static void PlaceDeliveryProp(Transform parent, string name, string modelId, string tint,
                                                float height, Vector3 foot, float yaw)
        {
            var prefab = Prefab(name, root =>
            {
                var model = Nest(root, $"Assets/Art/Props/PolyHaven/{modelId}/{modelId}_1k.fbx");
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                var wood = MaterialAsset(name + "Wood", tint, .24f, Asset<Material>(Timber));
                foreach (var renderer in renderers) renderer.sharedMaterial = wood;

                model.localScale *= height / ModelBounds(renderers).size.y;
                var bounds = ModelBounds(renderers);
                model.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                // 原点在脚底。碰撞随预制件移动，摆放时不用再寻找隐藏碰撞代理。
                var collider = root.AddComponent<BoxCollider>();
                collider.size = bounds.size;
                collider.center = Vector3.up * (bounds.size.y / 2f);
                root.layer = 9;
            });
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(foot, Quaternion.Euler(0, yaw, 0));
        }

        static GameObject Prefab(string name, Action<GameObject> configure)
        {
            string path = Folder + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder(Prefabs.TrimEnd('/'), "Bookshop");

            // 只初始化一次。后续场景重建引用磁盘上的最新 Prefab，保留艺术编辑。
            var root = new GameObject(name);
            try
            {
                configure(root);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (prefab == null) throw new IOException("写入书店 Prefab 失败 " + path);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Transform Nest(GameObject root, string path)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(path), root.transform);
            return model.transform;
        }

        static Material ClothMaterial(string name, string tint, Texture2D colorMap, Texture2D normalMap)
        {
            var material = MaterialAsset(name, tint, .08f);
            material.SetTexture("_BaseMap", colorMap);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", .21f);
            material.SetFloat("_SpecularHighlights", 0);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material MaterialAsset(string name, string tint, float smoothness, Material source = null)
        {
            string path = Folder + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static T Asset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException(path);
            return asset;
        }

        static Bounds ModelBounds(MeshRenderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
