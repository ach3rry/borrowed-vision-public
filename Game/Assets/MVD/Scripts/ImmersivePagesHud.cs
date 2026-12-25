using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Group9.MVD
{
    // 屏幕界面共用冷灰色阶。物证材质留给场景与检视画面。
    public sealed class ImmersivePagesHud : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        BVUiSprites sprites;
        Canvas canvas;
        GameplayMode? page;
        int journalTab, selectedRecord;
        bool entered;
        readonly Button[] visionButtons = new Button[3];
        readonly Text[] visionLabels = new Text[3];
        PerspectiveId? displayedCandidate;
        Text dialogueLine;
        Button continueButton, borrowButton, endDialogueButton;
        RectTransform journalList;
        RectTransform journalDetail;

        static readonly Color Surface = BVUi.Hex("#202A34");
        static readonly Color Raised = BVUi.Hex("#303E4B");
        static readonly Color Rest = BVUi.Hex("#26323D");
        static readonly Color Ink = BVUi.Hex("#D6DADF");
        static readonly Color Muted = BVUi.Hex("#A6B2BE");
        static readonly Color Borrowed = BVUi.Hex("#9AB5B8");
        static readonly string[] TabNames = { "人物", "地点", "资料", "事实与矛盾" };

        void Start()
        {
            var hud = GetComponent<ImmersiveHUD>();
            if (Experience == null) Experience = hud.Experience;
            sprites = hud.Sprites;
            canvas = BVUi.CreateCanvas(transform, "ImmersivePages", Experience.Game.Player.View);
            canvas.sortingOrder = 10;
            canvas.pixelPerfect = true;
            entered = Experience.Game.Mode == GameplayMode.Explore;
        }

        void Update()
        {
            if (canvas == null) return;
            var mode = Experience.Game.Mode;
            if (mode == GameplayMode.Explore) entered = true;
            canvas.enabled = mode == GameplayMode.Pause || mode == GameplayMode.Journal ||
                mode == GameplayMode.Dialogue || mode == GameplayMode.VisionSelect;
            if (!canvas.enabled) { page = null; return; }
            if (page != mode)
            {
                page = mode;
                Rebuild();
            }
            if (mode == GameplayMode.Dialogue) UpdateDialogue();
            if (mode == GameplayMode.VisionSelect) UpdateVision();
        }

        void Rebuild()
        {
            for (int i = canvas.transform.childCount - 1; i >= 0; i--)
            {
                var child = canvas.transform.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            if (page == GameplayMode.Pause) Pause();
            else if (page == GameplayMode.Journal) Journal();
            else if (page == GameplayMode.Dialogue) Dialogue();
            else if (page == GameplayMode.VisionSelect) Vision();
        }

        RectTransform Panel(string name, Vector2 center, Vector2 size, Sprite sprite = null)
        {
            // 纸面图按矩形拉伸铺满（纸纹理允许拉伸）；没有图时退化为色块。
            var image = BVUi.Img(canvas.transform, name, sprite, Surface);
            if (sprite != null) image.preserveAspect = false;
            BVUi.Place(image.rectTransform, new Vector2(.5f, .5f), size, center);
            return image.rectTransform;
        }

        Text Label(Transform parent, string name, string content, int size, Vector2 position, Vector2 dimensions,
            TextAnchor align = TextAnchor.UpperLeft, bool muted = false, Color? inkOverride = null)
        {
            var text = BVUi.Txt(parent, name, content, size, inkOverride ?? (muted ? Muted : Ink), align);
            text.verticalOverflow = VerticalWrapMode.Truncate;
            BVUi.Place(text.rectTransform, new Vector2(.5f, .5f), dimensions, position);
            return text;
        }

        Button Action(Transform parent, string name, string content, Vector2 position, Vector2 dimensions,
            UnityEngine.Events.UnityAction action, bool primary = false)
        {
            var button = BVUi.Btn(parent, name, null, null, content, 24, Ink, primary ? Raised : Rest);
            BVUi.Place(button.image.rectTransform, new Vector2(.5f, .5f), dimensions, position);
            var colors = button.colors;
            colors.highlightedColor = new Color(1.24f, 1.24f, 1.24f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.83f, .83f, .83f);
            colors.disabledColor = new Color(.74f, .74f, .74f);
            colors.fadeDuration = .12f;
            button.colors = colors;
            button.onClick.AddListener(action);
            return button;
        }

        void Pause()
        {
            var panel = Panel("PauseDossier", Vector2.zero, new Vector2(480f, 600f));
            BVUi.Place(panel, new Vector2(0f, .5f), panel.sizeDelta, new Vector2(320f, 0f));
            Label(panel, "Title", "目之所及", 48, new Vector2(0f, 207f), new Vector2(384f, 84f));
            Label(panel, "Chapter", "未曾响起的钟声", 24, new Vector2(0f, 151f), new Vector2(384f, 37f), muted: true);
            Action(panel, "Continue", entered ? "继续调查" : "开始调查", new Vector2(0f, 28f), new Vector2(384f, 56f), () =>
            {
                if (entered) Experience.Resume(); else Experience.NewGame();
            }, true);
            var load = Action(panel, "Load", "读取存档", new Vector2(0f, -42f), new Vector2(384f, 56f), Experience.LoadGame);
            load.interactable = Experience.HasSave;
            if (!load.interactable) load.GetComponentInChildren<Text>().color = Muted;
            var save = Action(panel, "Save", "保存调查", new Vector2(0f, -112f), new Vector2(384f, 56f), SaveInvestigation);
            save.interactable = entered;   // 门控照旧 DrawPause：进过探索态才给保存，标题页只管开局
            if (!save.interactable) save.GetComponentInChildren<Text>().color = Muted;
            Action(panel, "Settings", "设置", new Vector2(0f, -182f), new Vector2(384f, 56f),
                () => Experience.Game.SetMode(GameplayMode.Settings));
            Label(panel, "Controls", "E 调查   ·   Tab 笔记   ·   按住 Q 借眼", 20,
                new Vector2(0f, -252f), new Vector2(384f, 48f), TextAnchor.MiddleLeft, true);
        }

        // 「保存调查」：成功反馈用 SaveTo 内建的通知（「调查进度已保存。」）；失败照 LoadGame 的样式就地给原因，不向上抛。
        void SaveInvestigation()
        {
            try { Experience.SaveGame(); }
            catch (System.IO.IOException error) { Experience.Game.Notify("保存失败：" + error.Message); }
            catch (System.UnauthorizedAccessException error) { Experience.Game.Notify("保存失败：" + error.Message); }
            catch (System.InvalidOperationException error) { Experience.Game.Notify("保存失败：" + error.Message); }
        }

        void Journal()
        {
            var paper = sprites?.journal_page;
            var panel = Panel("JournalDossier", Vector2.zero, new Vector2(1240f, 760f), paper);
            Color paperInk = paper != null ? BVUi.Coal : Ink;
            Color paperMuted = paper != null ? BVUi.Hex("#4A5357") : Muted;
            Label(panel, "Title", "调查笔记", 42, new Vector2(-307f, 303f), new Vector2(530f, 62f), inkOverride: paperInk);
            string[] names = TabNames;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Action(panel, "Tab_" + names[i], names[i], new Vector2(-480f + i * 192f, 225f),
                    new Vector2(184f, 50f), () =>
                    {
                        journalTab = index;
                        selectedRecord = 0;
                        Rebuild();
                    }, journalTab == i);
            }
            journalList = BVUi.Node(panel, "JournalEntries");
            BVUi.Place(journalList, new Vector2(.5f, .5f), new Vector2(352f, 448f), new Vector2(-396f, -44f));
            if (journalTab < 2) Entries(journalTab == 0 ? Experience.Progress.People : Experience.Progress.Places, paperInk, paperMuted);
            else
            {
                journalDetail = BVUi.Img(panel, "RecordSurface", null, Rest).rectTransform;
                BVUi.Place(journalDetail, new Vector2(.5f, .5f), new Vector2(756f, 448f), new Vector2(194f, -44f));
                Records(paperMuted);
            }
            Action(panel, "CloseJournal", "合上笔记", new Vector2(476f, -321f), new Vector2(192f, 48f), Experience.Resume);
        }

        void Entries(List<string> entries, Color paperInk, Color paperMuted)
        {
            Label(journalList, "EntryHeading", journalTab == 0 ? "已经遇见的人" : "已经抵达的地方",
                28, new Vector2(0f, 195f), new Vector2(352f, 50f), inkOverride: paperInk);
            if (entries.Count == 0)
                Label(journalList, "Empty", "暂无记录", 24, new Vector2(0f, 128f), new Vector2(352f, 52f), inkOverride: paperMuted);
            for (int i = 0; i < entries.Count; i++)
                Label(journalList, "Entry", entries[i], 24,
                    new Vector2(0f, 128f - i * 48f), new Vector2(352f, 46f), inkOverride: paperInk);
        }

        void Records(Color paperMuted)
        {
            var records = new List<EvidenceRecord>();
            foreach (var record in Experience.Records)
                if (Experience.Progress.Evidence.Contains(record.Id)) records.Add(record);
            if (records.Count == 0)
                Label(journalList, "Empty", "尚未收录资料。", 24, new Vector2(0f, 195f), new Vector2(352f, 48f), inkOverride: paperMuted);
            selectedRecord = Mathf.Clamp(selectedRecord, 0, Mathf.Max(0, records.Count - 1));
            for (int i = 0; i < records.Count; i++)
            {
                int index = i;
                Action(journalList, "Record_" + records[i].Id, records[i].Title,
                    new Vector2(0f, 200f - i * 49f), new Vector2(352f, 44f), () =>
                    {
                        selectedRecord = index;
                        Rebuild();
                    }, i == selectedRecord);
            }
            if (records.Count == 0) return;
            var selected = records[selectedRecord];
            Label(journalDetail, "RecordTitle", selected.Title, 34,
                new Vector2(0f, 156f), new Vector2(684f, 58f));
            Label(journalDetail, "RecordSource", selected.Source + "\n" + selected.Place, 20,
                new Vector2(0f, 94f), new Vector2(684f, 62f), muted: true);
            string body = journalTab == 3 ? (selected.Contradiction ? "已记下的疑点\n\n" : "原始记载\n\n") + selected.Body : selected.Body;
            Label(journalDetail, "RecordBody", body, 26, new Vector2(0f, -68f), new Vector2(684f, 245f)).lineSpacing = 1.2f;
        }

        void Dialogue()
        {
            var panel = Panel("DialogueSurface", Vector2.zero, new Vector2(1080f, 254f), sprites?.dialogue_panel);
            BVUi.Place(panel, new Vector2(.5f, 0f), panel.sizeDelta, new Vector2(0f, 179f));
            Label(panel, "Speaker", Experience.DialogueSpeaker, 25, new Vector2(0f, 85f), new Vector2(1000f, 42f), muted: true);
            dialogueLine = Label(panel, "DialogueLine", Experience.DialogueLine, Experience.Options.SubtitleSize + 6,
                new Vector2(0f, 8f), new Vector2(1000f, 102f), TextAnchor.UpperLeft);
            continueButton = Action(panel, "ContinueDialogue", "继续", new Vector2(420f, -80f), new Vector2(160f, 48f),
                Experience.AdvanceDialogue, true);
            borrowButton = Action(panel, "Borrow", "借用视角", new Vector2(224f, -80f), new Vector2(200f, 48f),
                Experience.AcceptBorrow, true);
            endDialogueButton = Action(panel, "EndDialogue", "结束交谈", new Vector2(420f, -80f), new Vector2(160f, 48f),
                Experience.Resume);
        }

        void UpdateDialogue()
        {
            dialogueLine.text = Experience.DialogueLine;
            bool canBorrow = Experience.CanBorrow;
            if (continueButton.gameObject.activeSelf == !canBorrow && borrowButton.gameObject.activeSelf == canBorrow) return;
            continueButton.gameObject.SetActive(!canBorrow);
            borrowButton.gameObject.SetActive(canBorrow);
            endDialogueButton.gameObject.SetActive(canBorrow);
        }

        void Vision()
        {
            displayedCandidate = null;
            var panel = Panel("VisionDossier", Vector2.zero, new Vector2(900f, 224f));
            BVUi.Place(panel, new Vector2(.5f, 0f), panel.sizeDelta, new Vector2(0f, 164f));
            Label(panel, "VisionTitle", "借用视角", 29, new Vector2(0f, 70f), new Vector2(828f, 46f));
            for (int i = 0; i < 3; i++)
            {
                var id = (PerspectiveId)i;
                bool unlocked = i == 0 || (i == 1 ? Experience.Game.State.UnlockedStationMaster : Experience.Game.State.UnlockedArchivist);
                string title = id == PerspectiveId.Reality ? "自己" : id == PerspectiveId.StationMaster ? "老站长" : "档案管理员";
                string caption = id == Experience.Game.State.ActivePerspective ? "当前视角" : unlocked ? "可切换" : "尚未获得同意";
                var button = Action(panel, "Vision_" + id, title + "\n" + caption, new Vector2(-280f + i * 280f, -4f),
                    new Vector2(266f, 76f), () => Experience.ChooseVision(id));
                button.interactable = unlocked;
                if (sprites != null)
                {
                    // V6 抽屉标签：未借到=涂黑条，可切=空白卡，当前视角在 UpdateVision 换选中卡。
                    button.image.sprite = unlocked ? sprites.slot_open : sprites.slot_locked;
                    button.image.preserveAspect = false;
                    button.image.color = Color.white;
                }
                visionLabels[i] = button.GetComponentInChildren<Text>();
                visionLabels[i].color = unlocked ? Ink : Muted;
                if (unlocked)
                {
                    var trigger = button.gameObject.AddComponent<EventTrigger>();
                    var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    entry.callback.AddListener(_ => Experience.PendingPerspective = id);
                    trigger.triggers.Add(entry);
                }
                visionButtons[i] = button;
            }
            Label(panel, "VisionHint", "松开 Q 确认", 20, new Vector2(0f, -75f), new Vector2(828f, 36f),
                TextAnchor.MiddleCenter, true);
        }

        void UpdateVision()
        {
            var candidate = Experience.PendingPerspective;
            if (displayedCandidate == candidate) return;
            displayedCandidate = candidate;
            for (int i = 0; i < visionButtons.Length; i++)
            {
                var button = visionButtons[i];
                var id = (PerspectiveId)i;
                bool pending = button.interactable && id == candidate;
                bool active = id == Experience.Game.State.ActivePerspective;
                var label = visionLabels[i];
                string title = id == PerspectiveId.Reality ? "自己" : id == PerspectiveId.StationMaster ? "老站长" : "档案管理员";
                string status = active ? "当前视角" : pending ? "待确认" : button.interactable ? "可切换" : "尚未获得同意";
                label.text = title + "\n" + status;
                if (sprites != null && sprites.slot_selected != null)
                {
                    // V6 卡片三态：图里已带状态（涂黑/金边），只用图表达，不再叠色块。
                    button.image.sprite = pending && button.interactable ? sprites.slot_selected : button.interactable ? sprites.slot_open : sprites.slot_locked;
                    button.image.color = Color.white;
                }
                else
                {
                    button.image.color = pending ? Raised : Rest;
                }
                label.color = active && id != PerspectiveId.Reality ? Borrowed : button.interactable ? Ink : Muted;
            }
        }
    }
}
