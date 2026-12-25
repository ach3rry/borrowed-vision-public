using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 定点承托审计（SYS-02/TAV-01/ANT-05）：只查点名道具组，在整组最低点放一块薄板，
    /// 看有没有组外的碰撞体接住它。比逐网格向下打射线可靠：支撑面可能高于网格底点，
    /// 或者网格本身就埋在台面里。结果写 Logs/Audit/SupportReport.txt。
    /// </summary>
    public static class PropSupportAudit
    {
        static readonly string[] Groups =
        {
            "CC0_brass_goblets", "CC0_wine_bottles_01", "Barrel BP01", "Barrel BP02",
            "CC0_vintage_cabinet_01", "tea_set_01", "Alpha_ChurchKeyBox", "Alpha_ProjectionBox",
            "Statue", "UprightPiano", "desk ", "bed "
        };

        [MenuItem("Tools/Group 9/Stage/Audit Prop Support")]
        public static void Run()
        {
            var report = new List<string>();
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var group in Groups)
            {
                foreach (var root in all.Where(t => t.name == group || t.name.StartsWith(group)))
                {
                    var renderers = root.GetComponentsInChildren<MeshRenderer>(true)
                        .Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                        .ToArray();
                    if (renderers.Length == 0) continue;
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                    var probe = new Vector3(bounds.center.x, bounds.min.y + .02f, bounds.center.z);
                    var half = new Vector3(Mathf.Max(.02f, bounds.extents.x * .7f), .035f,
                        Mathf.Max(.02f, bounds.extents.z * .7f));
                    bool supported = Physics.OverlapBox(probe, half, Quaternion.identity,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .Any(collider => !collider.transform.IsChildOf(root));
                    report.Add((supported ? "SUPPORTED " : "FLOAT ") + PathOf(root) +
                               " minY=" + bounds.min.y.ToString("F3") +
                               " size=" + bounds.size.ToString("F2"));
                    if (!supported)
                        Debug.LogWarning("[Support] " + PathOf(root) + " 的最低点下方没有组外支撑面");
                }
            }
            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Audit/SupportReport.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
            File.WriteAllLines(output, report, new UTF8Encoding(false));
            Debug.Log("[Support] WROTE " + output + " lines=" + report.Count);
        }

        static string PathOf(Transform transform)
        {
            var names = new Stack<string>();
            for (var node = transform; node != null; node = node.parent) names.Push(node.name);
            return string.Join("/", names);
        }
    }
}
