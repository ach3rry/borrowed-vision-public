#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class UprightPianoPlayTests
    {
        const string Practice = "Assets/MVD/Scenes/Examples/UprightPianoPractice.unity";
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editorInput;

        [SetUp]
        public void DirectInputToThePlayView()
        {
            // 批处理的 Game View 没有窗口焦点，测试仍需经过正常的 Player Input 更新。
            background = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreEditorInput()
        {
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            InputSystem.settings.backgroundBehavior = background;
        }

        static IEnumerator ResumeIfUnfocused(Keyboard keyboard)
        {
            var control = Object.FindAnyObjectByType<UprightPianoPractice>();
            if (control.IsListening) yield break;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
            yield return new WaitForSecondsRealtime(.06f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(control.IsListening, Is.True);
        }

        [UnityTest]
        public IEnumerator HardwareInputPlaysTheRealKeysAndReleasesVoices()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            var view = Object.FindAnyObjectByType<UprightPianoPractice>().View;
            for (int midi = 21; midi <= 108; midi++)
            {
                Assert.That(piano.Key(midi).name, Is.EqualTo($"Key_{midi:000}"));
                Assert.That(piano.Key(midi).GetComponent<BoxCollider>(), Is.Not.Null);
            }
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                var output = new float[512];
                Vector3 front = (piano.Key(60).GetComponent<BoxCollider>().bounds.center - piano.Key(60).position);
                front.y = 0f;
                var key = piano.Key(60);
                var tip = key.InverseTransformPoint(key.position + front);
                float restingTip = key.TransformPoint(tip).y;
                var starting = key.localRotation;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.D, Key.G));
                yield return null;
                yield return new WaitForSecondsRealtime(.12f);
                Assert.That(keyboard.aKey.isPressed, Is.True, "Input System 应已处理键盘事件");
                Assert.That(piano.IsPressed(60) && piano.IsPressed(64) && piano.IsPressed(67), Is.True);
                Assert.That(piano.SoundingVoices, Is.GreaterThanOrEqualTo(3));
                Assert.That(Quaternion.Angle(starting, key.localRotation), Is.InRange(1.3f, 2.1f));
                Assert.That(key.TransformPoint(tip).y, Is.LessThan(restingTip - .001f), "键前缘应往下走");
                float peak = 0f;
                float deadline = Time.realtimeSinceStartup + .4f;
                do
                {
                    AudioListener.GetOutputData(output, 0);
                    foreach (float sample in output) peak = Mathf.Max(peak, Mathf.Abs(sample));
                    yield return null;
                } while (peak < .001f && Time.realtimeSinceStartup < deadline);
                Assert.That(peak, Is.GreaterThanOrEqualTo(.001f), "混音后的输出应有可测的波形");
                Capture(view);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForSecondsRealtime(.30f);
                Assert.That(piano.IsPressed(60), Is.False);
                Assert.That(piano.SoundingVoices, Is.GreaterThanOrEqualTo(3));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSecondsRealtime(.28f);
                Assert.That(piano.SoundingVoices, Is.Zero);
                Assert.That(Quaternion.Angle(starting, key.localRotation), Is.LessThan(.1f));

                var point = piano.Key(66).GetComponent<BoxCollider>().bounds.center;
                var screen = (Vector2)view.WorldToScreenPoint(point);
                Assert.That(piano.TryHit(view.ScreenPointToRay(screen), out int hit), Is.True);
                Assert.That(hit, Is.EqualTo(66));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }.WithButton(MouseButton.Left));
                yield return null;
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsPressed(66), Is.True);
                Assert.That(piano.SoundingVoices, Is.GreaterThanOrEqualTo(1));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
                yield return new WaitForSecondsRealtime(.28f);
                Assert.That(piano.IsPressed(66), Is.False);
                Assert.That(piano.SoundingVoices, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator AutomaticPlayingSharesVoicesAndYieldsToThePlayer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
                yield return new WaitForSecondsRealtime(.23f);
                Assert.That(piano.IsAutomatic, Is.True);
                Assert.That(piano.IsPressed(45) && piano.IsPressed(64), Is.True);
                Assert.That(piano.SoundingVoices, Is.GreaterThanOrEqualTo(2));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.X));
                yield return new WaitForSecondsRealtime(.10f);
                Assert.That(piano.IsAutomatic, Is.False);
                Assert.That(piano.IsPressed(45), Is.False);
                Assert.That(piano.IsPressed(72), Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Z));
                yield return null;
                Assert.That(piano.IsPressed(72), Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSecondsRealtime(.30f);
                Assert.That(piano.IsPressed(72), Is.False);
                Assert.That(piano.SoundingVoices, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator SamePitchHeldByTwoPhysicalKeysReleasesAfterBothKeys()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.K));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsPressed(72), Is.True);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.K, Key.X));
                yield return new WaitForSecondsRealtime(.08f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.K, Key.A));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.SoundingVoices, Is.EqualTo(1));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
                yield return new WaitForSecondsRealtime(.24f);
                Assert.That(piano.IsPressed(72), Is.True, "A 还按着，C5 应继续保持下压");
                Assert.That(piano.SoundingVoices, Is.EqualTo(1));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSecondsRealtime(.28f);
                Assert.That(piano.IsPressed(72), Is.False);
                Assert.That(piano.SoundingVoices, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator AutomaticPerformanceNaturallyReleasesFinalChordAndEnds()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                double start = AudioSettings.dspTime;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
                yield return new WaitForSecondsRealtime(.23f);
                Assert.That(piano.IsAutomatic, Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());

                float deadline = Time.realtimeSinceStartup + 10f;
                bool heardFinalChord = false;
                while (piano.IsAutomatic && Time.realtimeSinceStartup < deadline)
                {
                    if (AudioSettings.dspTime - start > 6.6 &&
                        piano.IsPressed(60) && piano.IsPressed(64) && piano.IsPressed(69) &&
                        piano.SoundingVoices >= 3)
                        heardFinalChord = true;
                    yield return null;
                }
                Assert.That(heardFinalChord, Is.True, "最后一组琴键和声部应在同一演奏段出现");
                Assert.That(piano.IsAutomatic, Is.False);
                yield return new WaitForSecondsRealtime(.28f);
                for (int midi = 21; midi <= 108; midi++)
                    Assert.That(piano.IsPressed(midi), Is.False, $"MIDI {midi} 尚未释放");
                Assert.That(piano.SoundingVoices, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator TimelineJumpSkipsExpiredCuesAndDoesNotLeaveKeysDown()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();

            const double start = 100d;
            piano.StartAutomaticAt(start);
            piano.StartAutomaticAt(start + 20d); // 重复启动不重置播放起点。
            piano.AdvanceAutomatic(start + 6.05d);
            Assert.That(piano.IsAutomatic, Is.True);
            Assert.That(piano.IsPressed(45) && piano.IsPressed(60), Is.True);
            Assert.That(piano.IsPressed(64) || piano.IsPressed(67) || piano.IsPressed(71), Is.False);
            Assert.That(piano.SoundingVoices, Is.EqualTo(2), "只发出跳到目标时刻仍有效的音");

            piano.AdvanceAutomatic(start + 9d);
            Assert.That(piano.IsAutomatic, Is.False);
            for (int midi = 21; midi <= 108; midi++)
                Assert.That(piano.IsPressed(midi), Is.False, $"跨过终点后 MIDI {midi} 应已抬起");
            yield return new WaitForSecondsRealtime(.30f);
            Assert.That(piano.SoundingVoices, Is.Zero);

            piano.StartAutomaticAt(start);
            piano.AdvanceAutomatic(start + 20d);
            Assert.That(piano.IsAutomatic, Is.False);
            Assert.That(piano.SoundingVoices, Is.Zero, "跳过整首曲子时保持安静");
        }

        [UnityTest]
        public IEnumerator ManualTakeoverKeepsPedalAndSeparatesKeyboardFromPointer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            var view = Object.FindAnyObjectByType<UprightPianoPractice>().View;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
                yield return new WaitForSecondsRealtime(.23f);
                Assert.That(piano.IsPressed(45), Is.True);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space, Key.A));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsAutomatic, Is.False);
                Assert.That(piano.IsPressed(45), Is.False);
                Assert.That(piano.IsPressed(60) && piano.IsSustained, Is.True);

                var bounds = piano.Key(60).GetComponent<BoxCollider>().bounds;
                Vector3 front = bounds.center - piano.Key(60).position;
                var screen = (Vector2)view.WorldToScreenPoint(bounds.center + .28f * front);
                Assert.That(piano.TryHit(view.ScreenPointToRay(screen), out var hit) && hit == 60, Is.True);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }.WithButton(MouseButton.Left));
                yield return new WaitForSecondsRealtime(.06f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsPressed(60), Is.True, "松开键盘时，鼠标仍按着同音");

                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
                yield return new WaitForSecondsRealtime(.24f);
                Assert.That(piano.IsPressed(60), Is.False);
                Assert.That(piano.SoundingVoices, Is.GreaterThanOrEqualTo(1), "踏板仍延音");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSecondsRealtime(.30f);
                Assert.That(piano.IsSustained, Is.False);
                Assert.That(piano.SoundingVoices, Is.Zero);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }
        }

        [UnityTest]
        public IEnumerator EscapeFocusLossAndDisableReturnToNeutral()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Practice, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var control = Object.FindAnyObjectByType<UprightPianoPractice>();
            var piano = control.Piano;
            var key = piano.Key(60);
            var rest = key.localRotation;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Space));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsPressed(60) && piano.IsSustained, Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Space, Key.Escape));
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(control.IsListening, Is.False);
                AssertNeutral(piano, key, rest);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Space, Key.Enter));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(control.IsListening, Is.True);
                AssertNeutral(piano, key, rest);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Space));
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(piano.IsPressed(60), Is.True);
                control.SendMessage("OnApplicationFocus", false);
                Assert.That(control.IsListening, Is.False);
                AssertNeutral(piano, key, rest);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return new WaitForSecondsRealtime(.06f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A, Key.Space));
                yield return new WaitForSecondsRealtime(.08f);
                Assert.That(piano.IsPressed(60), Is.True);
                piano.enabled = false;
                AssertNeutral(piano, key, rest);
                yield return null;
                yield return null;
                Assert.That(control.IsListening, Is.False);
                piano.enabled = true;
                Assert.That(piano.IsReady, Is.True);
                AssertNeutral(piano, key, rest);

                yield return ResumeIfUnfocused(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
                yield return new WaitForSecondsRealtime(.23f);
                Assert.That(piano.IsAutomatic, Is.True);
                control.SendMessage("OnApplicationPause", true);
                AssertNeutral(piano, key, rest);
                Assert.That(control.IsListening, Is.False);
                control.enabled = false;
                control.enabled = true;
                Assert.That(control.IsListening, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator BassPracticeSchedulesAccompanimentAndRetriesThroughRealInput()
        {
            const string scene = "Assets/MVD/Scenes/Examples/PianoBassPractice.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var control = Object.FindAnyObjectByType<UprightPianoPractice>();
            Assert.That(control, Is.Not.Null);
            var piano = control.Piano;
            var challenge = control.BassChallenge;
            Assert.That(challenge, Is.Not.Null);
            int completions = 0;
            challenge.OnCompleted ??= new UnityEngine.Events.UnityEvent();
            challenge.OnCompleted.AddListener(() => completions++);
            var key = piano.Key(48);
            var rest = key.localRotation;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return ResumeIfUnfocused(keyboard);
                var output = new float[512];
                AudioListener.GetOutputData(output, 0);
                yield return Tap(keyboard, Key.P);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.CountIn));
                yield return WaitForDsp(challenge.StartDsp + .16);
                Assert.That(piano.IsPressed(64), Is.True, "自动声部应在拍点落下实体琴键");
                AudioListener.GetOutputData(output, 0);
                Assert.That(System.Array.Exists(output, sample => Mathf.Abs(sample) > .001f), Is.True,
                    "听到的声部必须经 Unity 混音输出");
                var guide = new MaterialPropertyBlock();
                key.GetComponentInChildren<Renderer>().GetPropertyBlock(guide);
                Assert.That(guide.GetColor(Shader.PropertyToID("_BaseColor")).r, Is.GreaterThan(.5f));
                Assert.That(challenge.InTimingWindow, Is.False);
                Capture(control.View, "PianoBassChallenge", "01-gold-bass-guide.png");
                yield return WaitForDsp(challenge.StartDsp + challenge.Bass[0].At);
                Assert.That(challenge.InTimingWindow, Is.True);
                yield return Tap(keyboard, Key.S);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.Retry));
                Assert.That(challenge.Feedback, Is.EqualTo("按错了琴键"));
                Assert.That(completions, Is.Zero);
                AssertNeutral(piano, key, rest);

                yield return Tap(keyboard, Key.P);
                var keys = new[] { Key.A, Key.F, Key.G, Key.A };
                for (int i = 0; i < keys.Length; i++)
                {
                    yield return WaitForDsp(challenge.StartDsp + challenge.Bass[i].At);
                    yield return Tap(keyboard, keys[i]);
                    Assert.That(challenge.Matched, Is.EqualTo(i + 1), challenge.Feedback);
                }
                yield return WaitForDsp(challenge.StartDsp + 5.0);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.Complete));
                Assert.That(completions, Is.EqualTo(1));
                AssertNeutral(piano, key, rest);
                key.GetComponentInChildren<Renderer>().GetPropertyBlock(guide);
                Assert.That(guide.GetColor(Shader.PropertyToID("_BaseColor")), Is.EqualTo(default(Color)));

                yield return Tap(keyboard, Key.P);
                yield return WaitForDsp(challenge.StartDsp - .08);
                yield return Tap(keyboard, Key.Escape);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.Idle));
                Assert.That(control.IsListening, Is.False);
                yield return new WaitForSecondsRealtime(.25f);
                AssertNeutral(piano, key, rest);
                Assert.That(completions, Is.EqualTo(1));

                control.enabled = false;
                control.enabled = true;
                Assert.That(control.IsListening, Is.False);
                Assert.That(control.StartBass(), Is.True, "装配层重新入座应能恢复演奏输入");
                Assert.That(control.IsListening, Is.True);
                control.SendMessage("OnApplicationFocus", false);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.Idle));
                Assert.That(control.IsListening, Is.False);
                AssertNeutral(piano, key, rest);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }


        [UnityTest]
        public IEnumerator TavernScorePlaysThirtySecondsAndRequiresFiveBassHits()
        {
            const string scene = "Assets/MVD/Scenes/Examples/PianoBassPractice.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var control = Object.FindAnyObjectByType<UprightPianoPractice>();
            var challenge = control.BassChallenge;
            challenge.UseTavernScore();
            challenge.UseRecordedAccompaniment = false;   // 本测试只验证 DSP 判定窗，录音另测
            Assert.That(challenge.RoundDuration, Is.EqualTo(30f));
            Assert.That(challenge.Bass.Length, Is.EqualTo(5));
            int completions = 0;
            challenge.OnCompleted ??= new UnityEngine.Events.UnityEvent();
            challenge.OnCompleted.AddListener(() => completions++);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Assert.That(control.StartBass(), Is.True);
                for (int index = 0; index < challenge.Bass.Length; index++)
                {
                    double beat = challenge.StartDsp + challenge.Bass[index].At;
                    if (index == 0)
                    {
                        yield return WaitForDsp(beat - .45);
                        yield return Tap(keyboard, Key.Space);
                        Assert.That(challenge.Matched, Is.Zero, "窗口外预按不应命中");
                        Assert.That(challenge.HitAt(index), Is.False);
                        Assert.That(challenge.LiveFeedback, Does.Contain("过早"));
                    }
                    if (index == 1)
                    {
                        yield return WaitForDsp(beat - .6);
                        Capture(control.View, "TavernBassRhythm", "02-timing-window.png");
                    }
                    yield return WaitForDsp(beat);
                    Assert.That(challenge.InTimingWindow, Is.True);
                    yield return Tap(keyboard, Key.Space);
                    Assert.That(challenge.Matched, Is.EqualTo(index + 1), challenge.Feedback);
                    Assert.That(challenge.HitAt(index), Is.True);
                    Assert.That(control.Piano.IsPressed(challenge.Bass[index].Midi), Is.True,
                        "命中的目标低音应带动实体琴键");
                    if (index == 1)
                        Capture(control.View, "TavernBassRhythm", "03-hit-feedback.png");
                }
                Assert.That(completions, Is.Zero, "第五拍后应听完乐句");
                yield return WaitForDsp(challenge.StartDsp + challenge.RoundDuration + .16);
                Assert.That(challenge.State, Is.EqualTo(PianoBassChallenge.Attempt.Complete));
                Assert.That(completions, Is.EqualTo(1));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator RecordedAccompanimentIsScheduledForTheTavernScore()
        {
            const string scene = "Assets/MVD/Scenes/Examples/PianoBassPractice.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var control = Object.FindAnyObjectByType<UprightPianoPractice>();
            var challenge = control.BassChallenge;
            challenge.UseTavernScore();
            challenge.UseRecordedAccompaniment = true;
            Assert.That(control.StartBass(), Is.True);
            Assert.IsNotNull(challenge.RecordedAccompaniment, "应载入真实伴奏");
            Assert.IsTrue(challenge.RecordedAccompanimentScheduled, "伴奏应排进 DSP 时钟");
            Assert.That(challenge.RecordedAccompaniment.length, Is.EqualTo(30f).Within(.05f));
            challenge.Abort();
            Assert.IsFalse(challenge.RecordedAccompanimentScheduled);
        }

        [Test]
        public void TavernScoreRecordingAndTimingAssetsExist()
        {
            var clip = Resources.Load<AudioClip>("Audio/Piano/LaCathedrale_NoBass_30s");
            Assert.IsNotNull(clip, "缺少真实伴奏录音");
            Assert.That(clip.length, Is.EqualTo(30f).Within(.05f));
            Assert.That(clip.channels, Is.EqualTo(2));
            var timing = Resources.Load<TextAsset>("Audio/Piano/LaCathedrale_Timing");
            Assert.IsNotNull(timing, "缺少原谱/音源 timing JSON");
            StringAssert.Contains("FreePats", timing.text);
            StringAssert.Contains("LaCathedrale_Full_30s.wav", timing.text);
        }

        static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static IEnumerator WaitForDsp(double at)
        {
            float timeout = Time.realtimeSinceStartup + 12f;   // 新谱最后一个低音到乐句尾约 10.5 s
            while (AudioSettings.dspTime < at && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(AudioSettings.dspTime, Is.GreaterThanOrEqualTo(at), "DSP 时钟必须实际推进");
        }

        static void AssertNeutral(UprightPiano piano, Transform key, Quaternion rest)
        {
            Assert.That(piano.IsAutomatic || piano.IsSustained, Is.False);
            Assert.That(piano.SoundingVoices, Is.Zero);
            Assert.That(Quaternion.Angle(rest, key.localRotation), Is.LessThan(.1f));
            for (int midi = 21; midi <= 108; midi++)
                Assert.That(piano.IsPressed(midi), Is.False, $"MIDI {midi} 尚未释放");
        }

        static void Capture(Camera view, string round = "UprightPianoLive", string file = "01-practice-playing.png")
        {
            string folder = Path.Combine(Application.dataPath, "../Logs/VisualAudit", round,
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            var target = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            var oldTarget = view.targetTexture;
            var oldActive = RenderTexture.active;
            try
            {
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                string path = Path.Combine(folder, file);
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("[UprightPianoPlay] " + path);
            }
            finally
            {
                RenderTexture.active = oldActive;
                view.targetTexture = oldTarget;
                Object.Destroy(image);
                Object.Destroy(target);
            }
        }
    }
}
#endif
