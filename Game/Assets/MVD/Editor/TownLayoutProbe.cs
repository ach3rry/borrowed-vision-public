using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 布局施工探测（开发包 2.2/5.1-2，审查意见 5）：叶子级占地清单（薄墙/围栏保留、
    /// 地面与建筑分类）、候选搬迁点净空，导出结构化施工配置 JSON。只读，不改场景。
    /// -executeMethod Group9.MVD.Editor.TownLayoutProbe.Run
    /// </summary>
    public static class TownLayoutProbe
    {
        /// <summary>候选拆迁点（布局施工配置的种子，最终以本表+施工配置为准）。</summary>
        static readonly Vector2[] Candidates =
        {
            new(26f, 14f), new(24f, 16f), new(22f, 12f), new(28f, 12f), new(20f, 16f), new(24f, 8f),
        };

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);

            // 叶子级障碍分类：判定过滤只看高度与最大边，薄墙/围栏（0.3×8 一类）保留。
            var obstacles = new List<(string name, Vector3 c, Vector3 size, bool road)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var b = r.bounds;
                if (b.size.y < .25f) continue;                                  // 贴地件（路面/地砖/ decals）
                if (Mathf.Max(b.size.x, b.size.z) < 1.5f) continue;             // 小道具
                if (b.size.x > 60f || b.size.z > 60f) continue;                 // 整片天空/地面大板
                string n = r.gameObject.name;
                bool road = n.Contains("Road") || n.Contains("paving") || n.Contains("Paving") || n.Contains("Ground");
                obstacles.Add((n, b.center, b.size, road));
            }

            var report = new StringBuilder();
            report.AppendLine("## 建筑类障碍（不可侵占）");
            foreach (var o in obstacles.Where(o => !o.road).OrderByDescending(o => o.size.x * o.size.z).Take(40))
                report.AppendLine($"{o.name}  @({o.c.x:F1},{o.c.z:F1})  footprint=({o.size.x:F1}×{o.size.z:F1})  h={o.size.y:F1}");
            report.AppendLine();
            report.AppendLine("## 道路/地面（可重新规划）");
            foreach (var o in obstacles.Where(o => o.road).OrderByDescending(o => o.size.x * o.size.z).Take(30))
                report.AppendLine($"{o.name}  @({o.c.x:F1},{o.c.z:F1})  footprint=({o.size.x:F1}×{o.size.z:F1})");

            report.AppendLine();
            report.AppendLine("## 候选搬迁点净空（住宅需 6×8m）");
            var json = new StringBuilder("{\n  \"candidates\": [\n");
            bool first = true;
            foreach (var c in Candidates)
            {
                var center = new Vector3(c.x, 0f, c.y);
                var blocked = obstacles.Where(o => o.size.x < 60f && BoxOverlap(o, center, 3f, 4f)).ToList();
                string kind = blocked.Any(o => !o.road) ? "BLOCKED_BY_BUILDING"
                            : blocked.Any() ? "ROAD_ONLY（需道路重排）" : "CLEAR";
                report.AppendLine($"({c.x:F0},{c.y:F0}): {kind}" +
                                  (blocked.Any() ? " — " + string.Join(", ", blocked.Take(6).Select(o => o.name)) : ""));
                if (!first) json.Append(",\n");
                first = false;
                json.Append($"    {{\"x\": {c.x}, \"z\": {c.y}, \"verdict\": \"{kind}\", \"overlaps\": [{string.Join(", ", blocked.Take(8).Select(o => $"\"{o.name}\""))}]}}");
            }
            json.Append("\n  ]\n}");
            report.AppendLine();
            report.AppendLine("## 住宅锚点现状");
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            if (residence != null)
                report.AppendLine($"root={residence.transform.root.name}  entry={residence.Entry.position:F1}  spawn={residence.Spawn.position:F1}");

            Debug.Log("[LayoutProbe] 完成\n" + report);
            System.IO.File.WriteAllText("Logs/TownLayoutProbe.txt", report.ToString());
            System.IO.File.WriteAllText("Logs/TownLayoutProbe.json",
                "{\n \"generatedFor\": \"TownCompact 施工配置（草稿）\",\n " + json.ToString().TrimStart('{').TrimEnd('}') + "\n}\n");
        }

        static bool BoxOverlap((string name, Vector3 c, Vector3 size, bool road) o, Vector3 center, float hx, float hz)
            => o.c.x - o.size.x / 2f < center.x + hx && o.c.x + o.size.x / 2f > center.x - hx &&
               o.c.z - o.size.z / 2f < center.z + hz && o.c.z + o.size.z / 2f > center.z - hz;
    }
}
