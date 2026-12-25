using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>质感针 P1：街道敷料（R9 立 → R17e 扩）。
    /// R9 三件（急救包 §三招牌A案 + §四敷料表；体检"街道空如拆迁现场"）：
    /// 1) 电缆：路灯头到路灯头的悬链垂弧（相邻路灯 3-26m 连线，垂度 0.9m+4.5%跨距）——雨夜剪影的灵魂；
    /// 2) 无字铁艺吊牌（A案几何）：门侧 2.5m 挂臂+双链+铁牌+铁锈浮雕符号；
    /// 3) Poly Haven 道具落位（CC0 已登记）：酒桶×2/长椅/木箱堆×2/军用箱/探照灯剪影。
    /// R17e 五件（QA_R17C 审片处方，13/12/2/12 打回的布光欠账）：
    /// 4) 湿街信贷——路面水洼（深色高光滑）+ 亮源下湿光抹痕（additive 柔盘）；
    /// 5) 接触咬合——街件脚下软接触暗部；6) Photo 山花背雾卡；7) 西走廊灯锥。
    /// 全部 ArtOverrides/P1_Dressing，Root() 销毁重建=幂等；除道具 FBX 外零外采、零新增实时光。</summary>
    public static class P1StreetDressing
    {
        const string PropsDir = "Assets/Art/Props/PolyHaven/";
        const string ArtDir = TownMVDGenerator.Root + "Art/Dressing/";
        const float X0 = -53f, X1 = -16f;

        [MenuItem("Tools/Group 9/P1/P1 Street Dressing")]
        public static void Run()
        {
            try { Debug.Log("[P1Dressing] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            Directory.CreateDirectory(ArtDir);
            var t = BVBuilder.Root("P1_Dressing");
            int cables = Cables(t);
            int signs = Signs(t);
            int props = Props(t);
            int puddles = Puddles(t);
            int smears = WetSmears(t);
            int shadows = ContactShadows(t);
            FogCard(t);
            RoofFogBand(t);
            int cones = LampCones(t);
            int piers = HandwornPiers();   // R17d 书店墙面：橱窗两侧石墩"被摸亮"
            int notes = LoanNote(t);       // R17d 借条①：门口手写便条（奖读档）
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"街道敷料完成：电缆 {cables} 段 / 吊牌 {signs} 面 / 道具 {props} 件 / " +
                   $"水洼 {puddles} + 湿光抹痕 {smears} + 接触暗部 {shadows} + 灯锥 {cones} + 山花背雾卡 + 屋面雾带 + " +
                   $"摸亮墩 {piers} 面 + 借条 {notes} 张。";
        }

        // ———————————————————— 电缆（R9）————————————————————

        /// <summary>街灯灯头取位（R17f 修）：R17b 路灯置换后旧 StreetLamp 全部退役失活，
        /// 老名字链静默扑空（R17e 日志"找到路灯 <2，电缆跳过"）。改从 P1_Lighting/StreetLights
        /// 的现役点光取灯头（点光即挂在灯头下 .2m 处），再兜底扫 LampSwap_* 套件。</summary>
        static int Cables(Transform root)
        {
            var heads = new System.Collections.Generic.List<Vector3>();
            var lights = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            if (lights != null)
                foreach (Transform l in lights)
                {
                    if (!l.name.StartsWith("P1_StreetLight_Neutral_", StringComparison.Ordinal)) continue;
                    heads.Add(l.position + Vector3.up * .25f);
                }
            if (heads.Count < 2)
            {
                var fen = GameObject.Find("P1_Fenestration");
                if (fen != null)
                    foreach (Transform swap in fen.transform)
                    {
                        if (!swap.name.StartsWith("LampSwap", StringComparison.Ordinal)) continue;
                        float top = 0; Vector3 head = swap.position;
                        foreach (var r in swap.GetComponentsInChildren<MeshRenderer>())
                            if (r.bounds.max.y - swap.position.y > top)
                            { top = r.bounds.max.y - swap.position.y; head = r.bounds.center; }
                        heads.Add(head);
                    }
            }
            if (heads.Count < 2) { Debug.LogWarning("[P1Dressing] 找到路灯 <2，电缆跳过。"); return 0; }

            bool alongX = Spread(heads, v => v.x) >= Spread(heads, v => v.z);
            heads.Sort((a, b) => alongX ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            var metal = BVBuilder.PbrMat("#3A4046", .8f);
            int seg = 0;
            for (int i = 0; i + 1 < heads.Count; i++)
            {
                float d = Vector3.Distance(heads[i], heads[i + 1]);
                if (d > 26f || d < 3f) continue;   // 间距 15-20m 的路灯相邻连线即"跨街"
                seg += Catenary(root, heads[i], heads[i + 1], .9f + d * .045f, metal, seg);
            }
            return seg;
        }

        static float Spread(System.Collections.Generic.List<Vector3> pts, System.Func<Vector3, float> f)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (var p in pts) { float v = f(p); min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
            return max - min;
        }

        /// <summary>14 段折线近似悬链；每段一根细长 Box（LookRotation 对齐，无碰撞）。</summary>
        static int Catenary(Transform root, Vector3 a, Vector3 b, float sag, Material mat, int seedBase)
        {
            const int steps = 14;
            int made = 0;
            for (int i = 0; i < steps; i++)
            {
                float k0 = i / (float)steps, k1 = (i + 1) / (float)steps;
                Vector3 p0 = Vector3.Lerp(a, b, k0); p0.y -= sag * 4f * k0 * (1f - k0);
                Vector3 p1 = Vector3.Lerp(a, b, k1); p1.y -= sag * 4f * k1 * (1f - k1);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"P1_Cable_{seedBase + i:D3}";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(.05f, .05f, Vector3.Distance(p0, p1) * 1.06f + .02f); // R9：5cm 在 15m 外才可见
                go.transform.position = (p0 + p1) * .5f;
                go.transform.rotation = Quaternion.LookRotation(p1 - p0 == Vector3.zero ? Vector3.forward : p1 - p0);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.isStatic = true;
                go.transform.SetParent(root, true);
                made++;
            }
            return made;
        }

        // ———————————————————— 吊牌（R9；R17e 修锚点名）————————————————————

        /// <summary>无字铁艺吊牌：门侧 2.5m 挂臂出挑 0.45m，双链吊 0.42m 高铁牌，牌面一枚铁锈浮雕符号。
        /// R17e：楼体重铺后门件名 ShopDoor→RecessedDoor，两代名都认，防静默扑空。</summary>
        static int Signs(Transform root)
        {
            var iron = BVBuilder.PbrMat("#2A2F35", .6f);
            var rust = BVBuilder.PbrMat("#6E4A35", .45f);
            int made = 0, count = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!(r.name.Contains("ShopDoor") || r.name.Contains("RecessedDoor")) || count >= 5) continue;
                count++;
                var tr = r.transform;
                Vector3 fwd = tr.forward; if (fwd == Vector3.zero) fwd = Vector3.forward;
                float yaw = tr.eulerAngles.y;
                Vector3 anchor = tr.position + Vector3.up * 2.5f + fwd * .15f + tr.right * 1.05f;
                Vector3 armEnd = anchor + fwd * .5f;
                BVBuilder.Box($"P1_SignArm_{count}", new Vector3(.6f, .07f, .07f), anchor + fwd * .3f, iron, root, yaw, collision: false);
                BVBuilder.Box($"P1_SignBoard_{count}", new Vector3(.58f, .42f, .045f), armEnd + Vector3.down * .26f, iron, root, yaw, collision: false);
                for (int s = 0; s < 2; s++)
                    BVBuilder.Box($"P1_SignChain_{count}_{s}", new Vector3(.025f, .17f, .025f),
                                  armEnd + Vector3.down * .09f + tr.right * (s == 0 ? -.2f : .2f), rust, root, yaw, collision: false);
                Vector3 board = armEnd + Vector3.down * .26f + fwd * .04f;
                BVBuilder.Box($"P1_SignRelief_{count}", new Vector3(.16f, .16f, .03f), board, rust, root, yaw, collision: false);
                BVBuilder.Box($"P1_SignReliefBar_{count}", new Vector3(.3f, .05f, .03f), board + Vector3.up * .13f, rust, root, yaw, collision: false);
                made += 5;
            }
            if (made == 0) Debug.LogWarning("[P1Dressing] 未找到门件（ShopDoor/RecessedDoor），吊牌跳过。");
            return made;
        }

        // ———————————————————— 道具（R9）————————————————————

        static int Props(Transform root)
        {
            int n = 0;
            n += Place(root, "wine_barrel_01/wine_barrel_01_1k", new Vector3(-15.85f, 0, -19.6f), new Vector3(0, 15f, 0), "#6E4A35");
            n += Place(root, "wine_barrel_01/wine_barrel_01_1k", new Vector3(-15.10f, 0, -19.4f), new Vector3(0, 95f, 90f), "#6E4A35");
            FitBarrels(root);
            // 长椅：主街中段、面向最近的水洼
            var (benchPos, benchYaw) = BenchSpot();
            n += Place(root, "painted_wooden_bench/painted_wooden_bench_1k", benchPos, new Vector3(0, benchYaw, 0), "#3A4A52");
            // 木箱堆：杂货后门（主街中段西侧墙根）
            n += Place(root, "wooden_crate_01/wooden_crate_01_1k", new Vector3(-20.5f, 0, -7.4f), new Vector3(0, -18f, 0), "#4A4036");
            n += Place(root, "wooden_crate_01/wooden_crate_01_1k", new Vector3(-20.4f, .62f, -7.6f), new Vector3(0, 24f, 0), "#4A4036");
            // 军用箱：朝圣路旁（E3 机构植入）
            n += Place(root, "old_military_crate/old_military_crate_1k", new Vector3(16.2f, 0, 60f), new Vector3(0, 40f, 0), "#3D434B");
            // 探照灯剪影：朝圣路远端、指向环（机构之眼，非光源）
            n += Place(root, "portable_searchlight/portable_searchlight_1k", new Vector3(17f, 0, 69.5f), new Vector3(-12f, 38f, 0), "#3A4046");
            return n;
        }

        /// <summary>Poly Haven FBX 落位：刷 Proc 剪影材质 + 静态化 + 包围盒缩放自纠（米制直用，cm/mm 纠偏）。</summary>
        static int Place(Transform root, string rel, Vector3 pos, Vector3 euler, string hex)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsDir + rel + ".fbx");
            if (prefab == null) { Debug.LogWarning("[P1Dressing] 缺道具 FBX：" + rel); return 0; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(root, true);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(euler);
            var mat = BVBuilder.PbrMat(hex, .45f);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            { r.sharedMaterial = mat; r.gameObject.isStatic = true; }
            float maxDim = ComputeBounds(inst).size.magnitude;
            if (maxDim > 8f) inst.transform.localScale *= .01f;
            else if (maxDim < .15f) inst.transform.localScale *= 100f;
            inst.name = "P1_" + prefab.name;
            return 1;
        }

        static Bounds ComputeBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                b.Encapsulate(r.bounds);
            return b;
        }

        internal static void FitBarrels(Transform root)
        {
            if (root == null) return;
            int index = 0;
            foreach (Transform barrel in root)
            {
                if (barrel.name != "P1_wine_barrel_01_1k" || index >= 2) continue;
                barrel.position = index++ == 0 ? new Vector3(-15.85f, 0, -19.6f) : new Vector3(-15.10f, 0, -19.4f);
                float baseY = float.PositiveInfinity;
                foreach (var renderer in barrel.GetComponentsInChildren<MeshRenderer>())
                    baseY = Mathf.Min(baseY, renderer.bounds.min.y);
                if (float.IsPositiveInfinity(baseY)) throw new InvalidOperationException("酒桶缺可见模型。");
                barrel.position -= Vector3.up * baseY;
                PrefabUtility.RecordPrefabInstancePropertyModifications(barrel);
            }
        }

        /// <summary>主街中段（-14,-10 附近）最近的水洼旁 1.9m，长椅朝向水洼。</summary>
        static (Vector3 pos, float yaw) BenchSpot()
        {
            Transform best = null; float bestD = float.MaxValue;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!tr.name.StartsWith("PuddleP0")) continue;
                float d = (tr.position - new Vector3(-14, 0, -10)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = tr; }
            }
            if (best == null) return (new Vector3(-15.5f, 0, -12.4f), 140f);
            var dir = (best.position - new Vector3(-14, 0, -10));
            dir.y = 0; dir.Normalize();
            return (best.position - dir * 1.9f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
        }

        // ———————————————————— R17e 湿街/接触/空气 ————————————————————

        static Texture2D Tex(string name, int w, int h, Func<float, float, Color> f)
        {
            string path = ArtDir + "P1_Dressing_" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, f(x / (w - 1f), y / (h - 1f)));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Radial(float u, float v)            // 单位圆内 1→0 软降落
        {
            float du = u - .5f, dv = v - .5f;
            float d = Mathf.Sqrt(du * du + dv * dv) * 2f;
            return Mathf.SmoothStep(1f, .12f, d);
        }

        static Material SmearMat()   // additive 柔盘：光池落在湿路上的"亮痕"
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.name = "P1_Dressing_Smear";
            m.SetTexture("_BaseMap", Tex("SoftDisc", 128, 128, (u, v) => new Color(Radial(u, v), Radial(u, v), Radial(u, v), 1)));
            Transparent(m, additive: true);
            AssetDatabase.CreateAsset(m, ArtDir + "P1_Dressing_Smear.mat");
            return m;
        }

        static Material ShadowMat()  // alpha 黑盘：接触暗部
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.name = "P1_Dressing_Contact";
            m.SetTexture("_BaseMap", Tex("ShadowDisc", 128, 128, (u, v) => new Color(0, 0, 0, Radial(u, v) * .68f)));
            Transparent(m, additive: false);
            AssetDatabase.CreateAsset(m, ArtDir + "P1_Dressing_Contact.mat");
            return m;
        }

        /// <summary>只造材质、不落盘（存盘由 FogMaterial 负责）。
        /// 2026-11-24 修：此函数原来自己 CreateAsset 到写死的 FogCard.mat——被 _Dim 变体复用时撞同一路径，
        /// 返回的材质不在资产库里，存盘后引用变 null，画面上成了一整块品红（roofline 6173 个采样点）。null 材质的渲染器=品红。</summary>
        static Material FogMat(string name = "P1_Dressing_FogCard")     // 竖向渐变雾卡：底部雾色 → 顶上消散
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.name = name;
            m.SetTexture("_BaseMap", Tex("FogRamp", 4, 128, (u, v) => new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, v) * .92f)));
            ColorUtility.TryParseHtmlString("#4A5866", out var mist);
            m.SetColor("_BaseColor", mist * 1.18f);
            Transparent(m, additive: false);
            return m;
        }

        /// <summary>雾卡材质：按名取或建，且每次都把属性重写回代码值。
        /// 雾卡是纯生成物（属性全由代码决定、无手调价值）——重写保证幂等，也能把盘上被污染过的同名文件纠正回来。</summary>
        static Material FogMaterial(string name, float dim = 1f)
        {
            string path = ArtDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = FogMat(name);
                AssetDatabase.CreateAsset(m, path);       // 只在这里落盘，路径按 name
            }
            m.name = name;
            m.shader = Shader.Find("Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", Tex("FogRamp", 4, 128, (u, v) => new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, v) * .92f)));
            ColorUtility.TryParseHtmlString("#4A5866", out var mist);
            m.SetColor("_BaseColor", mist * 1.18f * dim);
            Transparent(m, additive: false);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material BeamMat()    // additive 竖渐变：灯锥筒身
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.name = "P1_Dressing_Beam";
            float Ramp(float v) { return Mathf.SmoothStep(0f, .55f, 1f - v) * .5f; }
            m.SetTexture("_BaseMap", Tex("BeamRamp", 4, 128, (u, v) => new Color(Ramp(v), Ramp(v), Ramp(v), 1)));
            ColorUtility.TryParseHtmlString("#8FA6B8", out var cold);
            m.SetColor("_BaseColor", cold * .16f);
            Transparent(m, additive: true);
            AssetDatabase.CreateAsset(m, ArtDir + "P1_Dressing_Beam.mat");
            return m;
        }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 1 : 0);
            m.SetInt("_SrcBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetFloat("_Cull", 0);                       // 双面：贴地盘片与雾卡不挑朝向
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static Material LoadOrCreate(string name, Func<Material> make)
        {
            string path = ArtDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = make();
                if (m == null) throw new InvalidOperationException("材质工厂返回 null：" + name);
                m.name = name;
                AssetDatabase.CreateAsset(m, path);     // 存到"自己的"路径（按 name），工厂不再各自写死路径
            }
            return m;                                   // 已存在：原样返回（与改前行为一致，不额外标脏）
        }

        static void FlatQuad(Transform parent, string name, Vector3 xz, float y, Vector2 scale, float heading, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = new Vector3(xz.x, y, xz.z);
            q.transform.rotation = Quaternion.Euler(90, heading, 0);
            q.transform.localScale = new Vector3(scale.x, scale.y, 1);
            q.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// ① 深色高光水洼：暗面 + smoothness .96，镜了灯与亮窗的 specular（湿路的地板级证据）。
        static int Puddles(Transform root)
        {
            var mat = LoadOrCreate("P1_Dressing_Puddle", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.name = "P1_Dressing_Puddle";
                m.SetColor("_BaseColor", Color.black);
                m.SetFloat("_Smoothness", .96f);
                m.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(m, ArtDir + "P1_Dressing_Puddle.mat");
                return m;
            });
            var holder = new GameObject("Puddles").transform;
            holder.SetParent(root, false);
            var rng = new System.Random(1717);
            int placed = 0, tries = 0;
            while (placed < 10 && tries++ < 60)
            {
                float x = X0 + 4f + (float)rng.NextDouble() * (X1 - X0 - 30f);
                float z = -6f + (float)rng.NextDouble() * 12f;          // 只落街心带，避开两侧门槛
                FlatQuad(holder, $"Puddle{placed:D2}", new Vector3(x, 0, z), .018f,
                         new Vector2(1.1f + (float)rng.NextDouble() * 1.6f, .55f + (float)rng.NextDouble() * .9f),
                         (float)rng.NextDouble() * 360f, mat);
                placed++;
            }
            return placed;
        }

        /// ② 湿光抹痕：加升灯头（冷）与两处叙事亮窗（暖）投影到路面的柔亮盘。
        static int WetSmears(Transform root)
        {
            var cold = LoadOrCreate("P1_Dressing_Smear", SmearMat);
            ColorUtility.TryParseHtmlString("#D9A441", out var amber);
            var warmMat = LoadOrCreate("P1_Dressing_Smear_Warm", () =>
            {
                var m = Object.Instantiate(cold);
                m.name = "P1_Dressing_Smear_Warm";
                AssetDatabase.CreateAsset(m, ArtDir + "P1_Dressing_Smear_Warm.mat");
                return m;
            });
            warmMat.SetColor("_BaseColor", amber * .34f);               // 烛金低档：不与锚点窗争焦点
            cold.SetColor("_BaseColor", new Color(.30f, .33f, .38f) * 1.1f);
            var holder = new GameObject("WetSmears").transform;
            holder.SetParent(root, false);
            int n = 0;
            // 冷抹痕：西走廊加升灯正下方（灯位从 P1_Lighting 取，不另立账）
            var lights = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            if (lights != null)
                foreach (Transform l in lights)
                {
                    if (!l.name.StartsWith("P1_StreetLight_Neutral_", StringComparison.Ordinal)) continue;
                    if (l.position.x > -25f) continue;                   // 西走廊三盏（-50/-41/-30）
                    FlatQuad(holder, $"SmearCold_{l.position.x:F0}", l.position, .03f,
                             new Vector2(4.6f, 2.6f), 0f, cold);
                    n++;
                }
            // 暖抹痕：书店橱窗 + Cafe 锚点窗 投影到人行道
            foreach (var (anchor, name) in new[] { (FindRenderer("BookshopWarmBackwall"), "Bookshop"), (AnchorWindow(), "CafeAnchor") })
            {
                if (anchor == null) continue;
                var p = anchor.bounds.center;
                float z = Mathf.Clamp(p.z + (p.z > 0 ? -2.4f : 2.4f), -12.5f, 12.5f);   // 朝街心退 2.4m 落在人行道
                FlatQuad(holder, $"SmearWarm_{name}", new Vector3(p.x, 0, z), .028f,
                         new Vector2(3.4f, 1.5f), 0f, warmMat);
                n++;
            }
            return n;
        }

        static MeshRenderer FindRenderer(string name)
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.enabled && r.name == name) return r;
            return null;
        }

        static MeshRenderer AnchorWindow()   // Cafe 烛金锚点窗（forced tier2 的那扇）
        {
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.enabled && r.sharedMaterial != null && r.sharedMaterial.name == "P1_Interior_Anchor") return r;
            return null;
        }

        /// ③ 接触暗部：街件脚下软黑盘（箱/桶/凳/车），消灭悬浮感。
        static int ContactShadows(Transform root)
        {
            var mat = LoadOrCreate("P1_Dressing_Contact", ShadowMat);
            var holder = new GameObject("Contacts").transform;
            holder.SetParent(root, false);
            string[] props = { "Crate", "Barrel", "Bench", "Box", "Cart", "Planter", "Bin" };
            int n = 0;
            Physics.SyncTransforms();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.transform.parent == null) continue;
                var b = r.bounds;
                if (b.min.y > .5f || b.size.y < .2f) continue;          // 要贴地且有体量
                if (b.center.x < X0 || b.center.x > X1) continue;
                if (b.center.z < -14f || b.center.z > 14f) continue;
                bool hit = false;
                foreach (var key in props)
                    if (r.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0) { hit = true; break; }
                if (!hit) continue;
                var foot = new Vector3(b.center.x, b.min.y + .06f, b.center.z);
                if (!Physics.Raycast(foot, Vector3.down, out var surface, .5f, 1 << 8, QueryTriggerInteraction.Ignore)) continue;
                FlatQuad(holder, $"Contact_{r.name}_{n:D2}", foot, surface.point.y + .014f,
                         new Vector2(b.size.x + .55f, b.size.z + .55f), 0f, mat);
                n++;
            }
            return n;
        }

        /// ④ Photo 楼阶梯山花背后的远带雾卡（z≈27，北排背墙之外）：
        ///    底部雾色上端消散，把 4.2/3.4/2.6 三阶从天上剥出来（审片 roofline 处方）。
        static void FogCard(Transform root)
        {
            var mat = FogMaterial("P1_Dressing_FogCard");
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(card.GetComponent<Collider>());
            card.name = "Photo_BackingMist";
            card.transform.SetParent(root, false);
            card.transform.position = new Vector3(-33f, 9.5f, 27f);
            card.transform.localScale = new Vector3(26f, 12f, 1);
            card.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>R17L 刀2：屋面雾带（审片官 hotel_roofline 空气厚度 0/2 处方）。
        /// 两面渐变雾卡：①北排背后 z=+14.5 大背板——屋脊线"从雾里长出来"，治天际线硬贴；
        /// ②西端 x=-51.5 弱幕——远灯/地平辉光混合区被雾吃一档沉进契约带（Buzludzha"雾吃下半截"语法）。
        /// 幂等：按名重建。雾色同 FogCard 的 #4A5866 蓝灰轴，不引入新色相。</summary>
        static void RoofFogBand(Transform root)
        {
            var holder = BVBuilder.Root("RoofFog");
            var mat = FogMaterial("P1_Dressing_FogCard");
            var matDim = FogMaterial("P1_Dressing_FogCard_Dim", .62f);   // 西幕弱一档：吃远灯但不闷近街
            Quad3D(holder, "RoofFog_NorthBackdrop", new Vector3(-41f, 10f, 14.5f), Quaternion.Euler(0, 180, 0), new Vector2(36f, 8.5f), mat);
            Quad3D(holder, "RoofFog_WestCurtain", new Vector3(-51.5f, 4.2f, 0f), Quaternion.Euler(0, 90, 0), new Vector2(30f, 8.4f), matDim);
        }

        static void Quad3D(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, Material mat)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = rot;
            q.transform.localScale = new Vector3(size.x, size.y, 1);
            q.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// ⑤ 灯锥：西走廊加升灯下的斜光筒（additive 渐变，雨夜空气的自证）。
        static int LampCones(Transform root)
        {
            var mat = LoadOrCreate("P1_Dressing_Beam", BeamMat);
            var holder = new GameObject("LampBeams").transform;
            holder.SetParent(root, false);
            var mesh = ConeMesh();
            int n = 0;
            var lights = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            if (lights == null) return 0;
            foreach (Transform l in lights)
            {
                if (!l.name.StartsWith("P1_StreetLight_Neutral_", StringComparison.Ordinal)) continue;
                if (l.position.x > -25f) continue;
                var cone = new GameObject($"Beam_{l.position.x:F0}");
                cone.transform.SetParent(holder, false);
                cone.transform.position = l.position + Vector3.up * .15f;
                cone.transform.rotation = Quaternion.LookRotation(new Vector3(.06f, -1f, .03f));   // 近乎竖直微斜
                cone.AddComponent<MeshFilter>().sharedMesh = mesh;
                cone.AddComponent<MeshRenderer>().sharedMaterial = mat;
                n++;
            }
            return n;
        }

        /// 开口圆锥（无端盖）：顶半径 .22、底半径 2.3、高 5.4，v=0 顶 → v=1 底。
        static Mesh ConeMesh()
        {
            const string path = ArtDir + "P1_BeamCone.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int seg = 18;
            var verts = new Vector3[seg * 2];
            var uvs = new Vector2[seg * 2];
            var tris = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i] = new Vector3(c * .22f, 0, s * .22f);
                verts[seg + i] = new Vector3(c * 2.3f, -5.4f, s * 2.3f);
                uvs[i] = new Vector2(i / (float)seg, 0);
                uvs[seg + i] = new Vector2(i / (float)seg, 1);
                int j = (i + 1) % seg;
                int k = i * 6;
                tris[k] = i; tris[k + 1] = seg + i; tris[k + 2] = seg + j;
                tris[k + 3] = i; tris[k + 4] = seg + j; tris[k + 5] = j;
            }
            var mesh = new Mesh { name = "P1_BeamCone" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ———————————————————— R17d 书店墙面（设计稿 附-R17d §一/§三）————————————————————

        /// <summary>摸亮带：橱窗两侧石砌墩换克隆材质 smoothness .55（基座砌石 .35，差 .20≥0.15）。
        /// 设计稿写的是 roughness（带 .65 vs 立面 .85）——URP Lit 属性是 _Smoothness=1−roughness，
        /// 照字面搬运会把"摸亮"做成"更糙"；取设计差值方向（带比周围光滑 .20）换算到实际石材质上。
        /// 几十年来买书人手靠出来的——smoothness 差在掠射角读作"被蹭亮的石面"，边界天然落在墩子结构线。
        /// 只取橱窗两侧（局部 x -3.8..2.1：左尽端墩 -3.375 / 中墩 1.775）；右侧尽端墩 3.49 在门侧，岁月照常。</summary>
        static int HandwornPiers()
        {
            var bookshop = GameObject.Find("GeneratedEnvironment")?.transform.Find("Bookshop");
            if (bookshop == null) return 0;
            int worn = 0;
            foreach (Transform child in bookshop)
            {
                if (child.name != "ShopPartyPier" && child.name != "ShopCentralPier") continue;
                float x = child.localPosition.x;
                if (x < -3.8f || x > 2.1f) continue;
                var r = child.GetComponent<MeshRenderer>();
                if (r == null || r.sharedMaterial == null) continue;
                if (!r.sharedMaterial.HasProperty("_Smoothness")) continue;
                if (r.sharedMaterial.name == "P1_HandwornPier") { worn++; continue; }   // 幂等
                var clone = Object.Instantiate(r.sharedMaterial);
                clone.name = "P1_HandwornPier";
                clone.SetFloat("_Smoothness", .55f);
                r.sharedMaterial = clone;
                worn++;
            }
            if (worn > 0) Debug.Log($"[P1Dressing] 书店摸亮墩 {worn} 面（smoothness .35→.55，方向=更光滑）。");
            return worn;
        }

        /// <summary>借条①（B5 背影勾连）："借出：《雾中灯号》。经手人：第七座。"——
        /// 门侧石墩上的手写便条：羊皮纸底+雨渍+伪手写行+图钉，程序化零外采。奖读档（&lt;1m）。</summary>
        static int LoanNote(Transform root)
        {
            var bookshop = GameObject.Find("GeneratedEnvironment")?.transform.Find("Bookshop");
            var door = bookshop?.Find("RecessedDoor");
            if (door == null) return 0;
            for (int i = root.childCount - 1; i >= 0; i--)                      // 幂等
                if (root.GetChild(i).name.StartsWith("LoanNote", StringComparison.Ordinal))
                    Object.DestroyImmediate(root.GetChild(i).gameObject);
            var note = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(note.GetComponent<Collider>());
            note.name = "LoanNote_Bookshop";
            note.transform.SetParent(root, false);
            note.transform.position = door.parent.TransformPoint(new Vector3(1.85f, 1.50f, -14f / 2f - .174f));  // 中墩面外 4mm
            note.transform.rotation = door.parent.rotation * Quaternion.Euler(0, 0, 4);                          // 随楼朝向+微歪
            note.transform.localScale = new Vector3(.16f, .11f, .004f);
            var mat = LoadOrCreate("P1_LoanNote", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_LoanNote" };
                m.SetTexture("_BaseMap", Tex("LoanNote", 128, 96, NoteInk));
                AssetDatabase.CreateAsset(m, ArtDir + "P1_LoanNote.mat");
                return m;
            });   // 独立资产（PbrMat 是共享缓存，挂贴图会污染同键使用者）
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(.30f, .26f, .18f) * .45f);   // 雨夜里纸不自发光，只留可读底
            note.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return 1;
        }

        /// <summary>便条贴图：羊皮纸底 + 右上雨渍 + 断续墨线（伪手写）+ 图钉。行 2 长行=书名、行 9 短行=署名。</summary>
        static Color NoteInk(float u, float v)
        {
            var paper = new Color(.812f, .769f, .682f);                        // #CFC4AE
            float edge = Mathf.SmoothStep(0f, .18f, u) * Mathf.SmoothStep(1f, .82f, u)
                       * Mathf.SmoothStep(0f, .12f, v) * Mathf.SmoothStep(1f, .88f, v);
            paper *= .82f + .18f * edge;                                       // 边缘沉一档
            paper = Color.Lerp(paper, new Color(.62f, .55f, .42f),
                Mathf.SmoothStep(.25f, 0f, Mathf.Abs(u - .85f) + Mathf.Abs(v - .2f)) * .5f);   // 右上雨渍
            int row = (int)(v * 11f);
            float rv = Mathf.Repeat(v * 11f, 1f);
            if (row is >= 2 and <= 9 && rv > .32f && rv < .68f)
            {
                float h1 = Mathf.Repeat(Mathf.Sin(row * 12.9898f) * 43758.5453f, 1f);
                float x0 = .12f + .1f * h1;
                float x1 = x0 + (row == 2 ? .72f : row == 9 ? .3f : .45f + .25f * h1);
                if (u > x0 && u < x1 && Mathf.Repeat(Mathf.Sin(u * 40f + row * 3f) * 43758.5f, 1f) > .18f)
                    return new Color(.16f, .14f, .12f, .9f);                   // 断续墨线=笔触
            }
            if (Mathf.Abs(u - .5f) < .016f && Mathf.Abs(v - .95f) < .016f) return new Color(.25f, .25f, .27f);   // 图钉
            return paper;
        }
    }
}
