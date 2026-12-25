using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 谜题近景用的简易提示层（标题 / 反馈 / 操作说明）。统一走 BVUi，避免每个谜题各搭一套画布。
    /// 只显示状态，不接输入；关闭时整块画布销毁，不留常驻 Canvas 与第二个 EventSystem。
    /// </summary>
    public sealed class PuzzleHud
    {
        readonly GameObject root;
        readonly UnityEngine.UI.Text title, feedback, controls;

        PuzzleHud(GameObject root, UnityEngine.UI.Text title, UnityEngine.UI.Text feedback, UnityEngine.UI.Text controls)
        {
            this.root = root;
            this.title = title;
            this.feedback = feedback;
            this.controls = controls;
        }

        public static PuzzleHud Create(string name, Transform parent, Camera view, string titleText = "")
        {
            var canvas = BVUi.CreateCanvas(parent, name);
            canvas.sortingOrder = 10;
            var ink = new Color(.91f, .88f, .79f);
            var muted = new Color(.72f, .74f, .72f);

            var title = Label(canvas.transform, "Title", titleText, 32, ink, new Vector2(.5f, 1f), -54f, 1200f);
            var feedback = Label(canvas.transform, "Feedback", "", 24, ink, new Vector2(.5f, 0f), 142f, 1200f);
            var controls = Label(canvas.transform, "Controls", "", 20, muted, new Vector2(.5f, 0f), 84f, 1240f);
            feedback.gameObject.SetActive(false);
            return new PuzzleHud(canvas.gameObject, title, feedback, controls);
        }

        static UnityEngine.UI.Text Label(Transform root, string name, string content, int size, Color color,
            Vector2 anchor, float y, float width)
        {
            var text = BVUi.Txt(root, name, content, size, color, TextAnchor.MiddleCenter);
            BVUi.Place(text.rectTransform, anchor, new Vector2(width, 44f), new Vector2(0f, y));
            var outline = text.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, .72f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        public void SetTitle(string value) { if (title) title.text = value; }

        public void SetFeedback(string value)
        {
            if (!feedback) return;
            feedback.text = value ?? "";
            feedback.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }

        public void SetControls(string value) { if (controls) controls.text = value ?? ""; }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
        }
    }
}
