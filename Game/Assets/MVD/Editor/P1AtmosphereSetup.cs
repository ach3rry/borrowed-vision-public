using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>质感针 P1：大气底光（R5 立 → R8 升格）。
    /// R5 病理：全场无月光/天光/环境底光，黑位压死一切。
    /// R7/R8 四帧审稿收敛出新病根：天空 0 值 → 剪影没有亮背景可压、湿地反射无天可反、
    /// 雾色=夜色所以雾"缺席"。判词：先交"天空渐变+雾+暖窗反射链"，再谈别的。
    /// 本针 R8 七件事，全部幂等：
    /// 1) 月光方向光：角度压低 48°→38° 掠射立面、强度 0.35→0.5；
    /// 2) 夜空：程序化天空盒（厚大气+低曝光=地平线辉光，月方向光即"太阳"出月盘）；
    /// 3) 环境光 Trilight：天顶蓝灰/赤道中灰/地面压暗——立面自动有上下方向性；
    /// 4) 雾色升提至 #2A333E 与天际同源（雾只在雾色≠夜色时被看见），密度 .013→.011；
    /// 5) 路灯物理流明：R7 收敛 20 流明室外不可见，street 级灯（名字链匹配）抬 380 流明/18m；
    /// 6) 暖窗节奏：纸窗/剪影窗/橱窗自发光 ×~2（原值≈2 nit 读作冷灰噪点）；
    /// 7) 水面基色深蓝黑 #0D141D + smoothness .96（倒影来自天+灯，不来自水体自身）。
    /// 不占 T44 预算：方向光不计点光数，抬升的都是既有灯。</summary>
    public static class P1AtmosphereSetup
    {
        [MenuItem("Tools/Group 9/P1/P1 Atmosphere Setup")]
        public static void Run()
        {
            try { Debug.Log("[P1Atmos] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            var t = BVBuilder.Root("P1_Atmosphere");

            // 1) 冷侧光在檐口和立面转角留下层次。
            var moonGo = new GameObject("P1_MoonLight");
            moonGo.transform.SetParent(t, false);
            moonGo.transform.rotation = Quaternion.Euler(30f, -52f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color32(0x85, 0x91, 0x9C, 0xFF);
            moon.intensity = 0.43f;
            moon.lightmapBakeType = LightmapBakeType.Realtime;
            moon.shadows = LightShadows.None;

            // 2) 让房檐轮廓透出有层次的低云。
            const string skyPath = TownMVDGenerator.Root + "Art/PostFX/BV_NightOvercast.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null) throw new System.IO.FileNotFoundException(skyPath);
            RenderSettings.skybox = sky;

            // 3) 环境光 Trilight（比 Flat 多一维：上亮下暗，建筑自动有体积）
            //    Unity 6 API：三色带 Color 后缀（ambientSkyColor 等），老代码里的 ambientSky 会 CS0117
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(0x38, 0x43, 0x4C, 0xFF);
            RenderSettings.ambientEquatorColor = new Color32(0x39, 0x40, 0x49, 0xFF);
            RenderSettings.ambientGroundColor = new Color32(0x18, 0x1C, 0x22, 0xFF);

            // 4) 雾：色与天际同源（远景融进天=空气透视），密度略降防闷死
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.02f;   // R11c：37m 街深只吃23%雾（审稿"雾等于没开"）→0.02 后42%，远楼终于进空气
            RenderSettings.fogColor = new Color32(0x36, 0x40, 0x49, 0xFF);

            // 5) 校准共享分级；独立重建后处理时复用同一组值。
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset");
            if (profile != null)
            {
                ApplyColorGrade(profile);
                AssetDatabase.SaveAssets();
            }

            // 6) 路灯物理流明：URP 衰减 ~1/d²，20 流明 3m 外≈黑（R7 三帧一致）。
            //    按名字链匹配 street 级灯抬 380/18m；其余 ArtOverrides 点光保留 20/12 兜底（蜡烛不动）。
            int lamps = 0, lanterns = 0, boosted = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point || !l.enabled) continue;
                var chain = new System.Text.StringBuilder();
                for (var p = l.transform; p != null; p = p.parent) chain.Append(p.name).Append('/');
                string n = chain.ToString();
                if (l.name.StartsWith("P1_StreetLight_Neutral_", System.StringComparison.Ordinal))
                {
                    lamps++;
                    continue;
                }
                if (n.Contains("WallLamp"))
                {
                    // R11c 定罪：门灯笼被名字链误抬 380 → 洗爆 PartyWall。12 又矫枉过正（墙全黑+暖锚断拍）→ 28
                    // R17L 刀2：28→18——street_west (825,499) 壁灯墙晕 p99 202 站上暖焦点，压进契约带（街灯层级之下）
                    l.intensity = 18f;
                    l.range = 8f;
                    EditorUtility.SetDirty(l);
                    lanterns++;
                    continue;
                }
                if (n.Contains("StreetLamp") || n.Contains("StreetLight") || n.Contains("Sodium")
                    || n.Contains("LampPost") || n.Contains("LampLight"))
                {
                    l.intensity = Mathf.Max(l.intensity, 380f);
                    l.range = Mathf.Max(l.range, 22f);   // R11c：18m 硬切边穿帮→22 软化光池边缘
                    EditorUtility.SetDirty(l);
                    lamps++;
                    continue;
                }
                if (n.Contains(BVBuilder.RootName + "/") && l.range >= 2f && l.intensity >= 4f)
                {
                    l.intensity = Mathf.Max(l.intensity, 20f);
                    l.range = Mathf.Max(l.range, 12f);
                    EditorUtility.SetDirty(l);
                    boosted++;
                }
            }

            // 7) 暖窗节奏（R8：暖窗是"镇上有人活着"的心跳，原值读作冷灰噪点）
            int mats = 0;
            SetEmi("P1_WinGlow_Paper", new Color(1.38f, .74f, .10f), ref mats); // 暖纸窗 ×2.2
            SetEmi("P1_Emi_SilWindow", new Color(1.03f, .78f, .31f), ref mats); // 剪影楼暖窗 ×2.2
            SetEmi("P1_ShopWarm", new Color(1.35f, .70f, .10f), ref mats);      // R10：西望机位暴露橱窗整面过曝，1.85→1.35（暖但不核爆）

            // 8) 水面基色深蓝黑（湿地审稿：死黑水体→深蓝黑，倒影交给天+灯）
            int waters = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader == null) continue;
                if (!IsWaterMaterial(m.name)) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color32(0x0D, 0x14, 0x1D, 0xFF));
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .96f);
                EditorUtility.SetDirty(m);
                waters++;
            }
            AssetDatabase.SaveAssets();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"大气完成：低云、冷三色天光、距离雾与 30° 方向光。保留街灯 {lamps} 盏、门灯笼 {lanterns} 盏，" +
                   $"校准补光 {boosted} 盏、暖窗 {mats} 种和水面材质 {waters} 件。";
        }

        /// <summary>「水面材质」判定（#22/#23，公开可测）：含 water/canal 且**不含 puddle**——
        /// 水坑的半透明 _BaseColor 属于 #22 的地盘，此前的模糊匹配（"rainwater" 含 "water"）
        /// 把 Puddle_ShallowRainwater 覆写成不透明，是贴地镜片感的成因之一。</summary>
        public static bool IsWaterMaterial(string materialName)
        {
            var mn = materialName.ToLowerInvariant();
            if (mn.Contains("puddle")) return false;
            return mn.Contains("water") || mn.Contains("canal");
        }

        /// <summary>暖窗自发光定值（幂等：每次写同一目标值，不是累乘），GI 标志保真防剥字。</summary>
        internal static void ApplyColorGrade(VolumeProfile profile)
        {
            // R17f：解压黑位，保留冷调；近景高反差边缘不再显出明显红蓝镶边。
            if (profile.TryGet<ColorAdjustments>(out var ca))
            {
                ca.postExposure.Override(0.25f);
                ca.saturation.Override(-8f);
                EditorUtility.SetDirty(ca);
            }
            if (profile.TryGet<ChromaticAberration>(out var chr))
            {
                chr.intensity.Override(0.02f);
                EditorUtility.SetDirty(chr);
            }
            EditorUtility.SetDirty(profile);
        }

        static void SetEmi(string matName, Color c, ref int count)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{TownMVDGenerator.Root}Art/Materials/{matName}.mat");
            if (m == null) return;
            m.SetColor("_EmissionColor", c);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            count++;
        }
    }
}
