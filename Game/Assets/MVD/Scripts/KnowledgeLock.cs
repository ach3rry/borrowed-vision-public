using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 约伯知识锁（#78）：三选一，只认 optionId。规则在 <see cref="KnowledgeLockRules"/>。
    /// 不要求先读任何文本，也不在选项上标「已读/未读」——#78 明确允许玩家凭已有知识直接作答。
    /// 契约与 #85 谜题一致：Interact → OnUse → 装配层 Open；ESC/装配层 Close；RestoreSolved 不重发奖励。
    /// </summary>
    public sealed class KnowledgeLock : MonoBehaviour, IInteractable
    {
        public string PuzzleId = "lock.job";
        [Tooltip("题面占位；正式文案由策划给，不在这里写死。")]
        public string Question = "石板书页上留着三个名字。翻到对的那一页。";
        public string[] OptionIds = { "job.a", "job.b", "job.c" };
        public string[] OptionLabels = { "册页一", "册页二", "册页三" };
        public string CorrectOptionId = "job.b";

        public string PromptText = "翻开石板书页";
        public Camera View;

        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnSolved = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();

        public string Prompt => PromptText;
        public bool IsOpen => canvas != null;
        public bool Solved => rules != null && rules.Solved;
        /// <summary>规则按配置惰性建立：Prefab 上的选项表在 Awake 之后才由装配层覆盖也能生效。</summary>
        public KnowledgeLockRules Rules
        {
            get
            {
                if (rules == null) rules = new KnowledgeLockRules(OptionIds, OptionLabels, CorrectOptionId);
                return rules;
            }
        }
        KnowledgeLockRules rules;
        public string Feedback { get; private set; } = "";

        Canvas canvas;
        UnityEngine.UI.Text status;
        readonly System.Collections.Generic.List<UnityEngine.UI.Button> buttons = new System.Collections.Generic.List<UnityEngine.UI.Button>();
        float openedAt;

        // 按钮底色：BVUi.Btn 的 fallback 就是这个色，Refresh 只能用同一个值，不能刷成白色（会变成白底白字）。
        static readonly Color IdleTint = new Color(.11f, .12f, .13f, 1f);
        static readonly Color ChosenTint = new Color(.58f, .47f, .28f, 1f);

        void Awake() { }   // 规则惰性建立，见 Rules

        public void Interact() => OnUse.Invoke();

        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || IsOpen) return false;
            View = view != null ? view : (View != null ? View : Camera.main);
            if (View == null) return false;
            _ = Rules;
            Build();
            openedAt = Time.unscaledTime;
            Feedback = Solved ? "封印已经松开。" : "";
            Refresh();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            Destroy(canvas.gameObject);
            canvas = null;
            status = null;
            buttons.Clear();
            OnClosed.Invoke();
        }

        /// <summary>读档：只置状态，不发 OnSolved。</summary>
        public void RestoreSolved(bool solved, string chosenId = null)
        {
            _ = Rules;
            Rules.RestoreSolved(solved, chosenId);
            if (IsOpen) Refresh();
        }

        /// <summary>UnityEvent&lt;bool&gt; 能绑的入口：可选参数的方法在 Inspector 下拉里选不到（#90 桥接用）。</summary>
        public void RestoreSolved(bool solved) => RestoreSolved(solved, null);

        /// <summary>选第 index 个选项。未知/重复/已解开返回 false；答对只发一次 OnSolved。</summary>
        public bool Choose(int index)
        {
            if (!IsOpen || index < 0 || index >= Rules.Count) return false;
            if (!Rules.ChooseAt(index)) return false;
            if (Rules.Solved)
            {
                Feedback = "书页合上了。";
                OnSolved.Invoke();
            }
            else Feedback = "翻过去没有反应。";
            Refresh();
            return true;
        }

        void Update()
        {
            if (!IsOpen) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame && Time.unscaledTime - openedAt > .25f)
            { Close(); return; }
            if (Solved) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Choose(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Choose(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Choose(2);
        }

        void Build()
        {
            canvas = BVUi.CreateCanvas(null, "KnowledgeLockUI", View);
            canvas.sortingOrder = 40;
            var backdrop = BVUi.Img(canvas.transform, "Backdrop", null, new Color(.02f, .025f, .03f, .78f));
            BVUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            var panel = BVUi.Img(canvas.transform, "Panel", null, new Color(.055f, .062f, .070f, .98f));
            BVUi.Place(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(760, 620), Vector2.zero);

            var title = BVUi.Txt(panel.transform, "Title", "石板书页", 32, BVUi.Parchment, TextAnchor.MiddleCenter);
            BVUi.Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(660, 40), new Vector2(0, -48));
            var question = BVUi.Txt(panel.transform, "Question", Question, 22, new Color(.80f, .79f, .73f), TextAnchor.MiddleCenter);
            BVUi.Place(question.rectTransform, new Vector2(.5f, 1f), new Vector2(640, 70), new Vector2(0, -112));

            for (int i = 0; i < Rules.Count; i++)
            {
                int index = i;
                var button = BVUi.Btn(panel.transform, "Option_" + i, null, null,
                    (i + 1) + "    " + Rules.LabelAt(i), 24, BVUi.Parchment, IdleTint);
                BVUi.Place((RectTransform)button.transform, new Vector2(.5f, 1f), new Vector2(600, 64),
                    new Vector2(0, -210 - i * 82));
                button.onClick.AddListener(() => Choose(index));
                buttons.Add(button);
            }

            status = BVUi.Txt(panel.transform, "Status", "", 20, new Color(.80f, .75f, .60f), TextAnchor.MiddleCenter);
            BVUi.Place(status.rectTransform, new Vector2(.5f, 0f), new Vector2(640, 30), new Vector2(0, 78));
            var footer = BVUi.Txt(panel.transform, "Footer", "PuzzleId · " + PuzzleId + "    ·    ESC 收起", 14,
                new Color(.45f, .48f, .46f), TextAnchor.MiddleCenter);
            BVUi.Place(footer.rectTransform, new Vector2(.5f, 0f), new Vector2(640, 24), new Vector2(0, 40));
        }

        void Refresh()
        {
            if (status == null) return;
            status.text = !string.IsNullOrEmpty(Feedback) ? Feedback
                : Solved ? "封印已经松开。" : "1–3 或点击作答";
            for (int i = 0; i < buttons.Count && i < Rules.Count; i++)
            {
                bool chosen = Rules.ChosenId == Rules.IdAt(i);
                var image = buttons[i].targetGraphic as UnityEngine.UI.Image;
                if (image != null) image.color = chosen ? ChosenTint : IdleTint;
            }
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
        }
    }
}
