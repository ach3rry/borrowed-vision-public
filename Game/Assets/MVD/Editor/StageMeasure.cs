using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>量关键家具的实际世界包围盒（TAV-10/CH-05/ANT-07）。只读，不改场景。</summary>
    public static class StageMeasure
    {
        static readonly string[] Names =
        {
            "BoothBO01", "pub-booth-4", "Booth_W_NTable", "Booth_W_STable",
            "Table", "Alpha_AnthonyHouse", "Statue", "Alpha_ChurchNave",
            "UprightPiano", "desk roll-top-desk", "bed wooden-single-bed", "Living rug", "Bed rug", "Piano sheet music", "Piano", "Bench"
        };

        [MenuItem("Tools/Group 9/Stage/Measure Key Furniture")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var lines = new List<string>();
            foreach (var transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!Names.Any(name => transform.name == name || transform.name.StartsWith(name))) continue;
                var renderers = transform.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                    .ToArray();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                lines.Add(PathOf(transform) + " pos=" + transform.position.ToString("F3") +
                          " size=" + bounds.size.ToString("F3") +
                          " min=" + bounds.min.ToString("F3") + " max=" + bounds.max.ToString("F3"));
            }
            lines.Sort(System.StringComparer.Ordinal);
            var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Audit/StageMeasure.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
            File.WriteAllLines(output, lines, new UTF8Encoding(false));
            foreach (var line in lines) Debug.Log("[Measure] " + line);
            Debug.Log("[Measure] WROTE " + output);
        }

        static string PathOf(Transform transform)
        {
            var names = new Stack<string>();
            for (var node = transform; node != null; node = node.parent) names.Push(node.name);
            return string.Join("/", names);
        }
    }
}
