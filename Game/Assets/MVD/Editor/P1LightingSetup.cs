using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// P0 点灯（Lighting Revival）：给雨夜镇恢复「有光」的观感（幂等，可重复执行）。
    /// ① 全部 9 盏街灯灯罩换自发光材质；4 盏升格为真钠灯/汞灯（暖冷交替，Hopper 语法），
    ///    其余只留发光头部、灯下组件若有弱光一律禁用（实时光预算）。
    /// ② 主街临街窗 ~40% 加假窗光板（纸暖 70% / 冷白 25% / 电视青 5%，纯发光零光耗）。
    /// ③ 书店橱窗 DisplayGlass 换 P1_ShopWarm 暖光玻璃——主街唯一强暖店面（烛金从简）。
    /// ④ 酒馆门口：门头壁灯 + 门内漏光（半开的门漏光）。
    /// ⑤ 巨构环背后上方一盏冷灰轮廓聚光（非事件青 #7FD4D8），只为剪影与天分离。
    /// 全部新增物挂 ArtOverrides/P1_Lighting（房规：BVBuilder.Root 幂等清空重建）。
    /// </summary>
    public static class P1LightingSetup
    {
        const string ScenePath = TitleSceneBuilder.GameScenePath;
        const string MatDir = TownMVDGenerator.Root + "Art/Materials";
        internal static readonly Color NeutralStreetLampColor = new Color32(0xC4, 0xC8, 0xC9, 255);

        internal static Material ColdLampGlow() => EnsureMat("P1_LampGlow_Cold", "#9AA5B0", 1.35f);   // R17L 刀2：HDR算术 #9AA5B0(线性0.35)×2.3≈0.80→后期~202 未达 ≤170；×1.35≈0.47→~170 契约线（刀1 定色相铅灰轴不动）

        // 四盏升格街灯（灯柱基座世界坐标，升格暖冷交替——街轴自西向东 暖/冷/暖/冷）
        // (-19,-19) 广场西南那盏不升格：它在 T44 预算锚点（酒馆 -18,-2,-12）15m 内，
        // 升格会让该幕实时灯到 7 盏超预算；且它半个底座压在酒馆天井框边上。
        static readonly Vector2[] BoostedLamps = { new(-50f, 7f), new(-41f, -10.5f), new(-30f, 7f), new(20f, -19f) };

        [MenuItem("Tools/Group 9/P1/Lighting Revival")]
        public static void Run()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid()) throw new FileNotFoundException(ScenePath);
                Apply();
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[P1LightingSetup] 幂等重建完成，场景已保存：" + ScenePath);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void Apply()
        {
            // —— 材质六件（URP Lit，煤黑底 + HDR 自发光；六色宪法：烛金 #D9A441 从简）——
            // R8 注：暖窗精确目标值以 P1AtmosphereSetup.SetEmi 为准（它在所有链路里最后跑）；此处仅近似保值
            var lampWarm = EnsureMat("P1_LampGlow_Warm", "#D9A441", 3.0f);
            var lampCold = ColdLampGlow();
            var headDim = EnsureMat("P1_HeadGlow_Dim", "#B3BCC4", .45f);  // R17L 刀2c：实测小发光面片+bloom 换算严酷——HDR0.35(0.7档)仍读202，≤170 需 HDR≈0.22 → 0.45 档
            var winCool = EnsureMat("P1_WinGlow_Cool", "#AEBFC9", .16f);
            var shopWarm = EnsureMat("P1_ShopWarm", "#D9A441", 1.8f);   // R10：配合 P1Atmosphere 降曝（西望机位过曝）
            RepairBookshopBackwall();   // 书店暖后墙：同一 GI 标志病，自发光从未上屏——修它成全「唯一暖橱窗」

            // —— 幂等根：ArtOverrides/P1_Lighting（房规 Root：已存在则清空子级重建）——
            var root = BVBuilder.Root("P1_Lighting");

            int boosted = StreetLampRevival(root, lampCold, headDim);
            ShapeStreetLightPools();
            int windows = WindowGlow(root, winCool);
            P1FacadeCraft.HideBoardedWindowGlow();
            string shopChoice = ShopWarmFront(shopWarm);
            BarEntry(root, lampWarm);
            MegaRim(root);
            int spill = SouthRowSpill(root);
            SweepOrphans(root);

            Debug.Log($"[P1LightingSetup] 中性街灯 {boosted}/4；暗窗 {windows}；" +
                      $"暖橱窗 → {shopChoice}；酒馆门口 2 盏；巨构轮廓聚光 1 盏；南排溢光 {spill} 盏。{BudgetReport()}");
        }

        internal static void ShapeStreetLightPools()
        {
            var pools = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            if (pools == null) return;
            foreach (var lamp in pools.GetComponentsInChildren<Light>())
            {
                float x = lamp.transform.position.x;
                if (x < -53f || x > -25f) continue;   // R17e：-37→-25，Photo/杂货走廊的灯也整形落池（oculus 死黑的半个原因）
                bool north = lamp.transform.position.z > 0;
                lamp.type = LightType.Spot;
                lamp.transform.rotation = Quaternion.LookRotation(north ?
                    new Vector3(.35f, -4.25f, 1.95f) : new Vector3(2.2f, -3.95f, -2.25f));
                lamp.spotAngle = 119f;
                lamp.innerSpotAngle = 53f;
                lamp.range = 15f;
                lamp.intensity = north ? 165f : 200f;
                lamp.shadows = LightShadows.Soft;
                lamp.shadowStrength = .56f;
            }
        }

        // —— ① 街灯复活 ——————————————————————————————————

        static int StreetLampRevival(Transform root, Material lampCold, Material headDim)
        {
            var holder = new GameObject("StreetLights").transform;
            holder.SetParent(root, false);
            int boosted = 0;
            var placed = new List<Vector2>();   // R17b 后原杆退役、LampSwap_ 接棒：按位置去重防双建
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr.parent == null || !tr.gameObject.activeSelf) continue;
                bool legacyPole = tr.name == "StreetLamp";
                bool swappedKit = tr.name.StartsWith("LampSwap_", System.StringComparison.Ordinal);
                if (!legacyPole && !swappedKit) continue;
                var diffuser = legacyPole ? tr.Find("LampDiffuser")?.GetComponent<MeshRenderer>() : null;
                var basePos = tr.position;
                Vector3 head;
                if (legacyPole)
                {
                    if (diffuser == null) continue;
                    head = diffuser.bounds.center;
                }
                else if (!P1Fenestration.TryGetSwapLampBulb(tr, out head) || head.y < basePos.y + 4f)
                    head = basePos + Vector3.up * 5.6f; // 旧场景的横躺套件将在同一重建链被替换。
                if (placed.Exists(p => Vector2.Distance(p, new Vector2(basePos.x, basePos.z)) < 1f)) continue;
                placed.Add(new Vector2(basePos.x, basePos.z));

                // 升格与否：按基座 XZ 确定性匹配（重复执行结果一致）
                int index = -1;
                for (int i = 0; i < BoostedLamps.Length; i++)
                    if (Vector2.Distance(new Vector2(basePos.x, basePos.z), BoostedLamps[i]) < .75f) { index = i; break; }

                if (index >= 0)
                {
                    // 中性路灯只负责街道辨识，烛金留给书店、教堂和室内。
                    AddPoint(holder, $"P1_StreetLight_Neutral_{basePos.x:F0}",
                             head + Vector3.down * .2f, NeutralStreetLampColor, 19f, index == 1 ? 150f : 145f);   // R17e：-41,-10.5 那盏 220→150（街西机位近景冷白团主源）
                    if (legacyPole) diffuser.sharedMaterial = lampCold;
                    else P1Fenestration.SetSwapLampMaterials(tr, P1Fenestration.SwapLampGlass());   // R17L 刀2：已置换灯用 3D 玻璃专用材质（lampCold 是无灯全亮面板件，上 3D 玻璃满亮 215 违约）
                    // R11c 定罪补刀：Diffuser 藏在 Housing 里，街平视角看不到发光面（审稿"灯头有亮无源"）——
                    // 灯罩下沿加外露发光条；R17e 起用独立低档材质（×2），冷光团不再越权分票
                    var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(glow.GetComponent<Collider>());
                    glow.name = $"P1_HeadGlow_{basePos.x:F0}";
                    glow.transform.SetParent(holder, true);
                    glow.transform.position = head + Vector3.down * .34f;
                    glow.transform.localScale = new Vector3(.24f, .1f, .24f);
                    glow.GetComponent<MeshRenderer>().sharedMaterial = headDim;
                    boosted++;
                }
                else if (legacyPole)
                {
                    // 只留发光头部；灯下若有旧弱光一律禁用（该场景现为 0 盏，防御性保留）
                    foreach (var l in tr.GetComponentsInChildren<Light>(true)) l.enabled = false;
                    diffuser.sharedMaterial = lampCold;
                }
            }
            return boosted;
        }

        // —— ①′ 南排对街溢光（R17e 审片处方①：南排地面层实测中位 0.9/255 全线压碎）——
        //    名义 = 北排檐口漏出来的街对面光，不是新"叙事灯"：铅灰族色、无影、宽角低垂，
        //    只负责把南排立面从 8-bit 压碎里捞回 ≥12/255；烛金跳档仍归 Cafe 锚点窗独占。
        static int SouthRowSpill(Transform root)
        {
            var holder = new GameObject("SouthSpill").transform;
            holder.SetParent(root, false);
            ColorUtility.TryParseHtmlString("#5E6874", out var slate);
            int n = 0;
            foreach (float x in new[] { -37.5f, -27.5f })        // 咖啡馆与裁缝铺前
            {
                var go = new GameObject($"P1_SouthSpill_{x:F0}");
                go.transform.SetParent(holder, false);
                go.transform.position = new Vector3(x, 6.4f, 13.5f);   // 北侧檐口高度
                go.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -4.2f, -33f));
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = slate;
                l.intensity = 110f;
                l.range = 42f;
                l.spotAngle = 62f;
                l.innerSpotAngle = 26f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                n++;
            }
            return n;
        }

        // —— ② 假窗光 ————————————————————————————————————

        internal static void HideWindowGlow(Vector3 glassPosition)
        {
            var lighting = GameObject.Find("P1_Lighting")?.transform.Find("WindowGlow");
            if (lighting == null) return;
            foreach (Transform pane in lighting)
                if (Vector3.Distance(pane.position, glassPosition) < .23f)
                    pane.GetComponent<Renderer>().enabled = false;
        }

        static int WindowGlow(Transform root, Material cool)
        {
            var holder = new GameObject("WindowGlow").transform;
            holder.SetParent(root, false);

            // 临街玻璃：主街走廊 x[-53,-16] z[-32,32]，法线朝南北（侧墙窗不算）
            var panes = new List<MeshRenderer>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name != "WindowGlass" && r.name != "InsetGlass") continue;
                var p = r.bounds.center;
                if (p.x < -53f || p.x > -16f || p.z < -32f || p.z > 32f) continue;
                if (Mathf.Abs((r.transform.rotation * Vector3.back).x) > .5f) continue;
                panes.Add(r);
            }
            panes.Sort((a, b) =>
            {
                var x = a.bounds.center.x.CompareTo(b.bounds.center.x);
                if (x != 0) return x;
                var z = a.bounds.center.z.CompareTo(b.bounds.center.z);
                return z != 0 ? z : a.bounds.center.y.CompareTo(b.bounds.center.y);
            });

            // 固定种子挑少量暗窗，避免一整排亮窗与书店竞争。
            var rng = new System.Random(9016);
            var order = new List<MeshRenderer>(panes);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            int take = Mathf.RoundToInt(order.Count * .14f);

            for (int i = 0; i < take; i++)
            {
                var r = order[i];

                var b = r.bounds;
                var n = r.transform.rotation * Vector3.back; // 朝街外法线（发光板放在玻璃外侧 2cm 才不被深色玻璃挡住）
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"P1_WindowGlow_{i:D2}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(holder, true);
                go.transform.position = b.center + n * (b.extents.z + .02f);
                go.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg, 0);
                go.transform.localScale = new Vector3(Mathf.Max(.3f, b.size.x - .06f), Mathf.Max(.3f, b.size.y - .06f), .012f);
                go.GetComponent<MeshRenderer>().sharedMaterial = cool;
            }
            return take;
        }

        // —— ③ 书店暖橱窗（主街唯一强暖店面）——————————————————

        static string ShopWarmFront(Material shopWarm)
        {
            var bookshop = GameObject.Find("Bookshop");
            Renderer target = null;
            if (bookshop != null)
            {
                var backwall = bookshop.transform.Find("BookshopWarmBackwall");
                if (backwall != null)
                {
                    var front = bookshop.transform.Find("DisplayGlass");
                    if (front != null) front.GetComponent<Renderer>().enabled = false;
                    return backwall.name;
                }
            }
            if (bookshop != null)
                foreach (var r in bookshop.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == "DisplayGlass") { target = r; break; }
            if (target == null)
            {
                // 兜底：x[-20,0] 街层最大玻璃面（当前布局不会走到，防御性保留）
                float best = 0;
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var p = r.bounds.center;
                    if (r.name != "DisplayGlass" && r.name != "ShopDoor" && r.name != "WindowGlass") continue;
                    if (p.x < -20f || p.x > 0f || p.y < .3f || p.y > 3f) continue;
                    float area = r.bounds.size.x * r.bounds.size.y;
                    if (area > best) { best = area; target = r; }
                }
            }
            if (target == null) return "未找到（书店与兜底玻璃均缺失）";
            target.enabled = true;                 // 生成器默认藏起了书店橱窗玻璃
            target.sharedMaterial = shopWarm;
            return target.transform.parent != null
                ? $"{target.transform.parent.parent?.name}/{target.name} @ {target.bounds.center}"
                : target.name;
        }

        // —— ④ 酒馆门口（门头壁灯 + 门内漏光）——————————————————

        static void BarEntry(Transform root, Material lampWarm)
        {
            var holder = new GameObject("BarEntry").transform;
            holder.SetParent(root, false);
            ColorUtility.TryParseHtmlString("#D9A441", out var warm);

            // 壁灯：地下酒馆门楣（地面下 0.7m ≈ 吧台地面以上 2m，门洞北面外）。
            // R11c：2.5 在夜里读不出、380 又洗爆邻墙——12 是"门口一盏暖"的剂量（大气针会钉住此值）
            AddPoint(holder, "P1_Bar_WallLamp", new Vector3(-18f, -.7f, -17.3f), warm, 7f, 12f);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bulb.name = "P1_Bar_Bulb";
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(holder, true);
            bulb.transform.position = new Vector3(-18f, -.62f, -17.08f);
            bulb.transform.localScale = new Vector3(.34f, .14f, .05f);
            bulb.GetComponent<MeshRenderer>().sharedMaterial = lampWarm;

            // 漏光：门内半开缝（门槛内侧低位的暖池）
            AddPoint(holder, "P1_Bar_DoorSpill", new Vector3(-18f, -2.2f, -16.45f), warm, 5f, 1.8f);
            FitBarEntry(holder);
        }

        internal static void FitBarEntry(Transform holder)
        {
            if (holder == null) return;
            float door = BasementBarBuilder.DoorZ;
            var light = holder.Find("P1_Bar_WallLamp").GetComponent<Light>();
            light.transform.position = new Vector3(-18f, -.57f, door - .32f);
            light.range = 4.8f;
            light.intensity = 5f;
            holder.Find("P1_Bar_Bulb").position = new Vector3(-18f, -.34f, door - .124f);
            holder.Find("P1_Bar_DoorSpill").position = new Vector3(-18f, -2.2f, door + .38f);
        }

        // —— ⑤ 巨构轮廓光（冷灰，不用事件青 #7FD4D8）————————————————

        static void MegaRim(Transform root)
        {
            var holder = new GameObject("MegaRim").transform;
            holder.SetParent(root, false);
            ColorUtility.TryParseHtmlString("#6B7F8C", out var rim);
            var go = new GameObject("P1_MegaRimLight");
            go.transform.SetParent(holder, false);
            go.transform.position = new Vector3(30f, 45f, 150f);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(18f, 20f, 85f) - go.transform.position);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = rim;
            // 任务书原文 3——但 URP 点/聚光按 1/d² 衰减：环距光心 ~71m，3/71²≈0.0006，
            // QA_R4 实拍完全不可见（黑上黑）。升到 300 → 环面辐照 ≈6%，才是「subtle rim」。
            // 偏离已记录在任务报告；range/角度/位置/色全部保持任务书数值。
            l.intensity = 300f;
            l.range = 120f;
            l.spotAngle = 35f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.shadows = LightShadows.None;   // 轮廓光不吃阴影预算
        }

        // —— 工具 ————————————————————————————————————

        static Light AddPoint(Transform parent, string name, Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.shadows = LightShadows.None;   // 点光阴影 = 每盏 6 面立方图，4 盏即 24 pass，不便宜 → 按任务书跳过
            return l;
        }

        static Material EnsureMat(string name, string emissionHex, float intensity)
        {
            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
                AssetDatabase.Refresh();
            }
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            ColorUtility.TryParseHtmlString("#14161A", out var coal);
            ColorUtility.TryParseHtmlString(emissionHex, out var em);
            m.SetColor("_BaseColor", coal);
            m.SetFloat("_Smoothness", .6f);
            m.SetColor("_EmissionColor", em.linear * intensity);   // 房规：HDR 强度乘进线性自发光色
            // 关键坑：脚本新建材质的 GI 标志默认 EmissiveIsBlack，导入期会把 _EMISSION 关键字
            // 整个剥掉（QA_R4 复盘坐实）——必须显式给 RealtimeEmissive + 双保险写关键字。
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            var keywords = new List<string>(m.shaderKeywords);
            if (!keywords.Contains("_EMISSION")) keywords.Add("_EMISSION");
            m.shaderKeywords = keywords.ToArray();
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        /// <summary>书店暖后墙 Street_WarmInterior 患同一 GI 病（生成器只 EnableKeyword，
        /// 资产导入后会剥离关键字。仅在夜间材质副本修复。</summary>
        static void RepairBookshopBackwall()
        {
            var backwall = GameObject.Find("Bookshop")?.transform.Find("BookshopWarmBackwall");
            if (backwall == null) return;
            var source = AssetDatabase.LoadAssetAtPath<Material>(BlockGeometry.ArtPath + "Materials/Street_WarmInterior.mat");
            if (source == null) throw new System.IO.FileNotFoundException("缺少书店橱窗源材质");
            const string path = MatDir + "/P1_Night_BookshopBackwall.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(source) { name = "P1_Night_BookshopBackwall" };
                AssetDatabase.CreateAsset(m, path);
            }
            m.CopyPropertiesFromMaterial(source);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            backwall.GetComponent<Renderer>().sharedMaterial = m;
        }

        /// <summary>防御：清掉任何散落在 P1_Lighting 之外的 P1_WindowGlow 残件（正常路径不会产生）。</summary>
        static void SweepOrphans(Transform root)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null || !t.name.StartsWith("P1_WindowGlow")) continue;
                bool inside = false;
                for (var p = t.parent; p != null; p = p.parent) if (p == root) { inside = true; break; }
                if (!inside) Object.DestroyImmediate(t.gameObject);
            }
        }

        /// <summary>按 T44 预算锚点自查：各幕 ArtOverrides 实时点/聚光数（≤6）。</summary>
        static string BudgetReport()
        {
            var anchors = new (string name, Vector3 p)[]
            {
                ("幕1旅馆",   new Vector3(-38f, 3.6f, -18f)),
                ("幕2主街",   new Vector3(-40f, 2f, 0f)),
                ("幕3酒馆",   new Vector3(-18f, -2f, -12f)),
                ("幕4巨构",   new Vector3(18f, 10f, 85f)),
                ("幕5湿地",   new Vector3(110f, 2f, 0f)),
            };
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var sb = new System.Text.StringBuilder("实时灯预算：");
            foreach (var a in anchors)
            {
                int n = 0;
                foreach (var l in lights)
                {
                    if (!l.enabled || l.lightmapBakeType != LightmapBakeType.Realtime) continue;
                    if ((l.transform.position - a.p).magnitude >= 15f) continue;
                    bool under = false;
                    for (var t = l.transform; t != null; t = t.parent)
                        if (t.name.StartsWith("P0_") || t.name == BVBuilder.RootName) { under = true; break; }
                    if (under) n++;
                }
                sb.Append($"{a.name}={n}/6 ");
            }
            return sb.ToString();
        }
    }
}
