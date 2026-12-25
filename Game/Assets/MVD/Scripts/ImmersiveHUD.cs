using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class ImmersiveHUD : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        public BVUiSprites Sprites;             // V6 界面图（由 P1UiWire 填）
        public ExploreHud Explore;              // 探索态已由 uGUI 接管时非空：OnGUI 跳过该屏
        public ImmersivePagesHud Pages;
        GUIStyle body, title, small, button, selected, heading;
        readonly Color ink = new Color(.87f, .86f, .79f);
        readonly Color muted = new Color(.62f, .70f, .69f);
        readonly Color paper = new Color(.035f, .057f, .064f, .91f);
        string prompt = "";
        RectTransform inspectionCanvas;
        float promptAlpha, perspectiveAt;
        PerspectiveId lastPerspective;
        bool entered;
        int journalTab, selectedRecord;
        Vector2 journalScroll, detailScroll, inspectionScroll;
        EvidenceRecord inspectedRecord;
        static readonly Rect InspectionCard = new Rect(975, 240, 425, 620);
        static readonly string[] JournalTabs = { "人物", "地点", "资料", "事实与矛盾" };

        void Initialize()
        {
            inspectionCanvas = BVUi.Node(transform, "InspectionHitArea");
            inspectionCanvas.gameObject.AddComponent<CanvasRenderer>();
            var hitArea = inspectionCanvas.gameObject.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = Color.clear;
            BVUi.Place(inspectionCanvas, new Vector2(1f, .5f), new Vector2(450f, 660f), new Vector2(-260f, -40f));
            body = new GUIStyle(GUI.skin.label) { font = MVDHUD.GetFont(), fontSize = 20, wordWrap = true, richText = false };
            body.normal.textColor = ink;
            small = new GUIStyle(body) { fontSize = 15 };
            small.normal.textColor = muted;
            title = new GUIStyle(body) { fontSize = 38 };
            heading = new GUIStyle(body) { fontSize = 24 };
            button = new GUIStyle(GUI.skin.button)
            {
                font = MVDHUD.GetFont(), fontSize = 18, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(17, 17, 8, 8), wordWrap = true
            };
            button.normal.textColor = ink;
            button.hover.textColor = Color.white;
            button.active.textColor = Color.white;
            selected = new GUIStyle(button);
            selected.normal.textColor = new Color(.87f, .76f, .51f);
            lastPerspective = Experience.Game.State.ActivePerspective;
            perspectiveAt = Time.unscaledTime;
        }

        void Update()
        {
            var game = Experience.Game;
            if (game.Mode == GameplayMode.Explore) entered = true;
            if (lastPerspective != game.State.ActivePerspective)
            {
                lastPerspective = game.State.ActivePerspective;
                perspectiveAt = Time.unscaledTime;
            }
            bool target = game.Mode == GameplayMode.Explore && Experience.Interactor.Target != null;
            if (target) prompt = "E  ·  " + Experience.Interactor.Target.Prompt;
            promptAlpha = Mathf.MoveTowards(promptAlpha, target ? 1 : 0, Time.unscaledDeltaTime * 4);
        }

        void OnGUI()
        {
            if (body == null) Initialize();
            if (Pages != null && (Experience.Game.Mode == GameplayMode.Pause || Experience.Game.Mode == GameplayMode.Journal ||
                Experience.Game.Mode == GameplayMode.Dialogue || Experience.Game.Mode == GameplayMode.VisionSelect)) return;
            Matrix4x4 previous = GUI.matrix;
            Color previousColor = GUI.color;
            float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1440 * scale) * .5f,
                (Screen.height - 900 * scale) * .5f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            switch (Experience.Game.Mode)
            {
                case GameplayMode.Explore: if (Explore == null) DrawExplore(); break;   // uGUI 接管探索态
                case GameplayMode.Dialogue: DrawDialogue(); break;
                case GameplayMode.Inspect: DrawInspection(); break;
                case GameplayMode.Read: DrawReading(); break;
                case GameplayMode.VisionSelect: DrawVision(); break;
                case GameplayMode.Journal: DrawJournal(); break;
                case GameplayMode.Pause: DrawPause(); break;
                case GameplayMode.Settings: DrawSettings(); break;
                case GameplayMode.Complete: DrawComplete(); break;
            }
            GUI.matrix = previous;
            GUI.color = previousColor;
        }

        void Panel(Rect rect)
        {
            Color old = GUI.color;
            GUI.color = new Color(paper.r, paper.g, paper.b, paper.a * old.a);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(.60f, .67f, .62f, .36f * old.a);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 2, rect.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
        void Label(float x, float y, float width, float height, string text, GUIStyle style = null)
            => GUI.Label(new Rect(x, y, width, height), text, style ?? body);
        bool Button(float x, float y, float width, string text, bool active = false)
            => GUI.Button(new Rect(x, y, width, 44), text, active ? selected : button);
        string PerspectiveName(PerspectiveId id)
            => id == PerspectiveId.Reality ? "自己" : id == PerspectiveId.StationMaster ? "老站长" : "档案管理员";

        public bool PointerOverInspectionCard(Vector2 screenPosition)
        {
            if (inspectionCanvas != null)
                return Experience.Game.Mode == GameplayMode.Inspect &&
                    RectTransformUtility.RectangleContainsScreenPoint(inspectionCanvas, screenPosition, null);
            float scale = Mathf.Min(Screen.width / 1440f, Screen.height / 900f);
            Vector2 position = new Vector2(
                (screenPosition.x - (Screen.width - 1440 * scale) * .5f) / scale,
                (Screen.height - screenPosition.y - (Screen.height - 900 * scale) * .5f) / scale);
            return Experience.Game.Mode == GameplayMode.Inspect && InspectionCard.Contains(position);
        }

        void DrawExplore()
        {
            Color old = GUI.color;
            GUI.color = new Color(1, 1, 1, .62f);
            GUI.DrawTexture(new Rect(719, 449, 3, 3), Texture2D.whiteTexture);
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01(5 - (Time.unscaledTime - perspectiveAt)));
            Label(42, 34, 350, 30, "视野  /  " + PerspectiveName(lastPerspective), small);
            GUI.color = new Color(1, 1, 1, promptAlpha);
            if (promptAlpha > 0)
            {
                Panel(new Rect(465, 798, 510, 56));
                Label(489, 813, 470, 35, prompt, small);
            }
            GUI.color = old;
            var game = Experience.Game;
            if (Time.unscaledTime < game.MessageUntil && !string.IsNullOrEmpty(game.Message))
            {
                float alpha = Mathf.Clamp01(game.MessageUntil - Time.unscaledTime);
                GUI.color = new Color(1, 1, 1, alpha);
                Label(43, 730, 560, 65, game.Message, small);
                GUI.color = old;
            }
        }

        void DrawDialogue()
        {
            Panel(new Rect(190, 550, 1060, 305));
            Label(225, 573, 940, 35, Experience.DialogueSpeaker, heading);
            body.fontSize = Experience.Options.SubtitleSize;
            Label(225, 626, 980, 125, Experience.DialogueLine);
            body.fontSize = 20;
            if (Experience.CanBorrow)
            {
                if (Button(225, 782, 620, "征得同意，借用您的视觉")) Experience.AcceptBorrow();
                if (Button(865, 782, 345, "结束交谈")) Experience.Resume();
            }
            else if (Button(895, 782, 315, "继续  ›")) Experience.AdvanceDialogue();
        }

        void DrawInspection()
        {
            var record = Experience.Inspection.Record;
            if (inspectedRecord != record)
            {
                inspectedRecord = record;
                inspectionScroll = Vector2.zero;
            }
            Panel(InspectionCard);
            Label(1000, 262, 370, 25, "物件档案", small);
            Label(1000, 300, 370, 67, record.Title, heading);
            Label(1000, 378, 370, 62, record.Source + "\n" + record.Place, small);
            float height = Mathf.Max(267, body.CalcHeight(new GUIContent(record.Body), 342) + 10);
            inspectionScroll = GUI.BeginScrollView(new Rect(1000, 456, 370, 277), inspectionScroll,
                new Rect(0, 0, 347, height));
            Label(0, 0, 342, height, record.Body);
            GUI.EndScrollView();
            Label(1000, 744, 370, 35, "拖拽旋转  ·  滚轮靠近", small);
            if (Button(1000, 795, 370, "放回原处")) Experience.Inspection.End();
        }

        void DrawReading()
        {
            var record = Experience.Reading;
            Panel(new Rect(822, 220, 570, 638));
            Label(850, 243, 510, 28, "阅 读  /  " + record.Place, small);
            Label(850, 289, 510, 80, record.Title, heading);
            Label(850, 374, 510, 46, "来源  ·  " + record.Source, small);
            DrawScrollableText(new Rect(850, 432, 510, 335), record.Body);
            if (Button(850, 793, 510, "合上")) Experience.CloseReading();
        }

        void DrawVision()
        {
            Panel(new Rect(354, 608, 732, 240));
            Label(382, 626, 680, 35, "借来的目光", heading);
            for (int i = 0; i < 3; i++)
            {
                var id = (PerspectiveId)i;
                bool unlocked = i == 0 || (i == 1 ? Experience.Game.State.UnlockedStationMaster : Experience.Game.State.UnlockedArchivist);
                Rect rect = new Rect(382 + i * 228, 684, 216, 80);
                if (unlocked && rect.Contains(Event.current.mousePosition)) Experience.PendingPerspective = id;
                bool oldEnabled = GUI.enabled;
                GUI.enabled = unlocked;
                if (GUI.Button(rect, PerspectiveName(id) + "\n" + (unlocked ? i == 0 ? "回到自己的视野" : "已获同意" : "交谈并征得同意"),
                    Experience.PendingPerspective == id ? selected : button)) Experience.ChooseVision(id);
                GUI.enabled = oldEnabled;
            }
            Label(382, 794, 680, 26, "移向目光，松开 Q 确认", small);
        }

        List<EvidenceRecord> CollectedRecords()
        {
            var list = new List<EvidenceRecord>();
            foreach (var record in Experience.Records)
                if (Experience.Progress.Evidence.Contains(record.Id)) list.Add(record);
            return list;
        }

        void DrawJournal()
        {
            Panel(new Rect(130, 94, 1180, 710));
            Label(164, 117, 740, 60, "调查笔记", title);
            for (int i = 0; i < JournalTabs.Length; i++)
            {
                if (Button(164 + i * 230, 195, 216, JournalTabs[i], journalTab == i))
                {
                    journalTab = i;
                    journalScroll = detailScroll = Vector2.zero;
                    selectedRecord = 0;
                }
            }
            var records = CollectedRecords();
            if (journalTab < 2)
            {
                var entries = journalTab == 0 ? Experience.Progress.People : Experience.Progress.Places;
                Label(167, 274, 1000, 35, journalTab == 0 ? "已经遇见的人" : "已经抵达的地方", heading);
                journalScroll = GUI.BeginScrollView(new Rect(164, 325, 1090, 355), journalScroll,
                    new Rect(0, 0, 1040, Mathf.Max(345, entries.Count * 65)));
                if (entries.Count == 0) Label(6, 8, 1000, 60, "纸页仍空着。", small);
                for (int i = 0; i < entries.Count; i++) Label(8, i * 65, 1000, 54, entries[i]);
                GUI.EndScrollView();
            }
            else
            {
                journalScroll = GUI.BeginScrollView(new Rect(164, 270, 350, 408), journalScroll,
                    new Rect(0, 0, 328, Mathf.Max(395, records.Count * 78)));
                if (records.Count == 0) Label(8, 12, 300, 65, "尚未收录资料。", small);
                for (int i = 0; i < records.Count; i++)
                {
                    if (GUI.Button(new Rect(0, i * 78, 326, 66), records[i].Title, i == selectedRecord ? selected : button))
                    {
                        selectedRecord = i;
                        detailScroll = Vector2.zero;
                    }
                }
                GUI.EndScrollView();
                if (records.Count > 0)
                {
                    selectedRecord = Mathf.Clamp(selectedRecord, 0, records.Count - 1);
                    var record = records[selectedRecord];
                    Label(555, 270, 680, 65, record.Title, heading);
                    Label(555, 341, 680, 65, "来源  ·  " + record.Source + "\n地点  ·  " + record.Place, small);
                    string content = record.Body;
                    if (journalTab == 3)
                        content = (record.Contradiction ? "已记下的疑点\n\n" : "原始记载\n\n") + content;
                    DrawScrollableText(new Rect(555, 424, 685, 253), content);
                }
            }
            Label(166, 712, 760, 44, "记下看见的事，也留下尚未理解的地方。", small);
            if (Button(1040, 724, 230, "合上笔记")) Experience.Resume();
        }

        void DrawScrollableText(Rect rect, string content)
        {
            float height = Mathf.Max(rect.height - 10, body.CalcHeight(new GUIContent(content), rect.width - 28) + 10);
            detailScroll = GUI.BeginScrollView(rect, detailScroll, new Rect(0, 0, rect.width - 23, height));
            Label(0, 0, rect.width - 28, height, content);
            GUI.EndScrollView();
        }

        void DrawPause()
        {
            Panel(new Rect(65, 115, 470, entered ? 725 : 679));
            Label(99, 142, 395, 35, "小镇调查  /  档案一", small);
            Label(99, 204, 395, 110, "目之所及", title);
            Label(99, 317, 395, 70, "未曾响起的钟声", heading);
            if (Button(99, 418, 398, entered ? "继续调查" : "开始调查"))
            {
                if (entered) Experience.Resume();
                else Experience.NewGame();
            }
            bool enabled = GUI.enabled;
            GUI.enabled = Experience.HasSave;
            if (Button(99, 477, 398, "读取存档")) Experience.LoadGame();
            GUI.enabled = enabled && entered;
            if (Button(99, 536, 398, "保存调查")) Experience.SaveGame();
            GUI.enabled = enabled;
            float next = 595;
            if (entered)
            {
                if (Button(99, next, 398, "重新调查")) Experience.NewGame();
                next += 59;
            }
            if (Button(99, next, 398, "设置")) Experience.Game.SetMode(GameplayMode.Settings);
            if (Button(99, next + 59, 398, "退出游戏")) Application.Quit();
            Label(100, next + 136, 390, 34, "雨仍在下。", small);
        }

        void DrawComplete()
        {
            Panel(new Rect(100, 330, 700, 488));
            Label(136, 358, 625, 30, "档案一  /  未曾响起的钟声", small);
            Label(136, 416, 625, 138, "钟声被记得。\n钟体却未曾安装。", title);
            Label(136, 575, 625, 72, "下一页，指向观测所那条没有接通的电话线。");
            if (Button(136, 691, 302, "回看调查笔记")) Experience.Game.SetMode(GameplayMode.Journal);
            if (Button(458, 691, 302, "重新调查")) Experience.NewGame();
        }

        void DrawSettings()
        {
            var options = Experience.Options;
            Panel(new Rect(195, 67, 1050, 766));
            Label(229, 88, 900, 57, "设置", title);
            Label(229, 159, 450, 31, "画面与视野", heading);
            Label(746, 159, 450, 31, "声音", heading);
            Label(229, 209, 150, 30, "分辨率", small);
            int[] widths = { 1920, 1600, 1280 };
            int[] heights = { 1080, 900, 720 };
            for (int i = 0; i < widths.Length; i++)
                if (Button(229 + i * 151, 245, 143, widths[i] + " × " + heights[i], options.Width == widths[i] && options.Height == heights[i]))
                { options.Width = widths[i]; options.Height = heights[i]; }
            string[] qualities = QualitySettings.names;
            Label(229, 305, 450, 28, "画面质量", small);
            int columns = 3;
            for (int i = 0; i < qualities.Length; i++)
                if (Button(229 + i % columns * 151, 341 + i / columns * 51, 143, qualities[i], options.Quality == i)) options.Quality = i;
            float afterQuality = 351 + Mathf.CeilToInt(qualities.Length / 3f) * 51;
            options.Sensitivity = Slider(229, afterQuality, 444, "观察灵敏度", options.Sensitivity, .03f, .3f, "0.00");
            options.Fov = Slider(229, afterQuality + 75, 444, "视野范围", options.Fov, 68, 80, "0");
            options.SubtitleSize = Mathf.RoundToInt(Slider(229, afterQuality + 150, 444, "字幕字号", options.SubtitleSize, 16, 30, "0"));
            options.Environment = Slider(746, 209, 445, "环境", options.Environment, 0, 1, "0%");
            options.Voice = Slider(746, 284, 445, "人声", options.Voice, 0, 1, "0%");
            options.Interaction = Slider(746, 359, 445, "交互", options.Interaction, 0, 1, "0%");
            options.Music = Slider(746, 434, 445, "音乐", options.Music, 0, 1, "0%");
            if (Button(746, 535, 445, "行走时的轻微起伏  ·  " + (options.HeadBob ? "开" : "关"))) options.HeadBob = !options.HeadBob;
            if (Button(746, 595, 445, "舒缓视角转换  ·  " + (options.GentleTransitions ? "开" : "关"))) options.GentleTransitions = !options.GentleTransitions;
            Label(746, 651, 445, 47, "减轻视角转换时的明暗与动态变化。", small);
            if (Button(746, 743, 445, "应用并返回"))
            {
                Experience.ApplyOptions(true);
                Experience.SaveOptions();
                Experience.Game.SetMode(GameplayMode.Pause);
            }
        }

        float Slider(float x, float y, float width, string label, float value, float minimum, float maximum, string format)
        {
            Label(x, y, width - 80, 30, label, small);
            Label(x + width - 75, y, 75, 30, value.ToString(format), small);
            return GUI.HorizontalSlider(new Rect(x, y + 37, width, 22), value, minimum, maximum);
        }
    }
}
