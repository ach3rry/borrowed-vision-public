using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 第一人称设置（#24）：灵敏度、垂直 FOV、准星、头晃、总音量。
    /// 存 PlayerPrefs，暂停页可改，改完立刻生效并持久化；不动存档文件。
    /// 只写「玩家自己的偏好」，不进 AlphaProgressFile，也不影响谜题状态。
    /// 2026-12-19：增加「分辨率比例」（全屏窗口下按所选比例渲染）；默认 BGM .80 / 音效 .90。
    /// 原 BGM .65 还要乘标题 .34、世界 .30，实际只剩两成，而音效顶满——抬高 BGM 并略收音效，层次更平衡。
    /// </summary>
    public static class AlphaPlayerSettings
    {
        const string KeySensitivity = "bv.fp.sensitivity";
        const string KeyFov = "bv.fp.fov";
        const string KeyCrosshair = "bv.fp.crosshair";
        const string KeyHeadBob = "bv.fp.headbob";
        const string KeyVolume = "bv.fp.volume";
        const string KeyMusic = "bv.audio.music";
        const string KeyEffects = "bv.audio.effects";
        const string KeyBrightness = "bv.display.brightness";
        public const string ResolutionPrefsKey = "bv.display.resolution";
        const float DefaultMusic = .60f, DefaultEffects = .30f;

        public const float SensitivityMin = .4f, SensitivityMax = 2.2f;
        public const float FovMin = 60f, FovMax = 90f;
        public const int ResolutionDefaultIndex = 0;

        // 分辨率比例：0 = 跟随屏幕（原生），其余按固定基准像素在全屏窗口里渲染。
        // Unity 会把渲染结果等比缩放到屏幕，比例不合时自动留黑边，不拉伸画面。
        static readonly string[] ResolutionLabels = { "跟随屏幕", "16:9", "16:10", "21:9", "4:3" };
        static readonly int[] ResolutionWidths = { 0, 1920, 1920, 2560, 1600 };
        static readonly int[] ResolutionHeights = { 0, 1080, 1200, 1080, 1200 };

        static bool loaded;
        static float sensitivity = 1f, fov = 70f, headBob = .45f, volume = 1f;
        static float music = DefaultMusic, effects = DefaultEffects, brightness = .5f;
        static bool crosshair = true;
        static int resolution = ResolutionDefaultIndex;

        /// <summary>任何一项改动后触发，HUD 据此重画。</summary>
        public static event System.Action Changed;

        /// <summary>鼠标灵敏度倍率（1 = 控制器基准）。</summary>
        public static float Sensitivity
        {
            get { Load(); return sensitivity; }
            set { Load(); sensitivity = Mathf.Clamp(value, SensitivityMin, SensitivityMax); Store(KeySensitivity, sensitivity); }
        }

        /// <summary>垂直 FOV。16:9 下 70 垂直约等于 100 水平。</summary>
        public static float FieldOfView
        {
            get { Load(); return fov; }
            set { Load(); fov = Mathf.Clamp(value, FovMin, FovMax); Store(KeyFov, fov); }
        }

        public static bool Crosshair
        {
            get { Load(); return crosshair; }
            set { Load(); crosshair = value; PlayerPrefs.SetInt(KeyCrosshair, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        /// <summary>走路起伏强度 0–1；0 = 关闭。</summary>
        public static float HeadBob
        {
            get { Load(); return headBob; }
            set { Load(); headBob = Mathf.Clamp01(value); Store(KeyHeadBob, headBob); }
        }

        public static float Volume
        {
            get { Load(); return volume; }
            set { Load(); volume = Mathf.Clamp01(value); Store(KeyVolume, volume); }
        }

        public static float Music
        {
            get { Load(); return music; }
            set { Load(); music = Mathf.Clamp01(value); Store(KeyMusic, music); }
        }

        public static float Effects
        {
            get { Load(); return effects; }
            set { Load(); effects = Mathf.Clamp01(value); Store(KeyEffects, effects); }
        }

        public static float Brightness
        {
            get { Load(); return brightness; }
            set { Load(); brightness = Mathf.Clamp01(value); Store(KeyBrightness, brightness); }
        }

        /// <summary>分辨率比例选项索引：0 跟随屏幕、1 16:9、2 16:10、3 21:9、4 4:3。改动立刻保存并应用。</summary>
        public static int ResolutionIndex
        {
            get { Load(); return resolution; }
            set
            {
                Load();
                resolution = Mathf.Clamp(value, 0, ResolutionOptionCount - 1);
                PlayerPrefs.SetInt(ResolutionPrefsKey, resolution);
                PlayerPrefs.Save();
                Changed?.Invoke();
                ApplyDisplay();
            }
        }

        public static int ResolutionOptionCount => ResolutionLabels.Length;

        public static string ResolutionLabel
        {
            get { Load(); return ResolutionLabels[Mathf.Clamp(resolution, 0, ResolutionOptionCount - 1)]; }
        }

        /// <summary>选项对应的基准宽度；0 = 跟随屏幕，不固定像素。</summary>
        public static int ResolutionWidth
        {
            get { Load(); return ResolutionWidths[Mathf.Clamp(resolution, 0, ResolutionOptionCount - 1)]; }
        }

        public static int ResolutionHeight
        {
            get { Load(); return ResolutionHeights[Mathf.Clamp(resolution, 0, ResolutionOptionCount - 1)]; }
        }

        public static string ResolutionDetail =>
            ResolutionWidth > 0 ? $"{ResolutionWidth} × {ResolutionHeight}" : "屏幕原生分辨率";

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            // 电话的 V 键提示和点击拨号已整项删除；只清掉它们留下的两项偏好，其余设置不动。
            PlayerPrefs.DeleteKey("bv.phone.hints");
            PlayerPrefs.DeleteKey("bv.phone.click");
            sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 1f), SensitivityMin, SensitivityMax);
            fov = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, 70f), FovMin, FovMax);
            headBob = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyHeadBob, .45f));
            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 1f));
            music = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, DefaultMusic));
            effects = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyEffects, DefaultEffects));
            brightness = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBrightness, .5f));
            crosshair = PlayerPrefs.GetInt(KeyCrosshair, 1) == 1;
            resolution = Mathf.Clamp(PlayerPrefs.GetInt(ResolutionPrefsKey, ResolutionDefaultIndex), 0,
                ResolutionOptionCount - 1);
        }

        static void Store(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        static void Store(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ResetToDefaults()
        {
            sensitivity = 1f; fov = 70f; headBob = .45f; volume = 1f; crosshair = true;
            music = DefaultMusic; effects = DefaultEffects; brightness = .5f;
            resolution = ResolutionDefaultIndex;
            PlayerPrefs.SetFloat(KeySensitivity, sensitivity);
            PlayerPrefs.SetFloat(KeyFov, fov);
            PlayerPrefs.SetFloat(KeyHeadBob, headBob);
            PlayerPrefs.SetFloat(KeyVolume, volume);
            PlayerPrefs.SetFloat(KeyMusic, music);
            PlayerPrefs.SetFloat(KeyEffects, effects);
            PlayerPrefs.SetFloat(KeyBrightness, brightness);
            PlayerPrefs.SetInt(KeyCrosshair, 1);
            PlayerPrefs.SetInt(ResolutionPrefsKey, resolution);
            PlayerPrefs.Save();
            AudioListener.volume = volume;
            Changed?.Invoke();
            ApplyDisplay();
        }

        /// <summary>循环切换分辨率比例：箭头按钮 +1 / -1，越界回绕。</summary>
        public static void CycleResolution(int step)
        {
            Load();
            int count = ResolutionOptionCount;
            if (count <= 0) return;
            ResolutionIndex = ((resolution + step) % count + count) % count;
        }

        /// <summary>
        /// 把已选比例应用到无边框全屏窗口。Unity 6 编辑器里它会改 Game View 尺寸，
        /// 而批处理/无窗口测试也不该动窗口——这两种情况都跳过；Build 内每次改动都会真正切分辨率。
        /// </summary>
        public static void ApplyDisplay()
        {
            Load();
            if (Application.isBatchMode || Application.isEditor) return;
            int index = Mathf.Clamp(resolution, 0, ResolutionOptionCount - 1);
            int width = ResolutionWidths[index], height = ResolutionHeights[index];
            if (width <= 0 || height <= 0)
            {
                // 跟随屏幕：用显示器原生像素。Screen.currentResolution 在窗口模式下返回的是窗口尺寸，
                // 所以不能当作原生分辨率（用户上次窗口化退出时尤其会踩到）；Display.main 才是原生的。
                width = Display.main.systemWidth;
                height = Display.main.systemHeight;
                if (width <= 0 || height <= 0)
                {
                    Resolution display = Screen.currentResolution;
                    width = display.width;
                    height = display.height;
                }
                if (width <= 0 || height <= 0) return;
            }
            if (Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == width && Screen.height == height)
                return;
            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
        }

        /// <summary>丢弃内存缓存，重新从 PlayerPrefs 读取；供测试验证持久化。</summary>
        public static void ReloadFromPlayerPrefs()
        {
            loaded = false;
            Load();
            Changed?.Invoke();
        }

        /// <summary>首次启动在加载标题前就按保存的比例进入无边框全屏（默认跟随屏幕 = 原生分辨率全屏）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplySavedDisplayOnStartup()
        {
            Load();
            ApplyDisplay();
        }

        /// <summary>把当前设置施加到角色：头晃强度、FOV、总音量。眼高与灵敏度在控制器里读。</summary>
        public static void Apply(FirstPersonController player)
        {
            if (player == null) return;
            Load();
            player.HeadBob = headBob;
            AudioListener.volume = volume;
            // 近景与照片有自己的取景 FOV，别在那些状态下把取景镜头改掉。
            if (player.View != null && player.Game != null &&
                (player.Game.Mode == GameplayMode.Explore || player.Game.Mode == GameplayMode.Pause))
                player.View.fieldOfView = fov;
        }

        public static string DescribeFov() => $"{fov:0}°（垂直）";

        public static void CycleFov(float step)
        {
            FieldOfView = Mathf.Clamp(fov + step, FovMin, FovMax);
        }
    }
}
