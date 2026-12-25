using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 一列 Figma 菜单项的键盘操作：↑↓ 在可用项之间移动当前项，Enter 触发当前项，鼠标悬停同样会移动当前项。
    /// 挂在菜单面板上，面板收起时随之停用。
    /// </summary>
    public sealed class FigmaMenuKeys : MonoBehaviour
    {
        public bool Blocked { get; set; }

        FigmaMenuButton[] items = Array.Empty<FigmaMenuButton>();
        int chosen = -1;

        /// <summary>菜单打开后调用：收集当前可见的菜单项，默认选第一项。</summary>
        public void Bind()
        {
            foreach (var item in items) item.Pointed -= Hover;
            items = GetComponentsInChildren<FigmaMenuButton>(false);
            foreach (var item in items) item.Pointed += Hover;
            // 按原稿的选中态选第一项可用的菜单项：无档时「继续游戏」固定禁用，
            // 默认就落到「开始新游戏」；有正式档时「继续游戏」可用，默认选中它。
            Choose(Array.FindIndex(items, item => item.IsInteractable()));
        }

        void Hover(FigmaMenuButton item) => Choose(Array.IndexOf(items, item));

        void Choose(int index)
        {
            chosen = index;
            for (int i = 0; i < items.Length; i++) items[i].Choose(i == chosen);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (Blocked || keyboard == null || items.Length == 0) return;
            bool up = keyboard.upArrowKey.wasPressedThisFrame;
            bool down = keyboard.downArrowKey.wasPressedThisFrame;
            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (up != down) Step(down ? 1 : -1);
            else if (enter && chosen >= 0 && items[chosen].IsInteractable()) items[chosen].onClick.Invoke();
        }

        void Step(int direction)
        {
            for (int hop = 1; hop <= items.Length; hop++)
            {
                int index = (int)Mathf.Repeat(chosen + direction * hop, items.Length);
                if (!items[index].IsInteractable()) continue;
                Choose(index);
                return;
            }
        }
    }
}
