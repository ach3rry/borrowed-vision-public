using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>Task1 复盘发现的 P0 级病根善后：脚本创建的自发光材质默认 globalIlluminationFlags=EmissiveIsBlack，
    /// 导入器在该状态下剥掉 _EMISSION 关键字——P0 全部脚本自发光（Glass_WarmWindow 暖窗、招牌辉光等）从未亮过。
    /// 本脚本扫场景全部 renderer 引用到的材质：凡 _EmissionColor 非黑但 GI 标志/关键字缺失的，按 Task1 方子修复
    /// （RealtimeEmissive + 双保险关键字）。只修标志，不动任何颜色/强度参数。</summary>
    public static class P1EmissiveRepair
    {
        [MenuItem("Tools/Group 9/P1/P1 Emissive Repair")]
        public static void Run()
        {
            try { Debug.Log("[P1EmiRepair] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            int fixedCount = 0, healthy = 0;
            var seen = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !seen.Add(m)) continue;
                    if (!m.HasProperty("_EmissionColor") || m.GetColor("_EmissionColor").maxColorComponent <= 0f) continue;
                    bool flagsOk = m.globalIlluminationFlags == MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    bool kwOk = m.IsKeywordEnabled("_EMISSION");
                    if (flagsOk && kwOk) { healthy++; continue; }
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    m.EnableKeyword("_EMISSION");
                    var keywords = new System.Collections.Generic.List<string>(m.shaderKeywords);
                    if (!keywords.Contains("_EMISSION")) keywords.Add("_EMISSION");
                    m.shaderKeywords = keywords.ToArray();
                    EditorUtility.SetDirty(m);
                    fixedCount++;
                }
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"自发光修复完成：修复 {fixedCount} 个材质（健康 {healthy} 个）。全镇暖窗应在下一轮 QA 里亮起来。";
        }
    }
}
