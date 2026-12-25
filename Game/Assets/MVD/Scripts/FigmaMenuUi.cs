using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 主菜单、Esc 菜单和设置页共用的 Figma 界面零件。坐标都是 1920×1080 参考画布上的设计坐标，左上角为原点。
    /// 贴图取自 Resources/UI/Figma/Menu；文字、按键框、滑块都是 Unity 原生控件。
    /// </summary>
    internal static class FigmaMenuUi
    {
        internal static void FitSettings(RectTransform panel, float width, bool centered = false)
        {
            const float preferredLeft = 548f;
            const float margin = 46f;
            // 画布 rect 在 CanvasScaler 下可能一直报参考宽度 1920，真实可用宽度按像素/缩放算。
            var canvas = panel.GetComponentInParent<Canvas>();
            if (canvas != null)
                width = Mathf.Min(width, canvas.rootCanvas.pixelRect.width / Mathf.Max(.0001f, canvas.scaleFactor));
            // alongside 是标题页的构图：菜单列在左、面板跟在右边。游戏内没有菜单列，
            // 面板孤零零偏右看着就是歪的——调用方传 centered=true 让它居中。
            bool alongside = !centered && width >= 1440f;
            float left = alongside ? preferredLeft : margin;
            float usable = Mathf.Max(1f, width - left - margin);
            float scale = Mathf.Min(1f, usable / 1326f);
            panel.localScale = Vector3.one * scale;
            // 窄窗口（批处理默认 640×480 时画布只有 1440 单位宽）里，按设计坐标摆会顶出右缘，
            // 关闭键就落到屏幕外点不到了；贴着右缘收回来。
            float half = 663f * scale;
            float center = alongside ? left + half : width * .5f;
            center = Mathf.Min(center, width - margin - half);
            center = Mathf.Max(center, margin + half);
            panel.anchoredPosition = new Vector2(center - width * .5f, -1.5f);
        }
        internal static readonly Color Ink = BVUi.Hex("#1B1916");
        internal static readonly Color Cream = BVUi.Hex("#E2D5B8");
        internal static readonly Color Gold = BVUi.Hex("#C8AE82");
        internal static readonly Color Muted = BVUi.Hex("#AE9E83");
        static Sprite closeGlyph;

        /// <summary>按设计尺寸建一块板，锚在父节点正中。</summary>
        internal static RectTransform Board(Transform parent, string name, float width, float height)
        {
            var board = BVUi.Node(parent, name);
            BVUi.Place(board, new Vector2(.5f, .5f), new Vector2(width, height), Vector2.zero);
            return board;
        }

        internal static void At(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // Figma 19:569 MainMenu / 19:607 MenuButtons：400×64，x=29，首项 y=382，步距 75；
        // 最后一行退出游戏在原稿里固定在 y=787。主菜单和暂停菜单都调用同一个布局方法。
        internal const float MenuColumnX = 29f;
        internal const float MenuColumnTop = 382f;
        internal const float MenuColumnStep = 75f;
        internal const float MenuColumnWidth = 400f;
        internal const float MenuColumnHeight = 64f;
        internal const float MenuQuitTop = 787f;
        internal const int MenuColumnRows = 5;

        /// <summary>按原稿 MenuButtons 的位置摆放一列菜单项与底部退出项。</summary>
        internal static void LayoutMenuColumn(IReadOnlyList<FigmaMenuButton> column, FigmaMenuButton quit)
        {
            if (column == null || column.Count > MenuColumnRows)
                throw new ArgumentException("Figma 菜单列最多容纳 " + MenuColumnRows + " 项。", nameof(column));
            for (int i = 0; i < column.Count; i++)
            {
                if (column[i] == null) continue;
                At((RectTransform)column[i].transform, MenuColumnX, MenuColumnTop + MenuColumnStep * i,
                    MenuColumnWidth, MenuColumnHeight);
            }
            if (quit != null) At((RectTransform)quit.transform, MenuColumnX, MenuQuitTop, MenuColumnWidth, MenuColumnHeight);
        }

        internal static Image Art(Transform parent, string asset, float x, float y, float width, float height)
        {
            var sprite = BVUi.FigmaSprite("Menu/" + asset);
            if (!sprite) throw new InvalidOperationException("缺少 Figma 界面素材 Menu/" + asset);
            var image = BVUi.Img(parent, asset, sprite, Color.white);
            image.preserveAspect = false;
            At(image.rectTransform, x, y, width, height);
            return image;
        }

        internal static Image Block(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            var image = BVUi.Img(parent, name, null, color);
            At(image.rectTransform, x, y, width, height);
            return image;
        }

        internal static Text Label(Transform parent, string name, string value, int size, Color color, float x, float y,
            float width, float height, TextAnchor align = TextAnchor.MiddleLeft, bool titleFont = false)
        {
            var label = BVUi.Txt(parent, name, value, size, color, align);
            if (titleFont) label.font = BVUi.FigmaTitleFont();
            At(label.rectTransform, x, y, width, height);
            return label;
        }

        /// <summary>原稿文字带 5 像素的柔影；uGUI 的描边没有模糊，用几层淡影叠出相近的效果。</summary>
        internal static Text SoftShadow(Text label)
        {
            Shadow(label, new Vector2(0f, -2f), .5f);
            Shadow(label, new Vector2(-1f, -1f), .34f);
            Shadow(label, new Vector2(1f, -1f), .34f);
            Shadow(label, new Vector2(0f, -1f), .34f);
            return label;
        }

        static void Shadow(Text label, Vector2 distance, float alpha)
        {
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.067f, .059f, .051f, alpha);
            shadow.effectDistance = distance;
        }

        /// <summary>设置页的底板：八成不透明的墨色、四角花、标题、标题下的分隔线、右上角的关闭键。</summary>
        internal static void Panel(Transform root, string title, Action close)
        {
            Block(root, "Panel background", new Color(Ink.r, Ink.g, Ink.b, .8f), 6, 0, 1320, 884).raycastTarget = true;
            Art(root, "CornersWide", 3, 0, 1320, 884);
            Label(root, "Heading", title, 64, Cream, 56, 37, 1000, 70, TextAnchor.UpperLeft, true);
            Block(root, "Heading rule", BVUi.Hex("#42392D"), 56, 144, 1208, 1);
            if (close != null) Close(root, close);
        }

        /// <summary>关闭键：平时只有一枚叉，悬停和按下时出现方形底板（原稿 CloseButton 的三个状态）。</summary>
        internal static Button Close(Transform parent, Action close)
        {
            var face = Block(parent, "Close", Color.clear, 1212, 30, 78, 82);
            var button = face.gameObject.AddComponent<FigmaStateButton>();
            button.Configure(face, false);
            if (!closeGlyph)
            {
                var source = BVUi.FigmaSprite("Menu/Close").texture;
                // 原始导出图有不对称留白，取可见区域后按按钮中心摆放。
                var artScale = new Vector2(source.width / 312f, source.height / 328f);
                closeGlyph = Sprite.Create(source,
                    new Rect(50f * artScale.x, 170f * artScale.y, 108f * artScale.x, 108f * artScale.y),
                    Vector2.one * .5f);
            }
            var glyph = BVUi.Img(face.transform, "Close glyph", closeGlyph, Color.white);
            BVUi.Place(glyph.rectTransform, Vector2.one * .5f, new Vector2(27f, 27f), Vector2.zero);
            button.onClick.AddListener(() => close());
            return button;
        }

        /// <summary>左侧菜单面板（原稿 MenuPanel，458×1080）：近黑底板、纸纹、暗金边线、四角花。贴着画布左上角。</summary>
        internal static RectTransform MenuPanel(Transform parent, string name)
        {
            var panel = BVUi.Node(parent, name);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(56f, 0f);
            panel.sizeDelta = new Vector2(458f, 1080f);
            Block(panel, "Panel background", BVUi.Hex("#191612"), 0, 0, 458, 1080).raycastTarget = true;
            Art(panel, "Paper", 0, 0, 458, 1080);
            Art(panel, "Border", 0, 0, 458, 1080);
            Art(panel, "Corners", 0, 0, 458, 1080);
            return panel;
        }

        /// <summary>面板顶部的印记、英文副标题、标题和标题下的分隔线。文字块都对着面板中线（229）摆，和分隔线同一个中心。</summary>
        internal static void MenuHeading(Transform panel, string title)
        {
            const float panelWidth = 458f;
            Art(panel, "Mark", 35, 32, 60, 68);
            Label(panel, "Subtitle", "B O R R O W E D   V I S I O N", 16, BVUi.Hex("#CFC0A3"), (panelWidth - 391f) * .5f, 118, 391, 27,
                TextAnchor.MiddleCenter);
            Label(panel, "Title", title, 78, BVUi.Hex("#EBDDBD"), (panelWidth - 398f) * .5f, 164, 398, 100, TextAnchor.MiddleCenter, true);
            Art(panel, "Divider", 54, 306, 350, 20);
        }

        internal static void MenuFooter(Transform panel)
        {
            Art(panel, "Divider", 54, 967, 350, 20).color = new Color(1f, 1f, 1f, .72f);   // 页脚分隔线略淡
            Label(panel, "Control hints", "↑ ↓  选择      Enter  确认", 15, BVUi.Hex("#A99A80"), 49, 1002, 360, 23,
                TextAnchor.MiddleCenter);
        }

        internal static FigmaMenuButton MenuButton(Transform parent, string name, string caption, float x, float y, Action click,
            float width = 400f, float height = 64f)
        {
            var face = BVUi.Img(parent, name, null, Color.clear);
            face.raycastTarget = true;
            At(face.rectTransform, x, y, width, height);
            var button = face.gameObject.AddComponent<FigmaMenuButton>();
            button.Build(caption, width, height, click);
            return button;
        }

        /// <summary>按键框（原稿 Keycap）：深底、铜线边、居中键名，高 34。宽度随键名，不窄于 42；传了 exactWidth 就用它。返回实际宽度。</summary>
        internal static float Keycap(Transform parent, string key, float x, float y, float exactWidth = 0f)
        {
            var box = BVUi.Node(parent, "Key " + key);
            BVUi.Stretch(BVUi.Img(box, "Face", null, BVUi.Hex("#211D18")).rectTransform);
            BVUi.FrameLines(box, BVUi.Hex("#9C835C"), 1f);
            var label = BVUi.Txt(box, "Name", key, 15, Cream, TextAnchor.MiddleCenter);
            float width = exactWidth > 0f ? exactWidth : Mathf.Max(42f, label.preferredWidth + 44f);
            At(box, x, y, width, 34f);
            At(label.rectTransform, 0, 5, width, 23);
            return width;
        }

        /// <summary>透明点击区里放一枚小图（选项左右两侧的箭头）。</summary>
        internal static Button ArrowButton(Transform parent, string name, string asset, float x, float y, Action click)
        {
            var hit = Block(parent, name, Color.clear, x, y, 36, 36);
            hit.raycastTarget = true;
            Art(hit.transform, asset, 14, 11, 7, 14);
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.onClick.AddListener(() => click());
            return button;
        }
    }
}
