using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class PuzzleInventoryPanel : MonoBehaviour
    {
        public PuzzleInventory Inventory;
        public Camera View;
        public System.Action CloseRequested { get; set; }
        public bool IsOpen { get; private set; }

        const int SlotCount = 16;
        static readonly Color Panel = BVUi.Hex("#1B1916CC");
        static readonly Color Row = BVUi.Hex("#1B191638");
        static readonly Color Ink = BVUi.Hex("#E2D5B8");
        static readonly Color Muted = BVUi.Hex("#A99A80");
        static readonly Color Brass = BVUi.Hex("#8F7453");

        readonly struct Entry
        {
            public readonly ItemDocumentData Document;
            public readonly string Name;
            public readonly ItemCategory Category;
            public Entry(ItemDocumentData document, string name, ItemCategory category)
                => (Document, Name, Category) = (document, name, category);
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly FigmaStateButton[] slots = new FigmaStateButton[SlotCount];
        readonly Image[] slotIcons = new Image[SlotCount];
        readonly Dictionary<ItemCategory, Sprite> icons = new Dictionary<ItemCategory, Sprite>();
        Canvas canvas, receipt;
        Text pageTitle, pageMeta, pageBody, pageCounter, slotCounter, receiptName, receiptIcon;
        Image illustration, receiptSprite, preview;
        Button previousPage, nextPage, previousSlots, nextSlots, readButton;
        FigmaDocumentSpread spread;
        int selection = -1, page, sheet;
        bool reading;
        const float ReceiptSeconds = 3.6f;
        struct ReceiptNotice { public string Reward; public ItemDocumentData Document; }
        readonly Queue<ReceiptNotice> receiptQueue = new Queue<ReceiptNotice>();
        bool hasReceipt;
        ReceiptNotice currentReceipt;
        float receiptRemaining;
        PuzzleInventory observed;

        void OnEnable() => ObserveInventory();
        void Start() => ObserveInventory();

        void OnDisable()
        {
            if (observed != null)
            {
                observed.Changed -= Refresh;
                observed.ItemAcquired -= ShowReceipt;
            }
            observed = null;
            receiptQueue.Clear();
            hasReceipt = false;
            receiptRemaining = 0f;
            Close();
            if (receipt != null) receipt.gameObject.SetActive(false);
        }

        void ObserveInventory()
        {
            if (observed == Inventory) return;
            if (observed != null)
            {
                observed.Changed -= Refresh;
                observed.ItemAcquired -= ShowReceipt;
            }
            observed = Inventory;
            if (observed == null) return;
            observed.Changed += Refresh;
            observed.ItemAcquired += ShowReceipt;
        }

        public void Toggle(Camera view)
        {
            if (IsOpen) Close();
            else Open(view);
        }

        public bool Open(Camera view)
        {
            if (IsOpen || Inventory == null) return false;
            ObserveInventory();
            View = view ?? View;
            if (canvas == null) Build();
            canvas.gameObject.SetActive(true);
            IsOpen = true;
            if (receipt != null) receipt.gameObject.SetActive(false);
            Refresh();
            return true;
        }

        public void Close()
        {
            IsOpen = false;
            reading = false;
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public void Select(ItemDocumentData document)
        {
            if (canvas == null) return;
            int index = entries.FindIndex(entry => entry.Document == document);
            if (index >= 0) sheet = index / SlotCount;
            SelectSlot(index);
        }

        void Build()
        {
            canvas = BVUi.CreateCanvas(transform, "InventoryHud");
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.sortingOrder = 60;
            var backdrop = BVUi.Img(canvas.transform, "Color overlay", BVUi.FigmaSprite("Decorations/InventoryBackdrop"), BVUi.Hex("#504A40"));
            backdrop.preserveAspect = false;
            BVUi.Stretch(backdrop.rectTransform);
            var vignette = BVUi.Img(canvas.transform, "Vignette", BVUi.FigmaSprite("Decorations/InventoryVignette"), Color.clear);
            vignette.preserveAspect = false;
            BVUi.Stretch(vignette.rectTransform);
            var panel = BVUi.Img(canvas.transform, "Panel", null, Panel).rectTransform;
            BVUi.Place(panel, new Vector2(.5f, .5f), new Vector2(1320f, 884f), Vector2.zero);
            var frame = BVUi.Img(panel, "Outer border", null, Color.clear);
            BVUi.Stretch(frame.rectTransform, 11f, 9f, 11f, 9f);
            BVUi.FrameLines(frame.rectTransform, Brass, 1.15f);
            var corners = BVUi.Img(panel, "Corner decorations", BVUi.FigmaSprite("Decorations/InventoryCorners"), Color.clear);
            corners.preserveAspect = false;
            BVUi.Stretch(corners.rectTransform);
            var title = Label(panel, "Title", "背包", 64, Ink, new Vector2(50f, -37f), new Vector2(240f, 76f));
            title.font = BVUi.FigmaTitleFont();
            var rule = BVUi.Img(panel, "Header rule", null, new Color(Brass.r, Brass.g, Brass.b, .4f));
            BVUi.Place(rule.rectTransform, new Vector2(.5f, 1f), new Vector2(1208f, 1f), new Vector2(-6f, -152f));

            for (int i = 0; i < SlotCount; i++)
            {
                int index = i;
                var face = BVUi.Img(panel, "Slot " + (i + 1), null, Color.clear);
                var slot = face.gameObject.AddComponent<FigmaStateButton>();
                slot.Configure(face, true);
                BVUi.Place((RectTransform)slot.transform, new Vector2(0f, 1f), new Vector2(126f, 126f),
                    new Vector2(113f + 142f * (i % 4), -259f - 142f * (i / 4)));
                var label = BVUi.Txt(slot.transform, "Label", "", 27, Ink, TextAnchor.MiddleCenter);
                BVUi.Stretch(label.rectTransform, 8f, 8f, 8f, 8f);
                slotIcons[i] = BVUi.Img(slot.transform, "Item icon", null, Color.clear);
                slotIcons[i].preserveAspect = true;
                BVUi.Stretch(slotIcons[i].rectTransform, 24f, 24f, 24f, 24f);
                slot.onClick.AddListener(() => SelectSlot(sheet * SlotCount + index));
                slots[i] = slot;
            }

            var detail = BVUi.Node(panel, "Item detail");
            BVUi.Place(detail, new Vector2(0f, 1f), new Vector2(611f, 552f), new Vector2(952.5f, -472f));
            var divider = BVUi.Img(panel, "Item divider", null, new Color(Brass.r, Brass.g, Brass.b, .46f));
            BVUi.Place(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 552f), new Vector2(624f, -472f));
            preview = BVUi.Img(detail, "Item preview", null, Color.clear);
            preview.preserveAspect = true;
            BVUi.Place(preview.rectTransform, new Vector2(0f, 1f), new Vector2(128f, 128f), new Vector2(305f, -96f));
            pageTitle = Label(detail, "PageTitle", "", 20, Ink, new Vector2(0f, -185f), new Vector2(611f, 30f));
            pageTitle.alignment = TextAnchor.MiddleCenter;
            pageMeta = Label(detail, "Item description", "", 20, Ink, new Vector2(46f, -233f), new Vector2(519f, 90f));
            pageMeta.alignment = TextAnchor.UpperCenter;
            pageBody = Label(detail, "PageBody", "", 20, Ink, new Vector2(27f, -32f), new Vector2(551f, 439f));
            pageBody.lineSpacing = 1.25f;
            pageBody.verticalOverflow = VerticalWrapMode.Truncate;
            illustration = BVUi.Img(detail, "Illustration", null, Color.clear);
            illustration.preserveAspect = true;
            BVUi.Place(illustration.rectTransform, new Vector2(0f, 1f), new Vector2(550f, 285f), new Vector2(305f, -320f));
            pageCounter = Label(detail, "PageCounter", "", 17, Muted, new Vector2(220f, -469f), new Vector2(170f, 27f));
            pageCounter.alignment = TextAnchor.MiddleCenter;
            previousPage = FooterButton(detail, "Previous", "‹ 上一页", 75f, 40f, () => { page--; RefreshPage(); });
            nextPage = FooterButton(detail, "Next", "下一页 ›", 495f, 40f, () => { page++; RefreshPage(); });
            readButton = BVUi.Btn(detail, "Read", null, null, "阅读", 24, Ink, Row);
            BVUi.Place((RectTransform)readButton.transform, new Vector2(0f, 1f), new Vector2(400f, 64f), new Vector2(305f, -422f));
            readButton.onClick.AddListener(() => { reading = !reading; page = 0; RefreshPage(); });

            previousSlots = FooterButton(panel, "Previous slots", "‹", 385f, 49f, () => TurnSlots(-1));
            nextSlots = FooterButton(panel, "Next slots", "›", 500f, 49f, () => TurnSlots(1));
            slotCounter = Label(panel, "Slot count", "", 16, Muted, new Vector2(420f, -807f), new Vector2(55f, 35f));
            FooterButton(panel, "Close", "B / Esc  收起", 115f, 49f, () =>
            {
                if (CloseRequested != null) CloseRequested();
                else Close();
            });
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, Vector2 corner, Vector2 bounds)
        {
            var label = BVUi.Txt(parent, name, text, size, color);
            BVUi.Place(label.rectTransform, new Vector2(0f, 1f), bounds,
                corner + new Vector2(bounds.x * .5f, -bounds.y * .5f));
            return label;
        }

        static Button FooterButton(Transform parent, string name, string label, float x, float y, UnityEngine.Events.UnityAction action)
        {
            var button = BVUi.Btn(parent, name, null, null, label, 18, Ink, Row);
            button.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Overflow;
            BVUi.Place((RectTransform)button.transform, new Vector2(0f, 0f), new Vector2(116f, 38f), new Vector2(x, y));
            button.onClick.AddListener(action);
            return button;
        }

        void Refresh()
        {
            if (!IsOpen || Inventory == null) return;
            var current = selection >= 0 && selection < entries.Count ? entries[selection].Name : null;
            entries.Clear();
            bool hasKeyDocument = false;
            foreach (var document in Inventory.Documents)
            {
                if (document == null) continue;
                entries.Add(new Entry(document, document.Title, document.Category));
                hasKeyDocument |= document.Id == "doc.key";
            }
            foreach (var reward in Inventory.Rewards)
            {
                if (reward == "item.church_key" && hasKeyDocument) continue;
                entries.Add(new Entry(null, RewardLabel(reward), ItemCategory.Key));
            }
            int index = current == null ? -1 : entries.FindIndex(entry => entry.Name == current);
            sheet = Mathf.Clamp(sheet, 0, LastSheet);
            if (current != null) selection = index;
            RefreshSlots();
            RefreshPage();
        }

        int LastSheet => Mathf.Max(0, (entries.Count - 1) / SlotCount);

        void TurnSlots(int direction)
        {
            sheet = Mathf.Clamp(sheet + direction, 0, LastSheet);
            RefreshSlots();
        }

        void SelectSlot(int index)
        {
            selection = index;
            reading = false;
            page = 0;
            RefreshSlots();
            RefreshPage();
        }

        void RefreshSlots()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                int index = sheet * SlotCount + i;
                var text = slots[i].GetComponentInChildren<Text>();
                bool occupied = index < entries.Count;
                var sprite = occupied ? IconFor(entries[index].Category) : null;
                text.text = occupied && sprite == null ? CategoryIcon(entries[index].Category) : "";
                slotIcons[i].sprite = sprite;
                slotIcons[i].color = sprite == null ? Color.clear : Color.white;
                slots[i].SetChosen(index == selection);
            }
            previousSlots.gameObject.SetActive(LastSheet > 0);
            nextSlots.gameObject.SetActive(LastSheet > 0);
            previousSlots.interactable = sheet > 0;
            nextSlots.interactable = sheet < LastSheet;
            slotCounter.text = LastSheet > 0 ? $"{sheet + 1}/{LastSheet + 1}" : "";
        }

        /// <summary>背包阅读的按页/读完事件（BV-M03：从背包读到指定页同样推进进度）。</summary>
        public event System.Action<ItemDocumentData, int> BagPageFirstShown;
        public event System.Action<ItemDocumentData> BagReadToLastPage;
        bool[] bagShown;
        ItemDocumentData bagShownDoc;
        bool bagReadDone;

        void MarkBagPageShown(ItemDocumentData doc, int index)
        {
            if (doc == null || doc.Pages == null || index < 0 || index >= doc.Pages.Length) return;
            if (bagShownDoc != doc || bagShown == null || bagShown.Length != doc.Pages.Length)
            {
                bagShownDoc = doc;
                bagShown = new bool[doc.Pages.Length];
            }
            if (bagShown[index]) return;
            bagShown[index] = true;
            BagPageFirstShown?.Invoke(doc, index);
            if (index == doc.Pages.Length - 1 && !bagReadDone)
            {
                bagReadDone = true;
                BagReadToLastPage?.Invoke(doc);
            }
        }

        void RefreshPage()
        {
            bool selected = selection >= 0 && selection < entries.Count;
            var entry = selected ? entries[selection] : default;
            var doc = entry.Document;
            int count = doc == null ? 0 : Mathf.Max(doc.Pages?.Length ?? 0, doc.PageImages?.Length ?? 0);
            page = Mathf.Clamp(page, 0, Mathf.Max(0, count - 1));
            reading &= count > 0;
            if (reading) MarkBagPageShown(doc, page);
            if (reading && FigmaDocumentSpread.Supports(doc) && doc.Pages?.Length > 0)
            {
                spread ??= new FigmaDocumentSpread(canvas.transform, direction => { page += direction; RefreshPage(); }, () =>
                {
                    reading = false;
                    RefreshPage();
                });
                page = Mathf.Clamp(page, 0, doc.Pages.Length - 1);
                spread.Visible = true;
                spread.Show(doc, page);
                return;
            }
            if (spread != null) spread.Visible = false;
            preview.sprite = selected && !reading ? IconFor(entry.Category) : null;
            preview.color = preview.sprite == null ? Color.clear : Color.white;
            pageTitle.text = selected && !reading ? DesignTitle(entry) : "";
            pageMeta.text = reading || selection < 0 ? "" : selected ? Description(entry) : "暂无道具";
            readButton.gameObject.SetActive(count > 0);
            readButton.GetComponentInChildren<Text>().text = reading ? "返回详情" : "阅读";
            var readRect = (RectTransform)readButton.transform;
            readRect.anchoredPosition = new Vector2(305f, reading ? -510f : -422f);
            readRect.sizeDelta = reading ? new Vector2(154f, 40f) : new Vector2(400f, 64f);
            var sprite = doc != null && doc.PageImages != null && page < doc.PageImages.Length ? doc.PageImages[page] : null;
            illustration.sprite = sprite;
            illustration.color = Color.white;
            illustration.gameObject.SetActive(reading && sprite != null);
            pageBody.text = reading && doc.Pages != null && page < doc.Pages.Length ? doc.Pages[page] : "";
            var bodyRect = pageBody.rectTransform;
            bodyRect.sizeDelta = new Vector2(551f, sprite == null ? 414f : 143f);
            bodyRect.anchoredPosition = new Vector2(302.5f, -32f - bodyRect.sizeDelta.y * .5f);
            pageCounter.text = reading && count > 1 ? $"{page + 1} / {count}" : "";
            previousPage.gameObject.SetActive(reading && page > 0);
            nextPage.gameObject.SetActive(reading && page + 1 < count);
        }

        void ShowReceipt(string reward, ItemDocumentData document)
        {
            var notice = new ReceiptNotice { Reward = reward, Document = document };
            if (hasReceipt && SameReceipt(currentReceipt, notice)) return;
            foreach (var queued in receiptQueue) if (SameReceipt(queued, notice)) return;
            receiptQueue.Enqueue(notice);
            PumpReceipt();
        }

        static bool SameReceipt(ReceiptNotice a, ReceiptNotice b) =>
            a.Document != null || b.Document != null ? a.Document == b.Document : a.Reward == b.Reward;

        /// <summary>通知只在探索态出现；阅读、谜题、对话、漫画、暂停、设置和观察者期间排队，不计时。</summary>
        bool ReceiptAllowed()
        {
            if (IsOpen || AlphaObserverMode.Active || AlphaInputCoordinator.OverlayActive) return false;
            if (AlphaPuzzleRuntime.Owner is AlphaMainlineFlow flow && flow.Game != null)
                return flow.Game.Mode == GameplayMode.Explore;
            return true;
        }

        void EnsureReceipt()
        {
            if (receipt != null) return;
            receipt = BVUi.CreateCanvas(transform, "ItemAcquired");
            receipt.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            receipt.sortingOrder = 28;
            // 背包/对话 Figma 10:5071：Acquisition Dialog 266.4×99.6、图标槽 77.4×76.2、
            // ItemName 16/lh18、Status 9.6/lh18、四角 12.6。按 1920×1080 画布一倍的原始数值，
            // 固定在右下留白（右 19.6、底 68.4），视觉尺度与右侧任务提示接近，不再用 960 画板的两倍尺寸。
            var card = BVUi.Img(receipt.transform, "Receipt", null, BVUi.Hex("#211E1A")).rectTransform;
            BVUi.Place(card, new Vector2(1f, 0f), new Vector2(266.4f, 99.6f), new Vector2(-152.8f, 118.2f));
            BVUi.FrameLines(card, Brass, .6f);
            var cornerSprite = BVUi.FigmaSprite("Decorations/ReceiptCorner");
            foreach (var anchor in new[] { Vector2.up, Vector2.one, Vector2.zero, Vector2.right })
            {
                var corner = BVUi.Img(card, "Corner", cornerSprite, Color.clear);
                BVUi.Place(corner.rectTransform, anchor, new Vector2(12.6f, 12.6f),
                    new Vector2(anchor.x == 0f ? 11.7f : -11.7f, anchor.y == 0f ? 11.7f : -11.7f));
                corner.rectTransform.localScale = new Vector3(anchor.x == 0f ? 1f : -1f, anchor.y == 0f ? -1f : 1f, 1f);
            }
            var icon = BVUi.Img(card, "Icon", null, Row).rectTransform;
            BVUi.Place(icon, new Vector2(0f, .5f), new Vector2(77.4f, 76.2f), new Vector2(68.1f, -.3f));
            BVUi.FrameLines(icon, Brass, .69f);
            receiptIcon = BVUi.Txt(icon, "Item type", "", 14, Ink, TextAnchor.MiddleCenter);
            BVUi.Stretch(receiptIcon.rectTransform);
            receiptSprite = BVUi.Img(icon, "Item sprite", null, Color.clear);
            receiptSprite.preserveAspect = true;
            BVUi.Stretch(receiptSprite.rectTransform);
            receiptName = Label(card, "Name", "", 16, Ink, new Vector2(68.4f, -31.8f), new Vector2(240f, 18f));
            receiptName.alignment = TextAnchor.MiddleCenter;
            Label(card, "Status", "已收入背包", 10, Muted, new Vector2(68.4f, -58.8f),
                new Vector2(240f, 14.4f)).alignment = TextAnchor.MiddleCenter;
        }

        void PresentReceipt(ReceiptNotice notice)
        {
            EnsureReceipt();
            receiptName.text = notice.Document != null ? notice.Document.Title : RewardLabel(notice.Reward);
            var category = notice.Document != null ? notice.Document.Category : ItemCategory.Key;
            receiptSprite.sprite = IconFor(category);
            receiptSprite.color = receiptSprite.sprite == null ? Color.clear : Color.white;
            receiptIcon.text = receiptSprite.sprite == null ? CategoryIcon(category) : "";
        }

        void PumpReceipt()
        {
            if (AlphaObserverMode.Active)
            {
                receiptQueue.Clear();
                hasReceipt = false;
                if (receipt != null) receipt.gameObject.SetActive(false);
                return;
            }
            if (!ReceiptAllowed())
            {
                if (receipt != null && receipt.gameObject.activeSelf) receipt.gameObject.SetActive(false);
                return;
            }
            if (!hasReceipt)
            {
                if (receiptQueue.Count == 0)
                {
                    if (receipt != null) receipt.gameObject.SetActive(false);
                    return;
                }
                currentReceipt = receiptQueue.Dequeue();
                hasReceipt = true;
                receiptRemaining = ReceiptSeconds;
                PresentReceipt(currentReceipt);
            }
            if (!receipt.gameObject.activeSelf) receipt.gameObject.SetActive(true);
            receiptRemaining -= Time.unscaledDeltaTime;
            if (receiptRemaining <= 0f)
            {
                hasReceipt = false;
                receipt.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (receiptQueue.Count > 0 || hasReceipt || receipt != null && receipt.gameObject.activeSelf) PumpReceipt();
        }

        static string CategoryIcon(ItemCategory category) => category switch
        {
            ItemCategory.Bible => "圣经",
            ItemCategory.PhoneBook => "电话簿",
            ItemCategory.Diary => "日记",
            ItemCategory.Newspaper => "报纸",
            ItemCategory.Toolbox => "工具箱",
            ItemCategory.Key => "钥匙",
            _ => "资料",
        };

        static string DesignTitle(Entry entry) => entry.Document?.Id switch
        {
            "doc.diary" => "安东尼的日记本",
            "doc.newspaper" => "镇报（副本）",
            "doc.bible" => "圣经故事书",
            "doc.key" => "教堂钥匙",
            _ => entry.Name,
        };

        static string Description(Entry entry) => entry.Document?.Id switch
        {
            "doc.phonebook" => "一本经常翻阅的硬壳电话簿。泛黄的纸页上记着镇上各处的电话号码。",
            "doc.diary" => "安东尼用细绳系住的私人日记，书页边缘已被翻得起毛。",
            "doc.newspaper" => "一份折起的《福格伯勒公报》副本，夹着小镇新闻和益智专栏。",
            "doc.bible" => "厚重的深色皮面圣经故事书，封面印着一枚暗金色十字架。",
            "doc.key" => "一把氧化的黄铜长柄钥匙，匙齿仍能辨认。可用于打开教堂内室。",
            _ => entry.Document?.Source ?? "",
        };

        Sprite IconFor(ItemCategory category)
        {
            if (icons.TryGetValue(category, out var sprite)) return sprite;
            string name = category switch
            {
                ItemCategory.Bible => "Bible",
                ItemCategory.PhoneBook => "Phonebook",
                ItemCategory.Diary => "AnthonyDiary",
                ItemCategory.Newspaper => "Newspaper",
                ItemCategory.Toolbox => "RepairToolbox",
                ItemCategory.Key => "ChurchKey",
                _ => null,
            };
            sprite = name == null ? null : BVUi.FigmaSprite("Inventory/" + name);
            icons.Add(category, sprite);
            return sprite;
        }

        static string RewardLabel(string id) => id switch
        {
            "item.church_key" => "黄铜钥匙",
            "item.anthony_key" => "安东尼的钥匙",
            _ => id,
        };
    }
}
