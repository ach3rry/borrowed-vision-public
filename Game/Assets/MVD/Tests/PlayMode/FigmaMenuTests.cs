using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// Figma 主菜单、Esc 菜单、设置页和探索界面的走查：入口一个不少、设置改了真生效、键盘能选能确认，
    /// 并把每个画面拍成 1920×1080 落到 Logs/FigmaMenu/，和设计稿对照。
    /// 相机 → RenderTexture → ReadPixels，不用 ScreenCapture（批处理下会挂，经验录 #39）。
    /// </summary>
    public sealed class FigmaMenuTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/FigmaMenu"));

        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInput;
        Keyboard keyboard;
        Mouse mouse;
        (float volume, float fov, float sensitivity, float headBob, bool crosshair) settings;
        (float music, float effects, float brightness) presentation;
        int savedResolution;
        bool hadResolutionPref;
        int savedResolutionPref;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            savedResolution = AlphaPlayerSettings.ResolutionIndex;
            hadResolutionPref = PlayerPrefs.HasKey(AlphaPlayerSettings.ResolutionPrefsKey);
            savedResolutionPref = PlayerPrefs.GetInt(AlphaPlayerSettings.ResolutionPrefsKey, AlphaPlayerSettings.ResolutionDefaultIndex);
            settings = (AlphaPlayerSettings.Volume, AlphaPlayerSettings.FieldOfView,
                AlphaPlayerSettings.Sensitivity, AlphaPlayerSettings.HeadBob, AlphaPlayerSettings.Crosshair);
            presentation = (AlphaPlayerSettings.Music, AlphaPlayerSettings.Effects, AlphaPlayerSettings.Brightness);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Directory.CreateDirectory(Folder);
            AlphaProgressFile.Path = Path.Combine(Folder, "save_" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
            AlphaObserverMode.RequestedFromTitle = false;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            AlphaPlayerSettings.Volume = settings.volume;
            AlphaPlayerSettings.FieldOfView = settings.fov;
            AlphaPlayerSettings.Sensitivity = settings.sensitivity;
            AlphaPlayerSettings.HeadBob = settings.headBob;
            AlphaPlayerSettings.Crosshair = settings.crosshair;
            AlphaPlayerSettings.Music = presentation.music;
            AlphaPlayerSettings.Effects = presentation.effects;
            AlphaPlayerSettings.Brightness = presentation.brightness;
            AlphaPlayerSettings.ResolutionIndex = savedResolution;
            if (hadResolutionPref) PlayerPrefs.SetInt(AlphaPlayerSettings.ResolutionPrefsKey, savedResolutionPref);
            else PlayerPrefs.DeleteKey(AlphaPlayerSettings.ResolutionPrefsKey);
            PlayerPrefs.Save();
            AlphaProgressFile.Delete();
            for (int slot = 1; slot <= AlphaProgressFile.ManualSlotCount; slot++)
                File.Delete(Path.Combine(Folder, Path.GetFileNameWithoutExtension(AlphaProgressFile.Path) + ".slot-" + slot + ".json"));
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInput;
        }

        [UnityTest]
        public IEnumerator MusicMatchesAcrossTitleAndTown()
        {
            AlphaPlayerSettings.ResetToDefaults();
            var clip = Resources.Load<AudioClip>("Audio/ExplorationNocturne");
            Assert.IsNotNull(clip);
            foreach (var scene in new[] { "Title", "Town" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return new WaitForSecondsRealtime(1.2f);
                var sources = System.Array.FindAll(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),
                    s => s.clip == clip && s.isPlaying);
                Assert.AreEqual(1, sources.Length, scene);
                var music = sources[0];
                Debug.Log($"[MusicMatch] {scene} clip={music.clip.name} gain={music.volume} listener={AudioListener.volume}");
                Assert.IsNull(music.outputAudioMixerGroup);
                Assert.AreEqual(1f, AudioListener.volume, .001f);
                Assert.AreEqual(.60f * .81f, music.volume, .001f);
                AlphaPlayerSettings.Music = .30f;
                Assert.AreEqual(.30f * .81f, music.volume, .001f);
                AlphaPlayerSettings.Music = .60f;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator C_ManualSaveSlotsAndLoadConfirmation()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            yield return FadeIn(flow.Story);
            flow.Input.Clear();
            flow.Game.SetMode(GameplayMode.Pause);
            yield return null;
            var hud = Object.FindAnyObjectByType<FigmaHud>();
            var camera = flow.Game.Player.View;
            Click(camera, Find(hud, "PauseMenu/OpenSaves"));
            yield return null;
            const string panel = "SaveLoad/SaveLoad panel/";
            Assert.IsFalse(Find(hud, panel + "Load 1").GetComponent<Button>().interactable);
            Click(camera, Find(hud, panel + "Save 1"));
            var saved = AlphaProgressFile.LoadSlot(1);
            Assert.IsNotNull(saved, "点「保存」应真的写盘");
            Assert.AreEqual(AlphaPuzzleRuntime.Current.Day, saved.Day);
            Assert.IsFalse(AlphaProgressFile.HasSlot(2));
            Assert.AreEqual(flow.Story.Stage.Title + "\n" + flow.Story.Stage.StepTitle,
                Find(hud, panel + "Progress 1").GetComponent<Text>().text,
                "档位进度应报日程表上能证实的阶段");

            // 再用真实鼠标（移动、按下、松开）存进 2 号档，证明事件系统这条链也是通的。
            yield return PressReal(camera, Find(hud, panel + "Save 2"));
            Assert.IsTrue(AlphaProgressFile.HasSlot(2), "真实鼠标点击应能存进 2 号档");
            Assert.IsNotNull(AlphaProgressFile.LoadSlot(2), "2 号档应能读回");
            yield return Snap(camera, "14_save_panel");

            Click(camera, Find(hud, panel + "Save 1"));
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<FigmaConfirmationDialog>());
            Click(camera, GameObject.Find("Cancel"));
            yield return null;
            Assert.IsNotNull(AlphaProgressFile.LoadSlot(1));
            Click(camera, Find(hud, panel + "Load 1"));
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<FigmaConfirmationDialog>());
            Click(camera, GameObject.Find("Confirm"));
            yield return null;
            Assert.AreEqual(saved.Day, AlphaProgressFile.Load().Day);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator A_Title_ShowsEveryEntry_AndSettingsChangeImmediately()
        {
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            yield return null;
            var title = Object.FindAnyObjectByType<SimpleTitleUI>();
            Assert.IsNotNull(title, "标题场景必须有 SimpleTitleUI");
            var canvas = title.GetComponent<Canvas>();
            foreach (var name in new[] { "Btn_继续", "Btn_开始", "Btn_自由漫游", "Btn_存读档", "Btn_设置", "Btn_退出" })
                Assert.IsNotNull(GameObject.Find(name), "标题菜单缺 " + name);
            Assert.IsNull(GameObject.Find("Btn_旧版试玩"), "所有构建模式都不应有旧版试玩入口");
            Assert.IsNull(GameObject.Find("Btn_工坊试玩"), "所有构建模式都不应有工坊试玩入口");
            Assert.IsNull(GameObject.Find("Btn_工坊试玩"), "开发版也不应出现工坊入口");

            var titleCamera = Camera.main;
            Assert.IsNotNull(titleCamera, "Title 必须有一台有效的 Base Camera");
            Assert.AreEqual(1, Object.FindObjectsByType<Camera>().Length, "Title 只应有一台相机");
            Assert.AreEqual(CameraClearFlags.SolidColor, titleCamera.clearFlags);
            Assert.AreEqual(0, titleCamera.cullingMask);
            Assert.AreEqual(0, titleCamera.targetDisplay);
            Assert.IsFalse(titleCamera.allowHDR);
            Assert.IsFalse(titleCamera.allowMSAA);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length, "Title 只应有一个 AudioListener");
            Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>().Length, "Title 只应有一个 EventSystem");

            var start = GameObject.Find("Btn_开始").GetComponent<FigmaMenuButton>();
            Assert.AreEqual(Selectable.Transition.None, start.transition, "可见笔触由状态函数控制，不靠 SpriteSwap");
            Assert.AreEqual("开始新游戏", start.Caption.text);
            Assert.IsTrue(start.Chosen, "无档时默认选中首个可用项「开始新游戏」");
            Assert.IsTrue(start.Stroke.enabled && start.Stroke.sprite != null, "选中项应有可见笔触");
            Assert.AreEqual("MenuSelected", start.Stroke.sprite.texture.name, "选中项应使用满笔墨刷");
            Assert.AreEqual("EBDDBD", ColorUtility.ToHtmlStringRGB(start.Caption.color), "选中态的字色");
            var backgroundRoot = title.transform.Find("Background");
            Assert.IsNotNull(backgroundRoot);
            Assert.IsNull(title.transform.Find("Screen brightness"), "不能再有盖住整个 UI 的全屏亮度蒙版");
            Assert.IsNull(title.transform.Find("Background/Screen brightness"), "白纱蒙版已经移除，改为背景材质曝光");
            Image brightImage = null;
            foreach (var image in backgroundRoot.GetComponentsInChildren<Image>(true))
                if (image.material != null && image.material.shader.name == "BorrowedVision/TitleBrightnessUI") { brightImage = image; break; }
            Assert.IsNotNull(brightImage, "标题 Background 应使用曝光乘法材质");
            foreach (var image in title.GetComponentsInChildren<Image>(true))
                if (image.material != null && image.material.shader.name == "BorrowedVision/TitleBrightnessUI")
                    Assert.IsTrue(image.transform.IsChildOf(backgroundRoot), "亮度材质只能给 Background，不能给菜单/设置 UI：" + image.name);
            var brightnessMaterial = brightImage.material;
            AlphaPlayerSettings.Brightness = .5f;
            yield return null;
            Assert.That(brightnessMaterial.GetFloat("_Brightness"), Is.EqualTo(1f).Within(.001f), "50% 中性时曝光为 1");
            AlphaPlayerSettings.Brightness = .25f;
            yield return null;
            Assert.That(brightnessMaterial.GetFloat("_Brightness"), Is.LessThan(.8f), "25% 时背景按曝光压暗");
            yield return SnapOverlay(canvas, "01b_title_brightness_25");
            AlphaPlayerSettings.Brightness = 1f;
            yield return null;
            Assert.That(brightnessMaterial.GetFloat("_Brightness"), Is.GreaterThan(2f), "100% 时背景按曝光提亮（不是白纱）");
            AlphaPlayerSettings.Brightness = .65f;
            yield return null;
            Assert.That(brightnessMaterial.GetFloat("_Brightness"), Is.GreaterThan(1.2f), "65% 时背景是多倍曝光");
            yield return SnapOverlay(canvas, "01c_title_brightness_65");
            AlphaPlayerSettings.Brightness = .5f;
            yield return null;
            Assert.That(brightnessMaterial.GetFloat("_Brightness"), Is.EqualTo(1f).Within(.001f), "50% 为中性");
            AlphaPlayerSettings.Brightness = presentation.brightness;
            yield return null;

            var heading = title.transform.Find("MenuPanel/Title").GetComponent<Text>();
            Assert.AreEqual("目之所及", heading.text);
            Assert.AreEqual("Huiwenmincho-improved", heading.font.name, "标题应使用随工程交付的汇文明朝体");

            var resume = GameObject.Find("Btn_继续").GetComponent<FigmaMenuButton>();
            Assert.IsFalse(resume.IsInteractable(), "无正式档时继续游戏应在固定位置禁用");
            foreach (var entry in new[] { ("Btn_继续", 382f), ("Btn_开始", 457f), ("Btn_自由漫游", 532f),
                         ("Btn_存读档", 607f), ("Btn_设置", 682f), ("Btn_退出", 787f) })
            {
                var rt = (RectTransform)GameObject.Find(entry.Item1).transform;
                Assert.AreEqual(29f, rt.anchoredPosition.x, .01f, entry.Item1 + " 列 x 来自 Figma MenuButtons");
                Assert.AreEqual(-entry.Item2, rt.anchoredPosition.y, .01f, entry.Item1 + " 行 y 来自 Figma MenuButtons");
                Assert.AreEqual(400f, rt.rect.width, .01f);
                Assert.AreEqual(64f, rt.rect.height, .01f);
            }
            var rects = new System.Collections.Generic.List<Rect>();
            foreach (var b in title.GetComponentsInChildren<FigmaMenuButton>(false))
                if (b.gameObject.activeInHierarchy) rects.Add(WorldRect((RectTransform)b.transform));
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), "菜单按钮 RectTransform 命中区域不能重叠");
            yield return SnapOverlay(canvas, "01_title");

            // 鼠标悬停：悬停项变成当前项，字色点亮。
            var settingsButton = GameObject.Find("Btn_设置").GetComponent<FigmaMenuButton>();
            ExecuteEvents.Execute(settingsButton.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            Assert.IsTrue(settingsButton.Chosen, "悬停应把当前项移过去");
            Assert.IsFalse(start.Chosen);
            Assert.IsTrue(settingsButton.Stroke.enabled && settingsButton.Stroke.sprite != null, "悬停项应出现笔触");
            Assert.AreEqual("MenuSelected", settingsButton.Stroke.sprite.texture.name,
                "鼠标悬停会把当前项移过去，按优先级「当前选中」高于「悬停」");
            Assert.IsFalse(start.Stroke.enabled, "离开选中后原来的笔触应收起");

            Trigger(Find(title, "MenuPanel/Btn_设置"));
            yield return null;
            Assert.IsTrue(title.transform.Find("Settings").gameObject.activeSelf, "「设置」应打开设置页");
            yield return SnapOverlay(canvas, "02_title_settings");

            var volume = Find(title, "Settings/Settings panel/总音量 slider").GetComponent<Slider>();
            volume.value = .33f;
            Assert.That(AlphaPlayerSettings.Volume, Is.EqualTo(.33f).Within(.001f), "拖动滑块应立刻写入设置");
            Trigger(Find(title, "Settings/Settings panel/开启／关闭 selector/Previous"));
            Assert.IsFalse(AlphaPlayerSettings.Crosshair, "箭头应切换开关");
            yield return SnapOverlay(canvas, "03_title_settings_changed");
            Trigger(Find(title, "Settings/Settings panel/Reset settings"));
            Assert.That(AlphaPlayerSettings.Volume, Is.EqualTo(1f).Within(.001f), "恢复默认应还原音量");
            Assert.IsTrue(AlphaPlayerSettings.Crosshair);
            Assert.That(AlphaPlayerSettings.Music, Is.EqualTo(.60f).Within(.001f), "恢复默认应还原背景音乐到 60%");
            Assert.That(AlphaPlayerSettings.Effects, Is.EqualTo(.30f).Within(.001f), "恢复默认应还原新的音效默认值");
            Assert.IsTrue(title.transform.Find("Settings").gameObject.activeSelf, "改完设置后设置页应还开着；屏幕 " +
                Screen.width + "×" + Screen.height);
            // 标题页也走同一块 FigmaSettingsPanel：进「视角、显示与操作」改分辨率比例并落盘。
            Trigger(Find(title, "Settings/Settings panel/Additional options button"));
            yield return null;
            var titleExtras = Find(title, "Settings/Settings panel/Additional options");
            Assert.IsTrue(titleExtras.activeSelf, "标题页应能打开附加设置");
            const string titleSelector = "Settings/Settings panel/Additional options/分辨率比例 selector/";
            int beforeResolution = AlphaPlayerSettings.ResolutionIndex;
            Trigger(Find(title, titleSelector + "Next"));
            Assert.AreEqual((beforeResolution + 1) % AlphaPlayerSettings.ResolutionOptionCount,
                AlphaPlayerSettings.ResolutionIndex, "标题页的箭头应切换分辨率比例");
            Assert.AreEqual(AlphaPlayerSettings.ResolutionLabel,
                Find(title, titleSelector + "State").GetComponent<Text>().text, "选项文字应显示当前比例");
            Assert.AreEqual(AlphaPlayerSettings.ResolutionIndex,
                PlayerPrefs.GetInt(AlphaPlayerSettings.ResolutionPrefsKey, -1), "分辨率比例应写入 PlayerPrefs");
            Trigger(Find(title, titleSelector + "Previous"));
            Assert.AreEqual(beforeResolution, AlphaPlayerSettings.ResolutionIndex, "反向箭头应回到原比例");
            Trigger(Find(title, "Settings/Settings panel/Close"));
            Assert.IsFalse(titleExtras.activeSelf, "附加页开着时，关闭键应先退回设置主页");
            Assert.IsTrue(title.transform.Find("Settings").gameObject.activeSelf);
            Trigger(Find(title, "Settings/Settings panel/Close"));
            yield return null;
            Assert.IsFalse(title.transform.Find("Settings").gameObject.activeSelf, "关闭键应收起设置页");

            // 键盘：↑↓ 移动当前项，且任何时候只有一项被选中。
            var keys = title.GetComponentInChildren<FigmaMenuKeys>();
            Assert.IsNotNull(keys);
            AssertChosen(title, Find(title, "MenuPanel/Btn_设置"));
            yield return Press(Key.UpArrow);
            AssertChosen(title, Find(title, "MenuPanel/Btn_存读档"));
            yield return Press(Key.UpArrow);
            AssertChosen(title, Find(title, "MenuPanel/Btn_自由漫游"));
            yield return Press(Key.UpArrow);
            AssertChosen(title, Find(title, "MenuPanel/Btn_开始"));
            // 继续游戏禁用时 ↑ 跳过它回绕到退出游戏；禁用项不能被键盘选中。
            yield return Press(Key.UpArrow);
            AssertChosen(title, Find(title, "MenuPanel/Btn_退出"));

            // 有正式档时，同一行的「继续游戏」可用，默认选中项是它。
            Assert.IsTrue(AlphaProgressFile.Save(new AlphaPuzzleState()));
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            yield return null;
            var resumeWithSave = GameObject.Find("Btn_继续").GetComponent<FigmaMenuButton>();
            Assert.IsTrue(resumeWithSave.IsInteractable(), "有正式档时继续游戏应可点");
            Assert.IsTrue(resumeWithSave.Chosen, "有正式档时默认选中继续游戏");
            yield return SnapOverlay(Object.FindAnyObjectByType<SimpleTitleUI>().GetComponent<Canvas>(), "01b_title_with_save");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator B_Town_EscMenu_Settings_AndExploreHud()
        {
            AlphaPlayerSettings.Crosshair = true;
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var game = flow.Game;
            var view = game.Player.View;
            yield return SettleStory(flow.Story, "day1");
            yield return FadeIn(flow.Story);
            flow.Input.Clear();   // 开场时自动打开的面板先收掉，下面的 Esc 才是「暂停」
            game.SetMode(GameplayMode.Explore);
            yield return null;

            var hud = Object.FindAnyObjectByType<FigmaHud>();
            Assert.IsNotNull(hud, "正式图应建出 Figma 界面层");
            Assert.AreSame(view, hud.GetComponent<Canvas>().worldCamera, "界面层应挂在玩家相机上，截图里才看得到");
            var pause = hud.transform.Find("PauseMenu").gameObject;
            Assert.IsFalse(pause.activeSelf, "探索时不该出现 Esc 菜单");

            // 真实按键：Esc 打开菜单。
            yield return Press(Key.Escape);
            Assert.AreEqual(GameplayMode.Pause, game.Mode);
            Assert.IsTrue(pause.activeSelf);
            yield return Snap(view, "10_pause");
            Click(view, Find(hud, "PauseMenu/OpenSettings"));
            yield return null;
            yield return null;
            Assert.AreEqual(GameplayMode.Settings, game.Mode);
            Assert.IsTrue(hud.transform.Find("Settings").gameObject.activeSelf);
            // 已删除的两项功能不在设置里留行：鼠标右键高亮、电话的辅助提示和点击拨号。
            Assert.IsNull(Find(hud, "Settings/Settings panel").transform.Find("高亮可交互对象"), "设置里不该再有右键高亮一行");
            var extrasPage = Find(hud, "Settings/Settings panel/Additional options");
            Assert.IsNull(extrasPage.transform.Find("电话辅助提示"), "设置里不该再有电话辅助提示");
            Assert.IsNull(extrasPage.transform.Find("电话拨号"), "设置里不该再有电话拨号方式");
            Assert.IsFalse(PlayerPrefs.HasKey("bv.phone.hints") || PlayerPrefs.HasKey("bv.phone.click"), "旧的电话辅助偏好应被清掉");
            yield return Snap(view, "11_settings");
            var close = Find(hud, "Settings/Settings panel/Close");
            var glyph = close.transform.Find("Close glyph").GetComponent<Image>();
            var center = glyph.rectTransform.position;
            var sprite = glyph.sprite;
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(close, pointer, ExecuteEvents.pointerEnterHandler);
            Assert.That(glyph.rectTransform.position, Is.EqualTo(center));
            Assert.AreSame(sprite, glyph.sprite);
            Assert.Greater(close.transform.Find("Border 0").GetComponent<Image>().color.a, 0f);
            yield return Snap(view, "11_settings-hover-close");
            ExecuteEvents.Execute(close, pointer, ExecuteEvents.pointerExitHandler);

            Click(view, Find(hud, "Settings/Settings panel/Additional options button"));
            var slider = Find(hud, "Settings/Settings panel/Additional options/视野 slider").GetComponent<Slider>();
            slider.value = 80f;
            Assert.That(view.fieldOfView, Is.EqualTo(80f).Within(.01f), "设置页里改视野应立刻反映到相机");
            const string resolutionSelector = "Settings/Settings panel/Additional options/分辨率比例 selector/";
            int resolutionBefore = AlphaPlayerSettings.ResolutionIndex;
            Click(view, Find(hud, resolutionSelector + "Next"));
            Assert.AreEqual((resolutionBefore + 1) % AlphaPlayerSettings.ResolutionOptionCount,
                AlphaPlayerSettings.ResolutionIndex, "箭头应切换分辨率比例");
            Assert.AreEqual(AlphaPlayerSettings.ResolutionLabel,
                Find(hud, resolutionSelector + "State").GetComponent<Text>().text, "选项文字应显示当前比例");
            Assert.AreEqual(AlphaPlayerSettings.ResolutionIndex,
                PlayerPrefs.GetInt(AlphaPlayerSettings.ResolutionPrefsKey, -1), "分辨率比例应写入 PlayerPrefs");
            Click(view, Find(hud, resolutionSelector + "Previous"));
            Assert.AreEqual(resolutionBefore, AlphaPlayerSettings.ResolutionIndex, "反向箭头应回到原比例");
            Click(view, close);
            Assert.IsFalse(Find(hud, "Settings/Settings panel/Additional options").activeSelf);
            Click(view, Find(hud, "Settings/Settings panel/Close"));
            yield return null;
            Assert.AreEqual(GameplayMode.Pause, game.Mode, "关闭键应回到 Esc 菜单");
            Click(view, Find(hud, "PauseMenu/ResumeGame"));
            yield return null;
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "「继续」应回到探索");
            Assert.IsFalse(pause.activeSelf);

            // 键盘走一遍：Esc 打开，↓ 移到下一项，↑ 回到「继续」，Enter 相当于点它。
            yield return Press(Key.Escape);
            Assert.AreEqual(GameplayMode.Pause, game.Mode);
            AssertChosen(hud, Find(hud, "PauseMenu/ResumeGame"));
            yield return Press(Key.DownArrow);
            AssertChosen(hud, Find(hud, "PauseMenu/EnterObserver"));
            yield return Press(Key.UpArrow);
            AssertChosen(hud, Find(hud, "PauseMenu/ResumeGame"));
            yield return Press(Key.Enter);
            yield return null;
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "Enter 应触发当前项");

            // 探索界面：准星、当前目标。
            var explore = hud.transform.Find("Explore");
            Assert.IsTrue(explore.Find("Crosshair").gameObject.activeSelf);
            Assert.IsTrue(explore.Find("Objective").gameObject.activeSelf, "有当前步骤时应显示任务目标");
            Assert.AreEqual(flow.CurrentStepTitle, explore.Find("Objective/Title").GetComponent<Text>().text);
            Assert.AreEqual(flow.CurrentStepHint, explore.Find("Objective/Hint").GetComponent<Text>().text);
            yield return Snap(view, "12_explore");
            AlphaPlayerSettings.Crosshair = false;
            yield return null;
            Assert.IsFalse(explore.Find("Crosshair").gameObject.activeSelf, "设置里关掉准星后应消失");
            AlphaPlayerSettings.Crosshair = true;
            game.Player.RestoreLook(-82f);
            yield return null;
            yield return null;
            Assert.IsFalse(explore.Find("Interaction prompt").gameObject.activeSelf, "没瞄准东西时不显示交互提示");

            // 固定在电话前方的观察机位，交互器仍用正式的玩家相机射线。
            var interactor = game.Player.GetComponent<PlayerInteractor>();
            var phone = flow.Phone.transform;
            game.Player.enabled = false;
            var eye = phone.position + phone.forward * .66f + Vector3.up * .63f;
            view.transform.SetPositionAndRotation(eye,
                Quaternion.LookRotation(phone.position + Vector3.up * .10f - eye));
            Assert.IsTrue(interactor.Scan());
            Assert.AreSame(flow.Phone, interactor.Target);
            yield return null;
            yield return null;
            var prompt = explore.Find("Interaction prompt");
            Assert.IsTrue(prompt.gameObject.activeSelf, "瞄准可交互物件时应显示交互提示");
            Assert.AreEqual(flow.Phone.Prompt, prompt.Find("Object").GetComponent<Text>().text);
            yield return Snap(view, "13_explore_prompt");

            // 鼠标右键不再高亮可交互物件：界面上没有高亮标记，按右键也不会冒出来。
            foreach (var node in hud.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(node.name.StartsWith("Highlighted", System.StringComparison.Ordinal), "探索界面不该再有高亮标记：" + node.name);
            int shown = hud.transform.Find("Explore").GetComponentsInChildren<Graphic>().Length;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = view.WorldToScreenPoint(phone.position) }.WithButton(MouseButton.Right));
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = view.WorldToScreenPoint(phone.position) });
            yield return null;
            Assert.AreEqual(shown, hud.transform.Find("Explore").GetComponentsInChildren<Graphic>().Length, "按右键不该多出任何界面元素");
            Assert.IsTrue(interactor.Scan(), "右键之后 E 交互的射线照常命中");
            Assert.AreSame(flow.Phone, interactor.Target);
            game.Player.enabled = true;

            // 退出游戏仍走二次确认。
            game.SetMode(GameplayMode.Pause);
            yield return null;
            yield return null;
            Click(view, Find(hud, "PauseMenu/QuitGame"));
            yield return null;
            Assert.IsNotNull(Object.FindAnyObjectByType<FigmaConfirmationDialog>(), "退出游戏应先弹确认");
            Click(null, GameObject.Find("Cancel"));
            yield return null;
            Assert.IsNull(Object.FindAnyObjectByType<FigmaConfirmationDialog>());
            Assert.AreEqual(GameplayMode.Pause, game.Mode);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator D_ObserverEscMenu_UsesTheNewPagesAndKeepsProgressIsolated()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var game = flow.Game;
            var view = game.Player.View;
            yield return SettleStory(flow.Story, "day1");
            flow.Input.Clear();
            game.SetMode(GameplayMode.Explore);
            flow.EnterObserver();
            yield return null;
            yield return null;
            var hud = Object.FindAnyObjectByType<FigmaHud>();
            var observer = hud.transform.Find("ObserverMenu");
            Assert.IsNotNull(observer, "自由漫游的 Esc 菜单应该用新界面");
            game.SetMode(GameplayMode.Pause);
            yield return null;
            Assert.IsTrue(observer.gameObject.activeSelf, "自由漫游暂停时应显示新菜单");
            foreach (var name in new[] { "StopWorkshop", "StopClock", "StopAnthony", "StopTavern", "StopChurch",
                         "StopInnerRoom", "ResumeObserver", "ExitObserver", "ObserverSettings", "ObserverReturnToTitle" })
                Assert.IsNotNull(observer.Find(name), "自由漫游菜单缺 " + name);
            Assert.AreEqual("返回主菜单", observer.Find("ObserverReturnToTitle").GetComponent<FigmaMenuButton>().Caption.text);
            yield return Snap(view, "20_observer_menu");

            // 暂停页的「返回主菜单」文案也统一了。
            Trigger(Find(hud, "ObserverMenu/ResumeObserver"));
            yield return null;
            Assert.AreEqual(GameplayMode.Explore, game.Mode);
            game.SetMode(GameplayMode.Pause);
            yield return null;
            Trigger(Find(hud, "ObserverMenu/ObserverSettings"));
            yield return null;
            yield return null;
            Assert.AreEqual(GameplayMode.Settings, game.Mode);
            Click(view, Find(hud, "Settings/Settings panel/Close"));
            yield return null;
            Assert.AreEqual(GameplayMode.Pause, game.Mode, "从设置关掉应回到自由漫游菜单");
            Assert.IsTrue(observer.gameObject.activeSelf);
            Trigger(Find(hud, "ObserverMenu/StopTavern"));
            yield return null;
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "选地点后回到自由漫游");
            Assert.IsTrue(AlphaObserverMode.Active);
            game.SetMode(GameplayMode.Pause);
            yield return null;
            Trigger(Find(hud, "ObserverMenu/ExitObserver"));
            yield return null;
            yield return null;
            Assert.IsFalse(AlphaObserverMode.Active, "退出自由漫游应回到剧情会话");
            var after = Object.FindAnyObjectByType<FigmaHud>();
            if (after != null)
                Assert.IsFalse(after.transform.Find("ObserverMenu").gameObject.activeSelf, "回到剧情后不该再挂着自由漫游菜单");
        }

        static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(Mathf.Min(c[0].x, c[2].x), Mathf.Min(c[0].y, c[2].y),
                Mathf.Max(c[0].x, c[2].x), Mathf.Max(c[0].y, c[2].y));
        }

        static GameObject Find(Component root, string path)
        {
            var found = root.transform.Find(path);
            Assert.IsNotNull(found, "界面上找不到 " + path);
            return found.gameObject;
        }

        static void AssertChosen(Component root, GameObject item)
        {
            int chosen = 0;
            foreach (var button in root.GetComponentsInChildren<FigmaMenuButton>())
            {
                if (!button.gameObject.activeInHierarchy) continue;
                if (button.gameObject == item) Assert.IsTrue(button.Chosen, "当前项应是 " + item.name);
                else Assert.IsFalse(button.Chosen, item.name + " 被选中时，" + button.gameObject.name + " 不该同时被选中");
                if (button.Chosen) chosen++;
            }
            Assert.AreEqual(1, chosen, "任何时候应恰好选中一项");
        }

        /// <summary>
        /// 对着按钮点一下。批处理不逐帧渲染，刚显示出来的界面没排进画布（渲染深度是 -1），事件系统的射线会直接跳过它；
        /// 真实玩家那边界面每帧都渲染，没有这个问题。所以先把相机挂到一张 1920×1080 的离屏图上渲染一帧，
        /// 换算指针和射线判定都在这个尺寸里做，和 Snap 拍照时是同一套坐标。
        /// </summary>
        static void Click(Camera camera, GameObject button)
        {
            Assert.IsNotNull(button);
            Assert.IsNotNull(EventSystem.current);
            var view = camera ?? button.GetComponentInParent<Canvas>().worldCamera;
            var previous = view ? view.targetTexture : null;
            var target = view ? RenderTexture.GetTemporary(1920, 1080, 24) : null;
            try
            {
                if (view) view.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                if (view) view.Render();
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(view,
                        button.transform.TransformPoint(((RectTransform)button.transform).rect.center)),
                    button = PointerEventData.InputButton.Left
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.IsNotEmpty(hits, button.name + " 点不到；指针=" + pointer.position +
                    "；画布=" + button.GetComponentInParent<Canvas>().renderMode +
                    "；命中：" + string.Join(",", hits.ConvertAll(hit => hit.gameObject.name)));
                var clicked = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Assert.AreSame(button, clicked, "按钮必须收到最上层图形的点击：" + button.name);
            }
            finally
            {
                if (view) view.targetTexture = previous;
                if (target) RenderTexture.ReleaseTemporary(target);
                Canvas.ForceUpdateCanvases();
            }
        }

        /// <summary>走真实鼠标设备：移到按钮上、按下、松开。批处理窗口只有几百像素，坐标按相机换算到实际屏幕。
        /// 鼠标坐标是真实的屏幕像素，所以离屏渲染那一帧也按屏幕尺寸来，只为了让界面排进画布。</summary>
        IEnumerator PressReal(Camera camera, GameObject button)
        {
            var previous = camera.targetTexture;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            Canvas.ForceUpdateCanvases();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(camera,
                button.transform.TransformPoint(((RectTransform)button.transform).rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            yield return null;
        }

        /// <summary>标题页是 Overlay 画布，批处理窗口只有 640×480 时画布单位和像素对不上，
        /// 手算的屏幕点会落到窗口外；这里直接对按钮触发点击，命中判定交给游戏内那条相机画布测试。</summary>
        static void Trigger(GameObject button)
        {
            Assert.IsNotNull(button);
            Assert.IsNotNull(EventSystem.current);
            var graphic = button.GetComponent<Graphic>();
            Assert.IsTrue(graphic != null && graphic.raycastTarget, button.name + " 应该是可点击的");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(button, pointer, ExecuteEvents.pointerEnterHandler);   // 真实点击前鼠标会先悬停
            ExecuteEvents.Execute(button, pointer, ExecuteEvents.pointerClickHandler);
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static IEnumerator SettleStory(AlphaStoryDirector director, string stage)
        {
            Assert.IsNotNull(director);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                if (director.Dialogue.WaitingChoice)
                {
                    if (director.Dialogue.CanContinue) director.Dialogue.ChooseContinue();
                    else director.Dialogue.Choose(director.Dialogue.Current.Choices.Length - 1);
                }
                if (director.Dialogue.Hud.PageShown) director.Dialogue.Hud.RequestPageTurn();
                yield return null;
                if (!director.Busy && director.StageId == stage) yield break;
            }
            Assert.Fail($"剧情应进入 {stage}，当前阶段为 {director.StageId}。");
        }

        /// <summary>等新一天的黑场完全亮起来，截图才不是一张黑图。</summary>
        static IEnumerator FadeIn(AlphaStoryDirector director)
        {
            float deadline = Time.realtimeSinceStartup + 4;
            while (director.Dialogue.Hud.Fade > 0f && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        static void Save(string name, RenderTexture target, Texture2D image)
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
        }

        /// <summary>标题画布平时是 Overlay，拍不到相机里；临时改挂到一台拍摄相机上。</summary>
        static IEnumerator SnapOverlay(Canvas canvas, string name)
        {
            var camera = new GameObject("UI capture camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = ~0;   // 标题页全是默认层的界面，剔任何一层都可能把画布剔空
            var target = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                camera.targetTexture = target;
                yield return null;
                yield return null;   // 让标题页按新的画布尺寸重排背景
                Canvas.ForceUpdateCanvases();
                camera.Render();
                Save(name, target, image);
            }
            finally
            {
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Canvas.ForceUpdateCanvases();
                RenderTexture.active = active;
                camera.targetTexture = null;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }

        static IEnumerator Snap(Camera camera, string name)
        {
            var target = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = target;
                yield return null;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                Save(name, target, image);
            }
            finally
            {
                RenderTexture.active = active;
                camera.targetTexture = previousTarget;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }
    }
}
