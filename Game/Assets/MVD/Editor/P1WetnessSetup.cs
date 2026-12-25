using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>质感急救包 Phase 0.5：湿化修正（病根修复）。
    /// 体检 R1-R3 判"路面完全干燥"的工程根因：RainyStreetPolish 的湿化把 _Smoothness 写成 0.12——
    /// Unity 里 smoothness 0=哑光干燥、1=镜面湿，方向写反了（等于把街道烘干了）。
    /// 本脚本三件事，全部幂等：
    /// 1) token 命中的路面材质，smoothness&lt;0.5 一律抬到 0.85（跳过 codex WIP 的 EnvironmentV03 材质，不踩未提交工作）；
    /// 2) RainyTown 库两块路面材质（Cobble/Pavement）提光滑+压暗 22%（雨湿发黑）；原色锚定，重建后再跑不叠乘；
    /// 3) 场景全部 ReflectionProbe 转 Realtime+TimeSliced——探针早已存在（Probes_* 6 组）但从未烘焙=黑探针，
    ///    转实时后湿路面才能吃到 P1 点灯的反射。出处：体检报告 §二 P0 湿感条目、§三修正 2。</summary>
    public static class P1WetnessSetup
    {
        const string CodexWipDir = BlockGeometry.ArtPath + "Materials/";
        const string CodexWipProc = "Assets/Art/PBR/Proc/Proc_7FD4D8_0.85.mat";
        static readonly string[] WetTokens = { "Asphalt", "Kerb", "Sidewalk", "Pavement", "Paving", "Plaza", "Square",
                                               "ground_", "street_link", "DrainChannel", "Approach",
                                               "Brick", "Cobble", "Sett" };  // R10：西望机位暴露"联锁砖路面没吃湿"——补砖石令牌

        [MenuItem("Tools/Group 9/P1/P1 Wetness Setup")]
        public static void Run()
        {
            try { Debug.Log("[P1Wetness] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            // 1) 反转错误湿化：token 命中的 renderer 材质 0.12 → 0.85
            int raised = 0, skippedCodex = 0;
            var done = new System.Collections.Generic.HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                bool wet = false;
                foreach (var tok in WetTokens) if (r.name.Contains(tok)) { wet = true; break; }
                if (!wet) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !m.HasProperty("_Smoothness") || !done.Add(m)) continue;
                    string path = AssetDatabase.GetAssetPath(m);
                    if (path.StartsWith(CodexWipDir) || path == CodexWipProc) { skippedCodex++; continue; }
                    if (m.GetFloat("_Smoothness") < 0.5f)
                    {
                        m.SetFloat("_Smoothness", 0.85f);
                        EditorUtility.SetDirty(m);
                        raised++;
                    }
                }
            }

            // 2) 库材质：提光滑+压暗（出厂色锚定，幂等）
            var lib = RainyMaterialLibrary.LoadExisting();
            int libCount = 0;
            libCount += DarkenWet(lib.Cobble, 0.92f, new Color(.66f, .69f, .69f));
            libCount += DarkenWet(lib.Pavement, 0.88f, new Color(.66f, .68f, .67f));
            libCount += WetCanal();

            // 3) 反射探针：场景里 Probes_* 组全是光探针（LightProbeGroup），反射探针此前不存在——
            //    湿路面要反出灯窗全靠它。缺则补 6 台（路口/主街中段/广场/酒馆门/巨构门/湿地），
            //    已存在的全部转 Realtime+TimeSliced（逐面分帧渲染，运行时开销摊平）。
            int probes = 0;
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                p.mode = ReflectionProbeMode.Realtime;
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                EditorUtility.SetDirty(p);
                probes++;
            }
            int created = 0;
            if (probes == 0)
            {
                var root = BVBuilder.Root("P1_ReflectionProbes");
                var spots = new (Vector3 pos, string id)[] {
                    (new Vector3(-28, 2.2f, -15), "StreetEntry"),   // 主街入口（act2 机位）
                    (new Vector3(-14, 2.2f, -10), "StreetMid"),     // 主街中段（长椅+水洼）
                    (new Vector3(0,   2.4f, 0),   "Plaza"),         // 广场（act3）
                    (new Vector3(-17, 2.2f, -19.5f),"BarGate"),     // 酒馆门（暖光池）
                    (new Vector3(18,  2.2f, 76),  "MegaDoor"),     // 巨构门厅
                    (new Vector3(100, 2.0f, 0),   "Wetland")       // 湿地水岸
                };
                foreach (var (pos, id) in spots)
                {
                    var go = new GameObject("P1_RefProbe_" + id);
                    go.transform.SetParent(root, false);
                    go.transform.position = pos;
                    var p = go.AddComponent<ReflectionProbe>();
                    p.mode = ReflectionProbeMode.Realtime;
                    p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                    p.boxProjection = true;
                    p.size = new Vector3(30, 8, 30);
                    p.nearClipPlane = .3f;
                    p.resolution = 128;                    // 雨夜倒影不需要高分辨率
                    p.shadowDistance = 20;
                    probes++; created++;
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return $"湿化修正完成：路面材质抬光滑 {raised} 个（跳过 codex WIP {skippedCodex} 个）/ 库材质 {libCount} 项 / " +
                   $"反射探针 {probes} 台（新建 {created}）+ TimeSliced。Play 态复核项：水洼倒影、ZoneFog、CanalWater 反射。";
        }

        /// <summary>库材质湿化：光滑抬到目标值；tint 与出厂值一致（说明未被处理过）才压暗 22%，保证幂等。</summary>
        static int DarkenWet(Material m, float smooth, Color stock)
        {
            if (m == null) return 0;
            int changed = 0;
            if (m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") < smooth)
            { m.SetFloat("_Smoothness", smooth); changed++; }
            if (m.HasProperty("_BaseColor"))
            {
                Color c = m.GetColor("_BaseColor");
                if (Mathf.Abs(c.r - stock.r) < .02f && Mathf.Abs(c.g - stock.g) < .02f && Mathf.Abs(c.b - stock.b) < .02f)
                { m.SetColor("_BaseColor", new Color(c.r * .78f, c.g * .78f, c.b * .78f)); changed++; }
            }
            if (changed > 0) EditorUtility.SetDirty(m);
            return changed;
        }

        /// <summary>湿地水面试湿：CanalWater 有光滑属性则抬到镜面级（倒影=体检 act5 P0 条目；运行时反射 Play 态复核）。</summary>
        static int WetCanal()
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.name.Contains("CanalWater")) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !m.HasProperty("_Smoothness") || m.GetFloat("_Smoothness") >= 0.95f) continue;
                    m.SetFloat("_Smoothness", 0.95f);
                    EditorUtility.SetDirty(m);
                    n++;
                }
            }
            return n;
        }
    }
}
