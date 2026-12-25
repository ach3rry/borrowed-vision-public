using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class UprightPianoPractice : MonoBehaviour
    {
        public UprightPiano Piano;
        public Camera View;
        public bool ShowInstructions = true;
        public bool ShowWorkshopNavigation = true;
        public PianoBassChallenge BassChallenge;
        public bool StoryPracticeOnly { get; set; }

        static readonly (Key Key, int Interval)[] Mapping =
        {
            (Key.A, 0), (Key.W, 1), (Key.S, 2), (Key.E, 3), (Key.D, 4), (Key.F, 5), (Key.T, 6),
            (Key.G, 7), (Key.Y, 8), (Key.H, 9), (Key.U, 10), (Key.J, 11), (Key.K, 12)
        };
        readonly int[] keyboardNotes = new int[Mapping.Length];
        Keyboard activeKeyboard;
        int lowest = 60;
        int pointer = -1;
        bool listening = true;
        bool pointerArmed = true;
        int openingFrame = -1;
        GUIStyle label;
        Canvas rhythmCanvas;
        Text rhythmStatus, rhythmCount, rhythmKey;
        Image rhythmKeycap;
        Image[] rhythmNeedles;
        Image[] beatMarks;
        RectTransform rhythmKeyboard;
        readonly Image[] rhythmKeys = new Image[UprightPiano.KeyCount];
        readonly int[] rhythmKeyDrawOrder = new int[UprightPiano.KeyCount];
        readonly Color blackKey = new Color(.15f, .12f, .10f);
        readonly Color whiteKey = new Color(.91f, .86f, .75f);
        readonly Color targetKey = BVUi.Hex("#DBAA55");
        readonly Color pressedKey = BVUi.Hex("#917957");
        readonly Color hoveredBlack = BVUi.Hex("#554736");
        readonly Color hoveredWhite = BVUi.Hex("#FDF0D3");
        readonly Color judging = BVUi.Hex("#EBDAB9");
        readonly Color landed = BVUi.Hex("#FFF0B4");
        readonly Color missed = BVUi.Hex("#E39A7E");
        int hoveredMidi = -1;

        public bool IsListening => listening && isActiveAndEnabled;

        /// <summary>由取得演奏控制权的装配层调用，复用同一琴体重新开始补奏。</summary>
        public bool StartBass()
        {
            if (!isActiveAndEnabled || !BassChallenge || !BassChallenge.Begin()) return false;
            listening = true;
            lowest = Mathf.Clamp(BassChallenge.Bass[0].Midi / 12 * 12, 24, 96);
            Array.Clear(keyboardNotes, 0, keyboardNotes.Length);
            pointer = -1;
            pointerArmed = false;
            openingFrame = Time.frameCount;
            return true;
        }

        void Awake()
        {
            if (!Piano || !View)
                throw new InvalidOperationException("钢琴练习场景需要乐器和演奏相机引用。");
        }

        void Start()
        {
            if (!ShowWorkshopNavigation || !BassChallenge || !AlphaWorkshopNavigation.Available) return;
            var canvas = BVUi.CreateCanvas(transform, "Workshop navigation", View);
            AlphaWorkshopNavigation.Attach(canvas.transform);
        }

        /// <summary>由装配层结束演奏：中止挑战、停掉延续音并清掉按住的键。退出叠层时调用。</summary>
        public void EndBass() => PauseInput();

        void Update()
        {
            if (openingFrame == Time.frameCount) return;
            // 只有当前叠层所有者可以读输入。否则退出琴区后按 Enter 会在任何地方恢复监听，
            // 玩家走在街上按键也会弹出琴音；独立工坊没有协调器，一律放行。
            if (!AlphaInputCoordinator.InputAllowed(this) || AlphaInputCoordinator.InputConsumedThisFrame) return;
            if (!Piano || !Piano.IsReady)
            {
                if (listening) PauseInput();
                return;
            }
            var keyboard = Keyboard.current;
            if (activeKeyboard != keyboard)
            {
                if (activeKeyboard != null) ReleaseKeyboard();
                activeKeyboard = keyboard;
            }
            if (!listening)
            {
                if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) listening = true;
                return;
            }
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    PauseInput();
                    return;
                }
                if (BassChallenge && BassChallenge.TimedTargets)
                {
                    if (BassChallenge.IsRunning)
                    {
                        if (keyboard.spaceKey.wasPressedThisFrame) BassChallenge.TryHitSpace();
                    }
                    else if (keyboard.pKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                        StartBass();
                    return;
                }
                ReadKeyboard(keyboard);
            }
            if (!BassChallenge || !BassChallenge.TimedTargets) ReadPointer();
        }

        void ReadKeyboard(Keyboard keyboard)
        {
            if (keyboard.zKey.wasPressedThisFrame) lowest = Mathf.Max(24, lowest - 12);
            if (keyboard.xKey.wasPressedThisFrame) lowest = Mathf.Min(96, lowest + 12);
            if (keyboard.pKey.wasPressedThisFrame)
            {
                if (BassChallenge)
                {
                    if (StartBass()) return;
                }
                else if (Piano.IsAutomatic) Piano.StopAutomatic();
                else Piano.StartAutomatic();
            }
            if (keyboard.spaceKey.wasPressedThisFrame && keyboard.spaceKey.isPressed) Piano.SetSustain(true);
            else if (!keyboard.spaceKey.isPressed) Piano.SetSustain(false);
            for (int i = 0; i < Mapping.Length; i++)
            {
                var control = keyboard[Mapping[i].Key];
                if (control.wasPressedThisFrame)
                {
                    int note = lowest + Mapping[i].Interval;
                    // 换八度时，新按键可能和仍按住的旧键同音。
                    bool firstKeyForNote = Array.IndexOf(keyboardNotes, note) < 0;
                    keyboardNotes[i] = note;
                    if (firstKeyForNote) Piano.Press(note, UprightPiano.InputSource.Keyboard);
                }
                if (control.wasReleasedThisFrame && keyboardNotes[i] != 0)
                {
                    int note = keyboardNotes[i];
                    keyboardNotes[i] = 0;
                    if (Array.IndexOf(keyboardNotes, note) < 0)
                        Piano.Release(note, UprightPiano.InputSource.Keyboard);
                }
            }
        }

        void ReadPointer()
        {
            var mouse = Mouse.current;
            int next = -1;
            bool dragging = mouse != null && mouse.leftButton.isPressed;
            Vector2 position = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            hoveredMidi = -1;
            bool overScore = mouse != null && TryScoreKey(position, out hoveredMidi);
            if (!dragging) pointerArmed = true;
            if (dragging && pointerArmed)
            {
                if (overScore) next = hoveredMidi;
                else
                {
                    var ray = View.ScreenPointToRay(position);
                    // 先选最近的琴键，再确认同一射线前面没有真实的墙/家具挡住；琴键代理和玩家自己不算遮挡。
                    if (Piano.TryHit(ray, out next, out float keyDistance) && BlockedBeforeKey(ray, keyDistance))
                        next = -1;
                }
            }
            if (next == pointer) return;
            if (pointer >= 0) Piano.Release(pointer, UprightPiano.InputSource.Pointer);
            pointer = next;
            if (pointer >= 0) Piano.Press(pointer, UprightPiano.InputSource.Pointer);
        }

        /// <summary>射线上是否有比琴键更近的真实遮挡物（不含琴键选择代理、玩家本体、触发器与琴根粗碰撞盒）。</summary>
        bool BlockedBeforeKey(Ray ray, float keyDistance)
        {
            var hits = Physics.RaycastAll(ray, keyDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (!hit.collider || Piano.IsKeyCollider(hit.collider)) continue;
                if (hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (hit.collider.gameObject == Piano.gameObject) continue;   // 琴根粗碰撞盒只负责探索 E
                if (hit.distance < keyDistance - .003f) return true;
            }
            return false;
        }

        bool TryScoreKey(Vector2 position, out int midi)
        {
            midi = -1;
            if (!rhythmCanvas || !rhythmCanvas.enabled ||
                !RectTransformUtility.RectangleContainsScreenPoint(rhythmKeyboard, position, View)) return false;
            // 按绘制的反顺序找键，重叠处先命中盖在白键上方的黑键。
            for (int i = rhythmKeyDrawOrder.Length - 1; i >= 0; i--)
            {
                int key = rhythmKeyDrawOrder[i];
                if (!RectTransformUtility.RectangleContainsScreenPoint(rhythmKeys[key].rectTransform, position, View)) continue;
                midi = UprightPiano.FirstNote + key;
                break;
            }
            return true;
        }

        void ReleaseKeyboard()
        {
            foreach (int note in keyboardNotes)
                if (note != 0) Piano.Release(note, UprightPiano.InputSource.Keyboard);
            Piano.SetSustain(false);
            Array.Clear(keyboardNotes, 0, keyboardNotes.Length);
        }

        void PauseInput()
        {
            if (rhythmCanvas) rhythmCanvas.enabled = false;
            if (BassChallenge) BassChallenge.Abort();
            if (Piano) Piano.StopPerformance();
            Array.Clear(keyboardNotes, 0, keyboardNotes.Length);
            pointer = -1;
            hoveredMidi = -1;
            pointerArmed = false;
            listening = false;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) PauseInput();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) PauseInput();
        }

        void OnDisable() => PauseInput();

        void OnGUI()
        {
            if (!ShowInstructions || !AlphaInputCoordinator.InputAllowed(this)) return;
            if (BassChallenge && BassChallenge.RoundDuration > 0) return;
            label ??= new GUIStyle(GUI.skin.label)
            {
                font = MVDHUD.GetFont(), fontSize = 17, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(.86f, .82f, .74f) }
            };
            var text = listening
                ? $"点击琴键  ·  A–K 白键 / W E T Y U 黑键  ·  Z / X 八度  ·  空格 延音  ·  P 自动演奏   C{lowest / 12 - 1}"
                : "演奏暂停  ·  Enter 继续";
            if (listening && BassChallenge && Piano)
            {
                DrawBassGuide(BassChallenge);
                text = BassChallenge.State switch
                {
                    PianoBassChallenge.Attempt.CountIn => $"准备补奏  ·  {Math.Max(1, Math.Ceiling(BassChallenge.StartDsp - AudioSettings.dspTime))}",
                    PianoBassChallenge.Attempt.Playing => $"{BassChallenge.Matched} / {BassChallenge.Bass.Length}",
                    PianoBassChallenge.Attempt.Retry => BassChallenge.Feedback + "  ·  P 重试",
                    PianoBassChallenge.Attempt.Complete => "补奏完成  ·  P 再弹一次",
                    _ => "P 开始补奏  ·  可点琴键或用键盘"
                };
                text += $"  ·  C{lowest / 12 - 1}  ·  Esc 暂停";
            }
            GUI.Label(new Rect(10, Screen.height - 52, Screen.width - 20, 36), text, label);
        }

        void LateUpdate()
        {
            bool show = ShowInstructions && listening && BassChallenge && BassChallenge.RoundDuration > 0 &&
                AlphaInputCoordinator.InputAllowed(this);
            if (!show)
            {
                if (rhythmCanvas) rhythmCanvas.enabled = false;
                return;
            }
            if (!rhythmCanvas) BuildRhythmUi();
            rhythmCanvas.enabled = true;
            var challenge = BassChallenge;
            var recent = challenge.LiveFeedback;
            rhythmCount.text = $"命中 {challenge.Matched} / {challenge.Bass.Length}     {Mathf.CeilToInt(challenge.SecondsLeft):00} 秒";
            rhythmStatus.text = challenge.State switch
            {
                PianoBassChallenge.Attempt.CountIn => $"{(StoryPracticeOnly ? "练习" : "准备")}  {Mathf.CeilToInt((float)(challenge.StartDsp - AudioSettings.dspTime))}",
                PianoBassChallenge.Attempt.Playing => recent,
                PianoBassChallenge.Attempt.Retry => challenge.Feedback + "  ·  P 重试",
                PianoBassChallenge.Attempt.Complete => StoryPracticeOnly ? "练习完成" : "补奏完成",
                _ => "P 开始补奏"
            };
            rhythmStatus.color = challenge.State == PianoBassChallenge.Attempt.Playing && recent != ""
                ? challenge.LastBeatHit ? landed : missed
                : judging;
            var next = challenge.NextTarget;
            for (int i = 0; i < beatMarks.Length; i++)
                beatMarks[i].color = i < next
                    ? (challenge.HitAt(i) ? landed : missed)
                    : i == next ? judging : new Color(.40f, .35f, .29f, .78f);
            float until = next < challenge.Bass.Length
                ? (float)(challenge.StartDsp + challenge.Bass[next].At - AudioSettings.dspTime)
                : float.PositiveInfinity;
            bool cue = challenge.IsRunning && until <= PianoBassChallenge.GuideLead && until >= -challenge.Tolerance;
            double elapsed = AudioSettings.dspTime - challenge.StartDsp;
            for (int i = 0; i < rhythmNeedles.Length; i++)
            {
                var needle = rhythmNeedles[i];
                float offset = (float)(elapsed - challenge.Bass[i].At);
                float phase = offset / PianoBassChallenge.GuideLead;
                needle.enabled = challenge.IsRunning && Mathf.Abs(phase) <= 1f;
                if (!needle.enabled) continue;
                needle.rectTransform.localRotation = Quaternion.Euler(0, 0, -88f * phase);
                Color tint = challenge.HitAt(i) ? landed : i < next ? missed :
                    Mathf.Abs(offset) <= challenge.Tolerance ? judging : targetKey;
                tint.a *= Mathf.SmoothStep(0, 1, (1f - Mathf.Abs(phase)) * 6f);
                needle.color = tint;
            }
            rhythmKey.enabled = cue;
            rhythmKey.text = "空格";
            rhythmKeycap.enabled = cue;
        }

        void BuildRhythmUi()
        {
            rhythmCanvas = BVUi.CreateCanvas(transform, "Tavern bass rhythm", View);
            rhythmCanvas.sortingOrder = 65;
            var group = rhythmCanvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var anchor = new Vector2(.5f, 0);
            var panel = BVUi.Node(rhythmCanvas.transform, "Rhythm panel");
            BVUi.Place(panel, anchor, new Vector2(1016, 248), new Vector2(0, 141));
            BVUi.FrameLines(panel, new Color(.62f, .48f, .29f, .66f));
            var paper = BVUi.Hex("#EBDAB9");
            rhythmStatus = BVUi.Txt(panel, "Judgment", "", 26, paper, TextAnchor.MiddleLeft);
            BVUi.Place(rhythmStatus.rectTransform, new Vector2(.5f, .5f), new Vector2(340, 34), new Vector2(-320, 91));
            rhythmCount = BVUi.Txt(panel, "Progress", "", 22, paper, TextAnchor.MiddleRight);
            BVUi.Place(rhythmCount.rectTransform, new Vector2(.5f, .5f), new Vector2(240, 34), new Vector2(380, 91));
            beatMarks = new Image[BassChallenge.Bass.Length];
            for (int i = 0; i < beatMarks.Length; i++)
            {
                var mark = BVUi.Img(panel, "Bass hit " + (i + 1), null, paper);
                BVUi.Place(mark.rectTransform, new Vector2(.5f, .5f), new Vector2(10, 10),
                    new Vector2(380 + (i - (beatMarks.Length - 1) * .5f) * 18, 61));
                beatMarks[i] = mark;
            }
            var gauge = BVUi.Node(panel, "Beat dial");
            BVUi.Place(gauge, new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, -21));
            for (int tick = -22; tick <= 22; tick++)
            {
                float angle = tick * 4f;
                bool hit = Mathf.Abs(angle) <= 88f * BassChallenge.Tolerance / PianoBassChallenge.GuideLead;
                var mark = BVUi.Img(gauge, "Dial tick", null, hit ? BVUi.Hex("#AF6D4F") : BVUi.Hex("#917759"));
                BVUi.Place(mark.rectTransform, new Vector2(.5f, .5f), new Vector2(2, hit ? 18 : 6),
                    Quaternion.Euler(0, 0, angle) * (Vector2.up * 115f));
                mark.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            }
            rhythmNeedles = new Image[beatMarks.Length];
            for (int i = 0; i < rhythmNeedles.Length; i++)
            {
                var needle = rhythmNeedles[i] = BVUi.Img(gauge, "Beat pointer " + i, null, paper);
                BVUi.Place(needle.rectTransform, new Vector2(.5f, .5f), new Vector2(3, 109), Vector2.zero);
                needle.rectTransform.pivot = new Vector2(.5f, 0f);
            }
            // 空格键帽和文字最后建，盖在表盘刻度之上；不再和真实钢琴键盘重复。
            rhythmKeycap = BVUi.Img(panel, "Space keycap", null, new Color(.89f, .82f, .70f, .14f));
            BVUi.Place(rhythmKeycap.rectTransform, new Vector2(.5f, .5f), new Vector2(120, 42), new Vector2(0, -94));
            rhythmKey = BVUi.Txt(panel, "Bass key", "", 23, paper, TextAnchor.MiddleCenter);
            BVUi.Place(rhythmKey.rectTransform, new Vector2(.5f, .5f), new Vector2(500, 30), new Vector2(0, -94));
            // 12-20 用户看截图：底部再叠一排 88 键和真实琴键/空格提示打架。计时补奏只需要一个清晰表盘。
            rhythmKeyboard = null;
        }

        static bool IsBlackKey(int midi) => midi % 12 is 1 or 3 or 6 or 8 or 10;

        void DrawBassGuide(PianoBassChallenge challenge)
        {
            if (Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            float left = (Screen.width - 1020f * scale) * .5f;
            float top = Screen.height - 142f * scale;
            var oldColor = GUI.color;
            var oldMatrix = GUI.matrix;
            int guidedMidi = -1;
            if (challenge.IsRunning && challenge.Bass != null && challenge.Matched < challenge.Bass.Length)
            {
                var target = challenge.Bass[challenge.Matched];
                guidedMidi = target.Midi;
                float until = (float)(challenge.StartDsp + target.At - AudioSettings.dspTime);
                float progress = Mathf.InverseLerp(.6f, -challenge.Tolerance, until);
                var pivot = new Vector2(Screen.width * .5f, top - 12f * scale);
                for (int tick = 0; tick <= 24; tick++)
                {
                    GUI.matrix = oldMatrix;
                    GUIUtility.RotateAroundPivot(-90f + tick * 7.5f, pivot);
                    GUI.color = tick >= 16 ? new Color(.55f, .30f, .19f) : new Color(.66f, .58f, .43f);
                    GUI.DrawTexture(new Rect(pivot.x - scale, pivot.y - 65f * scale, 2f * scale, 8f * scale), Texture2D.whiteTexture);
                }
                GUI.matrix = oldMatrix;
                GUIUtility.RotateAroundPivot(Mathf.Lerp(-90f, 90f, progress), pivot);
                GUI.color = new Color(.87f, .71f, .43f);
                GUI.DrawTexture(new Rect(pivot.x - scale, pivot.y - 55f * scale, 2f * scale, 55f * scale), Texture2D.whiteTexture);
                GUI.matrix = oldMatrix;
            }

            // 琴键图只显示当前目标和按键状态，鼠标仍由场景里的真实琴键处理。
            float keyWidth = 1020f * scale / 52f;
            int whites = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                whites = 0;
                for (int midi = UprightPiano.FirstNote; midi < UprightPiano.FirstNote + UprightPiano.KeyCount; midi++)
                {
                    int pitch = midi % 12;
                    bool black = pitch == 1 || pitch == 3 || pitch == 6 || pitch == 8 || pitch == 10;
                    float x = left + whites * keyWidth;
                    if (!black) whites++;
                    if (black != (pass == 1)) continue;
                    GUI.color = midi == guidedMidi ? new Color(.83f, .61f, .26f) :
                        Piano.IsPressed(midi) ? new Color(.62f, .47f, .30f) :
                        black ? new Color(.16f, .13f, .10f) : new Color(.90f, .85f, .72f);
                    GUI.DrawTexture(new Rect(x - (black ? keyWidth * .28f : 0f), top,
                        black ? keyWidth * .56f : keyWidth - scale, (black ? 33f : 54f) * scale), Texture2D.whiteTexture);
                }
            }
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }
    }
}
