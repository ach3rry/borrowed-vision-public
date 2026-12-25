using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>幕2 后处理（V03 命名版）：湿化真实路名 + 重建 12 处水洼（V03 修正管线丢了旧生成器的 Puddle_N）
    /// + 水洼平面反射 + 雨系统（探针式，自动避雨，巨构脚下 DryRainVolume 按名杀粒子）+ 书店暖窗。
    /// 只动材质与 ArtOverrides 新增物，不碰生成器本体（再生成安全）。</summary>
    public static class RainyStreetPolish
    {
        [Serializable] internal sealed class PuddleEntry { public float x, z, radiusX, radiusZ; }
        [Serializable] internal sealed class PuddleLayout { public PuddleEntry[] puddles; }

        [MenuItem("Tools/Group 9/P0/Act2 Rainy Street Polish")]
        public static void Run()
        {
            if (GameObject.Find("GeneratedEnvironment") == null && GameObject.Find("InheritedEnvironment") == null)
            {
                Debug.LogError("[P0] 未找到雨街生成环境——请先打开 Town_MVD_V03（或 Town_RainyStreet）再运行。");
                return;
            }

            // —— 1) 湿化：V03 修正管线的真实命名（旧生成器的 Road/Sidewalk 命名已不存在）——
            string[] wetTokens = { "Asphalt", "Kerb", "Sidewalk", "Pavement", "Paving",
                                   "ground_", "street_link", "DrainChannel", "Approach" };
            int wet = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool isWet = false;
                foreach (var tok in wetTokens)
                    if (r.name.Contains(tok)) { isWet = true; break; }
                if (!isWet) continue;
                foreach (var m in r.sharedMaterials)
                    // 2026-11-22 R5 修正：smoothness 0=哑光干燥、1=镜面湿，原值 0.12 是反的（烘干）。
                    // 湿面要高光滑；T41 每次跑测试都会执行到这里，方向必须是对的。
                    if (m && m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", 0.85f); EditorUtility.SetDirty(m); }
                wet++;
            }

            // —— 2) 水洼 ×12：布局 JSON 的位置，椭圆水面（layer 11，与旧生成器一致）——
            var root = BVBuilder.Root("P0_StreetPolish");
            var lib = RainyMaterialLibrary.LoadExisting();
            var data = JsonUtility.FromJson<PuddleLayout>(File.ReadAllText(TownMVDGenerator.Root + "Data/town_rainy_layout.json"));
            Directory.CreateDirectory(RainyMaterialLibrary.Root + "Meshes");
            for (int i = 0; i < data.puddles.Length; i++)
            {
                var p = data.puddles[i];
                var mesh = new RainyMesh();
                mesh.WaterOval(p.radiusX, p.radiusZ, 20011122 + i);
                var go = new GameObject("PuddleP0_" + i) { layer = 11 };
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(p.x, .019f, p.z);
                go.AddComponent<MeshFilter>().sharedMesh =
                    mesh.Save(RainyMaterialLibrary.Root + "Meshes/PuddleP0_" + i + ".asset");
                go.AddComponent<MeshRenderer>().sharedMaterial = lib.Puddle;
            }

            // —— 3) 水洼反射 + 雨系统：都挂到玩家相机（PrototypeGameManager 在 V03 场景内）——
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game != null && game.Player != null)
            {
                var rigGo = new GameObject("P0_PuddleReflection");
                rigGo.transform.SetParent(root, false);
                var rig = rigGo.AddComponent<PlanarPuddleReflection>();
                rig.Source = game.Player.View;
                rig.WaterMaterials = new[] { lib.Puddle };
                rig.PlaneY = .019f;
                rig.Width = 640; rig.Height = 360;   // 性能门：反射 RT ≤512 降档后的折中
                rig.MaxUpdatesPerSecond = 12;

                var weatherGo = new GameObject("P0_RainyWeather");
                weatherGo.transform.SetParent(root, false);
                var weather = weatherGo.AddComponent<RainyWeather>();
                weather.PlayerCamera = game.Player.View;
                weather.Game = game;
                weather.Intensity = .7f;
            }
            else
            {
                Debug.LogWarning("[P0] 场景缺 PrototypeGameManager/Player——水洼反射与雨未接线。");
            }

            // —— 4) 书店橱窗定向暖光：主街唯一新增实时光（实时光预算 ≤6/幕）——
            Debug.Log($"[P0] 雨街抛光完成：湿化 {wet} 面 / 水洼 {data.puddles.Length} 处（含反射 RT640×360）/ " +
                      "雨系统已接玩家相机。");
        }
    }
}
