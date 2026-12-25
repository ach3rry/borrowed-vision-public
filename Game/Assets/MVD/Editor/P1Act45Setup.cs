using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>质感急救包 P1：幕4/幕5 专项（体检报告 §二 act4/act5 条目，全部 P0 级病）。
    /// 幕4：碟殿加四座粗野支墩（audit"腿细如铁丝"——实为 CoreColumn 单柱，给下粗上细的接地体量）
    ///      + 前景三锚点（左下锈蚀围栏 / 右下暖钠路灯 / 中景观测所方块屋剪影+电弧青航标）
    ///      + 巨构门洞漏一点电弧青（audit"门洞纯黑像贴图丢失"）。
    /// 幕5：镇界墙湿地侧加带烟囱檐口起伏的镇屋剪影带（audit"中央灰墙挡死天际线"），
    ///      中央一栋给两扇暖窗（audit"镇上零暖窗"——水面要倒影的"光源"），芦苇按簇加密（audit"芦苇退化穿帮"）。
    /// 全部 ArtOverrides/P1_Act45，Root() 销毁重建=幂等。实时光预算：幕4 原呼吸灯+烛光 2 + 本路灯+门洞青光 2 = 4/6。</summary>
    public static class P1Act45Setup
    {
        [MenuItem("Tools/Group 9/P1/P1 Act4/5 Setup")]
        public static void Run()
        {
            try { Debug.Log("[P1Act45] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            var t = BVBuilder.Root("P1_Act45");
            var rng = new System.Random(20011123);
            int act4 = Act4(t);
            int act5 = Act5(t, rng);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"幕4/5 专项完成：act4 {act4} 件 / act5 {act5} 件。机位复核：act4_mega_look / act5_wetland_back。";
        }

        // ———————————————————— 幕4 ————————————————————

        static int Act4(Transform t)
        {
            int n = 0;
            var concrete = BVBuilder.PbrMat("#6E787D", .3f);   // 与巨构 #7B8589 同族略暗（接地物压重）
            var rust = BVBuilder.PbrMat("#5A3D2C", .5f);
            var silhouette = BVBuilder.PbrMat("#23282E", .25f);

            // 1) 碟殿支墩：中心(18,0,85)，碟底 y=4；四角 45° 方位避开南向门厅，下粗(2.6)上细(1.5)两段收分
            var center = new Vector3(18, 0, 85);
            for (int i = 0; i < 4; i++)
            {
                float a = (45 + 90 * i) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                BVBuilder.Box($"Haunch{i}_Low", new Vector3(2.6f, 2.4f, 2.6f), center + dir * 7.6f + Vector3.up * 1.2f, concrete, t);
                BVBuilder.Box($"Haunch{i}_Top", new Vector3(1.5f, 2.2f, 1.5f), center + dir * 6.6f + Vector3.up * 3.4f, concrete, t);
                n += 2;
            }

            // 2) 前景左下：锈蚀围栏沿 z 向（机位 18,1.65,56 朝北看，左侧 x≈10.5）
            float z0 = 50f;
            for (int i = 0; i < 9; i++)
            {
                BVBuilder.Box($"P1_Rail_Post{i}", new Vector3(.09f, 1.15f, .09f), new Vector3(10.5f, .57f, z0 + i * 1.5f), rust, t);
                n++;
            }
            BVBuilder.Box("P1_Rail_Low", new Vector3(.05f, .06f, 12.6f), new Vector3(10.5f, .5f, z0 + 6f), rust, t);
            BVBuilder.Box("P1_Rail_Top", new Vector3(.05f, .06f, 12.6f), new Vector3(10.5f, 1.05f, z0 + 6f), rust, t);
            n += 2;

            // 3) 前景右下：暖钠路灯（audit 指定锚点；实时光 3/6。R5 教训：物理衰减下 3 流明=看不见，给足 20）
            BVBuilder.Box("P1_Lamp_Pole", new Vector3(.14f, 4.6f, .14f), new Vector3(23.5f, 2.3f, 53f), silhouette, t);
            BVBuilder.Box("P1_Lamp_Head", new Vector3(.5f, .18f, .5f), new Vector3(23.5f, 4.6f, 53f), silhouette, t);
            BVBuilder.Box("P1_Lamp_Glow", new Vector3(.3f, .08f, .3f), new Vector3(23.5f, 4.5f, 53f), Emissive("#D9A441", .9f, "LampWarm"), t, collision: false);
            // R8：20 流明室外不可见（R7 审稿收敛 300-800），抬 380；钠灯池是幕4的地面前景锚
            BVBuilder.PointLight("P1_Act4_LampLight", new Vector3(23.5f, 4.3f, 53f), "#D9A441", 18f, 380f, realtime: true).transform.SetParent(t, true);
            n += 4;

            // 4) 中景：观测所方块屋剪影 + 天线桅 + 电弧青航标灯珠（E3 机构语言）
            BVBuilder.Box("P1_Blockhouse", new Vector3(3.2f, 2.3f, 2.4f), new Vector3(11f, 1.15f, 66f), silhouette, t);
            BVBuilder.Box("P1_Mast", new Vector3(.14f, 7f, .14f), new Vector3(11f, 5.75f, 66.8f), silhouette, t);
            BVBuilder.Box("P1_Beacon", new Vector3(.1f, .1f, .1f), new Vector3(11f, 9.3f, 66.8f), Emissive("#7FD4D8", .8f, "BeaconCyan"), t, collision: false);
            n += 3;

            // 5) 巨构门洞漏青光（实时光 4/6；微光但物理可感）
            BVBuilder.PointLight("P1_MegaDoorGlow", new Vector3(18f, 1.5f, 76.4f), "#7FD4D8", 7f, 30f, realtime: true).transform.SetParent(t, true);
            n++;
            return n;
        }

        // ———————————————————— 幕5 ————————————————————

        static int Act5(Transform t, System.Random rng)
        {
            int n = 0;

            // 1) 镇屋剪影带：R5 审稿"黑墙挡死天际线、节奏=0"——三档高度（4/7/10m）+ 楼间 1.8m 透光缝
            //    + 每 3 栋一根高烟囱（1.8-2.6m）。x=86（机位 100m 外 14m，FOV70 半高≈9.8m：顶上有天）。
            //    纯天际线布景不参与碰撞（T45 教训：任何动线都不许被它挡）。
            float bandX = 86f;
            float bandZ = 0f;
            var dark1 = BVBuilder.PbrMat("#252C36", .32f);   // R10：提亮+提光滑——审稿"中景纯黑融底"，给月光镜面和雾留落点
            var dark2 = BVBuilder.PbrMat("#303947", .32f);
            var chimney = BVBuilder.PbrMat("#3A3028", .25f);
            float z = bandZ - 26f;
            int house = 0;
            while (z < bandZ + 26f)
            {
                float w = 2.8f + (float)rng.NextDouble() * 2.6f;
                int tier = house % 3;   // 0=矮 1=中 2=高，循环出节奏
                // R14：三档整体压低（审稿"天空占比 20%，弗里德里希要 65%"——楼带让出天）
                // R14e 五审再压：最高档+烟囱曾达 10.4m（帧右"圆顶塔"吃天区的元凶），全带再降一档
                float h = tier == 0 ? 2.4f + (float)rng.NextDouble() * .8f
                        : tier == 1 ? 3.8f + (float)rng.NextDouble() * .6f
                        : 5.2f + (float)rng.NextDouble() * .8f;
                float x = bandX + ((float)rng.NextDouble() - .5f) * 2.2f;
                var mat = tier == 2 ? dark1 : dark2;
                float yaw = (float)((rng.NextDouble() - .5) * 4);
                BVBuilder.Box($"P1_SilHouse_{house}", new Vector3(3.2f, h, w), new Vector3(x, h / 2f, z + w / 2f), mat, t, yaw, collision: false);
                BVBuilder.Box($"P1_SilLip_{house}", new Vector3(3.3f, .28f, w + .1f), new Vector3(x, h + .14f, z + w / 2f), mat, t, yaw, collision: false);
                n += 2;
                if (house % 3 == 2)
                {
                    // R14e：烟囱 1.8-2.6 → 1.5-2.0 且中心随楼高下移（压天际线高点）
                    BVBuilder.Box($"P1_SilChim_{house}", new Vector3(.55f, 1.5f + (float)rng.NextDouble() * .5f, .55f),
                                  new Vector3(x + .8f, h + .7f, z + w * .6f), chimney, t, collision: false);
                    n++;
                }
                z += w + 1.8f;   // 楼间透光缝：天空/雾从缝里读出来=天际线节奏
                house++;
            }

            // 2) 中轴附近最高的那栋给两扇暖窗（同栋=画面一处烛金；水面倒影的"光源"），贴其湿地侧立面
            //    R14：emissive 裸面片换窗棂贴图（审稿"Bloom 中心裸露方形面片穿帮"）
            var winMat = Emissive("#D9A441", .38f, "SilWindow");   // R14a：0.55 被 Bloom 糊成光团，降辉让窗棂从光晕里读出来
            var winTex = WindowTex();
            winMat.SetTexture("_BaseMap", winTex);
            winMat.SetTexture("_EmissionMap", winTex);
            EditorUtility.SetDirty(winMat);
            Transform winHost = null;
            float winHostH = 0f;
            foreach (Transform ch in t)
            {
                if (!ch.name.StartsWith("P1_SilHouse_")) continue;
                float hz = ch.position.z;
                if (Mathf.Abs(hz - bandZ) > 2.5f) continue;
                if (ch.localScale.y > winHostH) { winHostH = ch.localScale.y; winHost = ch; }
            }
            Vector3 wa = new Vector3(bandX + 1.7f, 4.2f, bandZ - 2.2f), wb = new Vector3(bandX + 1.7f, 5.4f, bandZ - 1.1f);
            if (winHost != null)
            {
                wa = new Vector3(winHost.position.x + 1.7f, winHostH * .45f, winHost.position.z - .5f);
                wb = new Vector3(winHost.position.x + 1.7f, winHostH * .58f, winHost.position.z + .5f);
            }
            // R14b：0.65m 窗在 38m 外只占 15px，窗棂低于可读阈值——放大到 1.3×0.9（约 21-28px），灯 110→140
            BVBuilder.Box("P1_SilWindow_A", new Vector3(.06f, 1.3f, .9f), wa, winMat, t, collision: false);
            BVBuilder.Box("P1_SilWindow_B", new Vector3(.06f, 1.3f, .9f), wb, winMat, t, collision: false);
            // R9：暖窗配真点光——URP 里自发光材质不产生镜面反射（水面死黑的物理根源），
            // 窗前一盏暖光让水面出竖向光痕+楼面溢光，"里面真的有人"。R10：60→110。R14b：140。
            var winLightPos = new Vector3(wa.x + .55f, (wa.y + wb.y) * .5f, (wa.z + wb.z) * .5f);
            BVBuilder.PointLight("P1_SilWindow_Light", winLightPos, "#E8A857", 14f, 140f, realtime: true).transform.SetParent(t, true);
            // 主窗下方的临时辅助光带。近窗高、向观者渐矮，底边沉入水线。
            var streakTex = StreakTex();
            StreakQuad("P1_Window_Streak_A", new Vector3(wa.x + .5f, -.45f, wa.z), .7f, 1.15f,
                Emissive("#E8A857", 2.4f, "WinStreakMain"), streakTex, t);
            StreakQuad("P1_Window_Streak_B", new Vector3(wa.x + 1.6f, -.45f, wa.z), .55f, .9f,
                Emissive("#E8A857", 1.4f, "WinStreakMid"), streakTex, t);
            StreakQuad("P1_Window_Streak_C", new Vector3(wa.x + 2.8f, -.45f, wa.z), .45f, .55f,
                Emissive("#E8A857", .8f, "WinStreakTail"), streakTex, t);
            n += 3;

            // 3) 用同一套三维芦苇补足中景，并给两处暖点留出水面视线。
            n += WetlandReeds.BuildBanks(t, wa);

            // 4) R14 僧侣位（审稿"空而无神，情绪无处落地"——《海边僧侣》里得有僧侣）：
            //    涉水而立的极小背灯人影 + 手提灯珠，约 1% 画高的叙事锚点。
            //    地面已切到 x=84，此处在水中（水面 -0.4）——脚沉水下 25cm = 涉水，不悬空。
            var monkBody = BVBuilder.PbrMat("#1A2027", .3f);
            // R14b：z -6.5→-12.5 与暖窗错开（复审：窗/灯在画面上重叠，主次光源打架）
            BVBuilder.Box("P1_Monk_Body", new Vector3(.34f, 1.15f, .22f), new Vector3(95.2f, .32f, -12.5f), monkBody, t, collision: false);
            BVBuilder.Box("P1_Monk_Head", new Vector3(.17f, .17f, .17f), new Vector3(95.2f, 1.02f, -12.5f), monkBody, t, collision: false);
            // R14a：灯珠 2px@30m 审稿不可见——放大到 9cm、辉度 0.5→1.4，再配 45lm 点光给脚下水面一线暖痕
            // R14c：三审"窗:灯 20:1 该压到 5:1"——灯辉 1.4→2.0，再配脚下贴水短光痕
            // R14e 五审：副点色温向琥珀橙端偏（与主窗拉开层次，两点不再同相）
            BVBuilder.Box("P1_Monk_Lantern", new Vector3(.09f, .12f, .09f), new Vector3(95.45f, .66f, -12.42f),
                Emissive("#E8903F", 1.6f, "MonkLantern"), t, collision: false);
            BVBuilder.PointLight("P1_Monk_LanternLight", new Vector3(95.45f, .66f, -12.42f), "#E8903F", 7f, 45f, realtime: true).transform.SetParent(t, true);
            // 贴水光痕（R14c 倒影作弊 → R14e3 与主光带同根因同修法：躺着的改立着）
            // 列位在灯与观者连线上（倒影向观者延伸），x 96.6 在灯 95.45 东南侧
            var streakM = Emissive("#E8903F", 1.0f, "MonkStreak");
            StreakQuad("P1_Monk_Streak", WetlandReeds.MonkReflection, .5f, .7f, streakM, streakTex, t);
            n += 5;
            n += 4;
            return n;
        }

        /// <summary>R14 剪影楼暖窗贴图：64×64 手绘风——2×2 窗格，十字窗棂，一格调暗（半拉窗帘三态）。
        /// 幂等：资产存在即复用。</summary>
        static Texture2D WindowTex()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_SilWinTex.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            ColorUtility.TryParseHtmlString("#10141A", out var bg);
            ColorUtility.TryParseHtmlString("#E8A857", out var warm);
            ColorUtility.TryParseHtmlString("#8A6236", out var dim);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    // 窗框边距 10px，十字棂 6px，右下格调暗
                    bool inPane = x >= 10 && x < 54 && y >= 10 && y < 54
                        && !(x >= 29 && x < 35) && !(y >= 29 && y < 35);
                    var c = bg;
                    if (inPane) c = (x >= 35 && y < 29) ? dim : warm;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>R14e3 竖向倒影光柱面片：rotY90 立于水线、双面渲染（_Cull 0，绕行不消失），
        /// 贴图竖向渐变+拉丝列，底行近黑=无缝入水。basePos 是底边中点（沉水 5cm 吃进水面下）。</summary>
        static void StreakQuad(string name, Vector3 basePos, float width, float height, Material mat, Texture2D tex, Transform parent)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_EmissionMap", tex);
            mat.SetFloat("_Cull", 0f);   // URP Lit 的剔除模式：0=双面
            EditorUtility.SetDirty(mat);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.DestroyImmediate(q.GetComponent<MeshCollider>());
            q.transform.SetPositionAndRotation(basePos + new Vector3(0f, height * .5f, 0f), Quaternion.Euler(0f, 90f, 0f));
            q.transform.localScale = new Vector3(width, height, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
            q.transform.SetParent(parent, true);
        }

        /// <summary>R14e3 倒影光柱贴图：32×128 竖向渐变（顶暖亮→底近黑入水），幂1.35 衰减
        /// + 5 条竖向亮/暗丝（波纹拉丝）+ 行级碎闪。emission 再乘琥珀色成暖光柱。幂等：存在即复用。</summary>
        static Texture2D StreakTex()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_StreakTex.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int W = 32, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var rng = new System.Random(45);
            var filaments = new float[5];                    // 竖丝中心列：光柱的"拉丝"结构
            for (int f = 0; f < filaments.Length; f++) filaments[f] = rng.Next(W);
            for (int y = 0; y < H; y++)
            {
                float t = y / (float)(H - 1);                // 0=底(入水) 1=顶(窗根)
                float grad = Mathf.Pow(t, .85f);             // R14e4：1.35 衰减太狠（中段只剩25%被雾板吃掉）
                float rowFlux = .85f + .15f * (float)rng.NextDouble(); // 行级碎闪
                for (int x = 0; x < W; x++)
                {
                    float wisp = 1f;
                    foreach (var fc in filaments)
                    {
                        float d = Mathf.Min(Mathf.Abs(x - fc), W - Mathf.Abs(x - fc));
                        if (d < 2.5f) wisp *= 1.45f;         // 亮丝
                        else if (d < 4.5f) wisp *= .75f;     // 丝边压暗
                    }
                    float v = Mathf.Clamp01(grad * rowFlux * Mathf.Min(wisp, 1.6f));
                    tex.SetPixel(x, y, new Color(v, v * .92f, v * .78f));  // 微暖灰度，emission 上琥珀
                }
            }
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;       // 渐变两端别卷绕出亮缝
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>自发光材质（P1 专用资产，幂等）。Task1 发现：材质默认 EmissiveIsBlack 会让导入器剥掉
        /// _EMISSION 关键字（P0 暖窗集体发黑的根因）——必须显式 RealtimeEmissive + 双保险写关键字。</summary>
        static Material Emissive(string hex, float strength, string id)
        {
            const string dir = TownMVDGenerator.Root + "Art/Materials";
            string path = $"{dir}/P1_Emi_{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(TownMVDGenerator.Root + "Art", "Materials");
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_Emi_" + id };
                AssetDatabase.CreateAsset(m, path);
            }
            if (ColorUtility.TryParseHtmlString(hex, out var c))
            {
                m.color = c * .4f;
                m.SetColor("_EmissionColor", c * strength);
            }
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            var keywords = new System.Collections.Generic.List<string>(m.shaderKeywords);
            if (!keywords.Contains("_EMISSION")) keywords.Add("_EMISSION");
            m.shaderKeywords = keywords.ToArray();
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }
    }
}
