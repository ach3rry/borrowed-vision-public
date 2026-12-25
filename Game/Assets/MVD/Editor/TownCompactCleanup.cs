using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 3.3 场景清理：删除文字指路牌与方向招牌的现存实例（生成器已不再生成）。
    /// 保留剧情必需文本：接通铭牌、四柱铭文等。
    /// -executeMethod Group9.MVD.Editor.TownCompactCleanup.Run
    /// </summary>
    public static class TownCompactCleanup
    {
        static readonly string[] SignRoots =
        {
            "下街指路牌", "广场指路牌", "Alpha_TownSignpost",
            "金匙酒馆  ·  绕至雨棚后", "金匙酒馆  ↓", "钟表广场 ↑",
        };

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            int removed = 0;
            foreach (var name in SignRoots)
                foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                             .Where(g => g.name == name).ToArray())
                {
                    Object.DestroyImmediate(go);
                    removed++;
                }

            // 兜底：任何还带方向性文字的 TextMesh（「→」「↓」「↑」结尾或含「绕至」）一并清掉。
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToArray())
            {
                string t = tm.text ?? "";
                if (t.Contains("→") || t.Contains("↓") || t.Contains("↑") || t.Contains("绕至"))
                {
                    Debug.Log("[TownCleanup] 额外清除文字 " + tm.gameObject.name + "「" + t.Replace("\n", " ") + "」");
                    Object.DestroyImmediate(tm.transform.parent != null && tm.transform.parent.name != "TownGuideBlade"
                        ? tm.transform.parent.gameObject : tm.gameObject);
                    removed++;
                }
            }

            bool saved = EditorSceneManager.SaveScene(scene);
            int left = Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count();
            Debug.Log($"[TownCleanup] 移除 {removed} 个方向牌/招牌对象，场景保存={saved}，剩余 TextMesh {left} 个（应只剩接通铭牌与铭文）。");
        }
    }
}
