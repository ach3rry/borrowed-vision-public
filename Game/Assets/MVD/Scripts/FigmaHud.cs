using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 正式图的 Figma 界面层：探索界面的准星、交互提示、当前目标和系统消息，以及 Esc 菜单和设置页。
    /// 画布挂在玩家相机上渲染（Screen Space - Camera），自动截图里看得到。
    /// 只负责显示：模式切换、输入协调和存档都还是原来的逻辑。
    /// </summary>
    public sealed class FigmaHud : MonoBehaviour
    {
        MVDHUD hud;
        FigmaMenuKeys keys;
        FigmaSavePanel saves;
        RectTransform explore, pause, observerPause, settings, settingsBoard;
        FigmaMenuKeys observerKeys;
        Image crosshair;
        GameObject prompt, objective;
        Text promptName, objectiveTitle, objectiveHint, toast;
        RectTransform objectiveMarker;
        AlphaStep shownStep;
        float updatedUntil, nextGoalRefresh;

        public static FigmaHud Create(MVDHUD owner)
        {
            var view = owner.Game != null && owner.Game.Player != null ? owner.Game.Player.View : null;
            var canvas = BVUi.CreateCanvas(owner.transform, "FigmaHud", view);
            canvas.sortingOrder = 20;
            canvas.planeDistance = .12f;
            // 以高度为准缩放：各块界面都按 1080 高设计，贴边的元素跟着画布左右缘走。
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            var figma = canvas.gameObject.AddComponent<FigmaHud>();
            figma.hud = owner;
            figma.Build();
            return figma;
        }

        void Build()
        {
            BuildExplore();
            BuildPause();
            BuildObserverPause();
            BuildSettings();
            saves = FigmaSavePanel.Build(transform, hud.Alpha, null, null);
            FigmaPresentationSettings.AttachWorld(transform);
            pause.gameObject.SetActive(false);
            observerPause.gameObject.SetActive(false);
            settings.gameObject.SetActive(false);
            explore.gameObject.SetActive(false);
        }

        static Sprite Figma(string asset)
        {
            var sprite = BVUi.FigmaSprite("Menu/" + asset);
            if (!sprite) throw new InvalidOperationException("缺少 Figma 界面素材 Menu/" + asset);
            return sprite;
        }

        void BuildExplore()
        {
            explore = FigmaMenuUi.Board(transform, "Explore", 1920, 1080);
            BVUi.Stretch(explore);
            crosshair = BVUi.Img(explore, "Crosshair", Figma("Crosshair"), Color.white);
            BVUi.Place(crosshair.rectTransform, new Vector2(.5f, .5f), new Vector2(51.2f, 51.2f), Vector2.zero);

            // 交互提示贴着画面下缘居中：物件名、一道细分隔线、按键框加动作。
            prompt = BVUi.Node(explore, "Interaction prompt").gameObject;
            var promptRect = (RectTransform)prompt.transform;
            BVUi.Place(promptRect, new Vector2(.5f, 0f), new Vector2(340f, 93f), new Vector2(0f, 96f + 46.5f));
            promptName = FigmaMenuUi.Label(promptRect, "Object", "", 26, FigmaMenuUi.Cream, 0, -18, 340, 51, TextAnchor.MiddleCenter);
            FigmaMenuUi.SoftShadow(promptName);
            FigmaMenuUi.Art(promptRect, "Divider", -5, 26, 350, 20);
            FigmaMenuUi.Keycap(promptRect, "E", 126, 53.5f, 34f);
            FigmaMenuUi.SoftShadow(FigmaMenuUi.Label(promptRect, "Action", "互动", 20, FigmaMenuUi.Cream, 170, 55.5f, 90, 30));

            // 目标从右下向上展开。方位和距离只在主动打开帮助时显示。
            objective = BVUi.Node(explore, "Objective").gameObject;
            var box = (RectTransform)objective.transform;
            box.anchorMin = box.anchorMax = new Vector2(1f, .18f);
            box.pivot = new Vector2(0f, 0f);
            box.anchoredPosition = new Vector2(-428f, 0);
            box.sizeDelta = new Vector2(360f, 124f);
            objectiveTitle = FigmaMenuUi.Label(box, "Title", "", 28, FigmaMenuUi.Gold, 0, 0, 360, 40, TextAnchor.MiddleLeft, true);
            FigmaMenuUi.SoftShadow(objectiveTitle);
            objectiveMarker = FigmaMenuUi.Art(box, "ObjectiveMarker", 0, 60, 10, 10).rectTransform;
            objectiveHint = FigmaMenuUi.Label(box, "Hint", "", 21, FigmaMenuUi.Cream, 22, 49, 338, 33, TextAnchor.UpperLeft);
            FigmaMenuUi.SoftShadow(objectiveHint);

            toast = FigmaMenuUi.Label(explore, "Message", "", 20, FigmaMenuUi.Cream, 0, 0, 900, 36, TextAnchor.MiddleCenter);
            FigmaMenuUi.SoftShadow(toast);
            BVUi.Place(toast.rectTransform, new Vector2(.5f, 0f), new Vector2(900f, 36f), new Vector2(0f, 244f));
        }

        void BuildPause()
        {
            pause = FigmaMenuUi.MenuPanel(transform, "PauseMenu");
            FigmaMenuUi.MenuHeading(pause, "目之所及");
            var rows = new[]
            {
                FigmaMenuUi.MenuButton(pause, "ResumeGame", "继续", 29, 382, () => hud.Game.SetMode(GameplayMode.Explore)),
                FigmaMenuUi.MenuButton(pause, "EnterObserver", "自由漫游（观察者）", 29, 382, () => hud.Alpha.EnterObserver()),
                FigmaMenuUi.MenuButton(pause, "ReturnToTitle", "返回主菜单", 29, 382, ReturnToTitle),
                FigmaMenuUi.MenuButton(pause, "OpenSettings", "设置", 29, 382, () => hud.Game.SetMode(GameplayMode.Settings)),
                FigmaMenuUi.MenuButton(pause, "OpenSaves", "存读档", 29, 382, () => saves.Open()),
            };
            var quit = FigmaMenuUi.MenuButton(pause, "QuitGame", "退出游戏", 29, 382, ConfirmQuit);
            FigmaMenuUi.LayoutMenuColumn(rows, quit);
            FigmaMenuUi.MenuFooter(pause);
            keys = pause.gameObject.AddComponent<FigmaMenuKeys>();
        }

        /// <summary>自由漫游（观察者）的 Esc 菜单：六个地点、退出回剧情、设置、返回主菜单。
        /// 和暂停页同一套零件，只是版面换成分两列的地图式入口。</summary>
        void BuildObserverPause()
        {
            observerPause = FigmaMenuUi.Board(transform, "ObserverMenu", 1326, 867);
            void Resume() => hud.Game.SetMode(GameplayMode.Explore);
            FigmaMenuUi.Panel(observerPause, "自由漫游", Resume);
            FigmaMenuUi.Label(observerPause, "Hint", "选择地点 · 进度与剧情档隔离", 20, FigmaMenuUi.Cream, 56, 176, 900, 30);
            var stops = new (string name, string caption, AlphaObserverMode.Stop stop)[]
            {
                ("StopWorkshop", "维修师住所", AlphaObserverMode.Stop.Workshop),
                ("StopClock", "街心巨钟", AlphaObserverMode.Stop.Clock),
                ("StopAnthony", "安东尼住宅", AlphaObserverMode.Stop.Anthony),
                ("StopTavern", "金匙酒馆", AlphaObserverMode.Stop.Tavern),
                ("StopChurch", "教堂中殿", AlphaObserverMode.Stop.Church),
                ("StopInnerRoom", "教堂内室", AlphaObserverMode.Stop.InnerRoom),
            };
            for (int i = 0; i < stops.Length; i++)
            {
                var (name, caption, stop) = stops[i];
                FigmaMenuUi.MenuButton(observerPause, name, caption, i % 2 == 0 ? 56 : 676, 232 + (i / 2) * 78,
                    () =>
                    {
                        if (AlphaObserverMode.JumpTo(hud.Alpha, stop)) return;
                        hud.Game.SetMode(GameplayMode.Explore);
                        hud.Game.Notify("该地点的落脚位置被挡住了。");
                    }, 560, 64);
            }
            FigmaMenuUi.MenuButton(observerPause, "ResumeObserver", "继续自由漫游", 56, 486,
                () => hud.Game.SetMode(GameplayMode.Explore), 560, 64);
            FigmaMenuUi.MenuButton(observerPause, "ExitObserver", "退出并回到剧情", 676, 486,
                () => AlphaObserverMode.Exit(hud.Alpha), 560, 64);
            FigmaMenuUi.MenuButton(observerPause, "ObserverSettings", "设置", 56, 570,
                () => hud.Game.SetMode(GameplayMode.Settings), 560, 64);
            FigmaMenuUi.MenuButton(observerPause, "ObserverReturnToTitle", "返回主菜单", 676, 570,
                () => hud.Alpha.ReturnToTitle(), 560, 64);
            FigmaMenuUi.Label(observerPause, "Controls", "P 摄影 · F2 自由飞行 · Space 上升 · C 下降", 20, FigmaMenuUi.Muted,
                56, 760, 1200, 30);
            observerKeys = observerPause.gameObject.AddComponent<FigmaMenuKeys>();
        }

        void ReturnToTitle()
        {
            var flow = hud.Alpha;
            if (flow.Input.InOverlay || flow.LoadingScene || flow.TryReturnToTitle() || !Application.CanStreamedLevelBeLoaded(flow.TitleScene)) return;
            FigmaConfirmationDialog.Open(transform, FigmaConfirmationDialog.ActionKind.Discard,
                () => flow.TryReturnToTitle(true), flow.Input);
        }

        void ConfirmQuit() =>
            FigmaConfirmationDialog.Open(transform, FigmaConfirmationDialog.ActionKind.Quit, () => Application.Quit(), hud.Alpha.Input);

        void BuildSettings()
        {
            settings = BVUi.Node(transform, "Settings");
            BVUi.Stretch(settings);
            var scrim = FigmaMenuUi.Block(settings, "Scrim", new Color(0f, 0f, 0f, .35f), 0, 0, 0, 0);
            scrim.raycastTarget = true;   // 挡住对场景和后面菜单的点击
            BVUi.Stretch(scrim.rectTransform);
            settingsBoard = FigmaMenuUi.Board(settings, "Settings panel", 1326, 867);
            FigmaSettingsPanel.Build(settingsBoard, hud.Game.Player, () => hud.Game.SetMode(GameplayMode.Pause));
        }

        void Update()
        {
            var game = hud.Game;
            var alpha = hud.Alpha;
            if (game == null || alpha == null) return;

            bool setup = game.Mode == GameplayMode.Settings;
            bool observer = AlphaObserverMode.Active;
            bool paused = game.Mode == GameplayMode.Pause && !observer;
            bool roaming = game.Mode == GameplayMode.Pause && observer;
            if (pause.gameObject.activeSelf != paused)
            {
                pause.gameObject.SetActive(paused);
                if (paused) keys.Bind();
            }
            if (observerPause.gameObject.activeSelf != roaming)
            {
                observerPause.gameObject.SetActive(roaming);
                if (roaming) observerKeys.Bind();
            }
            bool blocked = setup || saves.gameObject.activeSelf
                || alpha.Input != null && alpha.Input.TopOwner == "figma.confirmation";
            keys.Blocked = blocked;
            observerKeys.Blocked = blocked;

            if (settings.gameObject.activeSelf != setup) settings.gameObject.SetActive(setup);
            if (setup) FigmaMenuUi.FitSettings(settingsBoard, ((RectTransform)transform).rect.width, centered: true);

            bool exploring = game.Mode == GameplayMode.Explore;
            if (explore.gameObject.activeSelf != exploring) explore.gameObject.SetActive(exploring);
            if (exploring) RefreshExplore();
        }

        void RefreshExplore()
        {
            var target = hud.Interactor != null ? hud.Interactor.Target : null;
            bool aimed = target != null && !string.IsNullOrEmpty(target.Prompt);
            crosshair.gameObject.SetActive(AlphaPlayerSettings.Crosshair);
            crosshair.sprite = Figma(aimed ? "CrosshairTarget" : "Crosshair");
            prompt.SetActive(aimed);
            if (aimed) promptName.text = target.Prompt;

            var game = hud.Game;
            bool message = Time.unscaledTime < game.MessageUntil && !string.IsNullOrEmpty(game.Message);
            if (toast.gameObject.activeSelf != message) toast.gameObject.SetActive(message);
            if (message && toast.text != game.Message) toast.text = game.Message;

            // 目标正文可能随任务进度变化。
            if (Time.unscaledTime < nextGoalRefresh) return;
            nextGoalRefresh = Time.unscaledTime + .25f;
            RefreshGoal();
        }

        void RefreshGoal()
        {
            var step = AlphaObserverMode.Active ? null : hud.Alpha.CurrentStep;   // 自由漫游里没有剧情目标
            objective.SetActive(step != null);
            if (step == null) return;
            if (step != shownStep)
            {
                shownStep = step;   // 目标刚更新：当前这一行先用金色亮一会儿（原稿 State=Updated）
                updatedUntil = Time.unscaledTime + 3f;
            }
            objectiveTitle.text = step.Title;
            objectiveHint.text = hud.Alpha.CurrentStepHint;
            float titleHeight = Mathf.Max(40f, Mathf.Ceil(objectiveTitle.preferredHeight));
            float hintTop = titleHeight + 9f;
            float hintHeight = Mathf.Max(33f, Mathf.Ceil(objectiveHint.preferredHeight));
            FigmaMenuUi.At(objectiveTitle.rectTransform, 0, 0, 360, titleHeight);
            FigmaMenuUi.At(objectiveHint.rectTransform, 22, hintTop, 338, hintHeight);
            FigmaMenuUi.At(objectiveMarker, 0, hintTop + 10, 10, 10);
            ((RectTransform)objective.transform).sizeDelta = new Vector2(360, hintTop + hintHeight);
            objectiveHint.color = Time.unscaledTime < updatedUntil ? FigmaMenuUi.Gold : FigmaMenuUi.Cream;
        }
    }
}
