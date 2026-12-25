using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    static class P1WindowAssets
    {
        const string ModelPath = "Assets/Art/Props/Windows/SashWindow.fbx";
        const string Folder = BlockGeometry.ArtPath + "Prefabs/Windows/";
        const string PrefabPath = Folder + "SashWindow.prefab";
        const string Materials = TownMVDGenerator.Root + "Art/Materials/";
        const float SourceWidth = 1.56f;
        const float SourceHeight = 1.68f;
        internal const float StreetPaneDepth = .08f;

        [MenuItem("Tools/Group 9/P1/Rebuild Hotel Sash Windows")]
        public static void RebuildHotelWindows()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var interior = GameObject.Find("ArtOverrides/P1_HotelFurnishings/InteriorSashWindow").transform;
            PlaceInterior(interior);

            var hotel = GameObject.Find("GeneratedEnvironment/Hotel").transform;
            int column = 0;
            foreach (Transform bay in hotel)
            {
                if (bay.name != "RecessedWindow") continue;
                var pane = bay.Find("WindowGlass");
                // 只更新下层的提拉窗，普通上层窗玻璃仍在 0.16m 深处。
                if (pane.localPosition.z >= .15f) continue;
                var position = pane.localPosition;
                position.z = StreetPaneDepth;
                pane.localPosition = position;
                if (!pane.TryGetComponent<BoxCollider>(out _)) pane.gameObject.AddComponent<BoxCollider>();
                PlaceStreet(bay, pane.localScale.x, pane.localScale.y, column++);
            }
            if (column == 0) throw new InvalidOperationException("未找到旅馆临街提拉窗洞");
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存旅馆窗到 " + scene.path);
            Debug.Log($"[P1WindowAssets] 已重建室内提拉窗及 {column} 扇临街提拉窗。");
        }

        internal static void PlaceStreet(Transform bay, float width, float height, int state)
        {
            var instance = Instantiate(bay, "HotelSashWindow");
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.localScale = new Vector3(width / SourceWidth, height / SourceHeight, 1f);
            Configure(instance, false, state);
        }

        internal static void PlaceInterior(Transform parent)
        {
            var instance = Instantiate(parent, "HotelInteriorSash");
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            Configure(instance, true, 0);
        }

        static GameObject Instantiate(Transform parent, string name)
        {
            var prefab = EnsurePrefab();
            GameObject instance = null;
            for (int index = parent.childCount - 1; index >= 0; index--)
            {
                var child = parent.GetChild(index).gameObject;
                if (PrefabUtility.GetCorrespondingObjectFromSource(child) == prefab)
                {
                    if (instance == null && child.transform.Find("Window_Frame") != null) instance = child;
                    else Object.DestroyImmediate(child);
                }
                else if (child.name == name || PrefabUtility.GetPrefabInstanceStatus(child) == PrefabInstanceStatus.MissingAsset)
                    Object.DestroyImmediate(child);
            }
            if (instance == null) instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            return instance;
        }

        static GameObject EnsurePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder(BlockGeometry.ArtPath + "Prefabs", "Windows");

            var source = Asset<GameObject>(ModelPath);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = "SashWindow";
            try
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                // FBX 轴向转换只留在 Unity 的变换层。烘焙到网格后，每件都可独立移动且不受导入版本影响。
                var baked = new System.Collections.Generic.Dictionary<Mesh, Mesh>();
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = filter.sharedMesh;
                    if (!baked.TryGetValue(mesh, out var copy))
                    {
                        copy = Object.Instantiate(mesh);
                        copy.name = mesh.name + "_UnityMeters";
                        var transform = filter.transform;
                        var vertices = mesh.vertices;
                        var normals = mesh.normals;
                        for (int i = 0; i < vertices.Length; i++)
                        {
                            vertices[i] = transform.TransformPoint(vertices[i]);
                            if (i < normals.Length) normals[i] = transform.TransformDirection(normals[i]);
                        }
                        copy.vertices = vertices;
                        if (normals.Length == vertices.Length) copy.normals = normals;
                        copy.RecalculateBounds();
                        string meshPath = Folder + copy.name + ".asset";
                        var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                        if (savedMesh == null) AssetDatabase.CreateAsset(copy, meshPath);
                        else
                        {
                            EditorUtility.CopySerialized(copy, savedMesh);
                            Object.DestroyImmediate(copy);
                            copy = savedMesh;
                        }
                        baked.Add(mesh, copy);
                    }
                    filter.sharedMesh = copy;
                    filter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    filter.transform.localScale = Vector3.one;
                }
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;
                var frame = Part(root.transform, "Window_Frame").GetComponent<MeshRenderer>();
                var bounds = frame.bounds;
                if (bounds.size.y < 1.60f || bounds.size.y > 1.76f || bounds.size.x < 1.54f || bounds.size.x > 1.58f)
                    throw new InvalidOperationException("提拉窗米制尺寸异常 " + bounds.size);
                // Unity 实例化模型 Prefab 时会重置根位置，居中必须进入网格，不能依赖根偏移。
                foreach (var pair in baked)
                {
                    var vertices = pair.Value.vertices;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] -= bounds.center;
                    pair.Value.vertices = vertices;
                    pair.Value.RecalculateBounds();
                    EditorUtility.SetDirty(pair.Value);
                }
                var wood = Material("SashPaintedTimber", Materials + "P1_Finish_HotelJoinery.mat", "#756653", .25f);
                var brass = Material("SashAgedBrass", null, "#716044", .38f);
                brass.SetFloat("_Metallic", .72f);
                var glass = InteriorGlass("SashInteriorGlass", "#566166", .10f);
                var cloth = Material("SashCurtainCotton", Materials + "P1_Finish_UpperWindowBlind.mat", "#8C8270", .08f);
                var stone = Material("SashStone", null, "#515854", .48f);
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    renderer.sharedMaterial = renderer.name switch
                    {
                        "Window_Frame" or "GEO-UpperSash" or "GEO-LowerSash" => wood,
                        "GEO-UpperHardware" or "GEO-LowerHardware" or "GEO-CurtainRod" => brass,
                        "GEO-UpperGlass" or "GEO-LowerGlass" => glass,
                        "GEO-CurtainLeft" or "GEO-CurtainRight" => cloth,
                        "GEO-OriginalStoneSill" => stone,
                        _ => throw new InvalidOperationException("未识别的提拉窗部件 " + renderer.name)
                    };
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null) throw new IOException("无法保存提拉窗 Prefab " + PrefabPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void Configure(GameObject instance, bool interior, int streetState)
        {
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.name;
                if (name == "GEO-OriginalStoneSill") renderer.gameObject.SetActive(false);
                if (name.StartsWith("GEO-Curtain", StringComparison.Ordinal))
                    renderer.gameObject.SetActive(interior);
                if (name == "GEO-UpperGlass" || name == "GEO-LowerGlass")
                {
                    renderer.gameObject.SetActive(interior);
                    if (interior)
                        renderer.sharedMaterial = InteriorGlass("Hotel" + name.Substring(4),
                            name == "GEO-UpperGlass" ? "#657070" : "#525F61",
                            name == "GEO-UpperGlass" ? .12f : .16f);
                }
            }
            // 右侧窗的下扇略提起，玻璃仍由窗洞里的假室内统一绘制。
            var lowerOffset = !interior && streetState == 2
                ? Vector3.up * (.09f / instance.transform.localScale.y)
                : Vector3.zero;
            Part(instance.transform, "GEO-LowerSash").localPosition = lowerOffset;
            Part(instance.transform, "GEO-LowerHardware").localPosition = lowerOffset;
        }

        internal static Transform Part(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            throw new InvalidOperationException($"缺少提拉窗独立部件 {root.name}/{name}");
        }

        static Material InteriorGlass(string name, string tint, float alpha)
        {
            string path = Materials + "P1_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            color.a = alpha;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", .82f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Material(string name, string sourcePath, string tint, float smoothness)
        {
            string path = Folder + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var source = sourcePath != null ? Asset<Material>(sourcePath) : null;
            var material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("提拉窗 FBX 没有网格 " + ModelPath);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static T Asset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException(path);
            return asset;
        }
    }
}
