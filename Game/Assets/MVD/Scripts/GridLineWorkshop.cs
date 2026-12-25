using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class GridLineWorkshop : MonoBehaviour
    {
        public GridLinePanel[] Panels;
        public Camera View;
        public AudioSource ClockMechanism;
        public AudioClip ClockChimes;

        public GridLinePanel Active { get; private set; }
        Text title;
        Text note;
        Text controls;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var canvas = BVUi.CreateCanvas(transform, "Panel controls", View);
            canvas.planeDistance = .12f;
            AlphaWorkshopNavigation.Attach(canvas.transform);
            title = Label(canvas.transform, "Title", new Vector2(.5f, 1), -76, 35);
            note = Label(canvas.transform, "Feedback", new Vector2(.5f, 0), 103, 27);
            controls = Label(canvas.transform, "Input", new Vector2(.5f, 0), 53, 22);
            Panels[0].OnSolved.AddListener(PlayClockChimes);
            Panels[0].OnClosed.AddListener(StopClock);
            Select(0);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
                if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
                if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
            }
            title.text = Active.Label;
            note.text = Active.IsOpen ? Active.Feedback ?? "" : "已离开面板";
            controls.text = Active.IsOpen && !Active.Solved
                ? Active.Instruction + "    R 重置  ·  Esc 离开   /   1–3 切换面板"
                : "1–3 选择面板";
            if (ClockMechanism)
            {
                if (Active == Panels[0] && Active.IsOpen && Active.Solved)
                {
                    if (!ClockMechanism.isPlaying) ClockMechanism.Play();
                }
                else if (ClockMechanism.isPlaying) StopClock();
            }
        }

        void PlayClockChimes()
        {
            if (!ClockMechanism || !ClockChimes) return;
            ClockMechanism.Play();
            ClockMechanism.PlayOneShot(ClockChimes, .62f);
        }

        void StopClock()
        {
            if (ClockMechanism) ClockMechanism.Stop();
        }

        void OnDisable() => StopClock();

        void Select(int index)
        {
            if (Active) Active.Close();
            Active = Panels[index];
            View.transform.SetPositionAndRotation(Active.ViewAnchor.position, Active.ViewAnchor.rotation);
            Active.Open(View);
        }

        static Text Label(Transform root, string name, Vector2 anchor, float y, int size)
        {
            var text = BVUi.Txt(root, name, "", size, new Color(.91f, .88f, .79f), TextAnchor.MiddleCenter);
            BVUi.Place(text.rectTransform, anchor, new Vector2(1450, 46), new Vector2(0, y));
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2f, -2f);
            return text;
        }
    }
}
