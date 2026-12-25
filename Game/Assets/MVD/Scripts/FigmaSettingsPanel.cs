using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Group9.MVD.FigmaMenuUi;

namespace Group9.MVD
{
    /// <summary>
    /// 设置页（原稿 SettingsPanel，1326×867）。只读写 AlphaPlayerSettings：改动立刻生效并保存，不碰存档。
    /// </summary>
    public sealed class FigmaSettingsPanel : MonoBehaviour
    {
        readonly List<Action> refresh = new();
        FirstPersonController player;
        Action close;
        bool escapeCloses;
        GameObject extraPage;

        /// <param name="close">关闭方式：游戏里回到 Esc 菜单，标题页是收起面板。</param>
        /// <param name="escapeCloses">标题页没有输入协调器，由面板自己读 Esc。</param>
        public static FigmaSettingsPanel Build(RectTransform root, FirstPersonController player, Action close, bool escapeCloses = false)
        {
            var panel = root.gameObject.AddComponent<FigmaSettingsPanel>();
            panel.player = player;
            panel.close = close;
            panel.escapeCloses = escapeCloses;
            Panel(root, "设置", null);
            panel.Section("音频", 163);
            panel.SliderRow("总音量", 201, 0f, 1f, () => AlphaPlayerSettings.Volume, v => AlphaPlayerSettings.Volume = v);
            panel.SliderRow("背景音乐", 244, 0f, 1f, () => AlphaPlayerSettings.Music, v => AlphaPlayerSettings.Music = v);
            panel.SliderRow("音效", 287, 0f, 1f, () => AlphaPlayerSettings.Effects, v => AlphaPlayerSettings.Effects = v);
            panel.Rule(338);
            panel.Section("亮度", 344);
            panel.SliderRow("屏幕亮度", 382, 0f, 1f, () => AlphaPlayerSettings.Brightness, v => AlphaPlayerSettings.Brightness = v);
            panel.Rule(440);
            panel.Section("十字准星", 445);
            panel.ChoiceRow("开启／关闭", 482, () => AlphaPlayerSettings.Crosshair, v => AlphaPlayerSettings.Crosshair = v);
            panel.Rule(542);
            panel.Section("按键说明", 553);
            panel.KeyRow("移动", 591, "W", "A", "S", "D");
            panel.KeyRow("加速", 638, "Shift");
            panel.KeyRow("跳跃", 685, "Space");
            panel.KeyRow("互动 / 背包", 732, "E", "B");
            var extras = Board(root, "Additional options", 1326, 867);
            panel.extraPage = extras.gameObject;
            At(extras, 0, 0, 1326, 867);
            Block(extras, "Opaque backing", BVUi.Hex("#1B1916"), 6, 0, 1320, 884).raycastTarget = true;
            Panel(extras, "视角、显示与操作", null);
            var rows = extras.gameObject.AddComponent<FigmaSettingsPanel>();
            rows.player = player;
            rows.SliderRow("鼠标灵敏度", 201, AlphaPlayerSettings.SensitivityMin, AlphaPlayerSettings.SensitivityMax,
                () => AlphaPlayerSettings.Sensitivity, v => AlphaPlayerSettings.Sensitivity = v, v => v.ToString("0.00") + "×");
            rows.SliderRow("视野", 252, AlphaPlayerSettings.FovMin, AlphaPlayerSettings.FovMax,
                () => AlphaPlayerSettings.FieldOfView, v => AlphaPlayerSettings.FieldOfView = v, v => $"{v:0}°");
            rows.SliderRow("走路起伏", 303, 0f, 1f, () => AlphaPlayerSettings.HeadBob, v => AlphaPlayerSettings.HeadBob = v);
            rows.KeyRow("暂停 / 提示 / 摄影", 354, "Esc", "H", "P");
            rows.Rule(410);
            rows.Section("分辨率比例", 417);
            rows.ResolutionRow(455);
            extras.gameObject.SetActive(false);
            var more = MenuButton(root, "Additional options button", "视角、显示与操作", 284, 838,
                () => extras.gameObject.SetActive(true), 260, 34);
            more.ShowArrow(false);
            more.Caption.fontSize = 20;
            At(more.Caption.rectTransform, 0, 0, 260, 34);
            var reset = MenuButton(root, "Reset settings", "恢复默认", 56, 838, AlphaPlayerSettings.ResetToDefaults, 220, 34);
            reset.ShowArrow(false);
            reset.Caption.fontSize = 20;
            At(reset.Caption.rectTransform, 0, 0, 220, 34);
            extras.SetAsLastSibling();
            Close(root, () =>
            {
                if (extras.gameObject.activeSelf) extras.gameObject.SetActive(false);
                else close();
            });
            panel.Refresh();
            return panel;
        }

        void OnEnable() { AlphaPlayerSettings.Changed += Refresh; Refresh(); }
        void OnDisable()
        {
            AlphaPlayerSettings.Changed -= Refresh;
            if (extraPage) extraPage.SetActive(false);
        }

