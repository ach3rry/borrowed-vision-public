using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 安东尼实验室的界面：探索准星与交互提示、Esc 菜单、设置页，全部复用主菜单同一套 Figma 零件。
    /// 正式地图由 FigmaHud 负责，这层只服务独立实验室。
    /// </summary>
    public sealed class AnthonyResidenceHud : MonoBehaviour
    {
        public AnthonyResidenceLab Lab;
        public PrototypeGameManager Game;
        public PlayerInteractor Interactor;
        public FirstPersonController Player;
        public Camera View;

        RectTransform pause, settings, settingsBoard;
        Image crosshair;
        GameObject prompt;
        Text promptText;
        FigmaMenuKeys keys;
        bool paused;
        public bool Paused => paused;
        string shownPrompt;

        public static AnthonyResidenceHud Create(AnthonyResidenceLab lab, PrototypeGameManager game,
            PlayerInteractor interactor, FirstPersonController player, Camera view)
        {
            var canvas = BVUi.CreateCanvas(lab.transform, "Anthony UI", view);
            canvas.sortingOrder = 20;
            canvas.planeDistance = .12f;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.matchWidthOrHeight = 1f;
            var hud = canvas.gameObject.AddComponent<AnthonyResidenceHud>();
            hud.Lab = lab;
            hud.Game = game;
            hud.Interactor = interactor;
            hud.Player = player;
            hud.View = view;
            hud.Build();
            return hud;
        }

        void Awake()
        {
            // 画布与零件随场景保存，重新加载时按名字找回引用；没有（运行时新建）才重新搭建。
            if (crosshair) return;
            var root = transform;
            crosshair = root.Find("Crosshair")?.GetComponent<Image>();
            var promptRoot = root.Find("Interaction prompt");
            prompt = promptRoot ? promptRoot.gameObject : null;
            promptText = promptRoot ? promptRoot.Find("Object")?.GetComponent<Text>() : null;
            pause = root.Find("PauseMenu") as RectTransform;
            settings = root.Find("Settings") as RectTransform;
            settingsBoard = root.Find("Settings/Settings panel") as RectTransform;
            keys = pause ? pause.GetComponent<FigmaMenuKeys>() : null;
            if (!crosshair || !prompt || !promptText || !pause || !settings || !settingsBoard || !keys) Build();
        }

        void Build()
        {
            crosshair = BVUi.Img(transform, "Crosshair", BVUi.FigmaSprite("Menu/Crosshair"), Color.white);
            BVUi.Place(crosshair.rectTransform, Vector2.one * .5f, new Vector2(51.2f, 51.2f), Vector2.zero);
            prompt = BVUi.Node(transform, "Interaction prompt").gameObject;
            var rect = (RectTransform)prompt.transform;
            BVUi.Place(rect, new Vector2(.5f, 0f), new Vector2(340f, 93f), new Vector2(0f, 96f + 46.5f));
            promptText = FigmaMenuUi.Label(rect, "Object", "", 26, FigmaMenuUi.Cream, 0, -18, 340, 51, TextAnchor.MiddleCenter);
            FigmaMenuUi.SoftShadow(promptText);
            FigmaMenuUi.Art(rect, "Divider", -5, 26, 350, 20);
            FigmaMenuUi.Keycap(rect, "E", 126, 53.5f, 34f);
            FigmaMenuUi.SoftShadow(FigmaMenuUi.Label(rect, "Action", "互动", 20, FigmaMenuUi.Cream, 170, 55.5f, 90, 30));
            prompt.SetActive(false);

            pause = FigmaMenuUi.MenuPanel(transform, "PauseMenu");
            FigmaMenuUi.MenuHeading(pause, "目之所及");
            FigmaMenuUi.MenuButton(pause, "Resume", "继续", 29, 382, Resume);
            FigmaMenuUi.MenuButton(pause, "OpenSettings", "设置", 29, 457, () => ShowSettings(true));
            FigmaMenuUi.MenuButton(pause, "Quit", "退出游戏", 29, 787, () =>
            {
#if UNITY_STANDALONE
                Application.Quit();
#endif
            });
            FigmaMenuUi.MenuFooter(pause);
            keys = pause.gameObject.AddComponent<FigmaMenuKeys>();
            pause.gameObject.SetActive(false);

            settings = BVUi.Node(transform, "Settings");
            BVUi.Stretch(settings);
            var blocker = BVUi.Img(settings, "Scrim", null, Color.clear);
            blocker.raycastTarget = true;
            BVUi.Stretch(blocker.rectTransform);
            settingsBoard = FigmaMenuUi.Board(settings, "Settings panel", 1326, 867);
            FigmaSettingsPanel.Build(settingsBoard, Player, () => ShowSettings(false));
            settings.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (settings.gameObject.activeSelf) { ShowSettings(false); return; }
            if (paused) Resume(); else Pause();
        }

        void Pause()
        {
            paused = true;
            pause.gameObject.SetActive(true);
            keys.Bind();
            Game.SetMode(GameplayMode.Pause);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Resume()
        {
            paused = false;
            pause.gameObject.SetActive(false);
            settings.gameObject.SetActive(false);
            Game.SetMode(GameplayMode.Explore);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void ShowSettings(bool show)
        {
            settings.gameObject.SetActive(show);
            keys.Blocked = show;
            if (show) FigmaMenuUi.FitSettings(settingsBoard, ((RectTransform)transform).rect.width, centered: true);
        }

        void Update()
        {
            bool exploring = !paused && Game.Mode == GameplayMode.Explore;
            if (crosshair.gameObject.activeSelf != exploring) crosshair.gameObject.SetActive(exploring);
            var target = Interactor != null ? Interactor.Target : null;
            bool aimed = exploring && target != null && !string.IsNullOrEmpty(target.Prompt);
            if (prompt.activeSelf != aimed) prompt.SetActive(aimed);
            if (aimed && shownPrompt != target.Prompt) { shownPrompt = target.Prompt; promptText.text = shownPrompt; }
        }
    }
}
