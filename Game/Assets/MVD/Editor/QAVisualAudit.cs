using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 固定机位视觉巡检。每个进程只拍一个机位，读回相机预渲染后的画面。
    /// </summary>
    public static class QAVisualAudit
    {
        const string ScenePath = TitleSceneBuilder.GameScenePath;
        const int W = 1920, H = 1080;

        struct Pose { public string id; public Vector3 pos; public Vector3 look; }

        // 五幕固定机位（坐标契约 X[-95,95] Z[-28,28]，眼高 1.65）
        static readonly Pose[] Poses =
        {
            new Pose{ id="act1_hotel_out",   pos=new Vector3(-34.8f,1.65f,-18f),  look=new Vector3(-14f,1.4f,-10f) },
            new Pose{ id="act2_street_entry", pos=new Vector3(-28f,1.65f,-15f),   look=new Vector3(-14f,1.4f,-10f) },
            new Pose{ id="act2_street_mid",  pos=new Vector3(-14f,1.65f,-10f),    look=new Vector3(0f,1.4f,0f) },
            new Pose{ id="act2_street_west", pos=new Vector3(-16f,1.65f,-10f),    look=new Vector3(-53f,3f,-8f) }, // R9新增：西望主街纵深（升格街灯/电缆/假窗光全在此走廊；契约定律：只加机位不改旧机位）
            new Pose{ id="act2_to_plaza",    pos=new Vector3(-6f,1.65f,-3f),      look=new Vector3(0f,1.4f,0f) },
            new Pose{ id="act3_plaza_center",pos=new Vector3(0f,1.65f,0f),        look=new Vector3(-18f,1.4f,-20.5f) },
            new Pose{ id="act3_plaza_church",pos=new Vector3(3f,1.65f,5f),        look=new Vector3(13f,9f,21f) }, // R8新增：广场东北望E1教堂（中殿+尖塔入画）
            new Pose{ id="act_railhouse_west",pos=new Vector3(-65f,1.65f,8f),   look=new Vector3(-59f,3.0f,20f) }, // 巡检所街西接近（Docs/Levels/旧铁路巡检所.md 对照机位）
            new Pose{ id="act_railhouse_near",pos=new Vector3(-64f,1.65f,15f),  look=new Vector3(-59f,1.8f,18.2f) }, // 巡检所近处斜看：檐口/窗台/窗板
            new Pose{ id="act_railhouse_far",pos=new Vector3(-78f,1.65f,2f),    look=new Vector3(-59f,4.5f,22f) }, // 巡检所远景：坡屋顶与偏门轮廓（首轮验收项）
            new Pose{ id="act3_bar_gate",    pos=new Vector3(-17f,1.65f,-19.5f),  look=new Vector3(-18f,1.4f,-20.5f) },
            new Pose{ id="act4_mega_look",   pos=new Vector3(18f,1.65f,56f),      look=new Vector3(18f,30f,140f) },
            new Pose{ id="act5_wetland_back",pos=new Vector3(100f,1.65f,0f),      look=new Vector3(0f,2f,0f) },
            new Pose{ id="act2_facade_close",pos=new Vector3(-39.2f,1.65f,4.6f), look=new Vector3(-43f,3.1f,11f) },
            new Pose{ id="act2_repairs_close",pos=new Vector3(-44.4f,1.65f,-7.8f), look=new Vector3(-47.4f,3f,-13f) },
            new Pose{ id="act5_water_level", pos=new Vector3(124.5f,0.95f,3f),    look=new Vector3(88f,9f,-1f) }, // R14a：仰角12.7°→天空≈68%（审稿量得46%：楼带顶够到画幅中线，抬看点让天当主角）
            new Pose{ id="act5_ghost_probe", pos=new Vector3(124.5f,0.95f,3f),    look=new Vector3(88f,9f,-1f) }, // R14e 反向验证：此机位只留 ReflectionOnly 层——GhostRing 必须发光（水里有环的机关仍活着）
            new Pose{ id="act5_reeds_close", pos=new Vector3(123f,1.05f,-4.25f), look=new Vector3(120.75f,.52f,-2.8f) },
            new Pose{ id="act2_roofline", pos=new Vector3(-21.5f,1.65f,.7f), look=new Vector3(-39f,5.0f,11.3f) },
            new Pose{ id="act2_shopfronts_south", pos=new Vector3(-31.5f,1.65f,-6f), look=new Vector3(-37.0f,3.0f,-13f) },
            new Pose{ id="act2_hotel_roofline", pos=new Vector3(-41f,7f,-3f), look=new Vector3(-41f,11.2f,13f) }, // R17a新增：街面上空无人机位验旅馆屋面（双老虎窗/檐口/烟囱），act2_roofline 被前景楼遮挡读不到
            new Pose{ id="act2_bookshop_window", pos=new Vector3(-49.7f,1.65f,9.45f), look=new Vector3(-49.75f,1.3f,11.15f) }, // R17d新增：书店橱窗正前 1.7m——三档全读（8m书架行/2m陈列台/1m借条）；契约定律：只加机位不改旧机位
            new Pose{ id="act2_south_looks_bookshop", pos=new Vector3(-45.5f,1.65f,-9.5f), look=new Vector3(-49.8f,2.3f,11f) },
            new Pose{ id="act2_roof_bookshop_glazed", pos=new Vector3(-53.5f,8.5f,2.5f), look=new Vector3(-49.5f,3.2f,11f) },
            new Pose{ id="act1_hotel_room", pos=new Vector3(-36.3f,5.25f,-19.0f), look=new Vector3(-39.3f,4.75f,-17.2f) },
            new Pose{ id="act1_hotel_bedside", pos=new Vector3(-36.85f,4.95f,-17.05f), look=new Vector3(-39.6f,4.21f,-18.05f) },
            new Pose{ id="act3_bar_interior", pos=new Vector3(-18.3f,-.89f,-15.25f), look=new Vector3(-18f,-1.1f,-9.1f) },
            new Pose{ id="act2_basin_close", pos=new Vector3(-40.2f,.72f,-3.1f), look=new Vector3(-44.3f,-.1f,-3.9f) }, // #22新增：水坑凹陷试作近观低角度（4m 贴地验盘缘/水面/湿润环），契约定律：只加机位不改旧机位
            new Pose{ id="act2_basin_top", pos=new Vector3(-44f,7f,-3.8f), look=new Vector3(-44f,0f,-3.8f) }, // #22新增：凹盆正俯视（7m 顶看验碟形轮廓/水线/湿润环），配 -probeHide P1_PuddleBasin 做单变量归因
        };

        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                if (Array.IndexOf(args, "-listPoses") >= 0)
                {
                    foreach (var pose in Poses) Debug.Log($"[QAVisualAudit] pose {pose.id}");
                    return;
                }

                string round = ReadArgument(args, "-round");
                string id = ReadArgument(args, "-pose");
                int index = Array.FindIndex(Poses, pose => pose.id == id);
                if (index < 0) throw new ArgumentException($"未知 QA 机位 {id}。使用 -listPoses 查看可用机位。");
                bool hideBarCeiling = Array.IndexOf(args, "-probeHideBarCeiling") >= 0;
                if (hideBarCeiling && (!Application.isBatchMode || id != "act2_street_west"))
                    throw new ArgumentException("酒馆顶板诊断只用于独立批处理的西望机位。");
                // R17L 单变量诊断：-probeHide <对象名> 临时失活同名根对象的全部 Renderer（不保存），
                // 输出到 Logs/VisualAudit/ProbeHide/<round>，供像素对照归因。只许批处理。
                string hideName = Array.IndexOf(args, "-probeHide") >= 0 ? ReadArgument(args, "-probeHide") : null;
                // #22 材质诊断：-probeNeutralLight 临时平光环境+关雾+关后期（不保存场景），
                // 输出到 Logs/VisualAudit/NeutralLight/<round>，供夜景吞噬对比度的材质评审。只许批处理。
                bool neutralLight = Array.IndexOf(args, "-probeNeutralLight") >= 0;
                // 输出位置：默认写 Logs/VisualAudit（本地留存，不进仓库——QA 截图是测试产物，不是资产；
                // 放在 Assets/ 里会让 Unity 为每张图做导入并拖慢启动）。
                // 显式传 -assetOutput 才会写入 Assets/MVD/Screenshots。
                // -localOutput 是旧开关名，语义与默认相同，保留以兼容现有调用。
                bool assetOutput = Array.IndexOf(args, "-assetOutput") >= 0;
                Capture(round, Poses[index], hideBarCeiling, hideName, assetOutput, neutralLight);
                Debug.Log($"[QAVisualAudit] {round} 已拍摄 {id}。");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static string ReadArgument(string[] args, string option)
        {
            int index = Array.IndexOf(args, option);
            if (index < 0 || index == args.Length - 1 ||
                !System.Text.RegularExpressions.Regex.IsMatch(args[index + 1], @"\A[A-Za-z0-9_][A-Za-z0-9_-]*\z"))
                throw new ArgumentException($"缺少有效的 {option}。全量巡检使用 Tools/CaptureVisualAudit.ps1。");
            return args[index + 1];
        }

        [MenuItem("Tools/Group 9/QA/Preview Bookshop (Current Editor)")]
        static void PreviewBookshop()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty ||
                UnityEngine.SceneManagement.SceneManager.sceneCount != 1)
            {
                EditorUtility.DisplayDialog("Bookshop preview", "Open Town_MVD_V03 by itself in Edit Mode without unsaved changes.", "OK");
                return;
            }

            // The interactive editor may already have rendered the scene.
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/InteractivePreview/",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)));
            RenderCapture(folder, Array.Find(Poses, p => p.id == "act2_bookshop_window"), null);
            Debug.Log($"[QAVisualAudit] Interactive preview: {folder}");
            EditorUtility.RevealInFinder(folder);
        }

        static void Capture(string round, Pose pose, bool hideBarCeiling, string hideName, bool assetOutput, bool neutralLight)
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new FileNotFoundException(ScenePath);
            foreach (var sign in Object.FindObjectsByType<RuntimeSign>(FindObjectsSortMode.None))
                sign.UpdateFontAtlas();
            if (hideName != null)
            {
                if (!Application.isBatchMode) throw new ArgumentException("-probeHide 只用于独立批处理。");
                var target = GameObject.Find(hideName);
                if (target == null) throw new ArgumentException($"-probeHide 找不到对象 {hideName}。");
                var hidden = target.GetComponentsInChildren<Renderer>(true);
                string probeFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/ProbeHide", round));
                foreach (var r in hidden) r.enabled = false;
                try { CaptureMaybeNeutral(neutralLight, probeFolder, pose); }
                finally { foreach (var r in hidden) r.enabled = true; }
                Debug.Log($"[QAVisualAudit] 诊断截图（临时失活 {hideName} 的 {hidden.Length} 个 Renderer，未保存）：{probeFolder}");
                return;
            }
            if (neutralLight)
            {
                if (!Application.isBatchMode) throw new ArgumentException("-probeNeutralLight 只用于独立批处理。");
                string neutralFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/NeutralLight", round));
                CaptureMaybeNeutral(true, neutralFolder, pose);
                Debug.Log($"[QAVisualAudit] 中性光诊断截图（临时平光+关雾+关后期，未保存场景）：{neutralFolder}");
                return;
            }
            if (!hideBarCeiling)
            {
                // 默认 Logs/VisualAudit（本地）；只有显式 -assetOutput 才写进 Assets/。
                string directory = assetOutput ? "Game/MVD/Screenshots" : "../Logs/VisualAudit";
                RenderCapture(Path.GetFullPath(Path.Combine(Application.dataPath, directory, round)), pose, round);
                return;
            }

            var ceiling = GameObject.Find("P0_BasementBar")?.transform.Find("Ceiling")?.GetComponent<Renderer>();
            if (ceiling == null || !ceiling.enabled)
                throw new InvalidOperationException("未找到可见的酒馆顶板，无法进行单变量对照。");
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/SeamProbe", round));
            ceiling.enabled = false;
            try { RenderCapture(folder, pose, null); }
            finally { ceiling.enabled = true; }
            Debug.Log($"[QAVisualAudit] 仅隐藏酒馆顶板的诊断截图：{folder}");
        }

        /// <summary>中性光（平光环境+关雾+关后期）可叠加的诊断拍摄；状态在拍完立即还原，不保存场景。</summary>
        static void CaptureMaybeNeutral(bool neutral, string folder, Pose pose)
        {
            if (!neutral) { RenderCapture(folder, pose, null); return; }
            var fogWas = RenderSettings.fog; var fogColorWas = RenderSettings.fogColor; var fogDensityWas = RenderSettings.fogDensity;
            var ambientWas = RenderSettings.ambientLight; var ambientModeWas = RenderSettings.ambientMode;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.85f, .87f, .9f);
            try { RenderCapture(folder, pose, null, flatLight: true); }
            finally
            {
                RenderSettings.fog = fogWas; RenderSettings.fogColor = fogColorWas; RenderSettings.fogDensity = fogDensityWas;
                RenderSettings.ambientLight = ambientWas; RenderSettings.ambientMode = ambientModeWas;
            }
        }

        static void RenderCapture(string folder, Pose pose, string round, bool flatLight = false)
        {
            Directory.CreateDirectory(folder);
            string manifestPath = Path.Combine(folder, "manifest.txt");
            string manifestHeader = $"QA round {round}; Unity {Application.unityVersion}; {SystemInfo.graphicsDeviceType}; URP; EditMode second render per pose; {W}x{H}; FOV 70";
            string[] previous = round != null && File.Exists(manifestPath) ? File.ReadAllLines(manifestPath) : Array.Empty<string>();
            if (previous.Length > 0 && previous[0] != manifestHeader)
                throw new InvalidOperationException("此轮已有不同渲染条件的截图，请使用新的 -Round 名称。");

            var go = new GameObject("QA_Camera");
            if (round == null) go.hideFlags = HideFlags.HideAndDontSave;
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            // 普通机位沿用玩家的剔除规则，独立探针只看镜像专用层。
            int ghostLayer = LayerMask.NameToLayer("ReflectionOnly");
            if (ghostLayer < 0) throw new InvalidOperationException("缺少 ReflectionOnly 层。");
            cam.cullingMask = pose.id == "act5_ghost_probe" ? 1 << ghostLayer : cam.cullingMask & ~(1 << ghostLayer);
            cam.transform.position = pose.pos;
            cam.transform.LookAt(pose.look);
            var extra = go.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = !flatLight;   // 中性光诊断绕过夜景分级（材质直读）
            var rt = new RenderTexture(W, H, 24) { name = "QA_RT" };
            cam.targetTexture = rt;

            var old = RenderTexture.active;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                // 旅馆的冷启动帧曾串入闹钟图集。同一相机、管线与目标的下一帧可正常采样。
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, pose.id + ".png"), image.EncodeToPNG());
                if (round != null) UpdateManifest(manifestPath, manifestHeader, previous, pose, cam.transform.rotation.eulerAngles);
            }
            finally
            {
                RenderTexture.active = old;
                Object.DestroyImmediate(image);
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        static void UpdateManifest(string path, string header, string[] previous, Pose pose, Vector3 rotation)
        {
            var lines = new List<string> { header };
            foreach (var candidate in Poses)
            {
                if (candidate.id == pose.id)
                    lines.Add($"{pose.id}: pos={Format(pose.pos)} rot={Format(rotation)} -> {Format(pose.look)}");
                else
                {
                    string row = Array.Find(previous, line => line.StartsWith(candidate.id + ":", StringComparison.Ordinal));
                    if (row != null) lines.Add(row);
                }
            }
            File.WriteAllLines(path, lines);
        }

        static string Format(Vector3 value) => value.ToString("F2", CultureInfo.InvariantCulture);
    }
}
