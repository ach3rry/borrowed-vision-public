using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 空间投影积木盒的 4×4 数独壳（#78 的「4×4 数独」项）。
    /// 规则在 <see cref="SudokuBoard"/>，本组件只做三件事：把盘面画出来、把点击/键盘翻译成落子、把解开事件发一次。
    /// 打开/关闭由装配层负责（与 #85 的 RotaryPhone / GridLinePanel 同款契约）：
    /// E → <see cref="OnUse"/> → 装配层调 <see cref="Open"/>；ESC 或装配层调 <see cref="Close"/>。
    /// <see cref="RestoreSolved"/> 只恢复状态，不重发放奖励。
    /// </summary>
    public sealed class SudokuPuzzle : MonoBehaviour, IInteractable
    {
        [Header("身份（存档用稳定 ID，不随场景改名）")]
        public string PuzzleId = "sudoku.anthony";
        [TextArea] public string Givens = "1004041020030320";
        [Tooltip("可选：解开后显示用的解。留空则不显示，只标「已解开」。")]
        public string Solution = "1234341221434321";

        [Header("交互")]
        public string PromptText = "打开铜扣木盒";
        public Camera View;

        [Header("事件")]
        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnSolved = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();

        public string Prompt => PromptText;
        public bool IsOpen => canvas != null;
        public bool Solved { get; private set; }
        /// <summary>盘面按打开时的题面惰性建立：Prefab 上的题面在 Awake 之后才由装配层覆盖也能生效。</summary>
        public SudokuBoard Board
        {
            get
            {
                if (board == null) board = new SudokuBoard(Givens);
                return board;
            }
        }
        SudokuBoard board;
        public int Selected { get; private set; } = -1;
        /// <summary>最近一次操作反馈（冲突/已固定/已解开）。</summary>
        public string Feedback { get; private set; } = "";

        Canvas canvas;
        RectTransform grid;
        readonly UnityEngine.UI.Image[] cellBackgrounds = new UnityEngine.UI.Image[SudokuBoard.CellCount];
        readonly UnityEngine.UI.Text[] cellLabels = new UnityEngine.UI.Text[SudokuBoard.CellCount];
        UnityEngine.UI.Text status;
        float openedAt;

        static readonly Color CellIdle = new Color(.075f, .085f, .095f, .96f);
        static readonly Color CellGiven = new Color(.145f, .160f, .175f, 1f);
        static readonly Color CellSelected = new Color(.30f, .255f, .155f, 1f);
        static readonly Color CellConflict = new Color(.34f, .115f, .095f, 1f);

        public void Interact() => OnUse.Invoke();

        /// <summary>装配层取得相机和输入后打开。已解开也允许打开查看，但不再触发事件。</summary>
        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || IsOpen) return false;
            View = view != null ? view : (View != null ? View : Camera.main);
            if (View == null) return false;
            _ = Board;   // 按当前题面建盘（Awake 之后才配置题面也能生效）
            Build();
            openedAt = Time.unscaledTime;
            Feedback = Solved ? "已解开" : "";
            Refresh();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            Destroy(canvas.gameObject);
            canvas = null;
            grid = null;
            status = null;
            Selected = -1;
            OnClosed.Invoke();
        }

        /// <summary>读档：只置状态，不发 OnSolved。可选快照恢复中途进度（保存列高/盘面用）。</summary>
        public void RestoreSolved(bool solved, string snapshot = null)
        {
            Solved = solved;
            _ = Board;
            if (!string.IsNullOrEmpty(snapshot))
            {
                try { Board.RestoreSnapshot(snapshot); }
                catch (ArgumentException error) { Debug.LogWarning("数独快照被拒绝，保留题面：" + error.Message); }
            }
            if (IsOpen) Refresh();
        }

        /// <summary>UnityEvent&lt;bool&gt; 能绑的入口：可选参数的方法在 Inspector 下拉里选不到（#90 桥接用）。</summary>
        public void RestoreSolved(bool solved) => RestoreSolved(solved, null);

        public string Snapshot => Board != null ? Board.Snapshot() : "";

        /// <summary>点选一格。固定格也能选中（用于看数字），但不能改。</summary>
        public void Select(int index)
        {
            if (!IsOpen || index < 0 || index >= SudokuBoard.CellCount) return;
            Selected = index;
            Feedback = Board.IsGiven(index) ? "已知数字不可更改" : "";
            Refresh();
        }

        /// <summary>给选中格填数字（0 = 清除）。返回是否真的改了盘面。</summary>
        public bool EnterDigit(int value)
        {
            if (!IsOpen || Selected < 0 || Solved) return false;
            if (Board.IsGiven(Selected))
            {
                Feedback = "已知数字不可更改";
                Refresh();
                return false;
            }
            bool changed = value == 0 ? Board.Clear(Selected) : Board.Set(Selected, value);
            if (!changed)
            {
                if (value != 0 && Board.WouldConflict(Selected, value)) Feedback = "这一行、列或方格里已经有 " + value + "。";
                Refresh();
                return false;
            }
            Feedback = Board.HasConflict(Selected) ? "有重复：" + Board[Selected] + " 已在同一行、列或方格里。" : "";
            if (Board.IsSolved) Solve();
            Refresh();
            return true;
        }

        public void ClearSelected() => EnterDigit(0);

        /// <summary>解开：只发一次。视图保持打开，由装配层决定何时关闭。</summary>
        public void Solve()
        {
            if (Solved) return;
            Solved = true;
            Feedback = "已解开";
            OnSolved.Invoke();
            Refresh();
        }

        void Update()
        {
            if (!IsOpen) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame && Time.unscaledTime - openedAt > .25f)
            { Close(); return; }
            if (Solved) return;
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) EnterDigit(1);
            if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) EnterDigit(2);
            if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) EnterDigit(3);
            if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) EnterDigit(4);
            if (keyboard.digit0Key.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame ||
                keyboard.deleteKey.wasPressedThisFrame || keyboard.numpad0Key.wasPressedThisFrame) ClearSelected();
            if (keyboard.leftArrowKey.wasPressedThisFrame) Move(-1, 0);
            if (keyboard.rightArrowKey.wasPressedThisFrame) Move(1, 0);
            if (keyboard.upArrowKey.wasPressedThisFrame) Move(0, -1);
            if (keyboard.downArrowKey.wasPressedThisFrame) Move(0, 1);
        }

        void Move(int dx, int dy)
        {
            if (Selected < 0) { Select(0); return; }
            int row = Mathf.Clamp(Selected / SudokuBoard.Size + dy, 0, SudokuBoard.Size - 1);
            int col = Mathf.Clamp(Selected % SudokuBoard.Size + dx, 0, SudokuBoard.Size - 1);
            Select(row * SudokuBoard.Size + col);
        }

        void Build()
        {
            canvas = BVUi.CreateCanvas(null, "SudokuPuzzleUI", View);
            canvas.sortingOrder = 40;
            var backdrop = BVUi.Img(canvas.transform, "Backdrop", null, new Color(.02f, .025f, .03f, .78f));
            BVUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            var panel = BVUi.Img(canvas.transform, "Panel", null, new Color(.055f, .062f, .070f, .98f));
            BVUi.Place(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(700, 800), Vector2.zero);

            var title = BVUi.Txt(panel.transform, "Title", "四乘四 · 铜扣木盒", 34, BVUi.Parchment, TextAnchor.MiddleCenter);
            BVUi.Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(640, 44), new Vector2(0, -46));
            var hint = BVUi.Txt(panel.transform, "Hint", "点击格子 · 1–4 落子 · 0/退格清除 · 方向键换格 · ESC 收起", 17,
                new Color(.62f, .66f, .63f), TextAnchor.MiddleCenter);
            BVUi.Place(hint.rectTransform, new Vector2(.5f, 1f), new Vector2(640, 28), new Vector2(0, -84));

            var board = BVUi.Node(panel.transform, "Grid");
            BVUi.Place(board, new Vector2(.5f, .5f), new Vector2(560, 560), new Vector2(0, 20));
            grid = board;
            const float cell = 128f, pitch = 136f;
            for (int i = 0; i < SudokuBoard.CellCount; i++)
            {
                int index = i;
                int row = i / SudokuBoard.Size, col = i % SudokuBoard.Size;
                var background = BVUi.Img(board, "Cell_" + i, null, CellIdle);
                BVUi.Place(background.rectTransform, new Vector2(.5f, .5f), new Vector2(cell, cell),
                    new Vector2((col - 1.5f) * pitch, (1.5f - row) * pitch));
                background.raycastTarget = true;
                var button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
                button.targetGraphic = background;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(.82f, .84f, .82f, 1f);
                colors.pressedColor = new Color(.7f, .7f, .68f, 1f);
                button.colors = colors;
                button.onClick.AddListener(() => Select(index));
                var label = BVUi.Txt(background.transform, "Value", "", 62, BVUi.Parchment, TextAnchor.MiddleCenter);
                BVUi.Stretch(label.rectTransform);
                cellBackgrounds[i] = background;
                cellLabels[i] = label;
            }

            status = BVUi.Txt(panel.transform, "Status", "", 20, new Color(.78f, .74f, .62f), TextAnchor.MiddleCenter);
            BVUi.Place(status.rectTransform, new Vector2(.5f, 0f), new Vector2(640, 30), new Vector2(0, 70));
            var footer = BVUi.Txt(panel.transform, "Footer", "PuzzleId · " + PuzzleId, 14,
                new Color(.45f, .48f, .46f), TextAnchor.MiddleCenter);
            BVUi.Place(footer.rectTransform, new Vector2(.5f, 0f), new Vector2(640, 24), new Vector2(0, 34));
        }

        void Refresh()
        {
            if (!IsOpen || Board == null) return;
            for (int i = 0; i < SudokuBoard.CellCount; i++)
            {
                if (cellLabels[i] == null) continue;
                cellLabels[i].text = Board.IsEmpty(i) ? "" : Board[i].ToString();
                bool conflict = Board.HasConflict(i);
                cellLabels[i].color = conflict ? new Color(1f, .68f, .58f) : BVUi.Parchment;
                var background = cellBackgrounds[i];
                if (background == null) continue;
                background.color = i == Selected ? CellSelected : conflict ? CellConflict : Board.IsGiven(i) ? CellGiven : CellIdle;
                background.transform.localScale = Vector3.one;
            }
            if (status != null)
            {
                status.text = Solved ? "已解开" : Feedback;
            }
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
        }
    }
}
