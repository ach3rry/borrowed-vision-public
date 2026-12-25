using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 只读诊断：转储主教 NPC 周边渲染器的名字与世界包围盒，用于给教堂文物选真实锚点。
    /// -executeMethod Group9.MVD.Editor.ChurchLandmarkDump.Run
    /// </summary>
    public static class ChurchLandmarkDump
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);

            var named = new[] { "Alpha_Bishop", "Alpha_BishopInner", "Cross_Liudolf", "Altar_Gertrude", "Cross_Gertrude", "Mourner_L", "Mourner_R", "Charcoal_Bed" };
            Vector3 center = Vector3.zero;
            foreach (var n in named)
            {
                var t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(x => x.name == n || x.name.StartsWith(n));
                if (t != null)
                {
                    Debug.Log($"[地标] {n}  pos={t.position:F2}  fwd={t.forward:F2}");
                    if (n == "Alpha_Bishop") center = t.position;
                }
                else Debug.Log($"[地标] {n}  (场景里没找到)");
            }

            if (center == Vector3.zero) { Debug.Log("[地标] 没有主教位置，中止。"); return; }
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var b = r.bounds;
                var c = b.center;
                if ((new Vector3(c.x - center.x, 0, c.z - center.z)).sqrMagnitude > 144f) continue;
                Debug.Log($"[地标] R {r.gameObject.name}  @({c.x:F2},{c.y:F2},{c.z:F2})  size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2})");
            }
        }
    }
}
