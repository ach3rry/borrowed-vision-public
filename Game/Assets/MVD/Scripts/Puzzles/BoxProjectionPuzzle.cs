using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 空间投影积木盒。安东尼的机械积木盒与教堂钥匙盒共用这一个组件，只有题面数据、盒壳（升降托盘或盒盖）和奖励 ID 不同。
    ///
    /// 交互分两段：
    ///   按 E 先是还没打开的盒子的近景：镜头从玩家眼前推到盒前，压成正交平视，盒子是一个正对的平面。
    ///   再按 E 托盘才升起（或者盒盖掀开），盒子同时转一整圈落定，积木从托盘里升出来。
    ///   A / D 把盒子转四分之一圈看下一个面。沿屏幕水平拖动整摞积木：贴着自己原来那一层滑、不抬起来，
    ///   只换格、不换排；拖出盒子也只停在边上的格，同一排上有别的摞挡着就停在它旁边。
    ///   盒身带刻纹的（机械盒）刻纹就是题面，对上的那一面染成完成色；不带的（教堂盒）在盒口画目标线框。
    ///   转到被自己盒壁挡住的那一面（教堂盒的高背板、高左板），近裁面把这一面切掉，照旧看得到积木；
    ///   掀开的盒盖转到镜头和积木之间时同样藏起来。
    ///   吸附只对格心，逻辑在落手时一次提交，动画单独插值。R 重置、Esc 离开。
    ///   Esc / 失焦 / 禁用都走 FocusPanel 的统一收尾。
    ///
    /// 契约：PuzzleId、Solved、OnSolved、RewardId + OnReward、RestoreSolved、ResetPuzzle 见 PuzzleModule。
    /// 相机：打开时保存（正交开关 / 尺寸 / 裁面 / 视场 / 位姿），关闭时原样恢复——不向外泄漏相机状态。
    /// 不修改 GameplayMode、光标、玩家移动。
    /// </summary>
    public sealed class BoxProjectionPuzzle : PuzzleModule
    {
        [Header("题面")]
        public BoxProjectionData Data;

        [Header("盒子")]
        [Tooltip("格子根节点。局部原点 = 格子 (0,0,0) 的地面角，局部 +X/+Y/+Z 就是格子的三个轴。")]
        public Transform BoxRoot;
        [Tooltip("单格边长（米）。")]
        public float CellSize = .062f;
        [Tooltip("积木预制体。留空时用程序化木块。")]
        public GameObject BlockPrefab;
        [Tooltip("二选一：盒盖。铰链在背板上沿；本地旋转 0 为关闭，掀开后倒向铰链那一侧。")]
        public Transform Lid;
        public Vector3 LidOpenEuler = new Vector3(-112f, 0f, 0f);
        [Tooltip("可选：解开后出现的奖励物件（教堂盒 = 黄铜钥匙）。")]
        public GameObject RewardVisual;
        [Tooltip("二选一：升降托盘。打开时抬到 LiftRaisedPosition，关闭后落回 LiftRestPosition（都是相对父节点的本地位置）。")]
        public Transform Lift;
        public Vector3 LiftRestPosition, LiftRaisedPosition;
        public Transform[] LiftStages = Array.Empty<Transform>();
        [Tooltip("BlockPrefab 建模时对应的格距；实例缩放 = CellSize / BlockCellSize。")]
        public float BlockCellSize = .062f;
        [Tooltip("可选：盒身前、后两面的刻纹，正面轮廓对上时染成完成色。两面都不给时在盒口画目标线框。")]
        public Renderer[] FrontEngravings;
        [Tooltip("可选：盒身左、右两面的刻纹，侧面对上时染成完成色。")]
        public Renderer[] SideEngravings;

        [Header("材质与声音")]
        public Material BlockMaterial;
        public Material TargetMaterial;
        public Material TargetMatchedMaterial;
        public AudioSource Speaker;
        public AudioClip GrabSound, PlaceSound, RejectSound, SolvedSound;

        const float TurnDuration = .36f, TurnSpeed = 200f;
        const float GlideDuration = .55f;
        const float RiseDuration = 1f;
        const float LidSpeed = 150f;
        const float ViewDistance = .68f;
        float shellRadius;
        // 标题和提示占着画面上下：盒子只放在屏幕高度的中间这一段，中心比屏幕中心略高。
        const float SafeHeight = .8f, SafeLift = .09f, FrameMargin = 1.06f;
        // 目标线框的前脸离观察侧格面的距离：要在切面的后面（线框是一圈实心方条，前脸被切掉就只剩背面，看不见）。
        const float OverlayInset = .0018f;
        static readonly string[] SideNames = { "正面", "右侧", "背面", "左侧" };
        // 四个面的外法线（格子局部坐标），下标和 side 一致：正面 −Z、右侧 +X、背面 +Z、左侧 −X。
        static readonly Vector3[] Outward = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };

        BoxProjectionRules rules;
        Camera camera;
        PuzzleHud hud;
        Transform blockRoot;
        Renderer[] lidParts;
        readonly Dictionary<Vector3Int, Transform> blocks = new Dictionary<Vector3Int, Transform>();
        readonly List<Vector3Int> unit = new List<Vector3Int>();
        readonly Dictionary<BoxProjectionFace, GameObject> overlayRoots = new Dictionary<BoxProjectionFace, GameObject>();
        readonly Dictionary<BoxProjectionFace, Material> overlayMaterials = new Dictionary<BoxProjectionFace, Material>();
        int side;
        float turnTime = TurnDuration, glideTime, riseTime, opening;
        int entryFrame;
        bool pendingOpen;
        float yaw, yawFrom, yawTo;
        bool opened, homeKnown;
        bool targetRevealed, lidOpen;
        bool[] blocked = Array.Empty<bool>();
        Vector3 viewToward, closedFrame, openFrame, pivot, pivotOffset;
        float closedSize, openSize, viewDistance, savedNear;
        Quaternion homeRotation;
        CameraPose glideFrom, savedCamera;
        Transform dragging;
        Vector3Int dragFrom;
        Coroutine settling;

        public BoxProjectionRules Rules => rules;
        public bool TargetRevealed => targetRevealed;
        public BoxProjectionFace CurrentFace => side % 2 == 0 ? BoxProjectionFace.Front : BoxProjectionFace.Side;
        /// <summary>第二段已经开始：托盘在升或已升起、盒盖在掀或已掀开。</summary>
        public bool TrayOpened => opened;

        protected override void OnOpen(Camera view)
        {
            if (Data == null) throw new InvalidOperationException("积木盒缺少题面数据。");
            if (!Data.Validate(out string error)) throw new InvalidOperationException("积木盒题面无效：" + error);
            if (BoxRoot == null) throw new InvalidOperationException("积木盒缺少 BoxRoot。");

            camera = view;
            savedCamera = CameraPose.Capture(view);
            savedNear = view.nearClipPlane;
            targetRevealed = Data.TargetVisibleFromStart || targetRevealed;
            rules = new BoxProjectionRules(Data.Size, Solved ? Data.Target : Data.Initial);
            // 上次关盒的收尾还没走完就又打开：当成合着的盒子看；已解的直接以开盖姿态进入，不再合盖（REV-02）。
            StopSettle();
            if (Solved) HoldOpen();
            else SnapClosed();

            BuildOverlay();
            hud = PuzzleHud.Create("BoxHud", transform, view, Data.Label);
            if (Speaker == null) Speaker = gameObject.AddComponent<AudioSource>();
            Speaker.playOnAwake = false;
            Speaker.spatialBlend = .6f;

            turnTime = TurnDuration;
            glideFrom = savedCamera;
            glideTime = 0f;
            entryFrame = Time.frameCount;
            pendingOpen = false;
            MeasureFrame();
            AimBox();
            ApplyPose();
            ShowCurrentTarget();
            SetHud();
            if (RewardVisual != null) RewardVisual.SetActive(Solved);
            RefreshFeedback();
        }

        protected override void OnClose()
        {
            EndDrag();
            ClearOverlay();
            if (Solved) HoldOpen();
            else CloseShell();
            if (hud != null) { hud.Dispose(); hud = null; }
            if (camera != null)
            {
                camera.ResetProjectionMatrix();
                savedCamera.Restore(camera);
            }
            camera = null;
        }

        public override void RestoreSolved(bool solved)
        {
            Solved = solved;
            // REV-02：恢复时就地建 rules——冷启动 HoldOpen 才能立刻重建目标积木，不等第一次进近景。
            if (Data != null && Data.Validate(out _))
                rules = new BoxProjectionRules(Data.Size, solved ? Data.Target : Data.Initial);
            EndDrag();
            if (!IsOpen)
            {
                if (solved) HoldOpen();   // 存档里已解开的盒子，世界保持开盖
                return;
            }
            if (opened) RebuildBlocks();
            if (RewardVisual != null) RewardVisual.SetActive(solved);
            TintOverlays();
            RefreshFeedback();
        }

        public override void ResetPuzzle()
        {
            if (!IsOpen || rules == null) return;
            if (Solved) return;
            rules.Reset();
            EndDrag();
            if (opened) RebuildBlocks();
            TintOverlays();
            RefreshFeedback();
        }

        /// <summary>目标轮廓从隐藏变为可见（教堂盒：读完日记后由装配层调用）。</summary>
        public void RevealTarget(bool reveal = true)
        {
            targetRevealed = reveal;
            ShowCurrentTarget();
            RefreshFeedback();
        }

        /// <summary>第二段：托盘升起或盒盖掀开，盒子同时转一整圈。近景里再按一次 E 走这里。</summary>
        public void OpenTray()
        {
            if (!IsOpen || opened) return;
            opened = true;
            RebuildBlocks();
            lidOpen = true;
            // 有盖的盒子落定时盖子背对镜头：掀开的盖子当成积木背后的衬板，不挡视线。
            int quarter = Lid == null ? 0 : LidQuarter();
            side = (side + quarter) % 4;
            yawFrom = yaw;
            yawTo = yaw + quarter * 90f - 360f;
            riseTime = 0f;
            ShowCurrentTarget();
            SetHud();
            RefreshFeedback();
        }

        /// <summary>逻辑提交一次整摞搬动（自动验证用）：from 所在那一摞沿它所在的排或列滑到 to 所在的格。失败不改任何状态。</summary>
        public bool Move(Vector3Int from, Vector3Int to, out string reason)
        {
            if (rules == null || !opened) { reason = "盒子还没有打开。"; return false; }
            var source = new Vector2Int(from.x, from.z);
            var target = new Vector2Int(to.x, to.z);
            if (!rules.TryMoveStack(source, target, out reason)) return false;
            Relocate(source, target, rules.TopOf(target.x, target.y) + 1);
            Evaluate();
            return true;
        }

        protected override void Tick()
        {
            if (camera == null) return;
            // 先判后推进：推进到头的那一帧还要再摆一次镜头，停在终点的取景上。
            // 只过滤进入检视的同一帧。镜头移动期间的第二次按键留到取景完成。
            if (!opened && Time.frameCount != entryFrame && Keyboard.current?.eKey.wasPressedThisFrame == true)
                pendingOpen = true;
            bool moving = glideTime < GlideDuration || opened && riseTime < RiseDuration;
            Animate();
            FaceLid();
            ApplyPose();
            if (moving)
            {
                glideTime = Mathf.Min(glideTime + Time.unscaledDeltaTime, GlideDuration);
                return;
            }
            if (turnTime < TurnDuration)
            {
                turnTime = Mathf.Min(turnTime + Time.unscaledDeltaTime, TurnDuration);
                TurnTo(Mathf.Lerp(yawFrom, yawTo, Mathf.SmoothStep(0f, 1f, turnTime / TurnDuration)));
                if (turnTime == TurnDuration) ShowCurrentTarget();
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) { EndDrag(); return; }
            if (opened && keyboard.rKey.wasPressedThisFrame) ResetPuzzle();
            if (pendingOpen)
            {
                pendingOpen = false;
                if (!opened) OpenTray();
                return;
            }
            if (Turn(keyboard)) return;
            if (!opened) return;
            var mouse = Mouse.current;
            if (mouse == null) { EndDrag(); return; }
            if (!mouse.leftButton.isPressed)
            {
                if (dragging != null) Drop(mouse);
                return;
            }
            if (mouse.leftButton.wasPressedThisFrame) Pick(mouse);
            if (dragging != null) Follow(mouse);
        }

        bool Turn(Keyboard keyboard)
        {
            bool right = keyboard.dKey.wasPressedThisFrame;
            if (!right && !keyboard.aKey.wasPressedThisFrame) return false;
            if (dragging != null) return true;
            turnTime = 0f;
            side = (side + (right ? 1 : 3)) % 4;
            yawFrom = yaw;
            // D 让盒子的下一个面顺时针转到正对镜头，A 相反。
            yawTo = yaw + (right ? 90f : -90f);
            ShowCurrentTarget();
            return true;
        }

        // ———— 指针 ————

        void Pick(Mouse mouse)
        {
            if (Solved) return;
            if (!TryHitBlock(LocalRay(mouse), out var cell)) return;
            if (!blocks.TryGetValue(cell, out var block)) return;
            dragging = block;
            dragFrom = cell;
            // 平视时同一格上摞着的几块分不开，所以整摞是一件事：抓哪一块都是整摞跟着走。
            unit.Clear();
            for (int y = 0; y <= rules.TopOf(cell.x, cell.z); y++) unit.Add(new Vector3Int(cell.x, y, cell.z));
            Play(GrabSound, PuzzleAudio.Click, .5f);
            hud?.SetFeedback("");
        }

        void Follow(Mouse mouse)
        {
            if (!TryColumn(mouse, out var column)) return;
            // 吸附只对格心；真正的位移由 Animate 插值，逻辑等落手才提交。
            for (int i = 0; i < unit.Count; i++)
            {
                if (!blocks.TryGetValue(unit[i], out var block)) continue;
                block.localPosition = Vector3.Lerp(block.localPosition, Center(new Vector3Int(column.x, unit[i].y, column.y)), .55f);
            }
        }

        void Drop(Mouse mouse)
        {
            var from = new Vector2Int(dragFrom.x, dragFrom.z);
            string reason = "";
            bool placed = false;
            var to = from;
            if (TryColumn(mouse, out var column) && column != from)
            {
                to = column;
                placed = rules.TryMoveStack(from, column, out reason);
            }
            // 拖回原格等于没动，不报错。
            if (!placed && reason == "") { EndDrag(); return; }
            EndDrag();
            if (!placed)
            {
                hud?.SetFeedback(reason);
                Play(RejectSound, PuzzleAudio.Reject, .5f);
                return;
            }
            Relocate(from, to, rules.TopOf(to.x, to.y) + 1);
            Play(PlaceSound, PuzzleAudio.Thud, .55f);
            hud?.SetFeedback("");
            Evaluate();
        }

        void EndDrag()
        {
            dragging = null;
            unit.Clear();
        }

        /// <summary>把 from 列上从地面起连续的 count 块改记到 to 列。</summary>
        void Relocate(Vector2Int from, Vector2Int to, int count)
        {
            for (int y = 0; y < count; y++)
            {
                var part = blocks[new Vector3Int(from.x, y, from.y)];
                blocks.Remove(new Vector3Int(from.x, y, from.y));
                blocks[new Vector3Int(to.x, y, to.y)] = part;
            }
        }

        bool TryColumn(Mouse mouse, out Vector2Int column)
        {
            column = new Vector2Int(dragFrom.x, dragFrom.z);
            // 平视只看得出屏幕横轴：取射线落在「这摞积木所在深度」那层竖直面上的横向位置，深度不变。
            bool alongX = CurrentFace == BoxProjectionFace.Front;
            var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(camera.transform.forward, BoxRoot.TransformPoint(Center(dragFrom))).Raycast(ray, out float reach)
                || reach <= 0f) return false;
            var local = BoxRoot.InverseTransformPoint(ray.GetPoint(reach));
            // 拖出盒子也只停在边上的格；这一排上别的摞挡着就停在它旁边。
            rules.Reach(column, alongX, out int low, out int high);
            int index = Mathf.Clamp(Mathf.FloorToInt((alongX ? local.x : local.z) / CellSize), low, high);
            column = alongX ? new Vector2Int(index, dragFrom.z) : new Vector2Int(dragFrom.x, index);
            return true;
        }

        /// <summary>鼠标射线换到盒子局部坐标。</summary>
        Ray LocalRay(Mouse mouse)
        {
            var ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            return new Ray(BoxRoot.InverseTransformPoint(ray.origin), BoxRoot.InverseTransformDirection(ray.direction));
        }

        /// <summary>平视取射线最先穿过的那块积木：前面的会挡住后面的，看见哪块就是哪块。</summary>
        bool TryHitBlock(Ray ray, out Vector3Int cell)
        {
            cell = default;
            float nearest = float.PositiveInfinity;
            foreach (var pair in blocks)
            {
                if (!RayCell(ray, pair.Key, out float distance) || distance >= nearest) continue;
                nearest = distance;
                cell = pair.Key;
            }
            return !float.IsInfinity(nearest);
        }

        bool RayCell(Ray ray, Vector3Int cell, out float distance)
        {
            Vector3 min = (Vector3)cell * CellSize, max = min + Vector3.one * CellSize;
            float enter = 0f, exit = float.PositiveInfinity;
            for (int axis = 0; axis < 3; axis++)
            {
                float origin = ray.origin[axis], direction = ray.direction[axis];
                if (Mathf.Abs(direction) < 1e-6f)
                {
                    if (origin < min[axis] || origin > max[axis]) { distance = 0f; return false; }
                    continue;
                }
                float near = (min[axis] - origin) / direction, far = (max[axis] - origin) / direction;
                enter = Mathf.Max(enter, Mathf.Min(near, far));
                exit = Mathf.Min(exit, Mathf.Max(near, far));
                if (enter > exit) { distance = 0f; return false; }
            }
            distance = enter;
            return true;
        }

        // ———— 判定与表现 ————

        void Evaluate()
        {
            if (Solved) return;
            bool solved = rules.Matches(
                Data.TargetProjection(BoxProjectionFace.Front),
                Data.TargetProjection(BoxProjectionFace.Side),
                null);
            TintOverlays();
            if (!solved) return;
            Complete();
            if (RewardVisual != null) RewardVisual.SetActive(true);
            Play(SolvedSound, PuzzleAudio.Chime, .8f);
            hud?.SetFeedback(string.IsNullOrEmpty(Data.RevealedHint) ? "轮廓对上了。" : Data.RevealedHint.Replace("三面轮廓", "轮廓"));
        }

        void SetHud()
        {
            if (hud == null) return;
            hud.SetControls(opened ? "A / D 转动盒子 · 左键拖动积木 · R 重置 · Esc 离开"
                : Lift != null ? "E 升起托盘 · A / D 转动 · Esc 离开" : "E 打开 · A / D 转动 · Esc 离开");
        }

        void RefreshFeedback()
        {
            if (hud == null) return;
            if (!opened || Solved) { hud.SetFeedback(""); return; }
            if (!targetRevealed) { hud.SetFeedback(Data.HiddenHint); return; }
            hud.SetFeedback("让积木与各面的轮廓重合");
        }

        void RebuildBlocks()
        {
            ClearBlocks();
            blockRoot = new GameObject("Blocks").transform;
            blockRoot.SetParent(BoxRoot, false);
            foreach (var cell in rules.Snapshot())
            {
                var block = CreateBlock(cell);
                blocks[cell] = block;
            }
        }

        Transform CreateBlock(Vector3Int cell)
        {
            Transform block;
            if (BlockPrefab != null)
            {
                block = Instantiate(BlockPrefab, blockRoot).transform;
                block.localScale = Vector3.one * (.93f * CellSize / BlockCellSize);
            }
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Block";
                block = cube.transform;
                block.SetParent(blockRoot, false);
                block.localScale = Vector3.one * (CellSize * .93f);
                foreach (var collider in block.GetComponentsInChildren<Collider>()) Destroy(collider);
                if (BlockMaterial != null) block.GetComponent<Renderer>().sharedMaterial = BlockMaterial;
            }
            block.localPosition = Center(cell);
            foreach (var renderer in block.GetComponentsInChildren<MeshRenderer>())
            {
                var tint = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(tint);
                tint.SetColor("_BaseColor", new Color(.48f, .30f, .18f));
                renderer.SetPropertyBlock(tint);
            }
            return block;
        }

        void ClearBlocks()
        {
            blocks.Clear();
            if (blockRoot != null)
            {
                blockRoot.gameObject.SetActive(false);
                Destroy(blockRoot.gameObject);
            }
            blockRoot = null;
        }

        Vector3 Center(Vector3Int cell) =>
            new Vector3((cell.x + .5f) * CellSize, (cell.y + .5f) * CellSize, (cell.z + .5f) * CellSize);

        // ———— 盒壳 ————

        Renderer[] LidRenderers()
        {
            if (lidParts == null) lidParts = Lid != null ? Lid.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
            return lidParts;
        }

        float LiftRise => Lift == null ? 0f
            : Vector3.Dot(Lift.parent.rotation * (LiftRaisedPosition - LiftRestPosition), Vector3.up);

        Quaternion? lidTarget;

        /// <summary>盒盖掀开后的朝向：绕铰链转 LidOpenEuler.x 的度数，方向取把盖子抬起来的那一边。
        /// 合着的盖子从铰链伸向哪边由模型决定，序列化里的正负号靠不住——老的切面视图里盖子转错了边也看不出来。</summary>
        Quaternion LidOpen()
        {
            if (!lidTarget.HasValue)
                lidTarget = Quaternion.Euler(Mathf.Abs(LidOpenEuler.x) * (LocalBounds(Lid, LidRenderers()).center.z < 0f ? 1f : -1f),
                    LidOpenEuler.y, LidOpenEuler.z);
            return lidTarget.Value;
        }

        /// <summary>有盖的盒子转几格落定：盖子掀开后倒向铰链那一侧，让它背对镜头。</summary>
        int LidQuarter()
        {
            // 合着时盖子从铰链伸出去的方向：掀开后它正好倒向相反的那一侧。
            Vector3 reach = LocalBounds(Lid, LidRenderers()).center;
            reach.y = 0f;
            Vector3 lean = -Lid.TransformDirection(reach.sqrMagnitude < 1e-8f ? Vector3.forward : reach.normalized);
            int best = 0;
            float most = float.PositiveInfinity;
            for (int quarter = 0; quarter < 4; quarter++)
            {
                float facing = Vector3.Dot(Quaternion.AngleAxis(quarter * 90f, Vector3.up) * lean, viewToward);
                if (facing < most - .01f) { most = facing; best = quarter; }
            }
            return best;
        }

        /// <summary>盖子掀开后倒向铰链那一侧，从那一侧平视会被它挡住：盖面转向镜头时把盖子藏起来。
        /// 切换发生在盖子侧立的那一瞬间，看不出跳变。</summary>
        void FaceLid() => ShowLid(Lid == null || Vector3.Dot(Lid.TransformDirection(Vector3.up), viewToward) <= .05f);

        void ShowLid(bool show)
        {
            foreach (var renderer in LidRenderers()) if (renderer != null) renderer.enabled = show;
        }

        /// <summary>绕盒子的水平中心转（世界 Y 轴）：根节点不一定在盒子中心（教堂盒的根在盒角），绕根转会整盒甩出去。</summary>
        void TurnTo(float angle)
        {
            yaw = angle;
            var turn = Quaternion.AngleAxis(yaw, Vector3.up);
            transform.SetPositionAndRotation(pivot + turn * pivotOffset, turn * homeRotation);
        }

        /// <summary>合盒：关掉面板后托盘落回盒口、积木沉回托盘、盖子合上、盒子转回原来的朝向，都在玩家眼前走完。</summary>
        void CloseShell()
        {
            lidOpen = false;
            ShowLid(true);
            if (!isActiveAndEnabled) { SnapClosed(); return; }
            // 回到摆放的朝向走短路：转了 270° 就当成 −90° 转回去。
            TurnTo(Mathf.DeltaAngle(0f, yaw));
            settling = StartCoroutine(Settle());
        }

        IEnumerator Settle()
        {
            while (!lidOpen && (opening > 0f || yaw != 0f
                                || Lift != null && Vector3.Distance(Lift.localPosition, LiftRestPosition) > .0005f))
            {
                float delta = Time.unscaledDeltaTime;
                opening = Mathf.MoveTowards(opening, 0f, delta / RiseDuration);
                SetLift(opening);
                if (Lid != null)
                    Lid.localRotation = Quaternion.RotateTowards(Lid.localRotation, Quaternion.identity, LidSpeed * delta);
                TurnTo(Mathf.MoveTowards(yaw, 0f, TurnSpeed * delta));
                PoseBlocks(Reveal(opening), delta);
                yield return null;
            }
            settling = null;
            if (lidOpen) yield break;
            SnapClosed();
        }

        /// <summary>解开后退出近景不再合盒：盖子保持掀开、托盘升起、积木按解法摆着，日记露在盒内等玩家靠近去读。</summary>
        void HoldOpen()
        {
            StopSettle();
            opened = true;
            lidOpen = true;
            opening = 1f;
            SetLift(1f);
            if (Lid != null) Lid.localRotation = LidOpen();
            ShowLid(true);
            // home 基准要第一次开近景才记录；冷启动直接 TurnTo 会把盒子挪到原点。
            if (homeKnown) TurnTo(0f);
            if (rules != null)
            {
                RebuildBlocks();
                PoseBlocks(Reveal(1f), 0f);
            }
        }

        /// <summary>直接归位到合着的盒子：托盘在盒口、盖子合上、朝向和位置回到摆放时的样子。</summary>
        void SnapClosed()
        {
            opened = false;
            riseTime = 0f;
            opening = 0f;
            ClearBlocks();
            TurnTo(0f);
            SetLift(0f);
            if (Lid != null) Lid.localRotation = Quaternion.identity;
            ShowLid(true);
        }

        void StopSettle()
        {
            if (settling == null) return;
            StopCoroutine(settling);
            settling = null;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            EndDrag();
            StopSettle();
            // 禁用≠重置（REV-02）：只收会话，已解的盒子保持开盖世界姿态，重新启用按逻辑状态重建。
            if (Solved) return;
            SnapClosed();
        }

        void Awake()
        {
            // REV-02：home 基准在初始化就记录，不依赖第一次进近景（冷启动恢复、禁用/启用都稳）。
            if (!homeKnown)
            {
                homeRotation = transform.rotation;
                pivot = transform.position;
                pivotOffset = Vector3.zero;
                homeKnown = true;
            }
        }

        void SetLift(float travel)
        {
            if (!Lift || LiftStages == null || LiftStages.Length == 0 || LiftStages[0] == null) return;
            Lift.localPosition = Vector3.Lerp(LiftRestPosition, LiftRaisedPosition, travel);
            float height = LiftRise * travel;
            for (int i = 1; i < LiftStages.Length; i++)
                if (LiftStages[i] != null)
                    LiftStages[i].localPosition = LiftStages[0].localPosition + Vector3.up * (height * i / (LiftStages.Length - 1));
        }

        void Animate()
        {
            float delta = Time.unscaledDeltaTime;
            float risen = Mathf.SmoothStep(0f, 1f, riseTime / RiseDuration);
            if (opened && riseTime < RiseDuration)
            {
                riseTime = Mathf.Min(riseTime + delta, RiseDuration);
                float travel = Mathf.SmoothStep(0f, 1f, riseTime / RiseDuration);
                TurnTo(Mathf.Lerp(yawFrom, yawTo, travel));
                SetLift(travel);
                if (riseTime >= RiseDuration) ShowCurrentTarget();
            }
            if (Lid != null)
                Lid.localRotation = Quaternion.RotateTowards(Lid.localRotation, lidOpen ? LidOpen() : Quaternion.identity,
                    LidSpeed * delta);
            opening = Lid != null ? LidFraction() : risen;
            PoseBlocks(Reveal(opening), delta);
        }

        float LidFraction()
        {
            if (Lid == null) return 0f;
            return Mathf.Clamp01(Quaternion.Angle(Lid.localRotation, Quaternion.identity) / Quaternion.Angle(LidOpen(), Quaternion.identity));
        }

        /// <summary>积木从托盘里升出来的进度：0 整摞沉在托盘下，1 落在托盘面上。
        /// 盖着的盒子要等盖子掀过大半再升，不然会顶穿盖子。</summary>
        float Reveal(float opening) => Lid == null ? opening : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((opening - .45f) / .45f));

        void PoseBlocks(float reveal, float delta)
        {
            Vector3 sunk = Vector3.down * (Data.Size.y * CellSize * (1f - reveal));
            float step = delta * CellSize * 9f;
            foreach (var pair in blocks)
            {
                var block = pair.Value;
                if (block == null || unit.Contains(pair.Key)) continue;
                block.localPosition = Vector3.MoveTowards(block.localPosition, Center(pair.Key) + sunk, step);
            }
        }

        // ———— 镜头 ————

        /// <summary>定下取景方向：镜头停在玩家与盒子之间，正对盒子上离视线最近的那个面。</summary>
        void AimBox()
        {
            Vector3 toEye = savedCamera.position - pivot;
            toEye.y = 0f;
            // 镜头不越过玩家的眼睛：离得近就贴近些看。
            toEye = toEye.sqrMagnitude < 1e-6f ? transform.forward : toEye.normalized;
            viewDistance = Mathf.Min(ViewDistance, Mathf.Max(.22f, Vector3.Distance(savedCamera.position, pivot) - .08f));
            var local = BoxRoot.InverseTransformDirection(toEye);
            int facing = Mathf.Abs(local.z) >= Mathf.Abs(local.x) ? (local.z < 0f ? 0 : 2) : (local.x > 0f ? 1 : 3);
            viewToward = BoxRoot.TransformDirection(Outward[facing]);
            side = 0;
            TurnTo(Mathf.DeltaAngle(0f, -90f * facing));
            // 镜头位被桌上的东西或墙占住时收近（正交下远近不改大小）。只量一次：桌子不会动。
            Vector3 probe = (closedFrame + openFrame) * .5f;
            foreach (var hit in Physics.RaycastAll(probe, viewToward, viewDistance, Physics.DefaultRaycastLayers,
                         QueryTriggerInteraction.Ignore))
                // 盒子自己的碰撞和玩家、路人的胶囊体（就挡在镜头位上）不算遮挡。
                if (!hit.collider.transform.IsChildOf(transform) && !(hit.collider is CharacterController))
                    viewDistance = Mathf.Min(viewDistance, Mathf.Max(.12f, hit.distance - .04f));
        }

        /// <summary>
        /// 量取景：合着时对着整只盒子；打开后从盒底到升起的托盘上最高一摞的顶，带盖的盒子再算上掀开的盖子。
        /// 画面宽度要装得下盒子和转到侧面时伸到盒后的盖子。顺带记下盒子的水平中心（转动轴）和被盒壁挡住的几个面。
        /// </summary>
        void MeasureFrame()
        {
            var shell = new Bounds(transform.position, Vector3.zero);
            var parts = new List<Renderer>();
            // 运行时生成的积木、线框此刻都不在（或停用），剩下的就是盒壳本身。
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                shell.Encapsulate(renderer.bounds);
                parts.Add(renderer);
            }
            pivot = new Vector3(shell.center.x, transform.position.y, shell.center.z);
            pivotOffset = transform.position - pivot;
            float bottom = shell.min.y;
            int tallest = 0;
            foreach (var cell in Data.Initial) tallest = Mathf.Max(tallest, cell.y + 1);
            foreach (var cell in Data.Target) tallest = Mathf.Max(tallest, cell.y + 1);
            float top = BoxRoot.position.y + LiftRise + tallest * CellSize;
            float halfWidth = Mathf.Max(shell.extents.x, shell.extents.z);
            shellRadius = halfWidth;
            if (Lid != null)
            {
                // 盖子绕铰链掀开：最高点和伸到盒后的距离都按盖子的局部包围盒转一圈量。
                Bounds leaf = LocalBounds(Lid, LidRenderers());
                Quaternion open = LidOpen();
                float rise = 0f, reach = 0f;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 turned = open * Corner(leaf, corner);
                    rise = Mathf.Max(rise, turned.y);
                    reach = Mathf.Max(reach, Mathf.Abs(turned.z));
                }
                top = Mathf.Max(top, Lid.position.y + rise);
                halfWidth = Mathf.Max(halfWidth,
                    Vector3.ProjectOnPlane(Lid.position - pivot, Vector3.up).magnitude + reach);
            }
            closedFrame = new Vector3(pivot.x, (bottom + shell.max.y) * .5f, pivot.z);
            openFrame = new Vector3(pivot.x, (bottom + top) * .5f, pivot.z);
            closedSize = Fit((shell.max.y - bottom) * .5f, halfWidth);
            openSize = Fit((top - bottom) * .5f, halfWidth);
            blocked = FindBlockedSides(parts);
        }

        float Fit(float halfHeight, float halfWidth) =>
            FrameMargin * Mathf.Max(halfHeight / SafeHeight, halfWidth / Mathf.Max(.4f, camera.aspect));

        /// <summary>
        /// 四个观察方向里哪几面被自己的盒壁挡住：从近侧格面往外让出一条「视线走廊」（离托盘面一厘米以上），
        /// 走廊里压着盒壳就挡积木，得用近裁面把这一面切掉。平视时教堂盒前沿、右沿的矮唇也会盖住最下一排积木的半截，
        /// 四面都要切；托盘升出盒身的机械盒四面的盒壳都在托盘下面，一面都不切。
        /// </summary>
        bool[] FindBlockedSides(List<Renderer> parts)
        {
            Vector3 size = (Vector3)Data.Size * CellSize;
            var result = new bool[4];
            for (int face = 0; face < 4; face++)
            {
                Vector3 low = Vector3.Scale(size, new Vector3(.25f, .25f, .25f));
                low.y = .012f;
                Vector3 high = Vector3.Scale(size, new Vector3(.75f, .9f, .75f));
                int axis = face % 2 == 0 ? 2 : 0;
                bool outward = face is 1 or 2;
                if (outward) { low[axis] = size[axis] + .004f; high[axis] = size[axis] + .5f; }
                else { low[axis] = -.5f; high[axis] = -.004f; }
                foreach (var renderer in parts)
                {
                    Bounds part = LocalBounds(BoxRoot, new[] { renderer });
                    if (part.min.x < high.x && part.max.x > low.x && part.min.y < high.y && part.max.y > low.y
                        && part.min.z < high.z && part.max.z > low.z)
                    {
                        result[face] = true;
                        break;
                    }
                }
            }
            return result;
        }

        /// <summary>此刻近裁面切掉观察侧盒壁的程度（0–1）：被挡的那一面正对镜头时切满，转到侧面就收回来。</summary>
        float Cut()
        {
            float cut = 0f;
            if (!opened) return cut;
            for (int face = 0; face < blocked.Length; face++)
            {
                if (!blocked[face]) continue;
                cut = Mathf.Max(cut, Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(Vector3.Dot(BoxRoot.TransformDirection(Outward[face]), viewToward))));
            }
            return cut;
        }

        /// <summary>近裁面切在观察侧格面往里 0.3 毫米：挡视线的盒壁整面不见（切在格面上会剩壁的内侧一层皮），
        /// 积木的前脸和盒口的目标线框都在裁面之后。</summary>
        float CutPlane(Vector3 eye)
        {
            // 格子区域：从格原点的 (0,0,0) 到 Size，包围盒要写中心。
            Bounds grid = new Bounds((Vector3)Data.Size * (CellSize * .5f), (Vector3)Data.Size * CellSize);
            Vector3 forward = -viewToward;
            float nearest = float.PositiveInfinity;
            for (int corner = 0; corner < 8; corner++)
                nearest = Mathf.Min(nearest, Vector3.Dot(BoxRoot.TransformPoint(Corner(grid, corner)) - eye, forward));
            return nearest + .0003f;
        }

        static Vector3 Corner(Bounds bounds, int corner) => new Vector3(
            (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
            (corner & 4) == 0 ? bounds.min.z : bounds.max.z);

        /// <summary>一组渲染体的包围盒换算到 frame 的局部坐标：八个角一起转，结果只会偏大。</summary>
        static Bounds LocalBounds(Transform frame, Renderer[] renderers)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = frame.InverseTransformPoint(Corner(renderer.bounds, corner));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        void ApplyPose()
        {
            Vector3 focus = Vector3.Lerp(closedFrame, openFrame, opening);
            float size = Mathf.Lerp(closedSize, openSize, opening);
            // 标题和提示占着画面上下：盒子放在中间，中心比屏幕中心略高。
            Vector3 position = focus + viewToward * viewDistance - Vector3.up * (size * SafeLift);
            var rotation = Quaternion.LookRotation(-viewToward, Vector3.up);
            // 退出时镜头从这里滑回头部：记下和正交画面等高的透视视场，切回透视的那一刻大小不变。
            float fov = 2f * Mathf.Atan(size / viewDistance) * Mathf.Rad2Deg;
            camera.nearClipPlane = savedNear;
            if (glideTime < GlideDuration)
            {
                // 推近的路上先把透视视场收窄，到了盒前再换成同样大小的正交画面：透视是渐渐压平的。
                float travel = Mathf.SmoothStep(0f, 1f, glideTime / GlideDuration);
                camera.orthographic = false;
                camera.transform.SetPositionAndRotation(Vector3.Lerp(glideFrom.position, position, travel),
                    Quaternion.Slerp(glideFrom.rotation, rotation, travel));
                camera.fieldOfView = Mathf.Lerp(glideFrom.fov, fov, travel);
                // 两种投影在盒心深度具有相同的齐次 w，逐渐消去前后排的透视差。
                camera.ResetProjectionMatrix();
                float flatten = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.42f, 1f, travel));
                if (flatten > 0f)
                {
                    var projection = camera.projectionMatrix;
                    float half = viewDistance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
                    float width = half * camera.aspect;
                    var flat = Matrix4x4.Ortho(-width, width, -half, half, savedNear, camera.farClipPlane);
                    for (int i = 0; i < 16; i++)
                        projection[i] = Mathf.Lerp(projection[i], flat[i] * viewDistance, flatten);
                    camera.projectionMatrix = projection;
                }
                return;
            }
            camera.ResetProjectionMatrix();
            camera.orthographic = true;
            camera.orthographicSize = size;
            // 正交画幅与距离无关，沿视线靠近盒子，给转动中的外角留出空间。
            float angle = yaw * Mathf.Deg2Rad;
            float extent = shellRadius * (Mathf.Abs(Mathf.Sin(angle)) + Mathf.Abs(Mathf.Cos(angle)));
            position -= viewToward * Mathf.Max(0f, viewDistance - extent - savedNear - .012f);
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.fieldOfView = fov;
            float cut = Cut();
            if (cut > 0f) camera.nearClipPlane = Mathf.Lerp(savedNear, CutPlane(position), cut);
        }

        // ———— 目标题面 ————

        /// <summary>盒身不带刻纹的盒子在盒口画目标线框；带刻纹的题面直接看盒身。</summary>
        void BuildOverlay()
        {
            ClearOverlay();
            if (FrontEngravings != null && FrontEngravings.Length > 0) return;
            foreach (BoxProjectionFace current in new[] { BoxProjectionFace.Front, BoxProjectionFace.Side })
            {
                var root = new GameObject("Target " + current);
                root.transform.SetParent(BoxRoot, false);
                overlayRoots[current] = root;
                overlayMaterials[current] = CreateOverlayMaterial();

                var mask = Data.TargetProjection(current);
                var extent = BoxProjectionLayout.ProjectionSize(Data.Size, current);
                for (int row = 0; row < extent.y; row++)
                for (int column = 0; column < extent.x; column++)
                {
                    if (!mask[column + extent.x * row]) continue;
                    var center = OverlayPosition(current, column, row);
                    var horizontal = current == BoxProjectionFace.Front ? Vector3.right : Vector3.forward;
                    float length = CellSize * .84f;
                    float thickness = CellSize * .04f;
                    foreach (int edge in new[] { -1, 1 })
                    {
                        AddTargetEdge(root.transform, center + Vector3.up * (edge * length * .5f), horizontal,
                            length + thickness, thickness, overlayMaterials[current]);
                        AddTargetEdge(root.transform, center + horizontal * (edge * length * .5f), Vector3.up,
                            length, thickness, overlayMaterials[current]);
                    }
                }
                root.SetActive(false);
            }
            TintOverlays();
        }

        static void AddTargetEdge(Transform parent, Vector3 center, Vector3 axis, float length, float thickness, Material material)
        {
            var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.name = "Target outline";
            Destroy(edge.GetComponent<Collider>());
            edge.transform.SetParent(parent, false);
            edge.transform.localPosition = center;
            edge.transform.localScale = Vector3.one * thickness + axis * (length - thickness);
            edge.GetComponent<Renderer>().sharedMaterial = material;
        }

        Material CreateOverlayMaterial()
        {
            if (TargetMaterial != null) return new Material(TargetMaterial);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? new Material(shader) : null;
        }

        Vector3 OverlayPosition(BoxProjectionFace current, int column, int row)
        {
            float inset = OverlayInset;
            return current == BoxProjectionFace.Front
                ? new Vector3((column + .5f) * CellSize, (row + .5f) * CellSize, inset)
                : new Vector3(Data.Size.x * CellSize - inset, (row + .5f) * CellSize, (column + .5f) * CellSize);
        }

        void TintOverlays()
        {
            if (rules == null) return;
            foreach (var pair in overlayMaterials)
            {
                var material = pair.Value;
                if (material == null) continue;
                bool matched = BoxProjectionLayout.Same(rules.Project(pair.Key), Data.TargetProjection(pair.Key));
                material.color = matched
                    ? (TargetMatchedMaterial != null ? TargetMatchedMaterial.color : new Color(.52f, .74f, .62f))
                    : (TargetMaterial != null ? TargetMaterial.color : new Color(.86f, .66f, .32f));
            }
            var done = TargetMatchedMaterial != null ? TargetMatchedMaterial.color : new Color(.52f, .74f, .62f);
            Tint(FrontEngravings, BoxProjectionLayout.Same(rules.Project(BoxProjectionFace.Front), Data.TargetProjection(BoxProjectionFace.Front)), done);
            Tint(SideEngravings, BoxProjectionLayout.Same(rules.Project(BoxProjectionFace.Side), Data.TargetProjection(BoxProjectionFace.Side)), done);
        }

        static void Tint(Renderer[] renderers, bool matched, Color color)
        {
            if (renderers == null) return;
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                var tint = new MaterialPropertyBlock();
                if (matched) tint.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(tint);
            }
        }

        void ClearOverlay()
        {
            foreach (var pair in overlayRoots)
                if (pair.Value != null) Destroy(pair.Value);
            overlayRoots.Clear();
            foreach (var pair in overlayMaterials)
                if (pair.Value != null) Destroy(pair.Value);
            overlayMaterials.Clear();
            Tint(FrontEngravings, false, Color.white);
            Tint(SideEngravings, false, Color.white);
        }

        void ShowCurrentTarget()
        {
            foreach (var pair in overlayRoots)
            {
                pair.Value.SetActive(opened && targetRevealed && pair.Key == CurrentFace && turnTime >= TurnDuration && riseTime >= RiseDuration);
                pair.Value.transform.localPosition = side switch
                {
                    2 => Vector3.forward * (Data.Size.z * CellSize - OverlayInset * 2f),
                    3 => Vector3.left * (Data.Size.x * CellSize - OverlayInset * 2f),
                    _ => Vector3.zero,
                };
            }
            hud?.SetTitle($"{Data.Label} · {SideNames[side]}");
        }

        void Play(AudioClip clip, AudioClip fallback, float volume)
        {
            if (Speaker == null) return;
            if (clip != null) Speaker.PlayOneShot(clip, volume);
            else PuzzleAudio.Play(Speaker, fallback, volume);
        }

        /// <summary>相机的临时接管：只保存自己改过的字段，关闭时逐项还原。</summary>
        struct CameraPose
        {
            public Vector3 position;
            public Quaternion rotation;
            bool orthographic;
            float size, near, far;
            public float fov;

            public static CameraPose Capture(Camera camera)
            {
                return new CameraPose
                {
                    position = camera.transform.position,
                    rotation = camera.transform.rotation,
                    orthographic = camera.orthographic,
                    size = camera.orthographicSize,
                    near = camera.nearClipPlane,
                    far = camera.farClipPlane,
                    fov = camera.fieldOfView,
                };
            }

            public void Restore(Camera camera)
            {
                camera.orthographic = orthographic;
                camera.orthographicSize = size;
                camera.nearClipPlane = near;
                camera.farClipPlane = far;
                camera.fieldOfView = fov;
                camera.transform.SetPositionAndRotation(position, rotation);
            }
        }
    }
}
