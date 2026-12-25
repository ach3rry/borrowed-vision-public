using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class GridLinePanel : MonoBehaviour, IInteractable
    {
        public GridLineLayout Layout;
        public string Label;
        [Tooltip("由上层的 AlphaInputCoordinator 统一处理 ESC；独立示例场景可勾选此项")]
        public bool HandleEscape = true;

        public float Spacing = .22f;
        public Transform Face;
        public Transform ViewAnchor;
        public LineRenderer[] Traces;
        public GameObject ConnectedIndicator;
        public GameObject LatchedPlate;
        [Tooltip("巨钟的必经六边形；顺序与各路线 Required 的展开顺序一致。")]
        public Renderer[] RequiredMarkers;
        public Material RequiredPending;
        public Material RequiredPassed;
        [Tooltip("面板上刻「起」「终」两个字。巨钟面板保留；住宅和酒馆按 Figma 只画端点形状。")]
        public bool ShowTerminalGlyphs = true;
        public AudioSource Speaker;
        public AudioClip StepSound;
        public AudioClip SolvedSound;
        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();
        public UnityEvent OnSolved = new UnityEvent();

        public string Prompt => Label;
        public bool IsOpen => camera;
        public bool Solved { get; private set; }
        float closeAfterSolve = float.PositiveInfinity;
        public string Feedback { get; private set; }
        public GridLineRules Rules { get; private set; }
        public string Instruction
        {
            get
            {
                if (Layout.Rule == GridLineRule.RequiredPath)
                    return "从起点沿导槽拖至终点，经过所有金色标记。按 R 重试。";
                if (Layout.AlternateStarts?.Length > 0) return "任选一个起点，用一条线连到终点，将黑格和白格分开。";
                if (Rules.RouteCount > 1) return "从各起点拖至同色终点，两条线路不能交叉。";
                return "从起点拖到终点，把黑格和白格分开。";
            }
        }

        Camera camera;
        Transform terminalLabels;
        int dragRoute = -1;
        bool armed;
        bool hasPointer;
        Vector2 previous;
        float nextTick;
        /// <summary>抓取线头的半径（格）。比单节点吸附宽，慢手也能按住。</summary>
        const float TipRadius = .46f;
        /// <summary>抓取线上任意已画节点的半径（格）：按住这里可退回该点重画。</summary>
        const float NodeRadius = .34f;
        /// <summary>拖拽时吸附到节点的半径（格）。</summary>
        const float StepRadius = .34f;

        void Awake()
        {
            Rules = new GridLineRules(Layout);
            if (!Face || !ViewAnchor || Traces?.Length != Rules.RouteCount || Spacing <= 0)
                throw new InvalidOperationException("连线面板需要面板平面、观察机位、网格尺寸和每路独立线条。");
            if (ShowTerminalGlyphs) AddTerminalLabels();
            else
            {
                terminalLabels = new GameObject("Terminal labels").transform;
                terminalLabels.SetParent(Face, false);
            }
            Refresh();
        }

        /// <summary>端子刻字的世界高度。格子间距 0.22，字高约三分之一格，不压到线头的铜圈上。</summary>
        const float TerminalTextHeight = .07f;
        /// <summary>字形按多少像素栅格化。近景里一个字在屏幕上约 50 像素高，128 足够，再小就发糊。</summary>
        const int TerminalGlyphPixels = 128;

        void AddTerminalLabels()
        {
            terminalLabels = new GameObject("Terminal labels").transform;
            terminalLabels.SetParent(Face, false);
            for (int route = 0; route < Rules.RouteCount; route++)
            {
                Mark("起", Rules.Path(route)[0]);
                Mark("终", Layout.Routes[route].End);
            }
            if (Layout.AlternateStarts != null)
                foreach (var start in Layout.AlternateStarts)
                    Mark("起", start);

            void Mark(string text, Vector2Int node)
            {
                var go = new GameObject("Terminal " + text);
                go.transform.SetParent(terminalLabels, false);
                float offset = node.y == 0 ? -.071f : .071f;
                go.transform.localPosition = LocalNode(node) + new Vector3(0f, offset, -.006f);
                var mesh = go.AddComponent<TextMesh>();
                // 和新界面同一套字体与颜色（起：米白，终：铜金）。
                mesh.font = BVUi.FigmaTitleFont();
                mesh.fontSize = TerminalGlyphPixels;
                mesh.characterSize = TerminalTextHeight / (TerminalGlyphPixels * .1f);
                mesh.text = text;
                mesh.anchor = TextAnchor.MiddleCenter;
                mesh.color = BVUi.Hex(text == "起" ? "#E2D5B8" : "#C8AE82");
                mesh.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
                mesh.gameObject.AddComponent<SignFace>();   // 字体材质不剔背面：只画朝人的那一面
            }
        }

        public void Interact() => OnUse.Invoke();

        /// <summary>装配层取得相机和输入控制后打开面板。</summary>
        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || !view || IsOpen) return false;
            camera = view;
            closeAfterSolve = float.PositiveInfinity;
            armed = false;
            Feedback = Solved ? "线路已接通" : "";
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            camera = null;
            dragRoute = -1;
            hasPointer = false;
            if (Speaker) Speaker.Stop();
            OnClosed.Invoke();
        }

        public void RestoreSolved(bool solved)
        {
            if (Solved == solved) return;
            Solved = solved;
            Rules.Reset();
            dragRoute = -1;
            hasPointer = false;
            armed = false;
            Feedback = Solved ? "线路已接通" : "";
            Refresh();
        }

        public Vector3 WorldNode(Vector2Int node) => Face.TransformPoint(LocalNode(node));

        Vector3 LocalNode(Vector2Int node) =>
            new Vector3((node.x - Layout.Width * .5f) * Spacing, (node.y - Layout.Height * .5f) * Spacing, -.014f);

        void Update()
        {
            if (!IsOpen) return;
            // 只有当前叠层所有者可以读输入（背包层压上来时暂停）；独立工坊没有协调器，一律放行。
            if (!AlphaInputCoordinator.InputAllowed(this)) return;
            if (Solved && Time.unscaledTime >= closeAfterSolve)
            {
                Close();
                return;
            }
            var keyboard = Keyboard.current;
            if (!AlphaInputCoordinator.OverlayActive && HandleEscape && keyboard?.escapeKey.wasPressedThisFrame == true) { Close(); return; }
            if (Solved) return;
            if (keyboard?.rKey.wasPressedThisFrame == true)
            {
                Rules.Reset();
                dragRoute = -1;
                hasPointer = false;
                armed = false;
                Feedback = "";
                Refresh();
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null)
            {
                dragRoute = -1;
                hasPointer = false;
                return;
            }
            if (!mouse.leftButton.isPressed)
            {
                armed = true;
                if (dragRoute >= 0)
                {
                    dragRoute = -1;
                    hasPointer = false;
                    VerifyAttempt();
                    if (!Solved && !Rules.EndpointsReached) Feedback = "拖动线头续接，拖动已画线路回退";
                }
                return;
            }
            if (!armed || !ReadPointer(mouse, out var point)) return;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                dragRoute = Grab(point);
                previous = point;
                hasPointer = dragRoute >= 0;
            }
            if (dragRoute < 0 || !hasPointer) return;
            bool changed = false;
            float distance = Vector2.Distance(previous, point);
            int samples = Mathf.Clamp(Mathf.CeilToInt(distance * 6f), 1, 128);
            for (int i = 1; i <= samples; i++)
            {
                var sample = Vector2.Lerp(previous, point, (float)i / samples);
                var node = Vector2Int.RoundToInt(sample);
                if ((sample - (Vector2)node).sqrMagnitude <= StepRadius * StepRadius)
                    changed |= Rules.TryStep(dragRoute, node);
            }
            previous = point;
            if (!changed) return;
            Refresh();
            if (Speaker && StepSound && Time.unscaledTime >= nextTick)
            {
                Speaker.PlayOneShot(StepSound, .44f);
                nextTick = Time.unscaledTime + .045f;
            }
        }

        bool ReadPointer(Mouse mouse, out Vector2 point)
        {
            point = default;
            var plane = new Plane(Face.forward, Face.position);
            var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!plane.Raycast(ray, out var depth)) return false;
            var local = Face.InverseTransformPoint(ray.GetPoint(depth));
            point = (Vector2)local / Spacing + new Vector2(Layout.Width, Layout.Height) * .5f;
            return true;
        }

        /// <summary>按住时决定抓哪条线：先看线头（续接），再看线上已画节点（退回重画）。
        /// 以前只认线头 0.30 格，玩家按在起点或线中间会得到「没有反应」，看起来像操作坏了。</summary>
        int Grab(Vector2 point)
        {
            for (int route = 0; route < Rules.RouteCount; route++)
                if (((Vector2)Rules.Tip(route) - point).sqrMagnitude < TipRadius * TipRadius) { Feedback = ""; return route; }
            var node = Vector2Int.RoundToInt(point);
            if (((Vector2)node - point).sqrMagnitude < TipRadius * TipRadius && Rules.SelectStart(node))
            {
                Refresh();
                Feedback = "";
                return 0;
            }
            for (int route = 0; route < Rules.RouteCount; route++)
            {
                var path = Rules.Path(route);
                for (int i = path.Count - 1; i > 0; i--)
                {
                    if (((Vector2)path[i] - point).sqrMagnitude >= NodeRadius * NodeRadius) continue;
                    if (!Rules.TrimTo(route, path[i])) continue;
                    Refresh();
                    Feedback = "";
                    return route;
                }
                if (((Vector2)path[0] - point).sqrMagnitude < TipRadius * TipRadius) { Feedback = ""; return route; }
            }
            Feedback = "从圆点开始拖动";
            return -1;
        }

        /// <summary>按面板实际尺寸算出取景：让整块板（含外框和侧灯）占到视野高度的 <paramref name="fill"/>。
        /// 各面板在场景里缩放不同（门锁 0.46、墙上大板 1.0），固定 2.75m 会让门锁只占屏幕一小块；
        /// 只按网格算又会让外框被画面边缘裁掉。</summary>
        public bool FramePose(float fov, float fill, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!Face || Layout == null || fov <= 0) return false;
            float height = Mathf.Max(.01f, Layout.Height * Spacing * Mathf.Abs(Face.lossyScale.y));
            float width = Mathf.Max(.01f, Layout.Width * Spacing * Mathf.Abs(Face.lossyScale.x));
            PanelExtents(out float panelWidth, out float panelHeight);   // world units already
            width = Mathf.Max(width, panelWidth);
            height = Mathf.Max(height, panelHeight);
            float span = Mathf.Max(height, width * .82f);   // 宽高比不同也保证整块板进画
            float distance = span / (2f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f) * Mathf.Clamp(fill, .25f, .9f));
            Vector3 center = Face.position;
            Vector3 axis = ViewAnchor ? ViewAnchor.position - center : -Face.forward;
            if (axis.sqrMagnitude < .0001f) axis = -Face.forward;
            position = center + axis.normalized * Mathf.Max(distance, .32f);
            rotation = Quaternion.LookRotation(center - position, Vector3.up);
            return true;
        }

        /// <summary>面板实际可见的宽高（世界尺度，绕面板中心量）：外框、侧灯、端子刻字都算在内。</summary>
        void PanelExtents(out float width, out float height)
        {
            width = height = 0f;
            var origin = Face.position;
            var right = Face.right.normalized;
            var up = Face.up.normalized;
            bool any = false;
            float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
            foreach (var renderer in GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is LineRenderer line && line.positionCount < 2) continue;
                var bounds = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    var point = bounds.center + Vector3.Scale(bounds.extents, sign) - origin;
                    float x = Vector3.Dot(point, right), y = Vector3.Dot(point, up);
                    if (!any) { minX = maxX = x; minY = maxY = y; any = true; continue; }
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
            }
            if (!any) return;
            width = Mathf.Max(0f, maxX - minX);
            height = Mathf.Max(0f, maxY - minY);
        }

        void VerifyAttempt()
        {
            if (!Rules.EndpointsReached) return;
            if (!Rules.IsSolved())
            {
                if (Layout.Rule == GridLineRule.RequiredPath)
                {
                    int remaining = Rules.RemainingRequired();
                    Feedback = remaining > 0
                        ? "还有 " + remaining + " 个金色标记未经过。按 R 重试。"
                        : "线路没有接通。按 R 重试。";
                }
                else Feedback = "还有标记未经过，或区域内混了两种颜色。";
                return;
            }
            Solved = true;
            if (AlphaInputCoordinator.OverlayActive) closeAfterSolve = Time.unscaledTime + .68f;
            Feedback = "线路已接通";
            Refresh();
            if (Speaker && SolvedSound) Speaker.PlayOneShot(SolvedSound, .42f);
            OnSolved.Invoke();
        }

        void Refresh()
        {
            bool latched = Solved && !Rules.EndpointsReached;
            if (ConnectedIndicator) ConnectedIndicator.SetActive(Solved);
            if (LatchedPlate) LatchedPlate.SetActive(latched);
            terminalLabels.gameObject.SetActive(!latched);
            for (int i = 0; i < Traces.Length; i++)
            {
                var path = Rules.Path(i);
                Traces[i].enabled = !latched;
                Traces[i].positionCount = path.Count;
                for (int j = 0; j < path.Count; j++)
                    Traces[i].SetPosition(j, LocalNode(path[j]));
            }
            RefreshRequiredMarkers();
        }

        /// <summary>巨钟的必经点：没走到是暗金，走过换成亮金（亮度差，不只靠色相）。</summary>
        void RefreshRequiredMarkers()
        {
            if (RequiredMarkers == null || RequiredMarkers.Length == 0) return;
            bool requiredPath = Layout.Rule == GridLineRule.RequiredPath;
            int index = 0;
            for (int route = 0; route < Rules.RouteCount; route++)
            {
                var required = Layout.Routes[route].Required;
                if (required == null) continue;
                foreach (var node in required)
                {
                    if (index < RequiredMarkers.Length)
                    {
                        var marker = RequiredMarkers[index];
                        if (marker)
                        {
                            bool passed = Rules.Path(route).Contains(node);
                            var target = requiredPath
                                ? (passed ? RequiredPassed : RequiredPending)
                                : null;
                            if (target != null && marker.sharedMaterial != target) marker.sharedMaterial = target;
                        }
                    }
                    index++;
                }
            }
        }

        void OnApplicationFocus(bool focused) { if (!focused) Close(); }
        void OnApplicationPause(bool paused) { if (paused) Close(); }
        void OnDisable() => Close();
    }
}
