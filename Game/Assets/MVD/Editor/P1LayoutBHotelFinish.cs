using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class P1LayoutBHotelFinish
    {
        const string Folder = "Assets/Art/Props/RoomKit/HotelRunner/";
        const string PrefabPath = Folder + "HotelRunner.prefab";
        const string RunnerName = "Bedside wool runner";
        const string WindowLightName = "Hotel Window Fill";

        [MenuItem("Tools/Group 9/P1/LayoutB Update Hotel Room Finish")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BakeRunner();
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var root = GameObject.Find(BVBuilder.RootName).transform;
            Apply(root.Find("P1_LayoutB_HotelFurnishings"),
                root.Find("LayoutB/Lamp_HotelRoom").GetComponent<Light>(), root.Find("LayoutB/Hotel_S_Window"));
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB 旅馆精修。");
            Debug.Log("[LayoutBHotelFinish] Scene saved.");
        }

        [MenuItem("Tools/Group 9/Assets/Build Hotel Runner")]
        public static void BakeRunner()
        {
            const string sourcePath = TownMVDGenerator.Root + "Art/Materials/P1_Finish_HotelRunner.mat";
            var cloth = Require<Material>(sourcePath);
            if (!cloth.GetTexture("_BaseMap") || !cloth.GetTexture("_BumpMap"))
                throw new InvalidOperationException("床边地毯需要现有织纹颜色与法线。");

            var palette = new Dictionary<string, Material>
            {
                ["RunnerField"] = Fabric(cloth, "RunnerField", "#8A7C62"),
                ["RunnerOxide"] = Fabric(cloth, "RunnerOxide", "#80493F"),
                ["RunnerFlax"] = Fabric(cloth, "RunnerFlax", "#B5A17D"),
                ["RunnerBinding"] = Fabric(cloth, "RunnerBinding", "#554B3A"),
                ["RunnerFringe"] = Fabric(cloth, "RunnerFringe", "#A49472"),
            };
            var root = new GameObject("HotelRunner");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(Folder + "HotelRunner.fbx"), root.transform);
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                foreach (var renderer in renderers)
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(slot => palette[slot.name]).ToArray();
                var bounds = P1RoomAssets.Bounds(root);
                if (bounds.size.x < 1.65f || bounds.size.x > 1.90f || bounds.size.y > .035f)
                    throw new InvalidOperationException("床边地毯导入尺寸或轴向异常。");
                if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)) throw new IOException("无法保存床边地毯 Prefab。");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
        }

        internal static void Apply(Transform furniture, Light lamp, Transform window)
        {
            var placeholder = furniture.Find("Room_Rug");
            if (placeholder) Object.DestroyImmediate(placeholder.gameObject);
            var runner = furniture.Find(RunnerName);
            if (!runner)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(PrefabPath), furniture);
                instance.name = RunnerName;
                runner = instance.transform;
            }
            runner.SetPositionAndRotation(new Vector3(-10.86f, P1TownLayoutB.RoomFloor + .002f, 1.64f),
                Quaternion.Euler(0f, -4f, 0f));

            lamp.color = new Color32(241, 194, 144, 255);
            lamp.intensity = 1.42f;
            lamp.range = 2.85f;

            DressWindow(furniture, window);
            var fill = furniture.Find(WindowLightName)?.GetComponent<Light>();
            if (!fill)
            {
                fill = new GameObject(WindowLightName).AddComponent<Light>();
                fill.transform.SetParent(furniture, false);
            }
            fill.type = LightType.Spot;
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            fill.color = new Color32(177, 196, 213, 255);
            fill.intensity = 2.25f;
            fill.range = 6.4f;
            fill.spotAngle = 77f;
            fill.innerSpotAngle = 54f;
            fill.shadows = LightShadows.Soft;
            fill.shadowStrength = .58f;
            var source = window.position + new Vector3(0f, .24f, .36f);
            fill.transform.SetPositionAndRotation(source,
                Quaternion.LookRotation(new Vector3(-10.95f, 4.1f, 2.2f) - source));
        }

        static void DressWindow(Transform furniture, Transform window)
        {
            // 光学和物理分开。原窗洞的碰撞尺寸保留，玩家看到独立的窗框、窗扇和帘布。
            window.GetComponent<MeshRenderer>().enabled = false;
            var trim = furniture.Find("Hotel room sash assembly");
            if (!trim)
            {
                trim = new GameObject("Hotel room sash assembly").transform;
                trim.SetParent(furniture, false);
            }
            trim.SetPositionAndRotation(window.position + Vector3.forward * .19f, Quaternion.Euler(0f, 180f, 0f));
            trim.localScale = new Vector3((window.localScale.x + .10f) / 1.56f, (window.localScale.y + .10f) / 1.68f, 1f);
            var windowPrefab = Require<GameObject>(BlockGeometry.ArtPath + "Prefabs/Windows/SashWindow.prefab");
            var sash = trim.Find("HotelInteriorSash");
            if (!sash)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(windowPrefab, trim);
                instance.name = "HotelInteriorSash";
                sash = instance.transform;
            }
            P1WindowAssets.Part(sash, "GEO-OriginalStoneSill").gameObject.SetActive(false);
            const string glassPath = TownMVDGenerator.Root + "Art/Materials/P1_LayoutB_HotelGlass.mat";
            var glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if (!glass)
            {
                var source = P1WindowAssets.Part(windowPrefab.transform, "GEO-UpperGlass").GetComponent<Renderer>().sharedMaterial;
                glass = new Material(source) { name = "P1_LayoutB_HotelGlass" };
                AssetDatabase.CreateAsset(glass, glassPath);
            }
            foreach (string pane in new[] { "GEO-UpperGlass", "GEO-LowerGlass" })
                P1WindowAssets.Part(sash, pane).GetComponent<Renderer>().sharedMaterial = glass;

            // 护墙板与窗套落在内墙面前；埋入灰泥会只剩竖梃露在墙纸上。
            foreach (string name in new[] { "Wainscot_South_W", "Wainscot_South_E" })
            {
                var panel = furniture.Find(name);
                var at = panel.position;
                at.z = window.position.z + .246f;
                panel.position = at;
            }
            if (furniture.Find("Hotel window surround")) return;
            var surround = new GameObject("Hotel window surround").transform;
            surround.SetParent(furniture, false);
            var wood = Require<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Finish_HotelJoinery.mat");
            foreach (float side in new[] { -1f, 1f })
                BVBuilder.Box("Window jamb", new Vector3(.085f, 1.74f, .24f),
                    window.position + new Vector3(side * .811f, 0f, .17f), wood, surround, collision: false);
            BVBuilder.Box("Window head lining", new Vector3(1.70f, .071f, .24f),
                window.position + new Vector3(0f, .858f, .17f), wood, surround, collision: false);
            BVBuilder.Box("Timber window stool", new Vector3(1.80f, .055f, .34f),
                window.position + new Vector3(0f, -.864f, .202f), wood, surround, collision: false);
        }

        static Material Fabric(Material cloth, string name, string tint)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(cloth) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", cloth.GetTexture("_BaseMap"));
            material.SetTexture("_BumpMap", cloth.GetTexture("_BumpMap"));
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureScale("_BumpMap", Vector2.one);
            material.color = BVUi.Hex(tint);
            material.SetFloat("_BumpScale", .42f);
            material.SetFloat("_Smoothness", .07f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
    }
}
