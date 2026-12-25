using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 开发包 5.1-1 只读审计：五处主地点实际坐标、关键路线直线距离、
    /// 世界文字/指路牌/工业管架/远景体块清单。不写场景。
    /// -executeMethod Group9.MVD.Editor.TownCompactAudit.Run
    /// </summary>
    public static class TownCompactAudit
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var report = new StringBuilder();
            report.AppendLine("## 关键地点实际坐标（世界系，XZ 平面）");

            var found = new System.Collections.Generic.Dictionary<string, Vector3>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = t.name;
                bool hit =
                    n.Contains("Alpha_Bishop") || n.Contains("Alpha_Anthony") || n.Contains("Alpha_Ivan") ||
                    n.Contains("RepairmanResidence") || n.Contains("Residence") && t.parent == null ||
                    n.Contains("TownClock") && t.parent == null ||
                    n.Contains("Church") && t.parent == null ||
                    n.Contains("Tavern") && t.parent == null ||
                    n.StartsWith("Anchor_");
                if (!hit || found.ContainsKey(n)) continue;
                found[n] = t.position;
                report.AppendLine($"{n}  pos=({t.position.x:F1}, {t.position.y:F1}, {t.position.z:F1})");
            }

            report.AppendLine();
            report.AppendLine("## 关键路线直线距离");
            Distance(report, found, "维修师住所", "巨钟");
            Distance(report, found, "巨钟", "教堂");

            report.AppendLine();
            report.AppendLine("## 世界文字对象（TextMesh/UI Text 组件的场景实例）");
            int texts = 0;
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                texts++;
                report.AppendLine($"TextMesh  {tm.gameObject.name}  @{tm.transform.position:F0}  「{(tm.text ?? "").Replace("\n", " ")}」");
            }
            if (texts == 0) report.AppendLine("（无 TextMesh）");

            report.AppendLine();
            report.AppendLine("## 指路牌 / 招牌 / 桥 / 管架候选（按名）");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("fingerpost") || n.Contains("signpost") || n.Contains("sign") ||
                    n.Contains("bridge") || n.Contains("pipe") || n.Contains("post"))
                    report.AppendLine($"{t.gameObject.name}  @{t.position:F0}  active={t.gameObject.activeInHierarchy}");
            }

            report.AppendLine();
            report.AppendLine("## 远景体块（P1FullArtUpgrade / Backdrop 候选）");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("backdrop") || n.Contains("farblock") || n.Contains("cityblock") || n.Contains("distant"))
                    report.AppendLine($"{t.gameObject.name}  @{t.position:F0}  active={t.gameObject.activeInHierarchy}");
            }

            string outPath = "Logs/TownCompactAudit.txt";
            System.IO.File.WriteAllText(outPath, report.ToString());
            Debug.Log($"[TownAudit] 审计完成 → {System.IO.Path.GetFullPath(outPath)}\n{report}");
        }

        static void Distance(StringBuilder report, System.Collections.Generic.Dictionary<string, Vector3> found, string aKey, string bKey)
        {
            var a = found.FirstOrDefault(kv => kv.Key.Contains(aKey));
            var b = found.FirstOrDefault(kv => kv.Key.Contains(bKey));
            if (a.Key == null || b.Key == null)
            {
                report.AppendLine($"{aKey} ↔ {bKey}: 找不到端点");
                return;
            }
            var d = Vector3.Distance(a.Value, b.Value);
            report.AppendLine($"{a.Key} ↔ {b.Key}: {d:F1}m（直线，默认步速 2.8m/s 约 {d / 2.8f:F0}s）");
        }
    }
}
