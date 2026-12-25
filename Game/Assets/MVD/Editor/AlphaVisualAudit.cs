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
    /// α0.1 正式地图的固定机位视觉巡检。机位由场景里的实际锚点算出（门、电话、钟、钢琴、教堂入口……），
    /// 每个点绕四个方向各拍一张 720p，用来检查普通玩家转身就会看到的背面、侧面和边界，而不是只挑好看的正面。
    /// 只读：打开场景、拍照、退出，不保存任何场景或资产。
    /// </summary>
    public static class AlphaVisualAudit
    {
        const string ScenePath = "Assets/MVD/Scenes/Town.unity";
        const int W = 1280, H = 720;
        const float Eye = 1.62f;

        struct Shot
        {
            public string id;
            public Vector3 pos, look;
            public float fov;
        }

        [MenuItem("Tools/Group 9/Alpha/Visual Audit (LayoutB)")]
        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            string round = ReadArgument(args, "-round") ?? "local";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("打不开正式地图：" + ScenePath);

            var shots = new List<Shot>();
            AddSpawn(shots);
            AddAround(shots, "tavern_door", Find<TavernDoor>()?.transform.position, 3.2f, 1.05f);
            shots.Add(new Shot { id = "10_tavern_approach", pos = new Vector3(10f, 1.62f, -1.1f), look = new Vector3(10f, -.2f, -7.2f), fov = 70f });
            shots.Add(new Shot { id = "11_tavern_stairhead", pos = new Vector3(10f, .62f, -7.05f), look = new Vector3(10f, -1.7f, -3.4f), fov = 70f });
            // 街道正对北侧店面：判断店面是不是「看得出是店」。
            shots.Add(new Shot { id = "12_north_street", pos = new Vector3(2f, 1.62f, -4.6f), look = new Vector3(2f, 2.1f, 7.3f), fov = 70f });
            shots.Add(new Shot { id = "13_east_lot", pos = new Vector3(19f, 1.62f, -4.2f), look = new Vector3(26f, 2.4f, 9f), fov = 70f });
            shots.Add(new Shot { id = "14_west_yard", pos = new Vector3(-13f, 1.62f, -4.6f), look = new Vector3(-19f, 2f, 14f), fov = 70f });
            AddAround(shots, "phone", Find<RotaryPhone>()?.transform.position, 1.6f, .95f);
            AddAround(shots, "clock", Find<TownClockLandmark>()?.transform.position, 9f, 4.5f);
            AddAround(shots, "bar_piano", FindAny<UprightPiano>()?.transform.position, 3.6f, 1.2f, true);
            AddAround(shots, "anthony", AnchorNamed("AnthonyDoor") ?? AnchorNamed("Anthony") ?? AnchorNamed("Door_Anthony"), 3.4f, 1.4f);
            AddAround(shots, "church", AnchorNamed("Anchor_Entry") ?? AnchorNamed("ChurchEntry") ?? AnchorNamed("Anchor_NaveCenter"), 5f, 1.2f);
            AddAround(shots, "square", new Vector3(27f, 4.4f, 21f), 11f, 2.2f);
            // REV-05 人物近景档案：角色当前实测站位（外观审查用；站位本身的整改见 V3 报告）。
            AddCharacterPortrait(shots, "char_anthony", new Vector3(6.2f, 0.02f, 2.6f));
            AddCharacterPortrait(shots, "char_ivan", new Vector3(-14.7f, -2.6f, -13.6f));
            AddCharacterPortrait(shots, "char_bishop", new Vector3(2.35f, 0f, 17.1f));
            AddCharacterPortrait(shots, "char_ferryman", new Vector3(1.6f, 0f, 12f));
            AddOverview(shots);

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../Deliverables/Media/Alpha01/" + round));
            Directory.CreateDirectory(folder);
            var manifest = new List<string>
            {
                $"α0.1 LayoutB 视觉巡检 {round}；Unity {Application.unityVersion}；{SystemInfo.graphicsDeviceType}；URP；{W}x{H}"
            };

            int captured = 0;
            foreach (var shot in shots)
            {
                if (shot.id == null) continue;
                Render(folder, shot, manifest);
                captured++;
            }
            File.WriteAllLines(Path.Combine(folder, "manifest.txt"), manifest);
            Debug.Log($"[AlphaVisualAudit] 拍摄 {captured} 张 → {folder}");

            // 三角面与渲染器规模：改动后便于判断「远景点」的预算。
            long triangles = 0;
            int renderers = 0;
            foreach (var mesh in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mesh.sharedMesh == null || !mesh.TryGetComponent<Renderer>(out var renderer) || !renderer.enabled) continue;
                triangles += mesh.sharedMesh.triangles.Length / 3;
                renderers++;
            }
            Debug.Log($"[AlphaVisualAudit] 场景网格 {renderers} 个，三角面 {triangles:N0}。");
            ReportMissingMaterials();
        }

        /// <summary>人物正面近景：正面平视一张 + 45° 斜近一张，眼高对准角色胸口以上。</summary>
        static void AddCharacterPortrait(List<Shot> shots, string id, Vector3 feet)
        {
            var chest = feet + new Vector3(0f, 1.45f, 0f);
            shots.Add(new Shot { id = id + "_front", pos = chest + new Vector3(0f, .15f, -1.9f), look = chest, fov = 34f });
            shots.Add(new Shot { id = id + "_quarter", pos = chest + new Vector3(1.35f, .15f, -1.35f), look = chest, fov = 34f });
        }

        /// <summary>
        /// 设置面板审片：标题场景把 Overlay 画布临时切到 RT 相机渲两帧取第二帧（ProductionNotes #1），
        /// 量面板有没有居中、行列对齐。批处理入口：-executeMethod Group9.MVD.Editor.AlphaVisualAudit.RunSettingsAudit
        /// </summary>
        [MenuItem("Tools/Group 9/Alpha/Settings Audit (capture)")]
        public static void RunSettingsAudit()
        {
            string round = ReadArgument(Environment.GetCommandLineArgs(), "-round") ?? "settings";
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Title.unity", OpenSceneMode.Single);
            var title = Object.FindAnyObjectByType<SimpleTitleUI>(FindObjectsInactive.Include);
            if (title == null) throw new InvalidOperationException("标题场景里没有 SimpleTitleUI。");
            // 整个标题 UI 都建在 Start 里：批处理里不会自己跑，先手动触发一次。
            const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(SimpleTitleUI).GetMethod("Start", instance)?.Invoke(title, null);
            typeof(SimpleTitleUI).GetMethod("ShowSettings", instance)?.Invoke(title, new object[] { true });
            var canvas = title.GetComponent<Canvas>();
            if (canvas == null) throw new InvalidOperationException("SimpleTitleUI 自己的 Canvas 不存在。");

            var go = new GameObject("SettingsAudit_Camera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 60f;
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24) { name = "SettingsAudit_RT" };
            cam.targetTexture = rt;
            var previousMode = canvas.renderMode;
            try
            {
                // 先把画布挂到 RT 相机再摆面板：批处理默认窗口只有几百像素宽，
                // FitSettings 会按真实像素宽把面板缩成 0.4 倍，照出来就不是游戏里的真实尺寸。
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
                // 游戏内（FigmaHud）走的是 centered 构图：拍之前按同一套数学把面板摆成居中，验证的就是它。
                var board = (RectTransform)typeof(SimpleTitleUI).GetField("settingsBoard", instance)?.GetValue(title);
                var menuUi = typeof(SimpleTitleUI).Assembly.GetType("Group9.MVD.FigmaMenuUi");
                menuUi?.GetMethod("FitSettings", instance | System.Reflection.BindingFlags.Static)
                    ?.Invoke(null, new object[] { board, (float)W, true });
                Debug.Log($"[SettingsAudit] board={board != null} menuUi={menuUi != null} pos={board?.anchoredPosition} scale={board?.localScale}");
                RenderTexture.active = rt;
                GL.Clear(false, true, Color.black);
                cam.Render();
                cam.Render();
                var image = new Texture2D(W, H, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                image.Apply();
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Game/Logs/VisualAudit/" + round));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "settings_panel.png"), image.EncodeToPNG());
                Debug.Log("[SettingsAudit] 已存 " + Path.Combine(folder, "settings_panel.png"));
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active = null;
                canvas.renderMode = previousMode;
                canvas.worldCamera = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>品红块＝材质槽为空或着色器不支持。巡检顺手点名，免得靠人眼在截图里找。</summary>
        public static void ReportMissingMaterials()
        {
            int missing = 0;
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var materials = renderer.sharedMaterials;
                bool bad = materials == null || materials.Length == 0;
                if (!bad)
                {
                    foreach (var material in materials)
                        if (material == null || material.shader == null || !material.shader.isSupported) { bad = true; break; }
                }
                if (!bad) continue;
                missing++;
                var chain = renderer.transform.name;
                for (var up = renderer.transform.parent; up != null; up = up.parent) chain = up.name + "/" + chain;
                Debug.Log($"[QAMat] 缺材质：{chain} @ {renderer.transform.position}");
            }
            Debug.Log(missing == 0
                ? "[QAMat] 场景内没有缺材质的渲染器。"
                : $"[QAMat] 共 {missing} 处缺材质（截图里会显示成品红块）。");
        }

        static void AddSpawn(List<Shot> shots)
        {
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null) return;
            var view = player.View;
            var pos = view ? view.transform.position : player.transform.position + Vector3.up * Eye;
            var look = view ? pos + view.transform.forward * 6f : pos + player.transform.forward * 6f;
            shots.Add(new Shot { id = "00_spawn", pos = pos, look = look, fov = 70f });
            if (view) shots.Add(new Shot { id = "01_spawn_back", pos = pos, look = pos - view.transform.forward * 6f + Vector3.up * .2f, fov = 70f });
        }

        /// <summary>绕锚点四个方向：正面、背面、左右，全部玩家眼高，避免只拍「好看的一面」。
        /// 室内锚点（酒馆厅在街面之下）不能再用向下射线找地——那会把人放到街面上，拍到的是一块地板。</summary>
        static void AddAround(List<Shot> shots, string prefix, Vector3? center, float radius, float lookHeight,
            bool indoors = false)
        {
            if (center == null) return;
            var c = center.Value;
            var directions = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int i = 0; i < directions.Length; i++)
            {
                var dir = directions[i];
                var pos = c + dir * radius;
                pos.y = indoors ? c.y + 1.05f : Mathf.Max(c.y + Eye * .35f, GroundAt(pos) + Eye);
                var look = new Vector3(c.x, c.y + lookHeight, c.z);
                shots.Add(new Shot { id = prefix + "_" + i, pos = pos, look = look, fov = 70f });
            }
        }

        static void AddOverview(List<Shot> shots)
        {
            var c = new Vector3(12f, 0f, 10f);
            shots.Add(new Shot { id = "90_overview", pos = new Vector3(12f, 58f, -38f), look = c, fov = 55f });
            shots.Add(new Shot { id = "91_overview_north", pos = new Vector3(12f, 46f, 62f), look = c, fov = 55f });
            // 远景：站在广场北缘抬头看，验证「北边不是空的」。
            shots.Add(new Shot { id = "92_horizon_north", pos = new Vector3(6f, 9f, 14f), look = new Vector3(6f, 15f, 150f), fov = 62f });
        }

        static float GroundAt(Vector3 at)
        {
            return Physics.Raycast(new Vector3(at.x, 60f, at.z), Vector3.down, out var hit, 90f,
                ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
        }

        static Vector3? CenterOf(string name)
        {
            var go = GameObject.Find(name);
            return go ? go.transform.position : (Vector3?)null;
        }

        static Vector3? AnchorNamed(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t.position;
            return null;
        }

        static T Find<T>() where T : Component => Object.FindAnyObjectByType<T>(FindObjectsInactive.Exclude);
        static T FindAny<T>() where T : Component => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

        static void Render(string folder, Shot shot, List<string> manifest)
        {
            var go = new GameObject("Audit_Camera");
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = shot.fov;
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 600f;
            cam.transform.position = shot.pos;
            cam.transform.LookAt(shot.look);
            var extra = go.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true;
            // 招牌刻字是逐帧按视点开关的：编辑期不会自己跑，不在这里手动定一次，
            // 拍到的就是正反两行字叠在一起（看着像镜像乱码），巡检图会误报。
            foreach (var face in Object.FindObjectsByType<SignFace>(FindObjectsSortMode.None)) face.Orient(cam.transform);
            var rt = new RenderTexture(W, H, 24) { name = "AlphaAudit_RT" };
            cam.targetTexture = rt;
            var old = RenderTexture.active;
            var image = new Texture2D(W, H, TextureFormat.RGB24, false);
            try
            {
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, shot.id + ".png"), image.EncodeToPNG());
                manifest.Add($"{shot.id}: pos={F(shot.pos)} look={F(shot.look)} fov={shot.fov:F0}");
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

        static string F(Vector3 v) => v.ToString("F2", CultureInfo.InvariantCulture);

        static string ReadArgument(string[] args, string key)
        {
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
