using System;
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
    /// 正式场景的稳定结构清单：对象路径、组件类型、世界位置（3 位小数）与激活状态。
    /// 两次生成后逐行比较，用来证明生成器幂等、没有重复父级/重复柜杯梁；也作为 SYS-01 的证据。
    /// 不写实例 ID（每次导入都会变），只写人和测试能核对的稳定信息。
    /// </summary>
    public static class StageManifest
    {
        static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Audit/StageManifest.txt"));

        [MenuItem("Tools/Group 9/Stage/Dump Manifest")]
        public static void Dump()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Output) ?? ".");
            var lines = new List<string>();
            foreach (var scenePath in TitleSceneBuilder.ReleaseScenes)
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                lines.Add("SCENE " + scenePath + " roots=" + scene.rootCount);
                var roots = scene.GetRootGameObjects();
                foreach (var root in roots)
                {
                    foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                    {
                        var path = PathOf(transform);
                        var components = transform.GetComponents<Component>()
                            .Where(component => component != null)
                            .Select(component => component.GetType().Name)
                            .OrderBy(name => name, StringComparer.Ordinal);
                        var position = transform.position;
                        lines.Add($"{path}|{transform.gameObject.activeSelf}|{position.x:F3},{position.y:F3},{position.z:F3}|" +
                                  string.Join(",", components));
                    }
                }
            }
            lines.Sort(StringComparer.Ordinal);
            File.WriteAllLines(Output, lines, new UTF8Encoding(false));
            var duplicates = DuplicateNames(lines);
            Debug.Log("[Manifest] WROTE " + Output + " lines=" + lines.Count + " duplicateNames=" + duplicates.Count);
            foreach (var duplicate in duplicates.Take(20)) Debug.Log("[Manifest] DUP " + duplicate);
            if (duplicates.Count > 0) Debug.LogWarning("[Manifest] 仍有 " + duplicates.Count + " 组同名对象（需人工核对是否为正常重复件）");
        }

        static string PathOf(Transform transform)
        {
            var names = new Stack<string>();
            for (var node = transform; node != null; node = node.parent) names.Push(node.name);
            return string.Join("/", names);
        }

        static List<string> DuplicateNames(IEnumerable<string> lines)
        {
            var groups = new Dictionary<string, int>();
            foreach (var line in lines)
            {
                if (line.StartsWith("SCENE ")) continue;
                var path = line.Split('|')[0];
                var name = path.Substring(path.LastIndexOf('/') + 1);
                groups.TryGetValue(name, out int count);
                groups[name] = count + 1;
            }
            return groups.Where(pair => pair.Value > 1)
                .OrderByDescending(pair => pair.Value)
                .Select(pair => pair.Key + " x" + pair.Value)
                .ToList();
        }
    }
}
