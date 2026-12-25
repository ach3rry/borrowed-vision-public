using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>照片模式（#30 v1）：P 进出。复用玩家相机自由取景——不建第二台相机，
    /// 反射视点、单一 AudioListener、借眼后处理都自然一致。HUD 因 Mode!=Explore 按现有
    /// 门控自动隐藏；Esc 经现有 HandleInput 落回 Explore，本组件监测到 Mode 变化即恢复相机。
    /// 不动 timeScale，世界照常走。截图默认 ScreenCapture.CaptureScreenshot；
    /// 批处理下 ScreenCapture/WaitForEndOfFrame 会挂（经验录 #39），测试经 CaptureImpl 注入假实现。
    /// 由 ImmersiveExperience.Start 运行时注册（存量场景免重建），幂等 + DisallowMultipleComponent。</summary>
    [DisallowMultipleComponent]
    public sealed class PhotoMode : MonoBehaviour
    {
        public PrototypeGameManager Game;
        [Header("取景")] public float MoveSpeed = 6f, FastSpeed = 18f, LookSpeed = .16f, FovMin = 24f, FovMax = 100f;
        [Header("软边界：留空则进场时按本图渲染包围盒自动求；外放少量余量")]
        public Vector3 MinBounds = new Vector3(-9999f, -9999f, -9999f);
        public Vector3 MaxBounds = new Vector3(9999f, 9999f, 9999f);
        [Tooltip("允许开发用飞行/穿墙（F2 切换）。只在自由漫游里开放；正式剧情默认关闭。")]
        public bool AllowNoclip;
        [Tooltip("测试接缝：设置后照片写到这里，不碰用户 Pictures 目录")]
        public string FolderOverride;
        /// <summary>截图实现接缝：批处理测试注入假实现，真实 Play 用 ScreenCapture。</summary>
        public System.Action<string> CaptureImpl = path => ScreenCapture.CaptureScreenshot(path);

        Camera viewCamera;
        Transform cam;
        Vector3 savedLocalPosition, min, max;
        Quaternion savedLocalRotation;
        float savedFov;
        bool active, noclip, boundsReady;
        Text statusText;
        Canvas photoHudCanvas;
        string pendingShot;
        float shotDeadline;
        public bool HasPendingShot => pendingShot != null;
        public bool IsActive => active;
        public bool Noclip => noclip;

        void Start()
        {
            if (Game == null) Game = GetComponent<PrototypeGameManager>();
        }

        void Update()
        {
            // 截图核实与取景 UI 状态不依赖输入设备（批处理下 Keyboard.current 为 null，不能挡在前面）。
            if (pendingShot != null && Time.unscaledTime > shotDeadline) ResolveShot();
            // 任何其他系统把 Mode 切走（Esc 经 HandleInput 回 Explore）都触发恢复；这条同样输入无关，
            // 保持在 Keyboard 判空之前，批处理下 Esc 路径也能恢复相机（#47 复审）。
            if (active && Game.Mode != GameplayMode.Photo) { Exit(); return; }
            if (active)
            {
                if (statusText != null)
                    statusText.text = $"FOV {(viewCamera != null ? viewCamera.fieldOfView : 0f):0}" +
                                      (noclip ? " · 自由飞行" : "") + (pendingShot != null ? " · 正在写照片…" : "");
                // 截图在帧末落盘：等待期间藏起取景 UI，别把它拍进照片里。
                if (photoHudCanvas != null) photoHudCanvas.enabled = pendingShot == null;
            }
            var k = Keyboard.current;
            if (k == null) return;
            if (!active)
            {
                if (k.pKey.wasPressedThisFrame && Game != null && Game.Mode == GameplayMode.Explore &&
                    (Game.Perspectives == null || !Game.Perspectives.Busy))
                    Enter();
                return;
            }
            var m = Mouse.current;
            if (m != null)
            {
                Vector2 look = m.delta.ReadValue() * LookSpeed;
                Vector3 e = cam.eulerAngles;
                e.y += look.x;
                float pitch = Normalize180(e.x - look.y);
                e.x = Mathf.Clamp(pitch, -89f, 89f);
                e.z = 0f;
                cam.rotation = Quaternion.Euler(e);
            }
            float ix = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            float iz = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
            float iy = (k.spaceKey.isPressed ? 1f : 0f) - (k.cKey.isPressed ? 1f : 0f);
            float speed = (k.leftShiftKey.isPressed ? FastSpeed : MoveSpeed) * Time.unscaledDeltaTime;
            Vector3 flat = cam.forward; flat.y = 0f;
            if (flat.sqrMagnitude < .001f) flat = Vector3.forward;
            Vector3 move = flat.normalized * iz + cam.right * ix + Vector3.up * iy;
            if (move.sqrMagnitude > 1f) move.Normalize();
            var next = cam.position + move * speed;
            // 正常摄影有软边界（按本图包围盒算），开发飞行才允许越界穿墙。
            if (!noclip) next = Vector3.Min(Vector3.Max(next, min), max);
            cam.position = next;
            float wheel = m != null ? m.scroll.ReadValue().y * .01f : 0f;
            if (k.leftBracketKey.wasPressedThisFrame) wheel = -4f;
            if (k.rightBracketKey.wasPressedThisFrame) wheel = 4f;
            if (wheel != 0f) viewCamera.fieldOfView = Mathf.Clamp(viewCamera.fieldOfView + wheel, FovMin, FovMax);
            if (AllowNoclip && k.f2Key.wasPressedThisFrame) noclip = !noclip;
            if (k.pKey.wasPressedThisFrame) { Exit(); return; }   // 退出即返回：同帧后续的 F/左键不能再触发 Shoot（#47 复审）
            if (k.fKey.wasPressedThisFrame || (m != null && m.leftButton.wasPressedThisFrame)) Shoot();
        }

        /// <summary>进入照片模式（公开供 PlayMode 测试驱动；正常入口是 Update 里的 P 键）。
        /// 入口守卫与 P 键路径一致：只在探索态且无借眼过渡时进入（#47 评审）。</summary>
        public void Enter()
        {
            if (Game == null) Game = GetComponent<PrototypeGameManager>();   // 测试同帧 AddComponent 时 Start 还没跑
            if (Game == null) return;
            if (active || Game.Mode != GameplayMode.Explore ||
                (Game.Perspectives != null && Game.Perspectives.Busy)) return;
            viewCamera = Game.Player != null && Game.Player.View != null ? Game.Player.View : Camera.main;
            if (viewCamera == null) return;
            cam = viewCamera.transform;
            savedLocalPosition = cam.localPosition;
            savedLocalRotation = cam.localRotation;
            savedFov = viewCamera.fieldOfView;
            EnsureBounds();
            noclip = false;
            // 开发飞行只在自由漫游（观察者）里可开：正式剧情里摄影不越界、不穿墙、不泄题。
            AllowNoclip = AlphaObserverMode.Active;
            active = true;
            Game.SetMode(GameplayMode.Photo);
            if (Game.Player != null) Game.Player.StopMomentum();   // 摄影期间身体不动，回来别带着旧速度
            BuildHud();
        }

        /// <summary>按本图实际渲染包围盒求软边界：换图不用改代码，也不会把相机开进虚空。</summary>
        void EnsureBounds()
        {
            if (boundsReady) return;
            boundsReady = true;
            bool first = true;
            var bounds = new Bounds();
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (renderer == null || !renderer.enabled) continue;
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (first) return;   // 没有渲染体（空场景）时保留调用方给的边界
            const float pad = 6f;
            var low = new Vector3(bounds.min.x - pad, Mathf.Min(bounds.min.y - 4f, -4f), bounds.min.z - pad);
            var high = new Vector3(bounds.max.x + pad, bounds.max.y + 18f, bounds.max.z + pad);
            // 调用方显式给了更紧的边界（旧 V03 契约）时取交集，避免摄影机跑到旧图范围外。
            if (MinBounds.x > -9000f) low = Vector3.Max(low, MinBounds);
            if (MaxBounds.x < 9000f) high = Vector3.Min(high, MaxBounds);
            min = low;
            max = high;
        }

        /// <summary>退出并恢复相机（公开供测试；Esc 路径经 Mode 监测也走到这里）。</summary>
        public void Exit()
        {
            active = false;
            noclip = false;
            if (cam != null)
            {
                // 相机是角色子物体：恢复局部姿态，别把世界坐标写回成偏移。
                cam.localPosition = savedLocalPosition;
                cam.localRotation = savedLocalRotation;
                if (viewCamera != null) viewCamera.fieldOfView = savedFov;
            }
            if (statusText != null) { Destroy(statusText.transform.gameObject); statusText = null; }
            var hudObj = transform.Find("PhotoHud");
            if (hudObj != null) Destroy(hudObj.gameObject);
            photoHudCanvas = null;
            if (Game != null)
            {
                if (Game.Player != null) Game.Player.StopMomentum();
                if (Game.Mode == GameplayMode.Photo) Game.SetMode(GameplayMode.Explore);
            }
        }

        void OnDisable()
        {
            // 组件被禁用（含场景卸载前）也恢复相机，不能把玩家留在照片态（#47 评审）。
            if (active) Exit();
        }

        /// <summary>拍摄（公开供测试）：只在摄影态且组件启用时触发截图，落盘结果在 Update 里限期核实并通知。</summary>
        public void Shoot()
        {
            // 摄影态守卫：外部误调、P 退出当帧残余输入、组件被禁用都不再意外截图（#47 复审）。
            if (!enabled || !active || Game == null || Game.Mode != GameplayMode.Photo) return;
            if (pendingShot != null) return;
            string folder = string.IsNullOrEmpty(FolderOverride)
                ? Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "BorrowedVision")
                : FolderOverride;
            try { Directory.CreateDirectory(folder); }
            catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
            { if (Game != null) Game.Notify("照片目录无法创建：" + folder); return; }
            pendingShot = UniqueShotPath(folder);
            shotDeadline = Time.unscaledTime + 3f;
            // 截图在本帧末落盘：先藏取景 UI 再交给捕获实现，否则当帧就会把它拍进去（#47 评审）。
            if (photoHudCanvas != null) photoHudCanvas.enabled = false;
            try { CaptureImpl(pendingShot); }
            catch (System.Exception e)
            {
                // 捕获实现抛错：清掉待核实状态、恢复取景 UI，只记录不再向上抛——
                // 一次失败不能卡死拍照循环（#47 复审）。
                pendingShot = null;
                if (photoHudCanvas != null) photoHudCanvas.enabled = true;
                Debug.LogException(e);
            }
        }

        string UniqueShotPath(string folder)
        {
            string stem = "BV_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = Path.Combine(folder, stem + ".png");
            for (int n = 1; File.Exists(path) && n < 100; n++)
                path = Path.Combine(folder, stem + "_" + n + ".png");
            return path;
        }

        static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        static bool LooksLikePng(string path)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    if (stream.Length < 1024) return false;
                    var header = new byte[8];
                    if (stream.Read(header, 0, 8) != 8) return false;
                    for (int i = 0; i < 8; i++) if (header[i] != PngSignature[i]) return false;
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (System.UnauthorizedAccessException) { return false; }
        }

        void ResolveShot()
        {
            string path = pendingShot;
            pendingShot = null;
            bool ok = LooksLikePng(path);
            if (statusText != null) statusText.text = ok ? "已保存 " + Path.GetFileName(path) : "保存失败";
            if (Game != null) Game.Notify(ok ? "照片已保存：" + path : "照片保存失败。");
        }

        void BuildHud()
        {
            var go = new GameObject("PhotoHud", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 800;
            var scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            photoHudCanvas = canvas;
            var hint = BVUi.Txt(go.transform, "PhotoHint",
                "照片模式 · 左键或 F 拍摄 · 滚轮变焦 · WASD 平移 · Space/C 升降 · Shift 加速 · P 或 Esc 退出" +
                (AllowNoclip ? " · F2 开发飞行" : ""),
                19, BVUi.Parchment, TextAnchor.UpperLeft);
            BVUi.Place(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1100f, 30f), new Vector2(24f, -20f));
            hint.rectTransform.pivot = new Vector2(0f, 1f);   // 左上 pivot：否则 1100 宽的中心定位会越出屏幕左边（#47 评审）
            statusText = BVUi.Txt(go.transform, "PhotoStatus", "", 19, BVUi.Hex("#D6DADF"), TextAnchor.LowerLeft);
            BVUi.Place(statusText.rectTransform, new Vector2(0f, 0f), new Vector2(900f, 30f), new Vector2(24f, 64f));
            statusText.rectTransform.pivot = new Vector2(0f, 0f);
        }

        static float Normalize180(float angle) => angle > 180f ? angle - 360f : angle;

        void OnDestroy()
        {
            if (!active) return;
            active = false;
            if (statusText != null) statusText = null;
            photoHudCanvas = null;
            var hudObj = transform.Find("PhotoHud");
            if (hudObj != null) Destroy(hudObj.gameObject);
        }
    }
}
