using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class FigmaStateButton : Button
    {
        [SerializeField] Image[] border;
        [SerializeField] bool slot;
        bool chosen;
        bool keyboardFocus;
        public bool IsKeyboardFocused => keyboardFocus;

        public void Configure(Image face, bool inventorySlot)
        {
            targetGraphic = face;
            face.raycastTarget = true;
            transition = Transition.None;
            slot = inventorySlot;
            border = BVUi.FrameLines(face.rectTransform, Color.clear, slot ? 1.15f : 1f);
            DoStateTransition(currentSelectionState, true);
        }

        public void SetChosen(bool value)
        {
            chosen = value;
            DoStateTransition(currentSelectionState, true);
        }

        /// <summary>对话选项的键盘焦点：只影响非 slot 按钮，不改变背包里的 chosen 语义。</summary>
        public void SetKeyboardFocus(bool value)
        {
            if (slot || keyboardFocus == value) return;
            keyboardFocus = value;
            DoStateTransition(currentSelectionState, true);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            if (targetGraphic == null || border == null) return;
            bool focused = state == SelectionState.Highlighted || (!slot && keyboardFocus);
            bool pressed = state == SelectionState.Pressed;
            bool selected = state == SelectionState.Selected;
            var copper = BVUi.Hex("#9C835C");
            var brass = BVUi.Hex("#8F7453");
            Color edge;
            Color fill;
            if (slot)
            {
                edge = chosen || pressed ? BVUi.Hex("#C8AE82") : focused || selected ? copper : brass;
                fill = chosen || pressed ? BVUi.Hex("#C8AE8211") : Color.clear;
            }
            else
            {
                edge = pressed || selected ? copper : focused ? BVUi.Hex("#9C835CD1") : Color.clear;
                fill = pressed ? BVUi.Hex("#1B1916B0") : selected ? BVUi.Hex("#1B19168F") :
                    focused ? BVUi.Hex("#1B191673") : Color.clear;
            }
            targetGraphic.color = fill;
            foreach (var line in border)
                if (line != null) line.color = edge;
        }
    }
}
