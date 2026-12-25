using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 标题画面（Figma「主菜单与展开原型」）：左侧菜单面板盖在历史街景版画上，右侧是设置页。
    /// 入口、存档与设置沿用游戏状态。
    /// </summary>
    public class SimpleTitleUI : MonoBehaviour
    {

        FigmaConfirmationDialog confirmation;
        FigmaMenuKeys keys;
        FigmaSavePanel saves;
        RectTransform settings, settingsBoard, background, frameLines;
        Image farFog, nearFog;
        internal static string LoadError;
        Text notice;
        bool loading;
        bool legacySaveNotice;

        const string MainScene = "Town";

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // 以高度为准缩放：面板按 1080 高设计，任何宽高比下都顶到上下边。
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var events = new GameObject("TitleEventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<InputSystemUIInputModule>();
            }

            BuildBackdrop();
            BuildMenu();
            BuildSettings();
            saves = FigmaSavePanel.Build(transform, null, () => keys.Blocked = false, () => FadeTo(MainScene));
            if (!string.IsNullOrEmpty(LoadError))
            {
                ShowError(LoadError);
                LoadError = null;
            }
            else if (legacySaveNotice)
                ShowError("检测到旧版存档，当前正式版本无法继续该存档；旧档未被修改。");
        }

        void ShowError(string message)
        {
            if (!notice)
            {
                notice = BVUi.Txt(transform, "Load error", "", 25, FigmaMenuUi.Cream, TextAnchor.MiddleCenter);
                BVUi.Place(notice.rectTransform, new Vector2(.5f, 0), new Vector2(960, 80), new Vector2(0, 64));
                FigmaMenuUi.SoftShadow(notice);
                notice.raycastTarget = false;
            }
            notice.text = message;
        }

        /// <summary>版画按 16:9 构图：画布更宽时按宽度铺满，上下多出来的部分裁掉。</summary>
        void LateUpdate()
        {
            float width = ((RectTransform)transform).rect.width;
            background.sizeDelta = new Vector2(Mathf.Max(1920f, width), Mathf.Max(1080f, width * 9f / 16f));
            frameLines.sizeDelta = new Vector2(Mathf.Max(0f, width - 612f), 1080f);
            float time = Time.unscaledTime;
            farFog.rectTransform.anchoredPosition = new Vector2(670f + 34f * Mathf.Sin(time * .075f), -555f);
            nearFog.rectTransform.anchoredPosition = new Vector2(315f + 58f * Mathf.Sin(time * .11f + 1.1f), -825f);
            farFog.color = new Color(1, 1, 1, .91f + .09f * Mathf.Sin(time * .13f));
            nearFog.color = new Color(1, 1, 1, .89f + .11f * Mathf.Cos(time * .17f));
            FigmaMenuUi.FitSettings(settingsBoard, width);
            keys.Blocked = loading || settings.gameObject.activeSelf || saves.gameObject.activeSelf || confirmation;
        }

        void BuildBackdrop()
        {
            background = BVUi.Node(transform, "Background");
            background.anchorMin = background.anchorMax = background.pivot = new Vector2(.5f, .5f);
            foreach (var layer in new[] { "StreetGraded", "Vignette" })
            {
                var image = BVUi.Img(background, layer, Figma(layer), Color.white);
                image.preserveAspect = false;
                BVUi.Stretch(image.rectTransform);
            }
            farFog = FigmaMenuUi.Art(background, "FogFar", 670, 555, 1160, 330);
            nearFog = FigmaMenuUi.Art(background, "FogNear", 315, 825, 1330, 220);
            // 标题背景是版画原图；屏幕亮度另由 FigmaPresentationSettings 的全屏层统一施加，不再固定曝光。
            FigmaPresentationSettings.AttachTitle(transform);

            // 右侧上下两条印刷边线：左端跟着面板（x=519），右端离画布右缘 93。
            frameLines = BVUi.Node(transform, "Frame lines");
            frameLines.anchorMin = frameLines.anchorMax = frameLines.pivot = new Vector2(1f, 1f);
            frameLines.anchoredPosition = new Vector2(-93f, 0f);
            Hairline(frameLines, "Top", 60f);
            Hairline(frameLines, "Bottom", 1025f);
        }

        static Sprite Figma(string asset)
        {
            var sprite = BVUi.FigmaSprite("Menu/" + asset);
            if (!sprite) throw new InvalidOperationException("缺少 Figma 界面素材 Menu/" + asset);
            return sprite;
        }

        static void Hairline(Transform parent, string name, float y)
        {
            var rect = FigmaMenuUi.Block(parent, name, BVUi.Hex("#76634E"), 0, y, 0, 1).rectTransform;
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1f);
            rect.sizeDelta = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
        }

        void BuildMenu()
        {
            var panel = FigmaMenuUi.MenuPanel(transform, "MenuPanel");
            FigmaMenuUi.MenuHeading(panel, "目之所及");

            // 正式玩家菜单只通往正式的 Town。旧版试玩、工坊试玩入口在所有构建模式都移除。
            // 「继续」按原稿保留固定位置；没有正式档时显示禁用态，不再按条目数压缩按钮行距。
            bool alphaSave = HasResumeSave();
            legacySaveNotice = !alphaSave && HasLegacySave();
            var rows = new List<FigmaMenuButton>();

            var resume = FigmaMenuUi.MenuButton(panel, "Btn_继续", "继续游戏", 29f, 382f, Resume);
            resume.interactable = alphaSave;
            rows.Add(resume);
            rows.Add(FigmaMenuUi.MenuButton(panel, "Btn_开始", "开始新游戏", 29f, 382f, () =>
            {
                ShowSettings(false);
                if (AlphaProgressFile.Exists) Confirm(FigmaConfirmationDialog.ActionKind.Overwrite, StartNewGame);
                else StartNewGame();
            }));
            // 自由漫游（观察者）：同一张正式图，进度与剧情档隔离，不需要先解任何谜题。
            rows.Add(FigmaMenuUi.MenuButton(panel, "Btn_自由漫游", "自由漫游", 29f, 382f, () =>
            {
                ShowSettings(false);
                if (!CanLoad(MainScene)) return;
                ImmersiveExperience.PendingTitleLoad = false;
                AlphaMainlineFlow.StartNewGameRequested = false;   // 观察者读现有档做底，不新建
                AlphaObserverMode.RequestedFromTitle = true;
                FadeTo(MainScene);
            }));
            rows.Add(FigmaMenuUi.MenuButton(panel, "Btn_存读档", "存读档", 29f, 382f, () =>
            {
                ShowSettings(false);
                saves.Open();
            }));
            rows.Add(FigmaMenuUi.MenuButton(panel, "Btn_设置", "设置", 29f, 382f, () => ShowSettings(true)));
            var quit = FigmaMenuUi.MenuButton(panel, "Btn_退出", "退出游戏", 29f, 382f, () =>
            {
                ShowSettings(false);
                Confirm(FigmaConfirmationDialog.ActionKind.Quit, () =>
                {
#if UNITY_STANDALONE
                    Application.Quit();
#endif
                });
            });
            FigmaMenuUi.LayoutMenuColumn(rows, quit);
            FigmaMenuUi.MenuFooter(panel);

            keys = panel.gameObject.AddComponent<FigmaMenuKeys>();
            keys.Bind();
        }

        void BuildSettings()
        {
            settings = BVUi.Node(transform, "Settings");
            BVUi.Stretch(settings);
            settingsBoard = FigmaMenuUi.Board(settings, "Settings panel", 1326, 867);
            FigmaSettingsPanel.Build(settingsBoard, null, () => ShowSettings(false), true);
            settings.gameObject.SetActive(false);
        }

        void ShowSettings(bool show)
        {
            settings.gameObject.SetActive(show);
            keys.Blocked = show;
        }

        void StartNewGame()
        {
            if (!CanLoad(MainScene) || loading) return;
            AlphaObserverMode.RequestedFromTitle = false;
            ImmersiveExperience.PendingTitleLoad = false; // 明确开新局，清掉可能的继续请求
            AlphaMainlineFlow.StartNewGameRequested = true;   // 进图后不读旧 α 进度
            FadeTo(MainScene);
        }

        void Resume()
        {
            ShowSettings(false);
            if (loading || !HasResumeSave() || !CanLoad(MainScene)) return;
            if (AlphaProgressFile.Load(out var status) == null)
            {
                if (status == AlphaProgressStatus.IOError)
                {
                    ShowError("暂时无法读取自动存档，请检查权限或稍后重试。");
                    return;
                }
                var backup = AlphaProgressFile.LoadBackup(out _);
                if (backup == null)
                {
                    ShowError("自动存档无法读取，也没有有效备份。请从存读档菜单选择手动存档。");
                    return;
                }
                Confirm(FigmaConfirmationDialog.ActionKind.Recover, () =>
                {
                    AlphaMainlineFlow.RequestLoad(backup);
                    FadeTo(MainScene);
                });
                return;
            }
            Confirm(FigmaConfirmationDialog.ActionKind.Load, () =>
            {
                AlphaMainlineFlow.StartNewGameRequested = false;
                ImmersiveExperience.PendingTitleLoad = false;
                FadeTo(MainScene);
            });
        }

        bool CanLoad(string scene)
        {
            if (Application.CanStreamedLevelBeLoaded(scene)) return true;
            Debug.LogWarning($"[SimpleTitleUI] 构建场景列表中找不到 {scene}。");
            return false;
        }

        void FadeTo(string scene)
        {
            if (loading) return;
            loading = true;
            GetComponent<GraphicRaycaster>().enabled = false;
            keys.Blocked = true;
            var fade = gameObject.AddComponent<IrisTransition>();
            fade.irisSprite = null;   // 不再使用瞳孔图，走纯黑淡出
            fade.CloseThen(() => StartCoroutine(LoadScene(scene)));
        }

        IEnumerator LoadScene(string scene)
        {
            var board = FigmaMenuUi.Board(transform, "Loading", 620, 300);
            FigmaMenuUi.Label(board, "Title", "目之所及", 84, FigmaMenuUi.Cream,
                0, 24, 620, 112, TextAnchor.MiddleCenter, true);
            FigmaMenuUi.Art(board, "Divider", 135, 150, 350, 20);
            var caption = FigmaMenuUi.Label(board, "Status", "正在载入", 24, FigmaMenuUi.Muted,
                0, 198, 620, 42, TextAnchor.MiddleCenter);
            FigmaMenuUi.Block(board, "Track", BVUi.Hex("#42392D"), 100, 268, 420, 2);
            var progress = FigmaMenuUi.Block(board, "Progress", FigmaMenuUi.Gold, 100, 268, 0, 2).rectTransform;
            var marker = FigmaMenuUi.Art(board, "Diamond", 94, 263, 12, 12).rectTransform;
            yield return null;
            var operation = SceneManager.LoadSceneAsync(scene);
            operation.allowSceneActivation = false;
            try
            {
                // 激活前，Unity 的场景读取进度上限是 0.9。
                while (true)
                {
                    float width = 420f * Mathf.Clamp01(operation.progress / .9f);
                    progress.sizeDelta = new Vector2(width, 2);
                    marker.anchoredPosition = new Vector2(94 + width, -263);
                    if (operation.progress >= .9f) break;
                    yield return null;
                }
                caption.text = "载入完成";
                yield return null;
            }
            finally { operation.allowSceneActivation = true; }
        }

        void Confirm(FigmaConfirmationDialog.ActionKind action, System.Action accepted)
        {
            if (loading || confirmation) return;
            confirmation = FigmaConfirmationDialog.Open(transform, action, accepted);
            keys.Blocked = confirmation;
        }

        [System.Serializable]
        sealed class SceneProbe { public string Scene; }

        static bool HasResumeSave() =>
            AlphaProgressFile.Exists || System.IO.File.Exists(AlphaProgressFile.BackupOf(AlphaProgressFile.Path));

        /// <summary>旧 Immersive 存档与旧场景名只用于告知玩家不能继续，不会再被加载进正式游戏。</summary>
        static bool HasLegacySave()
        {
            if (ImmersiveExperience.HasDefaultSave()) return true;
            string scene = SavedScene();
            return !string.IsNullOrEmpty(scene) && scene != MainScene;
        }

        /// <summary>轻量读取存档记录的场景名（JsonUtility 忽略其余字段，不碰 ImmersiveSave 结构）。</summary>
        static string SavedScene()
        {
            try
            {
                var path = ImmersiveExperience.DefaultSavePath;
                if (!System.IO.File.Exists(path)) return null;
                return JsonUtility.FromJson<SceneProbe>(System.IO.File.ReadAllText(path))?.Scene;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[SimpleTitleUI] 存档场景探测失败：{e.Message}");
                return null;
            }
        }
    }
}
