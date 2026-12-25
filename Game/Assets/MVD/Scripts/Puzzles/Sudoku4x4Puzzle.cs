using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 4×4 数独（#78）：报纸题面 + 行/列/宫判定 + 给定数锁定。
    ///
    /// 交互：点格子选中，按 1–4 或点数字键填入；Backspace/0 清除；R 重开；Esc 合上报纸。
    /// 非法输入当场拒绝并说明原因（同行/同列/同宫重复），不会把盘面留成非法状态。
    /// 全部填满且合法即 Complete()，奖励走 RewardId + OnReward。
    /// </summary>
    public sealed class Sudoku4x4Puzzle : PuzzleModule
    {
        public Sudoku4x4Data Data;
        public AudioSource Speaker;
        public AudioClip WriteSound, RejectSound, SolvedSound;

        readonly Color paper = new Color(.82f, .78f, .68f, .98f);
        readonly Color ink = new Color(.16f, .16f, .15f);
        readonly Color pencil = new Color(.18f, .27f, .34f);
        readonly Color cellIdle = new Color(.90f, .87f, .79f);
        readonly Color cellGiven = new Color(.76f, .72f, .62f);
        readonly Color cellSelected = new Color(.85f, .74f, .50f);
        readonly Color keyFace = BVUi.Hex("#251D14");
        readonly Color controlInk = BVUi.Hex("#E2D5B8");

        Sudoku4x4Rules rules;
        Camera camera;
        GameObject canvasRoot;
        Button[] cells;
        Text[] labels;
        Image[] tiles;
        Text feedback;
        Text progress;
        int selected = -1;

        public Sudoku4x4Rules Rules => rules;

        protected override void OnOpen(Camera view)
        {
            if (Data == null) throw new InvalidOperationException("数独缺少题面数据。");
            if (!Data.Validate(out string error)) throw new InvalidOperationException("数独题面无效：" + error);
            camera = view;
            rules = new Sudoku4x4Rules(Data.Given);
            if (Solved) rules.Load(Data.Solution);
            if (Speaker == null) Speaker = gameObject.AddComponent<AudioSource>();
            Speaker.playOnAwake = false;
            Speaker.spatialBlend = .35f;
            Build();
            Refresh();
        }

        protected override void OnClose()
        {
            if (canvasRoot != null) Destroy(canvasRoot);
            canvasRoot = null;
            cells = null;
            labels = null;
            tiles = null;
            feedback = null;
            progress = null;
            camera = null;
        }

        public override void RestoreSolved(bool solved)
        {
            Solved = solved;
            if (!IsOpen || rules == null) return;
            if (solved) rules.Load(Data.Solution);
            else rules.Reset();
            selected = -1;
            Refresh();
        }

        public override void ResetPuzzle()
        {
            if (!IsOpen || rules == null) return;
            if (Solved) { SetFeedback("这一局已经通了。"); return; }
            rules.Reset();
            selected = -1;
            Refresh();
            SetFeedback("");
        }

        protected override void Tick()
        {
            if (rules == null) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Enter(1);
            if (keyboard.digit2Key.wasPressedThisFrame) Enter(2);
            if (keyboard.digit3Key.wasPressedThisFrame) Enter(3);
            if (keyboard.digit4Key.wasPressedThisFrame) Enter(4);
            if (keyboard.backspaceKey.wasPressedThisFrame || keyboard.digit0Key.wasPressedThisFrame ||
                keyboard.deleteKey.wasPressedThisFrame) Enter(0);
            if (keyboard.rKey.wasPressedThisFrame) ResetPuzzle();
        }

        /// <summary>在选中的格子里填数（0 = 清除）。界面按钮与键盘共用同一条入口。</summary>
        public void Enter(int value)
        {
            if (!IsOpen || rules == null) return;
            if (Solved) { SetFeedback("这一局已经通了。"); return; }
            if (selected < 0) { SetFeedback("先点一个空格。"); return; }
            if (!rules.Set(selected, value, out string reason))
            {
                SetFeedback(reason);
                Play(RejectSound, PuzzleAudio.Reject, .45f);
                return;
            }
            Play(WriteSound, PuzzleAudio.Click, .4f);
            Refresh();
            if (rules.IsSolved())
            {
                Complete();
                SetFeedback("行列都通了。");
                Play(SolvedSound, PuzzleAudio.Chime, .8f);
            }
            else SetFeedback("");
        }

        public void Select(int index)
        {
            if (index < 0 || index >= Sudoku4x4Rules.CellCount) return;
            selected = index;
            Refresh();
        }

        // ———— 界面 ————

        void Build()
        {
            var canvas = BVUi.CreateCanvas(transform, "SudokuHud", camera);
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.planeDistance = .12f;
            canvas.sortingOrder = 10;
            canvasRoot = canvas.gameObject;

            BVUi.Stretch(BVUi.Img(canvas.transform, "Background", null, BVUi.Hex("#201C19")).rectTransform);
            var root = BVUi.Node(canvas.transform, "Card");
            BVUi.Place(root, new Vector2(.5f, .5f), new Vector2(1920f, 1080f), Vector2.zero);
            var paperRect = BVUi.Node(root, "Newspaper");
            BVUi.Place(paperRect, new Vector2(.5f, .5f), new Vector2(764f, 1010f), Vector2.zero);
            var news = paperRect.gameObject.AddComponent<RawImage>();
            news.raycastTarget = false;
            news.texture = Resources.Load<Texture2D>("UI/Figma/Read/Newspaper");
            // 裁掉原图烘进的英文按钮，数字与操作由当前游戏数据和 Unity 控件绘制。
            news.uvRect = new Rect(34f / 1055f, 129f / 1491f, 986f / 1055f, 1305f / 1491f);
            if (news.texture == null) news.color = paper;

            var grid = BVUi.Node(paperRect, "Grid");
            BVUi.Place(grid, new Vector2(.5f, 1f), new Vector2(224f, 218f), new Vector2(-77f, -728f));
            var gridBack = BVUi.Img(grid, "GridBack", null, ink);
            BVUi.Stretch(gridBack.rectTransform, -1f, -1f, -1f, -1f);

            cells = new Button[Sudoku4x4Rules.CellCount];
            labels = new Text[Sudoku4x4Rules.CellCount];
            tiles = new Image[Sudoku4x4Rules.CellCount];
            for (int index = 0; index < Sudoku4x4Rules.CellCount; index++)
            {
                int captured = index;
                int row = index / Sudoku4x4Rules.Size, column = index % Sudoku4x4Rules.Size;
                var button = BVUi.Btn(grid, "Cell " + index, null, null, "", 42, ink, cellIdle);
                BVUi.Place((RectTransform)button.transform, new Vector2(.5f, .5f), new Vector2(55f, 53f),
                    new Vector2((column - 1.5f) * 56f, (1.5f - row) * 54.5f));
                button.onClick.AddListener(() => Select(captured));
                var label = button.GetComponentInChildren<Text>();
                label.fontSize = 34;
                cells[index] = button;
                labels[index] = label;
                tiles[index] = (Image)button.targetGraphic;
            }

            for (int value = 1; value <= Sudoku4x4Rules.Size; value++)
            {
                int captured = value;
                int index = value - 1;
                var key = Control(root, "Key " + value, value.ToString(), new Vector2(72f, 72f),
                    new Vector2(-740f + index % 2 * 125f, 60f - index / 2 * 124f));
                key.onClick.AddListener(() => Enter(captured));
            }
            var clear = Control(root, "Clear", "擦除", new Vector2(224f, 81f), new Vector2(673f, 106f));
            clear.onClick.AddListener(() => Enter(0));

            progress = BVUi.Txt(root, "Progress", "", 18, controlInk, TextAnchor.MiddleCenter);
            BVUi.Place(progress.rectTransform, new Vector2(.5f, .5f), new Vector2(400f, 28f), new Vector2(673f, -185f));
            feedback = BVUi.Txt(root, "Feedback", "", 20, controlInk, TextAnchor.MiddleCenter);
            BVUi.Place(feedback.rectTransform, new Vector2(.5f, .5f), new Vector2(400f, 50f), new Vector2(673f, -235f));

            var reset = Control(root, "Reset", "重置", new Vector2(224f, 81f), new Vector2(673f, 0f));
            reset.onClick.AddListener(ResetPuzzle);
            var submit = Control(root, "Submit", "提交", new Vector2(224f, 81f), new Vector2(673f, -106f));
            submit.onClick.AddListener(Submit);
            var close = Control(root, "Close", "Esc  返回", new Vector2(119f, 34f), new Vector2(857f, 489f));
            close.onClick.AddListener(Close);
        }

        Button Control(RectTransform root, string name, string text, Vector2 size, Vector2 position)
        {
            var button = BVUi.Btn(root, name, null, null, text, size.y > 40f ? 27 : 17, controlInk, keyFace);
            BVUi.Place((RectTransform)button.transform, new Vector2(.5f, .5f), size, position);
            BVUi.FrameLines((RectTransform)button.transform, BVUi.Hex("#8F7453"));
            return button;
        }

        void Refresh()
        {
            if (cells == null || rules == null) return;
            for (int index = 0; index < cells.Length; index++)
            {
                int value = rules[index];
                bool given = rules.IsGiven(index);
                labels[index].text = value == 0 ? "" : value.ToString();
                labels[index].color = given ? ink : pencil;
                labels[index].fontStyle = given ? FontStyle.Bold : FontStyle.Normal;
                tiles[index].color = index == selected ? cellSelected : given ? cellGiven : cellIdle;
            }
            if (progress != null)
                progress.text = $"已填 {rules.Filled} / {Sudoku4x4Rules.CellCount}" + (Solved ? "  ·  已解开" : "");
        }

        /// <summary>提交：分开报「空格」和「冲突」，无效提交有拒绝音，不把没填完说成填错。</summary>
        void Submit()
        {
            if (rules == null) return;
            if (rules.IsSolved())
            {
                SetFeedback("行列都通了。");
                return;
            }
            int empty = Sudoku4x4Rules.CellCount - rules.Filled;
            SetFeedback(empty > 0
                ? $"还有 {empty} 个空格，填完再提交。"
                : "数字有冲突：检查每一行、每一列和每个 2×2 宫。");
            Play(RejectSound, PuzzleAudio.Reject, .45f);
        }

        void SetFeedback(string value)
        {
            if (feedback != null) feedback.text = value ?? "";
        }

        void Play(AudioClip clip, AudioClip fallback, float volume)
        {
            if (Speaker == null) return;
            if (clip != null) Speaker.PlayOneShot(clip, volume);
            else PuzzleAudio.Play(Speaker, fallback, volume);
        }
    }
}
