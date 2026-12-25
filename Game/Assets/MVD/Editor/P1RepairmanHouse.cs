using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 维修师住所独立建筑场景与 Prefab（与 AnthonyHouse.unity 同构，方便单独搭建与精修）。
    /// 包含建筑壳体、PBR 墙地材质、钟表维修工作台、旋转电话、铁床、暖光台灯与第一人称试走相机。
    /// </summary>
    public static class P1RepairmanHouse
    {
        public const string ScenePath = "Assets/MVD/Scenes/RepairmanHouse.unity";
        const string PrefabDir = "Assets/MVD/Prefabs/AlphaHouses";
        public const string PrefabPath = PrefabDir + "/RepairmanHouse.prefab";

        [MenuItem("Tools/Group 9/P1/Repairman House (Build Scene + Prefab)")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildHouse();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("维修师住所场景保存失败：" + ScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[RepairmanHouse] 完成：" + ScenePath);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static GameObject BuildHouse()
        {
            var root = new GameObject("Alpha_RepairmanHouse");
            root.transform.position = Vector3.zero;

            var plaster = PbrMat("#C6C2B8", .22f, "grey_plaster/grey_plaster_diff_1k.jpg", "grey_plaster/grey_plaster_nor_gl_1k.jpg", new Vector2(3f, 2f));
            var floor = PbrMat("#5B4736", .28f, "old_wood_floor/old_wood_floor_diff_1k.jpg", "old_wood_floor/old_wood_floor_nor_gl_1k.jpg", new Vector2(3f, 3f));
            var wood = PbrMat("#4D392A", .32f, "weathered_plank_siding/weathered_plank_siding_diff_1k.jpg", "weathered_plank_siding/weathered_plank_siding_nor_gl_1k.jpg", new Vector2(1.5f, 1.5f));
            var brick = PbrMat("#6E5950", .18f, "rough_plaster_brick_04/rough_plaster_brick_04_diff_1k.jpg", "rough_plaster_brick_04/rough_plaster_brick_04_nor_gl_1k.jpg", new Vector2(3f, 2f));

            // 6.4m x 5.6m x 3.0m 宽敞单层维修师住所（室内无卡顿窄道）
            BVBuilder.Box("Floor", new Vector3(6.4f, .16f, 5.6f), new Vector3(0, -.08f, 2.8f), floor, root.transform);
            BVBuilder.Box("Ceiling", new Vector3(6.4f, .16f, 5.6f), new Vector3(0, 3.08f, 2.8f), plaster, root.transform);
            BVBuilder.Box("Wall_N", new Vector3(6.4f, 3.0f, .24f), new Vector3(0, 1.5f, 5.6f), plaster, root.transform);
            BVBuilder.Box("Wall_W", new Vector3(.24f, 3.0f, 5.6f), new Vector3(-3.2f, 1.5f, 2.8f), plaster, root.transform);
            BVBuilder.Box("Wall_E", new Vector3(.24f, 3.0f, 5.6f), new Vector3(3.2f, 1.5f, 2.8f), brick, root.transform);
            // 南墙留 1.2m 宽门洞（x: -0.6..0.6）
            BVBuilder.Box("Wall_S_W", new Vector3(2.6f, 3.0f, .24f), new Vector3(-1.9f, 1.5f, 0f), plaster, root.transform);
            BVBuilder.Box("Wall_S_E", new Vector3(2.6f, 3.0f, .24f), new Vector3(1.9f, 1.5f, 0f), plaster, root.transform);
            BVBuilder.Box("Wall_S_Lintel", new Vector3(1.2f, .8f, .24f), new Vector3(0f, 2.6f, 0f), plaster, root.transform);

            // 钟表维修与通信工作台（靠北墙）
            BVBuilder.Box("Workbench_Top", new Vector3(2.4f, .08f, .85f), new Vector3(0.4f, .78f, 4.95f), wood, root.transform);
            foreach (float x in new[] { -0.7f, 1.5f })
            foreach (float z in new[] { 4.6f, 5.3f })
                BVBuilder.Box("Workbench_Leg", new Vector3(.08f, .76f, .08f), new Vector3(x, .38f, z), wood, root.transform);

            // 旋转电话落位在工作台中央
            var phonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/RotaryPhone/RotaryPhone.prefab");
            if (phonePrefab != null)
            {
                var phone = (GameObject)PrefabUtility.InstantiatePrefab(phonePrefab, root.transform);
                phone.name = "RotaryPhone";
                phone.transform.SetPositionAndRotation(new Vector3(0.4f, .82f, 4.92f), Quaternion.Euler(0, 180f, 0));
            }

            // 休息区（西侧铁床 + 床头柜）
            P1HotelFurnishings.DressBed(root.transform, new Vector3(-2.15f, 0f, 3.4f),
                BVBuilder.PbrMat("#D6CFC0", .10f), BVBuilder.PbrMat("#5B4738", .12f), BVBuilder.PbrMat("#DFD9CC", .10f));
            P1HotelFurnishings.Place(root.transform, "BedsideTable", "side_table_01", new Vector3(-2.45f, 0f, 1.75f), 90f, .95f, "#5C4738");

            // 室内暖光 + 阴天窗光
            BVBuilder.PointLight("Workbench_WarmLight", new Vector3(0.4f, 1.75f, 4.6f), "#F5C27A", 6.5f, 1.8f, realtime: true, parent: root.transform);
            BVBuilder.PointLight("Room_AmbientFill", new Vector3(-0.6f, 2.4f, 2.4f), "#C8D4E0", 9.0f, 1.1f, realtime: true, parent: root.transform);

            // 预览相机
            var cam = new GameObject("PreviewCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetPositionAndRotation(new Vector3(-0.4f, 1.62f, 0.8f), Quaternion.Euler(6f, 8f, 0f));

            Directory.CreateDirectory(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            return root;
        }

        static Material PbrMat(string hex, float smoothness, string diffRel, string normRel, Vector2 tiling)
        {
            var mat = BVBuilder.PbrMat(hex, smoothness);
            const string pbrRoot = "Assets/Art/PBR/PolyHaven/";
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(pbrRoot + diffRel);
            if (diff != null) { mat.SetTexture("_BaseMap", diff); mat.SetTextureScale("_BaseMap", tiling); }
            var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(pbrRoot + normRel);
            if (norm != null) { mat.SetTexture("_BumpMap", norm); mat.SetTextureScale("_BumpMap", tiling); mat.SetFloat("_BumpScale", .75f); mat.EnableKeyword("_NORMALMAP"); }
            return mat;
        }
    }
}
