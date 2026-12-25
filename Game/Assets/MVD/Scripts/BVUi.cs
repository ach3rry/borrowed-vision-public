using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>V6 界面图的 Sprite 槽（UI 重做，2026-11-24）。字段名 = 文件名（Assets/Art/UI/&lt;名&gt;.png）。
    /// 由编辑器针 P1UiWire 按名字填好存进场景——运行时不碰 AssetDatabase（工程惯例：运行时资产一律走序列化字段，
    /// 否则打包后 UnityEditor 不存在，构建直接失败）。图换了重跑针即可，代码不动。</summary>
    [Serializable]
    public sealed class BVUiSprites
    {
        public Sprite hud_crosshair, hud_crosshair_borrowed, hud_plate, prompt_bar;
        public Sprite dialogue_panel, name_tag;
        public Sprite slot_open, slot_locked, slot_selected;
        public Sprite journal_page, tab, tab_active, list_row;
        public Sprite slider_track, slider_knob, switch_off, switch_on;
        public Sprite deco_stamp, deco_tape, deco_clip, deco_redact;
        // 上一批（V1–V5）里直接可用的件
        public Sprite clue_card, menu_bg, settings_bg, icon_eye, icon_monocle, icon_keyhole, tape_label, btn_normal, btn_hover;

        /// <summary>缺图清单（给针和测试用：哪些槽还是空的）。</summary>
        public string Missing()
        {
            string missing = "";
            foreach (var field in GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                if (field.FieldType == typeof(Sprite) && field.GetValue(this) == null) missing += field.Name + " ";
            return missing.Trim();
        }
    }

    /// <summary>uGUI 控件工厂（UI 重做 V6，2026-11-24）。
    /// 所有界面由代码程序化搭建：不往场景里塞 prefab、不手改 YAML，与 SimpleTitleUI 同一做法。
    /// 纯运行时：不引用 UnityEditor。</summary>
    public static class BVUi
    {
        public const string ArtDir = "Assets/Art/UI/";

        public static Font Font() => MVDHUD.GetFont();
        public static Font BodyFont() => Resources.Load<Font>("Fonts/SourceHanSerifCN-Medium")
            ?? throw new InvalidOperationException("缺少思源宋体正文字体。");

        public static Font FigmaTitleFont()
        {
            var font = Resources.Load<Font>("Fonts/Huiwenmincho-improved");
            if (font == null)
                throw new System.InvalidOperationException("缺少汇文明朝体修正版字体。");
            return font;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> FigmaSprites = new();

        public static Sprite FigmaSprite(string path)
        {
            if (FigmaSprites.TryGetValue(path, out var sprite) && sprite != null) return sprite;
            var texture = Resources.Load<Texture2D>("UI/Figma/" + path);
            if (texture == null) return null;
            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), Vector2.one * .5f);
            FigmaSprites[path] = sprite;
            return sprite;
        }

        public static Image[] FrameLines(RectTransform root, Color color, float width = 1f)
        {
            var result = new Image[4];
            for (int edge = 0; edge < 4; edge++)
            {
                var line = Img(root, "Border " + edge, null, color);
                RectTransform rect = line.rectTransform;
                if (edge < 2)
                {
                    float y = edge;
                    rect.anchorMin = new Vector2(0f, y);
                    rect.anchorMax = new Vector2(1f, y);
                    rect.pivot = new Vector2(.5f, y);
                    rect.sizeDelta = new Vector2(0f, width);
                }
                else
                {
                    float x = edge - 2;
                    rect.anchorMin = new Vector2(x, 0f);
                    rect.anchorMax = new Vector2(x, 1f);
                    rect.pivot = new Vector2(x, .5f);
                    rect.sizeDelta = new Vector2(width, 0f);
                }
                rect.anchoredPosition = Vector2.zero;
                result[edge] = line;
            }
            return result;
        }

        // ———— 参考分辨率：全部界面按 1920×1080 设计，CanvasScaler 负责等比适配 ————
        public static Canvas CreateCanvas(Transform parent, string name, Camera worldCamera = null)
        {
            // uGUI 的点击/悬停靠 EventSystem；场景里没有就建一个（与 SimpleTitleUI 同款）。
            if (EventSystem.current == null)
            {
                var events = new GameObject("UIEventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<InputSystemUIInputModule>();
            }
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            if (worldCamera != null)
            {
                // Screen Space - Camera：随指定相机渲染——会进相机 RT，界面才能被自动化截图验收（IMGUI 做不到，经验录 #40）
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = worldCamera;
                canvas.planeDistance = .5f;
            }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            go.AddComponent<GraphicRaycaster>();
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        /// <summary>空节点（作容器/定位锚）。</summary>
        public static RectTransform Node(Transform parent, string name)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>图片。sprite 为 null 时退化为纯色块（fallback），保证缺图也能看出布局、不崩。</summary>
        public static Image Img(Transform parent, string name, Sprite sprite, Color fallback)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.raycastTarget = false;      // 默认不挡视线/点击；需要交互的由 Btn() 另开
            image.sprite = sprite;
            image.color = sprite != null ? Color.white : fallback;
            if (sprite != null) image.preserveAspect = true;
            return image;
        }

        /// <summary>使用随工程交付的中文字体。</summary>
        public static Text Txt(Transform parent, string name, string content, int size, Color color, TextAnchor align = TextAnchor.UpperLeft)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Font();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>按钮：图片底 + 文字。</summary>
        public static Button Btn(Transform parent, string name, Sprite normal, Sprite hover, string label, int size, Color textColor, Color fallback)
        {
            var image = Img(parent, name, normal, fallback);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (normal != null && hover != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState { highlightedSprite = hover, pressedSprite = hover };
            }
            else button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, .94f, .80f, 1f);
            colors.pressedColor = new Color(.84f, .78f, .66f, 1f);
            colors.disabledColor = new Color(.6f, .6f, .6f, .55f);
            button.colors = colors;
            var text = Txt(image.transform, "Label", label, size, textColor, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, 10, 4, 10, 4);
            return button;
        }

        /// <summary>铺满父节点（可留边距）。</summary>
        public static void Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>把 RectTransform 定到父节点某个锚点（0..1，y 向上），设定固定像素尺寸与偏移。pivot 居中。</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        /// <summary>按 Sprite 的真实宽高比，以指定高度定尺寸（宽度随比例），返回尺寸向量。</summary>
        public static Vector2 SizeForHeight(Sprite sprite, float height, float fallbackAspect = 4f)
        {
            float aspect = sprite != null && sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : fallbackAspect;
            return new Vector2(height * aspect, height);
        }

        /// <summary>按 Sprite 的真实宽高比，以指定宽度定尺寸。</summary>
        public static Vector2 SizeForWidth(Sprite sprite, float width, float fallbackAspect = 4f)
        {
            float aspect = sprite != null && sprite.rect.width > 0 ? sprite.rect.width / sprite.rect.height : fallbackAspect;
            return new Vector2(width, width / aspect);
        }

        /// <summary>把一张"四周有透明留白"的生图摆好，使它的【内容区】中心落在 anchor + offset 处、内容高度 = contentHeight。
        /// content = (x, y, w, h)：内容包围盒在图里的归一化位置（左下为原点，与 Rect 一致）。
        /// 做法：图整体缩放到"内容高 = 目标高"，再反向偏移，把内容中心推到目标点。
        /// 没有图（sprite 为 null）时退化为按 fallbackAspect 摆一个纯色块，内容区 = 整块。</summary>
        public static void PlaceContent(RectTransform rt, Vector2 anchor, Vector2 offset, float contentHeight, Vector4 content, Sprite sprite, float fallbackAspect)
        {
            float aspect = sprite != null && sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : fallbackAspect;
            var c = sprite != null ? content : new Vector4(0, 0, 1, 1);
            float canvasHeight = contentHeight / Mathf.Max(.01f, c.w);
            var canvasSize = new Vector2(canvasHeight * aspect, canvasHeight);
            // 内容中心相对画布中心的偏移（归一化 → 像素），取负把内容中心推回目标点
            var shift = new Vector2(-(c.x + c.z * .5f - .5f) * canvasSize.x, -(c.y + c.w * .5f - .5f) * canvasSize.y);
            Place(rt, anchor, canvasSize, offset + shift);
        }

        // ———— 六色宪法 ————
        public static readonly Color Coal = Hex("#14161A");       // 煤黑
        public static readonly Color Lead = Hex("#3D434B");       // 铅灰
        public static readonly Color Rust = Hex("#6E4A35");       // 铁锈褐
        public static readonly Color Parchment = Hex("#CFC4AE");  // 羊皮纸
        public static readonly Color Candle = Hex("#D9A441");     // 烛金（只给选中/焦点，配给制）
        public static readonly Color Arc = Hex("#7FD4D8");        // 电弧青（只给"正在借用的视角"）

        public static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var c);
            return c;
        }
    }
}
