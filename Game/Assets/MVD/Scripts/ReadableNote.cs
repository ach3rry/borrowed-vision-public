using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 可读物件（#78）：报纸、册页、便条。给一段 2D 纸面和可滚动正文，不重造阅读系统。
    /// ContentId 与道具/笔记系统共用（#8 可直接按 id 取同一份文案），本组件只负责「举起—读—放下」。
    /// 契约与谜题一致：Interact → OnUse → 装配层 Open；关闭回原模式；OnRead 每次读档周期只发一次。
    /// </summary>
    public sealed class ReadableNote : MonoBehaviour, IInteractable
    {
        public string ContentId = "note.newspaper";
        public string Title = "旧报纸";
        [TextArea(4, 20)] public string Body = "（正文槽位：正式文本由策划提供，此处不写死内容。）";
        public string PromptText = "读一读";
        public Camera View;
        public float TextSize = 24f;

        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnRead = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();

        public string Prompt => PromptText;
        public bool IsOpen => canvas != null;
        public bool HasBeenRead { get; private set; }

        Canvas canvas;
        RectTransform content;
        RectTransform viewport;
        float scroll;
        float openedAt;
        const float LineHeight = 34f;

        public void Interact() => OnUse.Invoke();

        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || IsOpen) return false;
            View = view != null ? view : (View != null ? View : Camera.main);
            if (View == null) return false;
            Build();
            scroll = 0f;
            openedAt = Time.unscaledTime;
            ApplyScroll();
            if (!HasBeenRead)
            {
                HasBeenRead = true;
                OnRead.Invoke();
            }
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            Destroy(canvas.gameObject);
            canvas = null;
            content = null;
            viewport = null;
            OnClosed.Invoke();
        }

        /// <summary>读档：恢复「已读过」，打开时不再发 OnRead（奖励不重复发放）。</summary>
        public void RestoreRead(bool read) => HasBeenRead = read;

        void Update()
        {
            if (!IsOpen) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame && Time.unscaledTime - openedAt > .25f)
                { Close(); return; }
                if (keyboard.downArrowKey.isPressed || keyboard.pageDownKey.isPressed) ScrollBy(-LineHeight * 8f * Time.unscaledDeltaTime * 6f);
                if (keyboard.upArrowKey.isPressed || keyboard.pageUpKey.isPressed) ScrollBy(LineHeight * 8f * Time.unscaledDeltaTime * 6f);
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .01f) ScrollBy(wheel * .08f);
            }
            ApplyScroll();
        }

        void ScrollBy(float amount)
        {
            scroll = Mathf.Clamp(scroll + amount, 0f, MaxScroll());
            ApplyScroll();
        }

        float MaxScroll()
        {
            if (content == null || viewport == null) return 0f;
            return Mathf.Max(0f, content.sizeDelta.y - viewport.rect.height);
        }

        void ApplyScroll()
        {
            if (content == null) return;
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(scroll, 0f, MaxScroll()));
        }

        void Build()
        {
            canvas = BVUi.CreateCanvas(null, "ReadableNoteUI", View);
            canvas.sortingOrder = 35;
            var backdrop = BVUi.Img(canvas.transform, "Backdrop", null, new Color(.02f, .025f, .03f, .74f));
            BVUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            var paper = BVUi.Img(canvas.transform, "Paper", null, new Color(.79f, .75f, .65f, .98f));
            BVUi.Place(paper.rectTransform, new Vector2(.5f, .5f), new Vector2(880, 940), Vector2.zero);

            var title = BVUi.Txt(paper.transform, "Title", Title, 34, new Color(.16f, .15f, .13f), TextAnchor.UpperLeft);
            BVUi.Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(760, 46), new Vector2(0, -58));

            var rule = BVUi.Img(paper.transform, "Rule", null, new Color(.30f, .27f, .23f, 1f));
            BVUi.Place(rule.rectTransform, new Vector2(.5f, 1f), new Vector2(760, 2), new Vector2(0, -96));

            var mask = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport = (RectTransform)mask.transform;
            viewport.SetParent(paper.transform, false);
            BVUi.Place(viewport, new Vector2(.5f, .5f), new Vector2(760, 700), new Vector2(0, -16));

            content = BVUi.Node(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            var body = BVUi.Txt(content, "Body", Body, Mathf.RoundToInt(TextSize), new Color(.17f, .16f, .14f), TextAnchor.UpperLeft);
            BVUi.Stretch(body.rectTransform);
            body.verticalOverflow = VerticalWrapMode.Overflow;
            Canvas.ForceUpdateCanvases();
            float height = Mathf.Max(viewport.rect.height, body.preferredHeight + 8f);
            content.sizeDelta = new Vector2(0f, height);

            var hint = BVUi.Txt(paper.transform, "Hint", "滚轮/↑↓ 阅读 · E 或 ESC 收起 · ContentId " + ContentId, 15,
                new Color(.33f, .31f, .27f), TextAnchor.MiddleCenter);
            BVUi.Place(hint.rectTransform, new Vector2(.5f, 0f), new Vector2(760, 26), new Vector2(0, 26));
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
        }
    }
}
