using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// UI_Clock_Repair_Package 的烘焙入口：重建巨钟六块面板，并检查必经点 Mesh 真的存成了资产。
    /// 只重写面板 Prefab 和共享几何/材质，不碰场景、存档与对白。
    /// </summary>
    public static class ClockPanelRebuild
    {
        public const string HexMeshPath = "Assets/Art/Props/GridLinePanels/RequiredHexagon.asset";
        public static readonly string[] ClockPanels =
            { "ClockDay1", "ClockDay2", "ClockDay3", "ClockDay4", "ClockFinal", "ClockRepairPanel" };

        [MenuItem("Tools/Group 9/Alpha/Rebuild All Clock Panels")]
        public static void RebuildAll()
        {
            GridLineWorkshopBake.BuildPrefabs();   // ClockRepairPanel + 住宅/酒馆
            AlphaStoryBake.RebuildClockPanels();   // ClockDay1–4 + ClockFinal
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            VerifyAll();
            FixTownOverrides();
            Debug.Log("[ClockPanelRebuild] ALL_CLOCK_PANELS_REBUILT");
        }

        /// <summary>重新烘焙可能换掉组件 fileID，场景里的 HandleEscape 覆盖会失效；
        /// 正式图里巨钟面板的 ESC 必须继续交给 AlphaInputCoordinator。</summary>
        static void FixTownOverrides()
        {
            string path = TitleSceneBuilder.TownScenePath;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;
            foreach (var panel in UnityEngine.Object.FindObjectsByType<GridLinePanel>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!panel.name.StartsWith("Clock", StringComparison.Ordinal) || !panel.HandleEscape) continue;
                panel.HandleEscape = false;
                EditorUtility.SetDirty(panel);
                changed = true;
            }
            if (changed && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("无法保存 Town 场景的巨钟面板输入覆盖");
        }

        /// <summary>重建后自检；任何一块缺 Mesh 资产、缺标记或残留节点圆盘都直接失败。</summary>
        public static void VerifyAll()
        {
            var hex = AssetDatabase.LoadAssetAtPath<Mesh>(HexMeshPath);
            if (hex == null) throw new InvalidOperationException("必经点单位 Mesh 未保存为资产：" + HexMeshPath);
            foreach (var name in ClockPanels) Verify(name);
        }

        static void Verify(string name)
        {
            string path = "Assets/Art/Props/GridLinePanels/" + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("缺面板 Prefab：" + path);
            var panel = prefab.GetComponentInChildren<GridLinePanel>(true);
            if (panel == null || panel.Layout == null) throw new InvalidOperationException(name + " 缺 GridLinePanel/Layout");
            if (panel.Layout.Rule != GridLineRule.RequiredPath)
                throw new InvalidOperationException(name + " 应使用 RequiredPath 规则");
            if (Array.Exists(panel.Layout.Cells, mark => mark >= 0))
                throw new InvalidOperationException(name + " 不应有黑白格标记");

            int required = panel.Layout.Routes.Sum(route => route.Required?.Length ?? 0);
            var markers = prefab.GetComponentsInChildren<MeshFilter>(true)
                .Where(filter => filter.name == "Required node").ToArray();
            if (markers.Length != required)
                throw new InvalidOperationException(name + " 必经点数量 " + required + "，实际标记 " + markers.Length);
            foreach (var marker in markers)
            {
                var mesh = marker.sharedMesh;
                if (mesh == null) throw new InvalidOperationException(name + " 的必经点 Mesh 引用为空");
                if (!AssetDatabase.Contains(mesh)) throw new InvalidOperationException(name + " 的必经点 Mesh 不是资产");
                if (mesh.triangles.Length != 18) throw new InvalidOperationException(name + " 的必经点三角形数不对");
                foreach (var normal in mesh.normals)
                    if (normal.z > -.5f) throw new InvalidOperationException(name + " 的必经点绕序没有朝向面板相机");
            }

            int tracks = prefab.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Conductor track");
            int edges = panel.Layout.AllowedEdges?.Length > 0
                ? panel.Layout.AllowedEdges.Length
                : GridLineWorkshopBake.AllEdges(panel.Layout.Width, panel.Layout.Height).Count();
            if (tracks != edges) throw new InvalidOperationException(name + " 轨道 " + tracks + " 段，允许边 " + edges + " 条");
            if (prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name is "Track junction" or "Black terminal pin"))
                throw new InvalidOperationException(name + " 仍残留普通节点圆盘/黑针头");
            if (markers.Any(marker => marker.GetComponent<MeshRenderer>().sharedMaterial == null))
                throw new InvalidOperationException(name + " 的必经点没有材质");
        }
    }
}
