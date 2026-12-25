using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class MVDHUD : MonoBehaviour
    {
        FigmaHud figma;
        public PrototypeGameManager Game;
        public PlayerInteractor Interactor;
        public AlphaMainlineFlow Alpha;
        public bool Minimal;
        static Font chineseFont;
        GUIStyle body, title, small, button, shadow, shadowSmall, dial;
        Texture2D panel;
        float born;
        bool controlsSeen;
        bool perf;
        float perfElapsed, perfMs, perfFps, perfWorstMs, perfWorst;
        int perfFrames;

        public static Font GetFont()
        {
            if (chineseFont == null)
            {
                chineseFont = Resources.Load<Font>("Fonts/NotoSerifSC-Medium");
                if (chineseFont == null)
                    throw new System.InvalidOperationException("缺少工程字体 Noto Serif SC Medium。");
            }
            return chineseFont;
        }
        void Initialize()
        {
            panel = new Texture2D(1, 1);
            panel.SetPixel(0, 0, new Color(.055f, .085f, .095f, .94f));
            panel.Apply();
            body = new GUIStyle(GUI.skin.label) { font = GetFont(), fontSize = 20, wordWrap = true, richText = true };
            body.normal.textColor = new Color(.86f, .86f, .79f);
            title = new GUIStyle(body) { fontSize = 34 };
            dial = new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 37 };
            dial.normal.textColor = BVUi.Hex("#F2DFBC");
            small = new GUIStyle(body) { fontSize = 15 };
            small.normal.textColor = new Color(.68f, .75f, .73f);
            button = new GUIStyle(GUI.skin.button) { font = GetFont(), fontSize = 19, padding = new RectOffset(16, 16, 10, 10) };
            shadow = new GUIStyle(body) { fontSize = 17 };
            shadow.normal.textColor = new Color(.03f, .04f, .05f, .92f);
            shadowSmall = new GUIStyle(small) { fontSize = 15 };
            shadowSmall.normal.textColor = new Color(.03f, .04f, .05f, .9f);
            born = Time.unscaledTime;
            controlsSeen = PlayerPrefs.GetInt("bv.alpha.controls", 0) == 1;
        }
        void Label(Rect r, string text, GUIStyle style = null) => GUI.Label(r, text, style ?? body);
        void Panel(Rect r) => GUI.DrawTexture(r, panel);
        bool Button(float x, float y, float w, string text) => GUI.Button(new Rect(x, y, w, 47), text, button);
        /// <summary>界面按 1440×900 设计，所有分辨率统一取「宽高比例里更小的那个」等比缩放，
        /// 再把画布居中——不能按宽高各自缩放，否则 16:10、4:3 上文字会被拉扁。
        /// 抽成静态函数是为了能在 EditMode 里直接验算式（窗口化实机截图走不通，见开发指南）。</summary>
        public static float LayoutScale(float width, float height) =>
            Mathf.Min(width / 1440f, height / 900f);

        /// <summary>等比缩放后画布左上角相对屏幕的偏移（居中留边，不会露到画面外）。
        /// 钳到 0：浮点误差会让「正好铺满」的边算出 -5e-6 这样的负偏移。</summary>
        public static Vector2 LayoutOrigin(float width, float height)
        {
            float scale = LayoutScale(width, height);
            return new Vector2(Mathf.Max(0f, (width - 1440f * scale) * .5f),
                Mathf.Max(0f, (height - 900f * scale) * .5f));
        }

        void OnGUI()
        {
            if (body == null) Initialize();
            // 等比缩放 + 居中留边：以前按宽高各自缩放，16:10/4:3 上文字被拉扁，720p 上又按 1440 布局挤出屏幕。
            float scale = LayoutScale(Screen.width, Screen.height);
            var origin = LayoutOrigin(Screen.width, Screen.height);
            GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x, origin.y, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            if (Alpha != null)
            {
                DrawAlpha();
                return;
            }
            var s = Game.State;
            string perspective = s.ActivePerspective == PerspectiveId.Reality ? "现实" : s.ActivePerspective == PerspectiveId.StationMaster ? "老站长的视觉" : "管理员的视觉";
            if (Minimal) Label(new Rect(40, 35, 350, 36), perspective, small);
            else
            {
                Panel(new Rect(28, 26, 380, 101));
                Label(new Rect(48, 40, 350, 25), "第 9 组   /   目之所及", small);
                Label(new Rect(48, 72, 350, 36), perspective);
                Label(new Rect(1000, 38, 415, 30), Game.WorldOnly ? "坡地上下街   /   布局样板" : "未曾响起的钟声   /   可玩原型", small);
            }
            if (Game.Mode == GameplayMode.Explore)
            {
                Label(new Rect(715, 435, 30, 30), "·");
                if (Interactor.Target != null)
                {
                    Panel(new Rect(480, 508, 480, 48));
                    Label(new Rect(500, 518, 450, 30), "E  /  " + Interactor.Target.Prompt);
                }
                if (!Minimal) Panel(new Rect(28, 803, 1384, 70));
                Label(new Rect(48, 815, 1100, 28), "1 现实     2 站长" + (s.UnlockedStationMaster ? " ✓" : " · 未借到") + "     3 管理员" + (s.UnlockedArchivist ? " ✓" : " · 未借到") + "        Tab 记录     Esc 暂停", small);
                Label(new Rect(48, 844, 1300, 25), "WASD 行走  /  鼠标观察  /  E 交互          " + Objective(), small);
                if (Time.unscaledTime < Game.MessageUntil)
                {
                    Panel(new Rect(330, 708, 1054, 58));
                    Label(new Rect(350, 723, 1000, 40), Game.Message);
                }
            }
            else
            {
                Panel(new Rect(270, 180, 900, 550));
                Label(new Rect(315, 210, 800, 60), Game.Mode == GameplayMode.Dialogue ? (Game.DialogueId == "station_master" ? "老站长" : "档案管理员") :
                    Game.Mode == GameplayMode.Journal ? "调查记录" : Game.Mode == GameplayMode.Complete ? "未曾响起的钟声" : "目之所及", title);
                if (Game.Mode == GameplayMode.Dialogue)
                {
                    bool station = Game.DialogueId == "station_master";
                    Label(new Rect(315, 310, 800, 180), station ?
                        "“你是来问十二年前那晚的事吧。钟响过，我记得很清楚。”\n\n“那时候广场东边还有一条高架通道。后来他们说，桥早就拆了。”" :
                        "“钟声？登记簿上写着设备停用。至于那座桥，档案里找不到当晚的通行记录。”\n\n“你们总相信自己记得的东西。但记录未必肯配合。”");
                    if (Button(315, 535, 800, station ? "能借我看看您记忆中的那条路吗？" : "让我看看您所知道的那部分吧。")) Game.AgreeBorrow();
                    if (Button(315, 602, 800, "我再看看周围。")) Game.SetMode(GameplayMode.Explore);
                }
                else if (Game.Mode == GameplayMode.Journal)
                {
                    Label(new Rect(315, 305, 800, 310), "01 / 老站长的记录\n" + (s.ClueACollected ? "旧站台编号 07 · 末班车后鸣钟一次。" : "尚未发现") +
                        "\n\n02 / 管理员的记录\n" + (s.ClueBCollected ? "维护登记：钟楼设备停用；既有钟体档案缺失。" : "尚未发现") + "\n\n" + Objective());
                    if (Button(315, 630, 800, "合上记录 · Tab")) Game.SetMode(GameplayMode.Explore);
                }
                else if (Game.Mode == GameplayMode.Complete)
                {
                    Label(new Rect(315, 325, 800, 160), "两个人都记得钟声。\n档案却显示，那口钟从未被安装。");
                    Label(new Rect(315, 485, 800, 65), "Demo 完成。人物、钟声与事件解释均为暂定内容。", small);
                    if (Button(315, 570, 385, "重新调查")) Game.ResetDemo();
                    if (Application.CanStreamedLevelBeLoaded("Town_World_Blockout")
                        && Button(730, 570, 385, "查看整镇骨架")) Game.LoadTown(true);
                }
                else
                {
                    // WorldOnly 分支 = LayoutB 主图（PR65 复审：旧灰盒「12 区/Demo」按钮指向已移出场景，改为本图语义）。
                    if (Game.WorldOnly)
                    {
                        Label(new Rect(315, 305, 800, 150), "坡地上下街 · 目之所及\n\n从旅馆房间出发：酒馆暗吧、大街台阶或缓步巷上山、教堂中殿、巨构槽缝，均可自由探索与折返。");
                        Label(new Rect(315, 470, 800, 45), "WASD 行走   鼠标观察   Esc 暂停", small);
                        if (Button(315, 545, 800, "继续探索")) Game.SetMode(GameplayMode.Explore);
                        if (Button(315, 612, 385, "重新开始（回旅馆房间）")) Game.ResetDemo();
                        if (Button(730, 612, 385, "退出游戏")) Application.Quit();
                    }
                    else
                    {
                        Label(new Rect(315, 305, 800, 150), "一座小镇，两份相互矛盾的记忆。\n\n与站长和管理员交谈，借用他们的视觉，比较旧桥与封存壁龛中的记录，进入档案室。");
                        Label(new Rect(315, 470, 800, 45), "WASD 行走   鼠标观察   E 交互   1/2/3 视角   Tab 记录", small);
                        if (Button(315, 545, 800, "继续探索")) Game.SetMode(GameplayMode.Explore);
                        // 整镇骨架场景已移出仓库：只有在构建列表里真有它时才显示按钮，不摆一个点了没反应的按钮。
                        if (Application.CanStreamedLevelBeLoaded("Town_World_Blockout"))
                        {
                            if (Button(315, 612, 385, "查看整镇骨架")) Game.LoadTown(true);
                        }
                        if (Button(730, 612, 385, "退出游戏")) Application.Quit();
                    }
                }
            }
            float fade = 1 - (Time.unscaledTime - Game.TransitionAt) / .3f;
            if (fade > 0)
            {
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, fade * .65f);
                GUI.DrawTexture(new Rect(0, 0, 1440, 900), panel);
                GUI.color = old;
            }
        }

        /// <summary>正式图：探索界面、Esc 菜单和设置页已换成 Figma 设计，由 <see cref="FigmaHud"/> 绘制。
        /// 这里只剩还没有新设计的部分：观察者的 Esc 菜单、帮助页和谜题旁注。</summary>
        void DrawAlpha()
        {
            DrawPerf();
            if (Game.Mode == GameplayMode.Pause) return;   // 暂停页（含自由漫游）已由 FigmaHud 绘制
            if (Game.Mode == GameplayMode.Inspect)
            {
                var owner = Alpha.Input.TopOwner;
                if (owner == "help") { DrawHelp(); return; }
                var grid = Alpha.ClockPanel != null && Alpha.ClockPanel.IsOpen ? Alpha.ClockPanel :
                    Alpha.Content.Find(station => station.Grid != null && station.Id == owner)?.Grid;
                if (owner == "bag") return;
                if (grid != null && grid.IsOpen)
                {
                    // 只留必要信息，贴着画面下缘，不挡铜板：规则一行、状态一行。
                    string rule = grid.Solved
                        ? ""
                        : grid.Instruction + "  R 重试。";
                    if (!grid.Solved && grid.Rules.RouteCount > 1)
                        rule += "    已完成 " + DoneRoutes(grid) + "/" + grid.Rules.RouteCount;
                    Shadowed(new Rect(46, 826, 900, 24), rule, small);
                    Shadowed(new Rect(46, 852, 900, 24), grid.Feedback, small);
                    Shadowed(new Rect(1148, 852, 250, 24), "B 背包 · Esc 退出", small);
                }
                else if (owner == "phone")
                {
                    var phone = Alpha.Phone;
                    if (phone != null && phone.Framed)
                    {
                        DrawPhone(phone);
                    }
                }
                else if (owner == "piano")
                {
                    Shadowed(new Rect(1148, 838, 250, 24), Alpha.PianoRoundActive ? "Esc 离开" : "B 背包 · Esc 离开", small);
                }
                return;
            }
        }

        // 别人关掉本组件时（例如内容间开着面板），Figma 界面层也要跟着收起。
        void OnEnable() { if (figma != null) figma.gameObject.SetActive(true); }
        void OnDisable() { if (figma != null) figma.gameObject.SetActive(false); }

        void DrawPhone(RotaryPhone phone)
        {
            Color tint = GUI.color;
            var bounds = new Rect(558, 46, 324, 66);
            void Fill(Rect rect,Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            var brass = new Color(.79f,.65f,.43f,.88f);
            Fill(bounds,new Color(.095f,.066f,.052f,.91f));
            foreach(float y in new[]{bounds.y+4,bounds.yMax-5})
                Fill(new Rect(bounds.x+9,y,bounds.width-18,1),brass);
            foreach(float side in new[]{-1f,1f})
            {
                float x=bounds.center.x+side*137;
                Fill(new Rect(x+(side<0?10:-42),bounds.center.y,32,1),brass);
            }
            GUI.color = tint;
            Label(bounds, phone.Dialed, dial);
            void Caption(Rect r,string value)
            {
                if(string.IsNullOrEmpty(value)) return;
                GUI.color=Color.black;
                Label(new Rect(r.x+1,r.y+1,r.width,r.height),value);
                GUI.color=tint;
                Label(r,value);
            }
            Caption(new Rect(46, 826, 620, 36), phone.DisplayStatus);
            Caption(new Rect(1085, 826, 325, 36), phone.Controls);
        }


        /// <summary>
        /// 两级帮助（α0.1 遗留项）：第一层是方向性提示，第二层是把提示升级成「跳过这一步」的确认。
        /// 面板只读会话状态，不改任何进度；真正跳过要玩家再按一次（Y 或点按钮）。
        /// </summary>
        void DrawObserverMenu()
        {
            Panel(new Rect(365, 204, 710, 508));
            Label(new Rect(415, 230, 610, 52), "自由漫游", title);
            Label(new Rect(415, 288, 610, 25), "选择地点 · 进度与剧情档隔离", small);
            Stop(415, 328, "维修师住所", AlphaObserverMode.Stop.Workshop);
            Stop(730, 328, "街心巨钟", AlphaObserverMode.Stop.Clock);
            Stop(415, 382, "安东尼住宅", AlphaObserverMode.Stop.Anthony);
            Stop(730, 382, "金匙酒馆", AlphaObserverMode.Stop.Tavern);
            Stop(415, 436, "教堂中殿", AlphaObserverMode.Stop.Church);
            Stop(730, 436, "教堂内室", AlphaObserverMode.Stop.InnerRoom);
            if (Button(415, 512, 295, "继续自由漫游")) Game.SetMode(GameplayMode.Explore);
            if (Button(730, 512, 295, "退出并回到剧情")) AlphaObserverMode.Exit(Alpha);
            if (Button(415, 569, 295, "设置")) Game.SetMode(GameplayMode.Settings);
            if (Button(730, 569, 295, "返回主菜单")) Alpha.ReturnToTitle();
            Label(new Rect(415, 640, 610, 25), "P 摄影 · F2 自由飞行 · Space 上升 · C 下降", small);

            void Stop(float x, float y, string label, AlphaObserverMode.Stop stop)
            {
                if (!Button(x, y, 295, label)) return;
                if (!AlphaObserverMode.JumpTo(Alpha, stop))
                {
                    Game.SetMode(GameplayMode.Explore);
                    Game.Notify("该地点的落脚位置被挡住了。");
                }
            }
        }

        void DrawHelp()
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, .55f);
            GUI.DrawTexture(new Rect(0, 0, 1440, 900), panel);
            GUI.color = old;

            Panel(new Rect(300, 196, 840, 508));
            Label(new Rect(345, 222, 750, 46), "提示", title);
            Label(new Rect(345, 278, 750, 26), "当前目标 · " + Alpha.CurrentStepTitle, small);
            Label(new Rect(345, 312, 750, 120), Alpha.CurrentStepHint);
            string bearing = Alpha.CurrentStepBearing;
            if (!string.IsNullOrEmpty(bearing)) Label(new Rect(345, 438, 750, 26), bearing, small);

            if (Alpha.HelpLevel >= 2)
            {
                Label(new Rect(345, 478, 750, 56), "跳过「" + Alpha.CurrentStepTitle + "」？\n将获得对应物品，存档会记录本次跳过。");
                if (Button(345, 552, 360, "Y 跳过这一步")) Alpha.SkipCurrentStep();
                if (Button(705, 552, 360, "Esc 取消")) Alpha.CloseHelp();
                return;
            }

            if (Alpha.CanSkipCurrentStep && Button(345, 552, 750, "跳过这一步（H）"))
                Alpha.EscalateHelp();
            if (Button(345, 612, 750, "返回探索（Esc）")) Alpha.CloseHelp();
        }

        static int DoneRoutes(GridLinePanel grid)
        {
            int done = 0;
            for (int route = 0; route < grid.Rules.RouteCount; route++)
                if (grid.Rules.Tip(route) == grid.Layout.Routes[route].End) done++;
            return done;
        }

        void Update()
        {
            if (figma == null && Alpha != null && Game != null && Game.Player != null)
                figma = FigmaHud.Create(this);   // 正式图的 Figma 界面层：探索界面、Esc 菜单、设置页
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f3Key.wasPressedThisFrame) perf = !perf;
            if (!perf) return;
            // FPS 采样不受暂停影响，用非缩放时间；只统计最近 1 秒。
            float frame = Time.unscaledDeltaTime;
            perfElapsed += frame;
            perfFrames++;
            perfWorst = Mathf.Max(perfWorst, frame);
            if (perfElapsed >= 1f)
            {
                perfFps = perfFrames / perfElapsed;
                perfMs = perfElapsed * 1000f / Mathf.Max(1, perfFrames);
                perfWorstMs = perfWorst * 1000f;
                perfElapsed = 0f;
                perfFrames = 0;
                perfWorst = 0f;
            }
        }

        void DrawPerf()
        {
            if (!perf) return;
            string text = $"FPS {perfFps:0}  ·  {perfMs:0.0} ms  ·  最差 {perfWorstMs:0.0} ms";
            Shadowed(new Rect(1090, 6, 340, 22), text, small);
        }

        /// <summary>暗底描边：贴在夜景上也能读，不再用整条深色面板压画面。</summary>
        void Shadowed(Rect rect, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text)) return;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, style == small ? shadowSmall : shadow);
            GUI.Label(rect, text, style);
        }
        string Objective()
        {
            if (Game.WorldOnly) return "沿主轴与两条环路探索小镇";
            if (Game.State.ArchiveDoorOpen) return "进入档案室";
            if (Game.State.ClueACollected && Game.State.ClueBCollected) return "回到现实，在档案楼正门对照记录";
            if (!Game.State.UnlockedStationMaster || !Game.State.UnlockedArchivist) return "与站长、广场南侧的管理员交谈";
            return "以站长视角调查桥上站牌，以管理员视角调查东岸壁龛";
        }
        void OnDestroy()
        {
            if (panel != null) Destroy(panel);
        }
    }
}
