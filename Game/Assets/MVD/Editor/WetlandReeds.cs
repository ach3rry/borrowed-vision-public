using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Group9.MVD.Editor
{
    internal static class WetlandReeds
    {
        const string AssetPath = "Assets/Art/Props/Grab3D/CommonReed/";
        const string ShoreName = "Reeds";
        const string BanksName = "P1_ReedClumps";
        const float RootHeight = -.53f;
        internal static readonly Vector3 MonkReflection = new(96.6f, -.45f, -12.42f);
        static readonly Vector2 WaterView = new(124.5f, 3f);

        [MenuItem("Tools/Group 9/P1/Rebuild Wetland Reeds")]
        public static void Rebuild()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var shore = GameObject.Find("P0_Wetland").transform;
            var act45 = GameObject.Find("P1_Act45").transform;
            BuildShore(shore);
            BuildBanks(act45, act45.Find("P1_SilWindow_A").position);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("湿地芦苇场景保存失败。");
        }

        internal static int BuildShore(Transform wetland)
        {
            var root = ReplaceChild(wetland, ShoreName);
            var assets = new ReedAssets();
            var random = new Random(20011122);

            // 近处沿泥滩边缘结丛，中央浅水交给暖窗和提灯的水线。
            for (int i = 0; i < 21; i++)
            {
                float z = Range(random, -26f, 26f);
                float edge = 116f + 3.2f * Mathf.Sin(z * .22f);
                float x = edge + Range(random, -6.5f, 4f);
                float height = Range(random, .76f, 1.19f);
                assets.Place(root, new Vector2(x, z), height, Range(random, .78f, 1.30f),
                    Range(random, -170f, 170f), Range(random, 1f, 10f), false);
                // 边缘新株扎在高秆脚边，草簇之间保留不规则的空水面。
                assets.Place(root, new Vector2(x + Range(random, .24f, .63f), z + Range(random, -.68f, .43f)),
                    height * .72f, Range(random, .72f, 1.04f), Range(random, -170f, 170f), Range(random, 5f, 13f), i % 3 == 0);
            }

            assets.Place(root, new Vector2(120.65f, -2.85f), 1.02f, 1.04f, 31f, 4f, false);
            assets.Place(root, new Vector2(120.26f, -3.28f), .73f, 1.08f, 118f, 16f, true);
            assets.Place(root, new Vector2(118.1f, -5.13f), .91f, 1.15f, -71f, 7f, false);
            assets.Place(root, new Vector2(120.65f, 6.02f), 1.01f, 1.03f, -38f, 6f, false);
            assets.Place(root, new Vector2(119.99f, 6.73f), .79f, 1.19f, 70f, 12f, true);
            return root.childCount;
        }

        internal static int BuildBanks(Transform act45, Vector3 window)
        {
            var root = ReplaceChild(act45, BanksName);
            var shore = GameObject.Find("P0_Wetland")?.transform.Find(ShoreName);
            if (shore != null)
                for (int i = shore.childCount - 1; i >= 0; i--)
                {
                    var clump = shore.GetChild(i);
                    var p = clump.position;
                    if (BlocksReflections(new Vector2(p.x, p.z), window)) Object.DestroyImmediate(clump.gameObject);
                }

            var assets = new ReedAssets();
            var random = new Random(20011125);
            for (int i = 0; i < 40; i++)
            {
                var center = new Vector2(Range(random, 91.8f, 101.8f), Range(random, -12.8f, 12.8f));
                if (BlocksReflections(center, window)) continue;
                assets.Place(root, center, Range(random, .58f, .98f), Range(random, .71f, 1.18f),
                    Range(random, -170f, 170f), Range(random, 1f, 8f), i % 3 == 0);
            }
            return root.childCount;
        }

        internal static bool BlocksReflections(Vector2 center, Vector3 window)
        {
            return CrossesGap(center, new Vector2(window.x, window.z), 1.40f)
                || CrossesGap(center, new Vector2(MonkReflection.x, MonkReflection.z), 1.65f);
        }

        static bool CrossesGap(Vector2 center, Vector2 target, float halfWidth)
        {
            if (center.x < target.x - .75f || center.x > WaterView.x + .75f) return false;
            float t = (WaterView.x - center.x) / (WaterView.x - target.x);
            return Mathf.Abs(center.y - Mathf.LerpUnclamped(WaterView.y, target.y, t)) < halfWidth;
        }

        static Transform ReplaceChild(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            return root;
        }

        static float Range(Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        sealed class ReedAssets
        {
            static readonly float[] LodHeights = { .23f, .075f, .014f };
            readonly GameObject[] models = new GameObject[LodHeights.Length];
            readonly Material wet, dry;

            internal ReedAssets()
            {
                for (int i = 0; i < models.Length; i++)
                {
                    string path = $"{AssetPath}Reed_LOD{i}.fbx";
                    models[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (models[i] == null) throw new System.IO.FileNotFoundException(path);
                }
                string normalPath = AssetPath + "Reed_Normal.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(normalPath);
                if (importer == null) throw new System.IO.FileNotFoundException(normalPath);
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var color = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetPath + "Reed_BaseColor.png");
                if (color == null) throw new System.IO.FileNotFoundException(AssetPath + "Reed_BaseColor.png");
                wet = Finish("Reed_Wet", "#B1B4A4", .26f, color, normal);
                dry = Finish("Reed_Dry", "#9F9681", .17f, color, normal);
            }

            internal void Place(Transform parent, Vector2 center, float height, float width, float yaw, float lean, bool withered)
            {
                var root = new GameObject($"Clump_{parent.childCount:00}").transform;
                root.SetParent(parent, false);
                root.SetPositionAndRotation(new Vector3(center.x, RootHeight, center.y), Quaternion.Euler(0, yaw, -lean));
                root.localScale = new Vector3(width, height, width);
                var lods = new LOD[LodHeights.Length];
                for (int i = 0; i < lods.Length; i++)
                {
                    // FBX 根节点包含从 Blender 轴向和单位到 Unity 的转换。
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(models[i], root);
                    visual.name = $"LOD{i}";
                    var renderer = visual.GetComponentInChildren<MeshRenderer>();
                    renderer.sharedMaterial = withered ? dry : wet;
                    // 窄叶的远处投影容易闪烁，低等级只保留可见轮廓。
                    if (i > 0) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lods[i] = new LOD(LodHeights[i], new Renderer[] { renderer });
                }
                var group = root.gameObject.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.RecalculateBounds();
            }

            static Material Finish(string name, string hex, float smoothness, Texture2D color, Texture2D normal)
            {
                string path = AssetPath + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null) throw new InvalidOperationException("找不到 URP Lit。");
                    material = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(material, path);
                }
                ColorUtility.TryParseHtmlString(hex, out var tint);
                material.SetColor("_BaseColor", tint);
                material.SetTexture("_BaseMap", color);
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", .6f);
                material.SetFloat("_Smoothness", smoothness);
                material.EnableKeyword("_NORMALMAP");
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                return material;
            }
        }
    }
}
