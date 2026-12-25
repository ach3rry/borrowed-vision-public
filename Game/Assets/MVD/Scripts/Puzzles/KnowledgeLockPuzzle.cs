using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 约伯知识锁（#78）：三选一，答错不罚、可重试；知道答案可以直接答对。
    ///
    /// 与对话系统的关系：本轮不写正式人物对话，面板自己显示题面与选项。
    /// #71 若要把这一步接进对话流程，只需把同一个 PuzzleId 挂在对话节点上、把 OnSolved 接过去；
    /// 面板本身不依赖对话系统，也不改 GameplayMode。
    /// </summary>
    public sealed class KnowledgeLockPuzzle : PuzzleModule
    {
        public KnowledgeLockData Data;
        public AudioSource Speaker;
        public AudioClip WrongSound, SolvedSound;

        static readonly Color Paper = new Color(.80f, .76f, .66f, .97f);
        static readonly Color Ink = new Color(.17f, .16f, .14f);
        static readonly Color OptionFace = new Color(.88f, .85f, .76f);
        static readonly Color MutedInk = new Color(.32f, .29f, .25f);

        Camera camera;
        GameObject canvasRoot;
        Text feedback;
        Button[] options;
        bool locked;

        protected override void OnOpen(Camera view)
        {
            if (Data == null) throw new InvalidOperationException("知识锁缺少题面数据。");
            if (!Data.Validate(out string error)) throw new InvalidOperationException("知识锁题面无效：" + error);
            camera = view;
            locked = Solved;
            if (Speaker == null) Speaker = gameObject.AddComponent<AudioSource>();
            Speaker.playOnAwake = false;
            Speaker.spatialBlend = .4f;
            Build();
            if (Solved) SetFeedback(Data.RightFeedback);
        }

        protected override void OnClose()
        {
            if (canvasRoot != null) Destroy(canvasRoot);
            canvasRoot = null;
            options = null;
            feedback = null;
            camera = null;
        }

        public override void RestoreSolved(bool solved)
        {
            Solved = solved;
            locked = solved;
            if (!IsOpen) return;
            SetFeedback(solved ? Data.RightFeedback : "");
            SetChoicesAvailable(!solved);
        }

        public override void ResetPuzzle()
        {
            if (!IsOpen || Solved) return;
            SetFeedback("");
        }

        protected override void Tick()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Answer(0);
            if (keyboard.digit2Key.wasPressedThisFrame) Answer(1);
            if (keyboard.digit3Key.wasPressedThisFrame) Answer(2);
        }

        /// <summary>选择第 index 个选项。答错只给反馈，不锁面板、不发奖励。</summary>
        public void Answer(int index)
        {
            if (!IsOpen || Data == null || locked) return;
            if (index < 0 || index >= Data.Options.Length) return;
            if (index != Data.Correct)
            {
                SetFeedback(Data.WrongFeedback);
                Play(WrongSound, PuzzleAudio.Reject, .5f);
                return;
            }
            locked = true;
            Complete();
            SetFeedback(Data.RightFeedback);
            Play(SolvedSound, PuzzleAudio.Chime, .8f);
            SetChoicesAvailable(false);
        }

        void Build()
        {
            var canvas = BVUi.CreateCanvas(transform, "KnowledgeHud", camera);
            canvas.planeDistance = .12f;
            canvas.sortingOrder = 10;
            canvasRoot = canvas.gameObject;

            var root = BVUi.Node(canvas.transform, "Card");
            BVUi.Place(root, new Vector2(.5f, .5f), new Vector2(820f, 680f), Vector2.zero);
            var edge = BVUi.Img(root, "Edge", null, new Color(.20f, .19f, .17f, .65f));
            BVUi.Stretch(edge.rectTransform, -8f, -8f, -8f, -8f);
            var face = BVUi.Img(root, "Face", null, Paper);
            BVUi.Stretch(face.rectTransform);

            var head = BVUi.Txt(root, "Headline", Data.Headline, 18, MutedInk, TextAnchor.MiddleCenter);
            BVUi.Place(head.rectTransform, new Vector2(.5f, 1f), new Vector2(700f, 26f), new Vector2(0f, -42f));
            var question = BVUi.Txt(root, "Question", Data.Question, 23, Ink, TextAnchor.UpperLeft);
            BVUi.Place(question.rectTransform, new Vector2(.5f, 1f), new Vector2(700f, 248f), new Vector2(0f, -198f));

            options = new Button[Data.Options.Length];
            for (int i = 0; i < Data.Options.Length; i++)
            {
                int captured = i;
                var button = BVUi.Btn(root, "Option " + i, null, null, $"{i + 1}   {Data.Options[i]}", 22, Ink, OptionFace);
                BVUi.Place((RectTransform)button.transform, new Vector2(.5f, 1f), new Vector2(700f, 54f),
                    new Vector2(0f, -362f - i * 66f));
                var label = button.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                button.onClick.AddListener(() => Answer(captured));
                options[i] = button;
            }
            SetChoicesAvailable(!locked);

            feedback = BVUi.Txt(root, "Feedback", "", 21, MutedInk, TextAnchor.MiddleCenter);
            BVUi.Place(feedback.rectTransform, new Vector2(.5f, 0f), new Vector2(700f, 56f), new Vector2(0f, 88f));

            var close = BVUi.Btn(root, "Close", null, null, "离开（Esc）", 20, Ink, new Color(.86f, .83f, .74f));
            BVUi.Place((RectTransform)close.transform, new Vector2(.5f, 0f), new Vector2(240f, 52f), new Vector2(0f, 34f));
            close.onClick.AddListener(Close);
        }

        void SetFeedback(string value)
        {
            if (feedback != null) feedback.text = value ?? "";
        }

        void SetChoicesAvailable(bool available)
        {
            if (options == null) return;
            foreach (var option in options)
                if (option != null) option.interactable = available;
        }

        void Play(AudioClip clip, AudioClip fallback, float volume)
        {
            if (Speaker == null) return;
            if (clip != null) Speaker.PlayOneShot(clip, volume);
            else PuzzleAudio.Play(Speaker, fallback, volume);
        }
    }
}
