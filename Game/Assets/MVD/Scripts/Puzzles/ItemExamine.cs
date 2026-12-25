using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    internal sealed class FigmaDocumentSpread
    {
        readonly RectTransform layer;
        readonly Image illustration;
        readonly Text title, body, count;
        readonly Button previous, next;

        public static bool Supports(ItemDocumentData document) =>
            document != null && document.Id is "doc.bible" or "doc.diary" or "doc.phonebook";

        public bool Visible { set => layer.gameObject.SetActive(value); }

        public FigmaDocumentSpread(Transform parent, Action<int> turn, UnityEngine.Events.UnityAction close)
        {
            layer = BVUi.Node(parent, "Book reader");
            BVUi.Stretch(layer);
            var veil = BVUi.Img(layer, "Background", null, BVUi.Hex("#35312C"));
            BVUi.Stretch(veil.rectTransform);
            veil.raycastTarget = true;
            var book = BVUi.Node(layer, "Spread");
            BVUi.Place(book, new Vector2(.5f, .5f), new Vector2(1410f, 794f), new Vector2(0f, 25f));
            for (int i = 0; i < 2; i++)
            {
                var leaf = BVUi.Img(book, i == 0 ? "Left paper" : "Right paper",
                    BVUi.FigmaSprite(i == 0 ? "Read/BiblePaperLeft" : "Read/BiblePaperRight"), BVUi.Hex("#F2E4C2"));
                BVUi.Place(leaf.rectTransform, new Vector2(.5f, .5f), new Vector2(705f, 794f),
                    new Vector2(i == 0 ? -352.5f : 352.5f, 0f));
            }
            Color ink = BVUi.Hex("#342413");
            illustration = BVUi.Img(book, "Illustration", null, Color.clear);
            illustration.preserveAspect = true;
            BVUi.Place(illustration.rectTransform, new Vector2(0f, .5f), new Vector2(590f, 690f), new Vector2(352f, 0f));
            title = BVUi.Txt(book, "Title", "", 52, ink);
            BVUi.Place(title.rectTransform, new Vector2(.5f, 1f), new Vector2(520f, 70f), new Vector2(353f, -155f));
            body = BVUi.Txt(book, "Text", "", 29, ink);
            body.lineSpacing = 1.45f;
            BVUi.Place(body.rectTransform, new Vector2(.5f, .5f), new Vector2(520f, 460f), new Vector2(353f, -90f));
            count = BVUi.Txt(layer, "Page number", "", 21, BVUi.Hex("#C8AE82"), TextAnchor.MiddleCenter);
            BVUi.Place(count.rectTransform, new Vector2(.5f, .5f), new Vector2(180f, 35f), new Vector2(0f, -435f));
            previous = Button(layer, "Previous page", "‹", new Vector2(.5f, .5f), new Vector2(-800f, 25f), new Vector2(68f, 68f),
                () => turn(-1));
            next = Button(layer, "Next page", "›", new Vector2(.5f, .5f), new Vector2(800f, 25f), new Vector2(68f, 68f),
                () => turn(1));
            Button(layer, "Close book", "Esc  返回", new Vector2(1f, 1f), new Vector2(-125f, -54f), new Vector2(119f, 34f), close);
        }

        public void Show(ItemDocumentData document, int page)
        {
            string content = document.Pages[page] ?? "";
            int divider = document.Id == "doc.bible" ? content.IndexOf('\n') : -1;
            title.text = divider > 0 ? content.Substring(0, divider) : document.Title;
            body.text = divider > 0 ? content.Substring(divider).TrimStart() : content;
            Sprite art = document.PageImages != null && page < document.PageImages.Length ? document.PageImages[page] : null;
            if (art == null && document.Id == "doc.bible")
                art = title.text switch
                {
                    "约伯" => BVUi.FigmaSprite("Read/Job"),
                    "摩西" => BVUi.FigmaSprite("Read/Moses"),
                    "亚伯拉罕" => BVUi.FigmaSprite("Read/Abraham"),
                    _ => null,
                };
            if (art == null && page == 0 && document.Id == "doc.phonebook")
                art = BVUi.FigmaSprite("Read/Phonebook");
            illustration.sprite = art;
            illustration.color = Color.white;
            illustration.gameObject.SetActive(art != null);
            count.text = $"{page + 1} / {document.Pages.Length}";
            previous.interactable = page > 0;
            next.interactable = page + 1 < document.Pages.Length;
        }

        static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
            UnityEngine.Events.UnityAction click)
        {
            var button = BVUi.Btn(parent, name, null, null, label, size.y > 40f ? 36 : 18, BVUi.Hex("#E2D5B8"), BVUi.Hex("#221E18"));
            BVUi.Place((RectTransform)button.transform, anchor, size, position);
            BVUi.FrameLines((RectTransform)button.transform, BVUi.Hex("#8F7453"));
            button.onClick.AddListener(click);
            return button;
        }
    }

    /// <summary>
    /// 道具检视 + 阅读（#78 的道具内容 / #8 的阅读页）。
    ///
    /// 为什么不直接用旧的 ItemInspection：那个组件要求 ImmersiveExperience、退出时无条件 AddEvidence，
    /// 而且把「机关运行」和「看东西」绑在一起（#18 已指出）。这里只做查看，读完发一个 OnFirstRead
    /// 让装配层决定记什么线索，不改公共调查进度。
    ///
    /// 交互：翻页（←/→ 或按钮）、拖拽旋转模型、Esc 放下。
    /// </summary>
    public sealed class ItemExamine : FocusPanel
    {
        public ItemDocumentData Data;
        public AudioSource Speaker;
        public AudioClip PageSound;

        /// <summary>第一次读到时触发一次（装配层接线索记录、揭示教堂盒目标等）。重复打开不再触发。</summary>
        public UnityEvent OnFirstRead = new UnityEvent();
        /// <summary>某页首次有效展示（BV-M03：按页登记的线索在这里发，不随首次翻开全量发）。</summary>
        public event System.Action<int> PageFirstShown;
        /// <summary>读到最后一页：正式阅读完成（anthony.diary 阶段的完成依据）。</summary>
        public event System.Action ReadToLastPage;

        static readonly Color Paper = new Color(.84f, .80f, .70f, .98f);
        static readonly Color Ink = new Color(.19f, .18f, .16f);
        static readonly Color Muted = new Color(.36f, .33f, .28f);

        Camera camera;
        GameObject canvasRoot;
        GameObject model;
        Text pageText, pageCounter, titleText, sourceText;
        Image illustration;
        FigmaDocumentSpread spread;
        int page;
        bool seen;
        bool[] pageShown;
        bool readCompleteFired;

        public void RestoreRead(bool read) => seen = read;

        int coverFrame;
        bool onCover;
        public bool OpenCover(Camera view)
        {
            if (IsOpen || !isActiveAndEnabled || !view) return false;
            onCover = true;
            coverFrame = Time.frameCount;
            return Open(view);
        }

        protected override void OnOpen(Camera view)
        {
            if (Data == null) throw new InvalidOperationException("道具缺少内容数据。");
            if (!Data.Validate(out string error)) throw new InvalidOperationException("道具内容无效：" + error);
            camera = view;
            page = 0;
            if (Speaker == null) Speaker = gameObject.AddComponent<AudioSource>();
            Speaker.playOnAwake = false;
            Speaker.spatialBlend = .3f;
            if (onCover)
            {
                var canvas = BVUi.CreateCanvas(transform, "Diary cover");
                canvas.sortingOrder = 12;
                canvasRoot = canvas.gameObject;
                var hint = BVUi.Txt(canvas.transform, "Hint", "E 翻开日记　·　Esc 放下", 30, BVUi.Hex("#F2DFBC"), TextAnchor.MiddleCenter);
                BVUi.Place(hint.rectTransform, new Vector2(.5f,.09f), new Vector2(900,62), Vector2.zero);
                return;
            }
            ReadPages();
        }

        void ReadPages()
        {
            Build();
            SpawnModel();
            ShowPage(0);
            if (!seen)
            {
                seen = true;
                OnFirstRead.Invoke();
            }
        }

        protected override void OnClose()
        {
            onCover = false;
            if (model != null) Destroy(model);
            model = null;
            if (canvasRoot != null) Destroy(canvasRoot);
            canvasRoot = null;
            illustration = null;
            spread = null;
            camera = null;
        }

        protected override void Tick()
        {
            var keyboard = Keyboard.current;
            if (onCover)
            {
                if (Time.frameCount == coverFrame || keyboard == null || !keyboard.eKey.wasPressedThisFrame) return;
                onCover = false;
                Destroy(canvasRoot);
                ReadPages();
                return;
            }
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame) ShowPage(page - 1);
                if (keyboard.rightArrowKey.wasPressedThisFrame) ShowPage(page + 1);
            }
            var mouse = Mouse.current;
            if (mouse == null || model == null || camera == null) return;
            if (!mouse.leftButton.isPressed) return;
            var delta = mouse.delta.ReadValue();
            if (delta.sqrMagnitude < .01f) return;
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
            model.transform.Rotate(camera.transform.up, -delta.x * .42f, Space.World);
            model.transform.Rotate(camera.transform.right, delta.y * .42f, Space.World);
        }

        public void ShowPage(int index)
        {
            if (Data == null || Data.Pages == null || Data.Pages.Length == 0) return;
            int clamped = Mathf.Clamp(index, 0, Data.Pages.Length - 1);
            if (clamped != page) Play(PageSound, PuzzleAudio.Click, .45f);
            page = clamped;
            MarkPageShown(page);
            if (spread != null)
            {
                spread.Show(Data, page);
                return;
            }
            // 这一页有插图（日记里的盒样图）时，正文让出下半页给它。
            var picture = Data.PageImages != null && page < Data.PageImages.Length ? Data.PageImages[page] : null;
            if (pageText != null)
            {
                pageText.text = Data.Pages[page];
                // 文字区的上沿始终在标题下面（-120）；有插图时高度收到 290，给下面的图让位。
                BVUi.Place(pageText.rectTransform, new Vector2(.5f, 1f), new Vector2(520f, picture != null ? 290f : 560f),
                    new Vector2(0f, picture != null ? -265f : -400f));
            }
            if (illustration != null)
            {
                illustration.gameObject.SetActive(picture != null);
                illustration.sprite = picture;
                illustration.color = Color.white;
            }
            if (pageCounter != null)
                pageCounter.text = Data.Pages.Length > 1 ? $"{page + 1} / {Data.Pages.Length}" : "";
            if (titleText != null) titleText.text = Data.Title;
            if (sourceText != null)
                sourceText.text = string.IsNullOrEmpty(Data.Source) ? Data.Place : $"{Data.Source}  ·  {Data.Place}";
        }

        void MarkPageShown(int index)
        {
            if (pageShown == null || pageShown.Length != Data.Pages.Length) pageShown = new bool[Data.Pages.Length];
            if (pageShown[index]) return;
            pageShown[index] = true;
            PageFirstShown?.Invoke(index);
            if (index == Data.Pages.Length - 1 && !readCompleteFired)
            {
                readCompleteFired = true;
                ReadToLastPage?.Invoke();
            }
        }

        void Build()
        {
            var canvas = BVUi.CreateCanvas(transform, "ExamineHud");
            canvas.sortingOrder = 12;
            canvasRoot = canvas.gameObject;
            if (FigmaDocumentSpread.Supports(Data))
            {
                canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                spread = new FigmaDocumentSpread(canvas.transform, direction => ShowPage(page + direction), Close);
                return;
            }

            var card = BVUi.Node(canvas.transform, "Page");
            BVUi.Place(card, new Vector2(1f, .5f), new Vector2(620f, 820f), new Vector2(-420f, 0f));
            var edge = BVUi.Img(card, "Edge", null, new Color(.22f, .20f, .17f, .6f));
            BVUi.Stretch(edge.rectTransform, -6f, -6f, -6f, -6f);
            var surface = BVUi.Img(card, "Paper", null, Paper);
            BVUi.Stretch(surface.rectTransform);

            titleText = BVUi.Txt(card, "Title", Data.Title, 30, Ink, TextAnchor.UpperLeft);
            BVUi.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(520f, 44f), new Vector2(300f, -52f));
            sourceText = BVUi.Txt(card, "Source", "", 17, Muted, TextAnchor.UpperLeft);
            BVUi.Place(sourceText.rectTransform, new Vector2(0f, 1f), new Vector2(520f, 26f), new Vector2(300f, -96f));

            pageText = BVUi.Txt(card, "Body", "", 21, Ink, TextAnchor.UpperLeft);
            pageText.lineSpacing = 1.35f;
            BVUi.Place(pageText.rectTransform, new Vector2(.5f, 1f), new Vector2(520f, 560f), new Vector2(0f, -400f));
            illustration = BVUi.Img(card, "Illustration", null, Color.clear);
            illustration.preserveAspect = true;
            BVUi.Place(illustration.rectTransform, new Vector2(.5f, 1f), new Vector2(500f, 300f), new Vector2(0f, -530f));
            illustration.gameObject.SetActive(false);

            pageCounter = BVUi.Txt(card, "Counter", "", 17, Muted, TextAnchor.MiddleCenter);
            BVUi.Place(pageCounter.rectTransform, new Vector2(.5f, 0f), new Vector2(200f, 26f), new Vector2(0f, 96f));

            var previous = BVUi.Btn(card, "Previous", null, null, "‹ 上一页", 19, Ink, new Color(.86f, .83f, .74f));
            BVUi.Place((RectTransform)previous.transform, new Vector2(.5f, 0f), new Vector2(160f, 48f), new Vector2(-160f, 44f));
            previous.onClick.AddListener(() => ShowPage(page - 1));
            var next = BVUi.Btn(card, "Next", null, null, "下一页 ›", 19, Ink, new Color(.86f, .83f, .74f));
            BVUi.Place((RectTransform)next.transform, new Vector2(.5f, 0f), new Vector2(160f, 48f), new Vector2(20f, 44f));
            next.onClick.AddListener(() => ShowPage(page + 1));
            var close = BVUi.Btn(card, "Close", null, null, "放下（Esc）", 19, Ink, new Color(.80f, .77f, .68f));
            BVUi.Place((RectTransform)close.transform, new Vector2(.5f, 0f), new Vector2(190f, 48f), new Vector2(200f, 44f));
            close.onClick.AddListener(Close);

            var hint = BVUi.Txt(canvas.transform, "Hint", "拖拽旋转  ·  ← → 翻页  ·  Esc 放下", 17,
                new Color(.88f, .86f, .80f), TextAnchor.MiddleCenter);
            BVUi.Place(hint.rectTransform, new Vector2(.5f, 0f), new Vector2(700f, 28f), new Vector2(0f, 44f));
        }

        void SpawnModel()
        {
            if (spread != null) return;
            if (Data.InspectionModel == null || camera == null) return;
            model = Instantiate(Data.InspectionModel, camera.transform);
            model.name = "Held_" + Data.Id;
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;

            var bounds = LocalBounds(model);
            float extent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float scale = extent > .0001f ? .34f / extent : 1f;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-.34f, -.04f, .52f) - bounds.center * scale;
            model.transform.localRotation = Quaternion.Euler(12f, -22f, 4f);
        }

        static Bounds LocalBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one * .1f);
            var bounds = new Bounds(root.transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var renderer in renderers)
            {
                var world = renderer.bounds;
                var min = root.transform.InverseTransformPoint(world.min);
                var max = root.transform.InverseTransformPoint(world.max);
                bounds.Encapsulate(min);
                bounds.Encapsulate(max);
            }
            return bounds;
        }

        void Play(AudioClip clip, AudioClip fallback, float volume)
        {
            if (Speaker == null) return;
            if (clip != null) Speaker.PlayOneShot(clip, volume);
            else PuzzleAudio.Play(Speaker, fallback, volume);
        }
    }
}
