using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// Figma 菜单项（MenuButton/V2，400×64）。四态取自原稿：默认只有字和箭头；悬停是七成的赤墨笔刷加空心菱形；
    /// 选中是满笔墨刷；不可用是灰字和半透明箭头。鼠标悬停和 ↑↓ 都会移动当前项，Enter 触发它；
    /// 空格不触发，所以暂停时按跳转键不会误点菜单。
    /// </summary>
    public sealed class FigmaMenuButton : Button
    {
        static readonly Color Rest = BVUi.Hex("#CFC0A3");
        static readonly Color Lit = BVUi.Hex("#EBDDBD");
        static readonly Color Off = BVUi.Hex("#A99A80");

        public Text Caption { get; private set; }
        public Image Arrow { get; private set; }
        /// <summary>可见的笔触层。根 Image 始终保持透明，只当命中区，避免 alpha 被状态切换吃掉。</summary>
        public Image Stroke { get; private set; }
        public bool Chosen { get; private set; }
        public event Action<FigmaMenuButton> Pointed;

        Image face;
        Sprite hoverArt, chosenArt;

        internal void Build(string text, float width, float height, Action click)
        {
            hoverArt = BVUi.FigmaSprite("Menu/MenuHover");
            chosenArt = BVUi.FigmaSprite("Menu/MenuSelected");
            if (!hoverArt || !chosenArt) throw new InvalidOperationException("缺少 Figma 菜单按钮素材。");
            face = GetComponent<Image>();
            targetGraphic = face;
            transition = Transition.None;
            navigation = new Navigation { mode = Navigation.Mode.None };
            Stroke = BVUi.Img(transform, "Stroke", null, Color.clear);
            Stroke.raycastTarget = false;
            BVUi.Stretch(Stroke.rectTransform);
            Stroke.enabled = false;
            float top = (height - 64f) * .5f;
            Arrow = FigmaMenuUi.Art(transform, "Arrow", width - 46f, top + 20f, 20f, 24f);
            Caption = FigmaMenuUi.Label(transform, "Label", text, 26, Rest, 70f, top + 14f, width - 124f, 36f);
            if (click != null) onClick.AddListener(() => click());
            DoStateTransition(currentSelectionState, true);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            Pointed?.Invoke(this);
        }

        // 事件系统自带的「提交」不接：它把空格也算进去，而这里只认 FigmaMenuKeys 读到的 Enter。
        public override void OnSubmit(BaseEventData eventData) { }

        public void Choose(bool value)
        {
            if (Chosen == value) return;
            Chosen = value;
            DoStateTransition(currentSelectionState, true);
        }

        public void SetCaption(string value) => Caption.text = value;

        public void ShowArrow(bool shown) => Arrow.gameObject.SetActive(shown);

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (Caption == null || Arrow == null) return;
            bool usable = IsInteractable();
            bool pressed = state == SelectionState.Pressed || state == SelectionState.Selected;
            // 优先级：禁用 > 按下 > 当前选中 > 悬停 > 默认。鼠标悬停会立刻把「当前项」移过来，
            // 所以非当前项即使还残留 Highlighted（批处理里没有 PointerExit）也不能再画笔触。
            Sprite art = usable && (pressed || Chosen) ? chosenArt : null;
            if (Stroke != null)
            {
                Stroke.sprite = art;
                Stroke.enabled = art != null;
                Stroke.color = art != null ? Color.white : Color.clear;
            }
            Caption.color = !usable ? Off : pressed || Chosen ? Lit : Rest;
            Arrow.color = new Color(1f, 1f, 1f, usable ? 1f : .45f);
        }
    }
}
