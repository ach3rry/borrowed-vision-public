using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class FigmaConfirmationDialog : MonoBehaviour
    {
        public enum ActionKind { Quit, Overwrite, Load, Recover, Discard }

        AlphaInputCoordinator input;
        Action accepted;
        GameObject previousSelection;
        bool closing;

        public static FigmaConfirmationDialog Open(Transform owner, ActionKind action, Action accepted,
            AlphaInputCoordinator input = null)
        {
            // 嵌套在相机画布里时，子画布会继承根画布的渲染方式；worldCamera 也要一起继承，
            // 否则按画布相机换算屏幕坐标会全偏，射线点不中按钮。
            var root = owner.GetComponentInParent<Canvas>();
            var camera = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            var canvas = BVUi.CreateCanvas(owner, "Confirmation dialog", camera);
            canvas.overrideSorting = true;
            canvas.sortingOrder = 140;
            if (owner.GetComponentInParent<Canvas>())
                BVUi.Stretch((RectTransform)canvas.transform);
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var dialog = canvas.gameObject.AddComponent<FigmaConfirmationDialog>();
            dialog.accepted = accepted;
            dialog.input = input;
            dialog.previousSelection = EventSystem.current?.currentSelectedGameObject;
            if (input && !input.Push("figma.confirmation", GameplayMode.Pause, dialog.Close, dialog))
            {
                Destroy(dialog.gameObject);
                return null;
            }
            dialog.Build(action);
            return dialog;
        }

        void Build(ActionKind action)
        {
            var (heading, first, second) = action switch
            {
                ActionKind.Quit => ("退出游戏", "确定要退出游戏吗？", "未保存的游戏进度将会丢失。"),
                ActionKind.Overwrite => ("覆盖存档", "确定要覆盖此存档吗？", "此存档原有的游戏进度将被替换。"),
                ActionKind.Load => ("读取存档", "确定要读取此存档吗？", "当前未保存的游戏进度将会丢失。"),
                ActionKind.Recover => ("恢复备份", "自动存档无法读取。要使用上一次有效备份吗？", "成功进入小镇后才会更新自动存档。"),
                ActionKind.Discard => ("放弃进度", "存档写入失败。仍要返回主菜单吗？", "未保存的进度将会丢失。取消后可以重试。"),
                _ => throw new ArgumentOutOfRangeException(nameof(action))
            };
            var shade = BVUi.Img(transform, "Modal scrim", null, new Color(0f, 0f, 0f, .62f));
            BVUi.Stretch(shade.rectTransform);
            shade.raycastTarget = true;

            var panel = BVUi.Img(shade.transform, "Panel", null, BVUi.Hex("#191612"));
            panel.rectTransform.sizeDelta = new Vector2(790, 430);
            Artwork(panel.transform, "SurfaceTexture", 0, 0, 790, 430);
            Artwork(panel.transform, "Frame", 0, 0, 790, 430);
            Artwork(panel.transform, "Divider", 68, 131, 654, 24);

            var title = Label(panel.transform, "Title", heading, 64, "#EBDDBD", 68, 66, 654, 64);
            title.font = BVUi.FigmaTitleFont();
            Label(panel.transform, "Message first line", first, 26, "#CFC0A3", 68, 182, 654, 43);
            Label(panel.transform, "Message second line", second, 26, "#CFC0A3", 68, 225, 654, 43);

            var confirm = ActionButton(panel.transform, "Confirm", heading, 68, Color.clear);
            confirm.gameObject.AddComponent<RectMask2D>();
            var brush = Artwork(confirm.transform, "ConfirmBrush", 0, 0, 318, 79);
            brush.transform.SetAsFirstSibling();
            confirm.targetGraphic = brush;
            confirm.onClick.AddListener(() => Complete(true));
            var cancel = ActionButton(panel.transform, "Cancel", "取消", 404, BVUi.Hex("#30271F"));
            cancel.onClick.AddListener(() => Complete(false));
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        }

        static Button ActionButton(Transform parent, string name, string caption, float x, Color color)
        {
            var button = BVUi.Btn(parent, name, null, null, caption, 26, BVUi.Hex("#EBDDBD"), color);
            At((RectTransform)button.transform, x, 295, 318, 72);
            var label = button.GetComponentInChildren<Text>();
            At(label.rectTransform, 35, 17, 248, 38);
            var transition = button.colors;
            transition.selectedColor = new Color(1f, .94f, .8f);
            label.color = name == "Cancel" ? BVUi.Hex("#CFC0A3") : BVUi.Hex("#EBDDBD");
            button.colors = transition;
            return button;
        }

        static Text Label(Transform parent, string name, string value, int size, string color,
            float x, float y, float width, float height)
        {
            var label = BVUi.Txt(parent, name, value, size, BVUi.Hex(color), TextAnchor.MiddleCenter);
            At(label.rectTransform, x, y, width, height);
            return label;
        }

        static Image Artwork(Transform parent, string asset, float x, float y, float width, float height)
        {
            var sprite = BVUi.FigmaSprite("Confirmation/" + asset);
            if (!sprite) throw new InvalidOperationException("缺少 Figma 确认弹窗素材：" + asset);
            var image = BVUi.Img(parent, asset, sprite, Color.white);
            At(image.rectTransform, x, y, width, height);
            return image;
        }

        static void At(RectTransform rect, float x, float y, float width, float height)
        {
            var topLeft = new Vector2(0f, 1f);
            rect.anchorMin = rect.anchorMax = rect.pivot = topLeft;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        void Update()
        {
            if (!input && Keyboard.current?.escapeKey.wasPressedThisFrame == true) Complete(false);
        }

        void Complete(bool confirm)
        {
            if (closing) return;
            Action next = confirm ? accepted : null;
            if (input) input.Pop();
            else Close();
            next?.Invoke();
        }

        void Close()
        {
            closing = true;
            gameObject.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(previousSelection);
            Destroy(gameObject);
        }
    }
}
