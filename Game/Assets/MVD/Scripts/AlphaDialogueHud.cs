using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 对话与过场的界面层（#8）。清冷克制：墨色半透明的底、一道细铜线、衬线字、留白；
    /// 不用整块面板压画面，也不做羊皮纸。挂在玩家相机上渲染，所以自动截图里看得到。
    /// 只负责显示，输入与节奏在 <see cref="AlphaDialogueRunner"/>，章节推进在剧情导演。
    /// </summary>
    public sealed class AlphaDialogueHud
    {
        // 墨、字、次要字、旧铜、冷青：全局只用这五个颜色，铜色只给名字与焦点。
        public static readonly Color Ink = new Color(.106f, .098f, .086f, .70f);
        public static readonly Color Paper = new Color(.886f, .835f, .722f);
        public static readonly Color Muted = new Color(.604f, .635f, .624f);
        public static readonly Color Copper = new Color(.612f, .514f, .361f);
        public static readonly Color Chill = new Color(.624f, .702f, .714f);

        readonly Canvas canvas;
        readonly GameObject box, card, cinema, choiceRoot;
        readonly UnityEngine.UI.Text nameText, bodyText, hint, cardTitle, cardBody, cardHint;
        readonly Image accent;
        readonly Image fade;
        readonly GameObject choiceTemplate;
        readonly GameObject continueRoot;
        readonly UnityEngine.UI.Text continueLabel;
        readonly FigmaStateButton continueButton;
        readonly CanvasGroup choiceGroup;
        readonly List<ChoiceRow> choiceRows = new List<ChoiceRow>();
        int choiceFocus = -1;
        readonly GameObject page;
        readonly CanvasGroup pageGroup;
        readonly UnityEngine.UI.Text pageText;
        Texture2D pageGrain;
        Sprite pageGrainSprite;
        static Sprite chevron;
        AlphaStoryPage pendingPage;
        bool pageSpaced;
        int pageTurns;
        float pageAlpha, pageAlphaTarget;
        float boxHeight = 200f;

        string body, cardText;
        float pulse;
        AlphaLineStyle style;
        internal EndingIllustration Ending { get; private set; }

        internal void ShowEnding(AlphaDialogueLine line, int index, Action advance, Action skip)
        {
            Ending ??= new EndingIllustration(canvas.transform, Chevron(), advance, skip);
            Ending.Present(index);
            body = line.Text;
        }

        public AlphaDialogueHud(Camera view, Transform parent)
        {
            canvas = BVUi.CreateCanvas(parent, "AlphaDialogueHud", view);
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (view != null) canvas.planeDistance = .12f;
            canvas.sortingOrder = 30;

            // 对话正文保留实时场景背景和原有逐字显示。
            box = BVUi.Node(canvas.transform, "Box").gameObject;
            var boxRect = (RectTransform)box.transform;
            BVUi.Place(boxRect, new Vector2(.5f, 0f), new Vector2(1600f, 200f), new Vector2(0f, 158f));
            var back = BVUi.Img(boxRect, "Back", null, Ink);
            BVUi.Stretch(back.rectTransform);
            accent = BVUi.Img(boxRect, "Accent", null, new Color(Copper.r, Copper.g, Copper.b, .9f));
            BVUi.Place(accent.rectTransform, new Vector2(0f, .5f), new Vector2(3f, 160f), new Vector2(24f, 0f));
            nameText = BVUi.Txt(boxRect, "Name", "", 28, Copper, TextAnchor.UpperLeft);
            nameText.font = BVUi.FigmaTitleFont();
            BVUi.Stretch(nameText.rectTransform, 32f, 32f, 32f, 132f);
            bodyText = BVUi.Txt(boxRect, "Body", "", 26, Paper, TextAnchor.UpperLeft);
            bodyText.font = BVUi.BodyFont();
            bodyText.lineSpacing = 1.5f;
            BVUi.Stretch(bodyText.rectTransform, 32f, 76f, 218f, 12f);
            hint = BVUi.Txt(boxRect, "Hint", "", 16, Muted, TextAnchor.LowerRight);
            BVUi.Stretch(hint.rectTransform, 800f, 155f, 32f, 22f);

            // 旁白卡只显示日期和正文。
            card = BVUi.Node(canvas.transform, "Card").gameObject;
            var cardRect = (RectTransform)card.transform;
            BVUi.Stretch(cardRect);
            var veil = BVUi.Img(cardRect, "Veil", null, new Color(.02f, .027f, .031f, .94f));
            BVUi.Stretch(veil.rectTransform);
            cardTitle = BVUi.Txt(canvas.transform, "CardTitle", "", 20, Copper, TextAnchor.MiddleCenter);
            BVUi.Place(cardTitle.rectTransform, new Vector2(.5f, .5f), new Vector2(900f, 40f), new Vector2(0f, 152f));
            cardBody = BVUi.Txt(cardRect, "Body", "", 31, Paper, TextAnchor.MiddleCenter);
            cardBody.font = BVUi.BodyFont();
            cardBody.lineSpacing = 1.7f;
            BVUi.Place(cardBody.rectTransform, new Vector2(.5f, .5f), new Vector2(1040f, 340f), new Vector2(0f, 8f));
            cardHint = BVUi.Txt(cardRect, "Hint", "E 继续    ·    Esc 跳过", 16, Muted, TextAnchor.MiddleCenter);
            BVUi.Place(cardHint.rectTransform, new Vector2(.5f, 0f), new Vector2(600f, 28f), new Vector2(0f, 150f));

            // —— 神明揭示：上下黑边加一层很淡的冷色 ——
            cinema = BVUi.Node(canvas.transform, "Cinema").gameObject;
            var cinemaRect = (RectTransform)cinema.transform;
            BVUi.Stretch(cinemaRect);
            var chill = BVUi.Img(cinemaRect, "Chill", null, new Color(.23f, .34f, .38f, .15f));
            BVUi.Stretch(chill.rectTransform);
            var top = BVUi.Img(cinemaRect, "BarTop", null, new Color(.01f, .012f, .014f, .95f));
            BVUi.Place(top.rectTransform, new Vector2(.5f, 1f), new Vector2(1920f, 72f), new Vector2(0f, -36f));
            var bottom = BVUi.Img(cinemaRect, "BarBottom", null, new Color(.01f, .012f, .014f, .95f));
            BVUi.Place(bottom.rectTransform, new Vector2(.5f, 0f), new Vector2(1920f, 72f), new Vector2(0f, 36f));

            // —— 选项：一列左对齐的文字行，悬停变铜色 ——
            choiceRoot = BVUi.Node(canvas.transform, "Choices").gameObject;
            BVUi.Stretch((RectTransform)choiceRoot.transform);
            choiceGroup = choiceRoot.AddComponent<CanvasGroup>();
            var choiceFace = BVUi.Img(choiceRoot.transform, "Choice", null, Color.clear);
            var choiceButton = choiceFace.gameObject.AddComponent<FigmaStateButton>();
            choiceButton.Configure(choiceFace, false);
            choiceTemplate = choiceButton.gameObject;
            var templateText = BVUi.Txt(choiceTemplate.transform, "Text", "", 24, Paper, TextAnchor.UpperLeft);
            templateText.font = BVUi.BodyFont();
            BVUi.Stretch(templateText.rectTransform, 36f, 0f, 12f, 0f);
            // Figma ChoiceText 24/36（432 宽）。Unity 字体自带行高与 36 不同，按实际量出的行距补差。
            var choiceSettings = templateText.GetGenerationSettings(new Vector2(432f, 10000f));
            choiceSettings.scaleFactor = 1f;
            float advance = templateText.cachedTextGeneratorForLayout.GetPreferredHeight("国\n国", choiceSettings) -
                            templateText.cachedTextGeneratorForLayout.GetPreferredHeight("国", choiceSettings);
            if (advance > 0f) templateText.lineSpacing += (36f - advance) / 24f;
            var marker = BVUi.Txt(choiceTemplate.transform, "Marker", "◇", 16, Copper, TextAnchor.MiddleCenter);
            BVUi.Place(marker.rectTransform, new Vector2(0f, .5f), new Vector2(16f, 16f), new Vector2(18f, 0f));
            var choiceShadow = templateText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            choiceShadow.effectColor = new Color(0f, 0f, 0f, .7f);
            choiceShadow.effectDistance = new Vector2(1f, -1f);
            choiceTemplate.SetActive(false);

            // 独立于剧情选项的「继续」控件：较低字重、较小字号，仅在此节点明确允许退出时出现。
            var continueFace = BVUi.Img(choiceRoot.transform, "Continue", null, Color.clear);
            continueRoot = continueFace.gameObject;
            continueButton = continueRoot.AddComponent<FigmaStateButton>();
            continueButton.Configure(continueFace, false);
            continueLabel = BVUi.Txt(continueRoot.transform, "Label", "继续", 20,
                new Color(Muted.r, Muted.g, Muted.b, .78f), TextAnchor.MiddleLeft);
            BVUi.Stretch(continueLabel.rectTransform, 14f, 0f, 48f, 0f);
            var continueKey = BVUi.Txt(continueRoot.transform, "Key", "Esc", 13,
                new Color(Muted.r, Muted.g, Muted.b, .62f), TextAnchor.MiddleRight);
            BVUi.Stretch(continueKey.rectTransform, 0f, 1f, 12f, 0f);
            continueRoot.SetActive(false);

            fade = BVUi.Img(canvas.transform, "Fade", null, Color.black);
            BVUi.Stretch(fade.rectTransform);
            fade.color = Color.clear;

            // —— 全屏故事页：深色纸面、上下各一道细线、居中的一段大字、右下角的翻页箭头 ——
            page = BVUi.Node(canvas.transform, "Page").gameObject;
            pageGroup = page.AddComponent<CanvasGroup>();
            var pageRect = (RectTransform)page.transform;
            BVUi.Stretch(pageRect);
            var sheet = BVUi.Img(pageRect, "Sheet", null, BVUi.Hex("#211C18"));
            BVUi.Stretch(sheet.rectTransform);
            sheet.raycastTarget = true;
            var turn = sheet.gameObject.AddComponent<Button>();
            turn.transition = Selectable.Transition.None;
            turn.onClick.AddListener(TurnFromClick);
            pageGrain = Grain();
            pageGrainSprite = Sprite.Create(pageGrain, new Rect(0f, 0f, pageGrain.width, pageGrain.height), Vector2.one * .5f, 100f);
            var grain = BVUi.Img(pageRect, "Grain", pageGrainSprite, Color.white);
            grain.type = Image.Type.Tiled;
            grain.color = new Color(1f, 1f, 1f, .76f);
            BVUi.Stretch(grain.rectTransform);
            foreach (bool upper in new[] { true, false })
            {
                var rule = BVUi.Img(pageRect, upper ? "Upper rule" : "Lower rule", null, BVUi.Hex("#745B40"));
                var ruleRect = rule.rectTransform;
                ruleRect.anchorMin = new Vector2(0f, upper ? 1f : 0f);
                ruleRect.anchorMax = new Vector2(1f, upper ? 1f : 0f);
                ruleRect.pivot = new Vector2(.5f, upper ? 1f : 0f);
                ruleRect.sizeDelta = new Vector2(-128f, 1f);
                ruleRect.anchoredPosition = new Vector2(0f, upper ? -52f : 52f);
            }
            pageText = BVUi.Txt(pageRect, "Text", "", 96, BVUi.Hex("#E8D9BB"), TextAnchor.UpperCenter);
            pageText.font = BVUi.FigmaTitleFont();
            var textRect = pageText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(1f, 1f);
            textRect.pivot = new Vector2(.5f, 1f);
            var next = BVUi.Img(pageRect, "Next", null, Color.clear);
            next.raycastTarget = true;
            BVUi.Place(next.rectTransform, new Vector2(1f, 0f), new Vector2(72f, 62f), new Vector2(-107f, 178f));
            var arrow = BVUi.Img(next.transform, "Arrow", Chevron(), BVUi.Hex("#B39770"));
            BVUi.Place(arrow.rectTransform, new Vector2(.5f, .5f), new Vector2(28f, 14f), Vector2.zero);
            var button = next.gameObject.AddComponent<Button>();
            button.targetGraphic = arrow;
            var states = button.colors;
            states.normalColor = BVUi.Hex("#B39770");
            states.highlightedColor = BVUi.Hex("#E4C69A");
            states.selectedColor = states.normalColor;
            states.pressedColor = BVUi.Hex("#9D7954");
            states.fadeDuration = .12f;
            button.colors = states;
            button.onClick.AddListener(TurnFromClick);
            page.SetActive(false);

            Hide();
        }

        void TurnFromClick() => RequestPageTurn();

        /// <summary>翻页请求（箭头、点页面、按键、自动化走查都算）：翻页后自增，导演按次数取走。</summary>
        public void RequestPageTurn()
        {
            if (page.activeSelf && pageAlpha >= 1f) pageTurns++;
        }

        /// <summary>已收到的翻页请求次数。</summary>
        public int PageTurns => pageTurns;

        /// <summary>纸纹：一小块深浅起伏的噪声图，平铺在故事页的底色上。随界面生成，不另存资产。</summary>
        static Texture2D Grain()
        {
            const int Size = 256, Cells = 32;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            { name = "StoryPageGrain", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var random = new System.Random(7);
            var low = new float[(Cells + 2) * (Cells + 2)];
            for (int i = 0; i < low.Length; i++) low[i] = (float)random.NextDouble();
            var dark = BVUi.Hex("#1B1714");
            var light = BVUi.Hex("#3A312A");
            var pixels = new Color32[Size * Size];
            int stride = Cells + 2;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = x * Cells / (float)Size, v = y * Cells / (float)Size;
                    int x0 = (int)u, y0 = (int)v;
                    float fx = u - x0, fy = v - y0;
                    float a = Mathf.Lerp(low[y0 * stride + x0], low[y0 * stride + x0 + 1], fx);
                    float b = Mathf.Lerp(low[(y0 + 1) * stride + x0], low[(y0 + 1) * stride + x0 + 1], fx);
                    float noise = Mathf.Lerp(a, b, fy) * .8f + (float)random.NextDouble() * .2f;
                    pixels[y * Size + x] = Color.Lerp(dark, light, noise);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>翻页箭头：28×14 的扁箭头，两道 4 像素粗的折线在右端相接。颜色由按钮的状态染。</summary>
        internal static Sprite Chevron()
        {
            if (chevron != null) return chevron;
            const int Scale = 4, Width = 28 * Scale, Height = 14 * Scale;
            var pixels = new Color32[Width * Height];
            var ink = new Color32(255, 255, 255, 255);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float px = (x + .5f) / Scale, py = 14f - (y + .5f) / Scale;
                    bool upper = Mathf.Abs(py - (14f - px * .25f)) <= 2f;
                    bool lower = Mathf.Abs(py - px * .25f) <= 2f;
                    pixels[y * Width + x] = upper || lower ? ink : new Color32(0, 0, 0, 0);
                }
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "StoryPageArrow" };
            texture.SetPixels32(pixels);
            texture.Apply();
            chevron = Sprite.Create(texture, new Rect(0f, 0f, Width, Height), Vector2.one * .5f, Scale);
            return chevron;
        }

        // ———— 全屏故事页 ————

        public bool PageShown => page.activeSelf;

        /// <summary>当前故事页上的字。</summary>
        public string PageText => pageText.text;

        public void ShowPage(AlphaStoryPage storyPage)
        {
            ApplyPage(storyPage);
            pendingPage = null;
            pageAlpha = pageAlphaTarget = 1f;
            pageGroup.alpha = 1f;
            page.SetActive(true);
        }

        /// <summary>翻到下一页：这一页先溶走（0.3 秒），换字后再溶出来，合计 0.6 秒。</summary>
        public void TurnPage(AlphaStoryPage storyPage)
        {
            pendingPage = storyPage;
            pageAlphaTarget = 0f;
        }

        public void HidePage()
        {
            page.SetActive(false);
            pendingPage = null;
        }

        void ApplyPage(AlphaStoryPage storyPage)
        {
            bool sizedText = (storyPage.Text ?? "").Contains("<size=");
            pageText.fontSize = sizedText ? 40 : 96;
            if (!pageSpaced)
            {
                // 行距按设计稿是 100 像素一行（96 号字）：字体自带的行高和它不一样，差多少补多少。
                var settings = pageText.GetGenerationSettings(new Vector2(1920f, 10000f));
                settings.scaleFactor = 1f;
                var generator = pageText.cachedTextGeneratorForLayout;
                float advance = generator.GetPreferredHeight("国\n国", settings) - generator.GetPreferredHeight("国", settings);
                pageText.lineSpacing += (100f - advance) / 96f;
                pageSpaced = true;
            }
            // 富文本使用各字号自己的行高，避免按 96 号字校正后压缩小字行距。
            if (sizedText) pageText.lineSpacing = 1.15f;
            pageText.text = storyPage.Text ?? "";
            pageText.rectTransform.sizeDelta = new Vector2(0f, storyPage.Height);
            pageText.rectTransform.anchoredPosition = new Vector2(0f, -storyPage.Top);
        }

        public void Hide()
        {
            Ending?.Close();
            Ending = null;
            box.SetActive(false);
            card.SetActive(false);
            cinema.SetActive(false);
            cardTitle.gameObject.SetActive(false);
            SetChoices(null, null);
        }

        /// <summary>对话框按正文的高度长高：同一个人的几句话并进一个文本框时也放得下，最高到画面的一半。</summary>
        void FitBox(string text)
        {
            var settings = bodyText.GetGenerationSettings(new Vector2(1350f, 10000f));
            settings.scaleFactor = 1f;
            float height = bodyText.cachedTextGeneratorForLayout.GetPreferredHeight(text ?? "", settings);
            boxHeight = Mathf.Clamp(88f + height, 200f, 470f);
            ((RectTransform)box.transform).sizeDelta = new Vector2(1600f, boxHeight);
        }

        public void Present(AlphaDialogueLine line, int number, int count)
        {
            style = line.Style;
            body = line.Text ?? "";
            FitBox(body);
            bool narration = style == AlphaLineStyle.Narration;
            box.SetActive(!narration);
            card.SetActive(narration);
            cinema.SetActive(style == AlphaLineStyle.Revelation);
            cardTitle.gameObject.SetActive(narration && cardTitle.text.Length > 0);
            if (narration)
            {
                cardTitle.color = Copper;
                cardText = body;
                cardBody.text = "";
                return;
            }
            bool monologue = style == AlphaLineStyle.Monologue;
            accent.enabled = monologue;
            nameText.text = monologue ? "维修师" : line.Speaker ?? "";
            if (style == AlphaLineStyle.Phone && !string.IsNullOrEmpty(nameText.text)) nameText.text += "   ·   电话";
            nameText.color = monologue ? Muted : style == AlphaLineStyle.Phone ? Chill : Copper;
            bodyText.text = "";
            bodyText.color = monologue ? new Color(Paper.r, Paper.g, Paper.b, .88f) : Paper;
        }

        /// <summary>正文逐字显示：<paramref name="characters"/> 是已经露出来的字数。</summary>
        public void SetRevealed(int characters)
        {
            characters = Mathf.Clamp(characters, 0, body.Length);
            string shown = body.Substring(0, characters);
            if (Ending != null) { Ending.Reveal(shown); return; }
            if (style == AlphaLineStyle.Narration) cardBody.text = shown;
            else bodyText.text = shown;
            hint.text = characters < body.Length ? "" : "E   继续";
        }

        const string ClosingPunctuation = "，。！？；：、）】》」』”’…—,.!?;:)]}";

        /// <summary>原稿 ChoiceText 固定宽 432、高度随文本增长。用 TextGenerator 实测，不能用固定 36 高。</summary>
        static float ChoiceHeight(Text text, string value, float width)
        {
            var settings = text.GetGenerationSettings(new Vector2(width, 10000f));
            settings.scaleFactor = 1f;
            return Mathf.Max(36f, Mathf.Ceil(text.cachedTextGeneratorForLayout.GetPreferredHeight(value, settings)));
        }

        /// <summary>行首禁则：若自动换行把句读放在行首，就把前一个汉字一起搬到下一行。</summary>
        static string ChoiceText(Text text, string value, float width)
        {
            for (int guard = 0; guard < 8; guard++)
            {
                var settings = text.GetGenerationSettings(new Vector2(width, 10000f));
                settings.scaleFactor = 1f;
                var generator = new TextGenerator();
                generator.Populate(value, settings);
                int insertAt = -1;
                for (int i = 0; i < generator.lineCount; i++)
                {
                    int start = generator.lines[i].startCharIdx;
                    while (start < value.Length && value[start] == '\n') start++;
                    if (start > 0 && start < value.Length && ClosingPunctuation.IndexOf(value[start]) >= 0)
                    {
                        insertAt = start - 1;
                        break;
                    }
                }
                if (insertAt <= 0 || value[insertAt] == '\n') break;
                value = value.Substring(0, insertAt) + "\n" + value.Substring(insertAt);
            }
            return value;
        }

        sealed class ChoiceRow
        {
            public int Index;
            public GameObject Root;
            public Text Text;
            public Text Marker;
            public FigmaStateButton Button;
            public bool Historical;
            public bool Continue;
        }

        static readonly Color ChoiceSelectedPaper = new Color(Paper.r, Paper.g, Paper.b, .68f);
        static readonly Color ChoiceSelectedCopper = new Color(Copper.r, Copper.g, Copper.b, .64f);

        /// <summary>由执行器告诉 HUD 当前是否拥有输入（背包等叠层在上面时为 false）。只切 CanvasGroup，不触碰剧情状态。</summary>
        public void SetChoiceInput(bool allowed)
        {
            if (choiceGroup == null) return;
            choiceGroup.interactable = allowed;
            choiceGroup.blocksRaycasts = allowed;
        }

        /// <summary>键盘/悬停焦点：纯显示状态。选中历史仍由 SelectedDialogueChoices 决定。</summary>
        public void SetChoiceFocus(int index)
        {
            choiceFocus = index;
            for (int i = 0; i < choiceRows.Count; i++)
            {
                var row = choiceRows[i];
                if (row?.Root == null) continue;
                bool focused = i == index;
                if (row.Button != null) row.Button.SetKeyboardFocus(focused);
                ApplyChoiceVisual(row, focused);
            }
        }

        /// <summary>测试/无障碍只读探针：只报告当前显示，不提供改状态入口。</summary>
        public string SpeakerText => nameText.text;
        public string BodyText => bodyText.text;
        public Color ContinueTextColor => continueLabel != null ? continueLabel.color : Color.clear;
        public int ChoiceCount => choiceRows.Count;
        public string ChoiceMarkerAt(int index) => index >= 0 && index < choiceRows.Count ? choiceRows[index].Marker.text : "";
        public Color ChoiceTextColorAt(int index) => index >= 0 && index < choiceRows.Count ? choiceRows[index].Text.color : Color.clear;
        public bool ChoiceFocusAt(int index) => index >= 0 && index < choiceRows.Count && choiceRows[index].Button != null && choiceRows[index].Button.IsKeyboardFocused;
        /// <summary>独立「继续」控件当前是否显示（只读探针）。</summary>
        public bool ContinueVisible => continueRoot != null && continueRoot.activeSelf;
        public string ContinueText => continueLabel != null ? continueLabel.text : "";

        /// <summary>显示/收起独立的「继续」控件，并把它接到当前选择版本的 Token 上；不写剧情状态。</summary>
        public void SetContinue(bool visible, Action onContinue)
        {
            if (continueRoot == null) return;
            continueButton.onClick.RemoveAllListeners();
            continueRoot.SetActive(visible);
            continueButton.interactable = visible && onContinue != null;
            if (visible && onContinue != null) continueButton.onClick.AddListener(() => onContinue());
            hint.text = "↑↓ 选择    ·    Enter 确认    ·    数字键" + (visible ? "    ·    Esc 继续" : "");
        }

        static void ApplyChoiceVisual(ChoiceRow row, bool focused)
        {
            if (row == null || row.Text == null || row.Marker == null) return;
            // 所有正式选项都按已选历史降明度（实心菱形 + 文字 alpha .68），无新增文字/徽章。
            bool dim = row.Historical;
            // 原稿：文字色不随 hover 改变（始终纸色），焦点由既有边框/底面 + 菱形表示；这里只让焦点覆盖历史明度。
            Color text = focused ? Paper : dim ? ChoiceSelectedPaper : Paper;
            Color mark = focused ? Copper : dim ? ChoiceSelectedCopper : Copper;
            if (row.Button != null && !row.Button.interactable)
            {
                text.a *= .42f;
                mark.a *= .42f;
            }
            row.Text.color = text;
            row.Marker.text = dim ? "◆" : "◇";
            row.Marker.color = mark;
        }

        /// <summary>
        /// 纯显示数据：选项文字、稳定 ChoiceId、历史（selectedIds）、焦点和按钮回调。不写剧情状态。
        /// 旧调用 SetChoices(choices, pick) 保持兼容（无历史、无焦点）。
        /// </summary>
        public void SetChoices(AlphaDialogueChoice[] choices, Action<int> pick,
            IReadOnlyCollection<string> selectedIds = null, int focus = -1, Action<int> focusChanged = null)
        {
            // 立即摘掉旧回调并禁用旧按钮：Destroy 到帧末才生效，不能留下同帧可点的残影。
            for (int i = choiceRoot.transform.childCount - 1; i >= 0; i--)
            {
                var child = choiceRoot.transform.GetChild(i);
                if (child.gameObject == choiceTemplate || child.gameObject == continueRoot) continue;
                var oldButton = child.GetComponent<Button>();
                if (oldButton != null) { oldButton.onClick.RemoveAllListeners(); oldButton.interactable = false; }
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            choiceRows.Clear();
            choiceFocus = -1;
            if (continueRoot != null) { continueButton.onClick.RemoveAllListeners(); continueButton.interactable = false; continueRoot.SetActive(false); }
            if (choices == null || choices.Length == 0) return;
            hint.text = "↑↓ 选择    ·    Enter 确认    ·    数字键";
            var selected = new HashSet<string>();
            if (selectedIds != null) foreach (var id in selectedIds) if (!string.IsNullOrEmpty(id)) selected.Add(id);
            var rows = new GameObject[choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                int captured = i;
                var row = UnityEngine.Object.Instantiate(choiceTemplate, choiceRoot.transform);
                row.name = "Choice " + (i + 1);
                var text = row.transform.Find("Text").GetComponent<UnityEngine.UI.Text>();
                text.text = ChoiceText(text, choices[i]?.Text ?? "", style == AlphaLineStyle.Narration ? 952f : 432f);
                var button = row.GetComponent<Button>();
                button.interactable = pick != null && !string.IsNullOrWhiteSpace(text.text);
                if (button.interactable) button.onClick.AddListener(() => pick(captured));
                var view = new ChoiceRow
                {
                    Index = i, Root = row, Text = text, Button = row.GetComponent<FigmaStateButton>(),
                    Marker = row.transform.Find("Marker").GetComponent<UnityEngine.UI.Text>(),
                    Historical = choices[i] != null && selected.Contains(choices[i].ChoiceId ?? ""),
                    Continue = choices[i] != null && choices[i].Kind == AlphaDialogueChoiceKind.Continue,
                };
                choiceRows.Add(view);
                var hover = row.AddComponent<AlphaDialogueChoiceHover>();
                hover.Index = i; hover.Enter = focusChanged; hover.Exit = focusChanged;
                row.SetActive(true);
                rows[i] = row;
            }

            float top = -173f;
            float bottomStart = 0f;
            float bottomRowHeight = 36f;
            if (style == AlphaLineStyle.Narration)
            {
                // 旁白选项仍在正文下方居中，从原稿的首行顶向下排；多行时行高随文本增长。
                for (int i = 0; i < rows.Length; i++)
                {
                    var text = rows[i].transform.Find("Text").GetComponent<UnityEngine.UI.Text>();
                    float height = ChoiceHeight(text, text.text, 952f);
                    BVUi.Place((RectTransform)rows[i].transform, new Vector2(.5f, .5f), new Vector2(1000f, height),
                        new Vector2(0f, top - height * .5f));
                    top -= height + 8f;
                }
            }
            else
            {
                // Figma 4:592：容器左 192、宽 480，底边贴正文面板上方 16px，从最后一项向上排。
                // 每行高 = max(36, 实际文本高度)，间距 8；行加高时整列向上长，不再用固定 44 pitch。
                float bottom = 158f + boxHeight * .5f + 16f;
                bottomStart = bottom;
                var bottomText = rows[rows.Length - 1].transform.Find("Text").GetComponent<UnityEngine.UI.Text>();
                bottomRowHeight = ChoiceHeight(bottomText, bottomText.text, 432f);
                for (int i = rows.Length - 1; i >= 0; i--)
                {
                    var text = rows[i].transform.Find("Text").GetComponent<UnityEngine.UI.Text>();
                    float height = ChoiceHeight(text, text.text, 432f);
                    BVUi.Place((RectTransform)rows[i].transform, new Vector2(.5f, 0f), new Vector2(480f, height),
                        new Vector2(-528f, bottom + height * .5f));
                    var marker = rows[i].transform.Find("Marker").GetComponent<UnityEngine.UI.Text>();
                    // Figma stackCounterAlignItems=CENTER：16×16 指示框在行内垂直居中，菱形墨迹中心在首行顶下 12.34。
                    marker.rectTransform.anchoredPosition = new Vector2(23.66f, height * .5f - 12.34f);
                    bottom += height + 8f;
                }
            }
            if (continueRoot != null)
            {
                var continueRect = (RectTransform)continueRoot.transform;
                if (style == AlphaLineStyle.Narration)
                    BVUi.Place(continueRect, new Vector2(.5f, .5f), new Vector2(128f, 36f), new Vector2(0f, top - 18f));
                else
                    BVUi.Place(continueRect, new Vector2(.5f, 0f), new Vector2(128f, 36f), new Vector2(-208f, bottomStart + bottomRowHeight * .5f));
            }
            SetChoiceFocus(focus);
        }
        public void SetCardTitle(string title) => cardTitle.text = title switch
        {
            "第一天" or "第二天" => title,
            "第三天 · 停摆" => "第三天",
            _ => ""
        };

        /// <summary>当前黑场的不透明度。</summary>
        public float Fade => fade.color.a;

        /// <summary>黑场不透明度：0 透明，1 全黑。换天与场景过渡用它。</summary>
        public void SetFade(float alpha)
        {
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
        }

        public void Tick(float deltaTime)
        {
            pulse += deltaTime;
            if (box.activeSelf && !string.IsNullOrEmpty(hint.text) && hint.text.StartsWith("E", StringComparison.Ordinal))
                hint.color = new Color(Muted.r, Muted.g, Muted.b, .62f + .3f * (1f + Mathf.Sin(pulse * 2.6f)) * .5f);
            if (cardHint != null) cardHint.color = new Color(Muted.r, Muted.g, Muted.b, .6f + .25f * (1f + Mathf.Sin(pulse * 2.2f)) * .5f);
            if (page.activeSelf && !Mathf.Approximately(pageAlpha, pageAlphaTarget))
            {
                pageAlpha = Mathf.MoveTowards(pageAlpha, pageAlphaTarget, deltaTime / .3f);
                pageGroup.alpha = Mathf.SmoothStep(0f, 1f, pageAlpha);
                if (pageAlpha == 0f && pendingPage != null)
                {
                    ApplyPage(pendingPage);
                    pendingPage = null;
                    pageAlphaTarget = 1f;
                }
            }
        }

        public void Dispose()
        {
            Ending?.Close();
            Ending = null;
            if (canvas != null) UnityEngine.Object.Destroy(canvas.gameObject);
            if (pageGrainSprite != null) UnityEngine.Object.Destroy(pageGrainSprite);
            if (pageGrain != null) UnityEngine.Object.Destroy(pageGrain);
        }
    /// <summary>对话选项的指针焦点桥：标出悬停项，离开时清掉焦点；不改剧情状态。</summary>
    public sealed class AlphaDialogueChoiceHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        public int Index;
        public Action<int> Enter;
        public Action<int> Exit;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData) { Enter?.Invoke(Index); }
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData) { Exit?.Invoke(-1); }
    }

    }
}