        void Update()
        {
            if (!escapeCloses || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            if (extraPage && extraPage.activeSelf) extraPage.SetActive(false);
            else close();
        }

        void Refresh()
        {
            foreach (var update in refresh) update();
            if (player)
            {
                AlphaPlayerSettings.Apply(player);
                if (player.View && player.Game.Mode == GameplayMode.Settings)
                    player.View.fieldOfView = AlphaPlayerSettings.FieldOfView;
            }
            else AudioListener.volume = AlphaPlayerSettings.Volume;
        }

        void Rule(float y) => Block(transform, "Rule " + y, BVUi.Hex("#42392D"), 56, y, 1208, 1);

        void Section(string caption, float y) => Label(transform, caption, caption, 26, Cream, 56, y, 400, 36);

        void SliderRow(string caption, float y, float min, float max, Func<float> read, Action<float> write,
            Func<float, string> describe = null)
        {
            Label(transform, caption, caption, 20, Cream, 56, y + 5, 420, 30);
            var hit = Block(transform, caption + " slider", Color.clear, 56 + 678, y, 530, 38);
            hit.raycastTarget = true;
            var range = BVUi.Node(hit.transform, "Range");
            At(range, 20, 0, 420, 38);
            Block(range, "Track", BVUi.Hex("#51483B"), 0, 18, 420, 2);
            var fill = Block(range, "Fill", Gold, 0, 18, 420, 2);
            var handle = Art(range, "Diamond", 0, 12, 14, 14);
            var value = Label(transform, caption + " value", "", 15, Cream, 56 + 678 + 465, y + 7, 65, 23, TextAnchor.MiddleRight);
            var slider = hit.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            // Slider 只驱动锚点：填充条是 2 高、贴左；滑块菱形 14 见方、垂直居中。
            var fillRect = fill.rectTransform;
            fillRect.pivot = new Vector2(0f, .5f);
            fillRect.sizeDelta = new Vector2(0f, -36f);
            fillRect.anchoredPosition = Vector2.zero;
            var handleRect = handle.rectTransform;
            handleRect.pivot = Vector2.one * .5f;
            handleRect.sizeDelta = new Vector2(14f, -24f);
            handleRect.anchoredPosition = Vector2.zero;
            slider.onValueChanged.AddListener(v => write(v));
            refresh.Add(() =>
            {
                float current = read();
                slider.SetValueWithoutNotify(current);
                value.text = describe?.Invoke(current) ?? $"{current:P0}";
            });
        }

        void ChoiceRow(string caption, float y, Func<bool> read, Action<bool> write, string on = "开启", string off = "关闭")
        {
            Label(transform, caption, caption, 20, Cream, 56, y + 5, 420, 30);
            var row = BVUi.Node(transform, caption + " selector");
            At(row, 56 + 850, y + 2, 174, 36);
            var value = Label(row, "State", "", 20, Cream, 40, 3, 94, 30, TextAnchor.MiddleCenter);
            ArrowButton(row, "Previous", "ChevronLeft", 0, 0, () => write(!read()));
            ArrowButton(row, "Next", "ChevronRight", 138, 0, () => write(!read()));
            refresh.Add(() => value.text = read() ? on : off);
        }

        /// <summary>分辨率比例：沿用 ChoiceRow 的左右箭头和居中数值；左侧另给基准像素/原生说明。</summary>
        void ResolutionRow(float y)
        {
            Label(transform, "分辨率比例", "分辨率比例", 20, Cream, 56, y + 5, 180, 30);
            var detail = Label(transform, "分辨率比例 detail", "", 16, Muted, 56 + 206, y + 8, 300, 24);
            var row = BVUi.Node(transform, "分辨率比例 selector");
            At(row, 56 + 850, y + 2, 174, 36);
            var value = Label(row, "State", "", 20, Cream, 40, 3, 94, 30, TextAnchor.MiddleCenter);
            ArrowButton(row, "Previous", "ChevronLeft", 0, 0, () => AlphaPlayerSettings.CycleResolution(-1));
            ArrowButton(row, "Next", "ChevronRight", 138, 0, () => AlphaPlayerSettings.CycleResolution(1));
            refresh.Add(() =>
            {
                value.text = AlphaPlayerSettings.ResolutionLabel;
                detail.text = AlphaPlayerSettings.ResolutionDetail;
            });
            Label(transform, "分辨率比例 hint", "全屏窗口按所选比例渲染；与屏幕比例不同时自动留黑边。", 15, Muted,
                56, y + 42, 900, 24);
        }

        void KeyRow(string caption, float y, params string[] keys)
        {
            float x = 56 + 304;
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) x += 10f;
                x += Keycap(transform, keys[i], x, y + 5);
            }
            Label(transform, caption, caption, 20, Cream, 56 + 678, y + 5, 530, 30);
        }
    }
}
