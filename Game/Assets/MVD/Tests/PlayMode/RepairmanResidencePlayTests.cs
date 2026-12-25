#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    public sealed class RepairmanResidencePlayTests
    {
        const string Scene = "Assets/MVD/Scenes/Examples/RepairmanResidenceExperience.unity";
        RepairmanResidenceExperience experience;
        RepairmanResidence House => experience.Residence;
        FirstPersonController Player => experience.Game.Player;
        Camera View => Player.View;
        Keyboard keyboard;
        Mouse mouse;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInput;

        [SetUp]
        public void SetUp()
        {
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInput;
        }

        [UnityTest]
        public IEnumerator ExploresReadsDialsAndLeavesThroughTheFrontDoor()
        {
            yield return Load();
            yield return Walkthrough();
        }

        IEnumerator Walkthrough()
        {
            yield return CaptureView("01-spawn");
            Vector3 initial = Player.transform.position;
            Queue(Key.W);
            yield return Wait(.43f);
            Queue();
            Assert.That(Vector3.Distance(Player.transform.position, initial), Is.GreaterThan(.30f));
            yield return Tap(Key.O);
            Assert.That(experience.Observer, Is.True);
            yield return Tap(Key.O);
            Assert.That(experience.Observer, Is.False);
            yield return Shoot(House.WorkbenchView, "02-workbench");
            yield return Shoot(House.DeskView, "03-communications");
            yield return Shoot(House.BedView, "04-bed");
            yield return Shoot(House.WashView, "05-washstand");
            yield return Shoot(House.WindowView, "06-view-through-window");
            foreach (var clue in House.Clues)
            {
                AimAt(clue, Mathf.Clamp(clue.GetComponentInChildren<Collider>().bounds.center.z - .63f, 1.1f, 6.88f));
                yield return Tap(Key.E);
                Assert.That(experience.Input.TopOwner, Is.EqualTo(clue.Id), clue.Caption);
                yield return Wait(.37f);
                yield return CaptureView(clue.Id);
                if (clue == House.Clues[3])
                {
                    yield return Tap(Key.RightArrow);
                    Assert.That(clue.VisiblePage, Is.EqualTo(1));
                    yield return Wait(.26f);
                    yield return CaptureView("07-register-rules");
                    yield return Tap(Key.RightArrow);
                    Assert.That(clue.VisiblePage, Is.EqualTo(2));
                    yield return Wait(.26f);
                    yield return CaptureView("08-register-directory");
                }
                yield return Tap(Key.Escape);
                Assert.That(experience.Game.Mode, Is.EqualTo(GameplayMode.Explore));
            }
            AimAt(House.RepairDrawing, 6.12f);
            yield return Tap(Key.E);
            Assert.That(experience.Input.TopOwner, Is.EqualTo(House.RepairDrawing.Id));
            yield return Tap(Key.Escape);

            var phone = House.Phone;
            AimAt(phone, 6.04f);
            var before = View.transform.localPosition;
            yield return Tap(Key.E);
            yield return Wait(.61f);
            Assert.That(phone.Active, Is.True);
            // 过渡 0.48 s 之后听筒还要 0.28 s 才落定，落定前按下指孔会被忽略：等到能拨号再截图、再拨。
            yield return Settle(() => phone.Framed && phone.Handset.Settled, "进入近景并拿起听筒后才能拨号");
            yield return CaptureView("09-dial");
            yield return Dial(1, capture: true);
            // 正式号码是五位（19810）：拨满五位才会判定，四位还停在等待下一位。
            for (int i = 0; i < 4; i++) yield return Dial(1);
            yield return Settle(() => phone.State == RotaryPhone.LineState.Busy, "错误号码应转入忙音并清空缓冲");
            Assert.That(phone.Solved, Is.False);
            Assert.That(phone.Dialed, Is.Empty);
            yield return CaptureView("09c-line-busy");
            yield return Tap(Key.Escape);
            yield return Settle(() => !phone.Active, "Esc 后应退回探索视角");
            Assert.That(Vector3.Distance(before, View.transform.localPosition), Is.LessThan(.001f));
            yield return Tap(Key.E);
            yield return Wait(.59f);
            yield return Settle(() => phone.Framed && phone.Handset.Settled, "重新进入近景并拿起听筒后才能拨号");
            int connected = 0;
            phone.OnConnected.AddListener(() => connected++);
            foreach (char digit in "1981") yield return Dial(digit - '0');
            Assert.IsFalse(phone.Solved, "第四位回盘后应继续等待最后一位");
            yield return Dial(0);
            yield return Settle(() => phone.Solved, "拨对 19810 应接通");
            Assert.That(connected, Is.EqualTo(1));
            Assert.That(phone.Solved, Is.True);
            yield return CaptureView("10-connected");
            yield return Tap(Key.Escape);
            // 退出有一段 0.38 s 的相机过渡，过渡结束才交还探索模式；没等完就去开门，E 还归电话管。
            yield return Settle(() => !phone.Active, "拨通后 Esc 也应退回探索视角");
            yield return CaptureView("10a-back-to-explore");

            Place(new Vector3(.69f, .025f, 1.16f), 180, new Vector3(.69f, 1.10f, .04f));
            yield return null;
            Assert.That(experience.Game.Mode, Is.EqualTo(GameplayMode.Explore), "退出电话后应回到探索模式");
            Assert.That(experience.Interactor.Scan() && ReferenceEquals(experience.Interactor.Target, House.FrontDoor), Is.True,
                "门口的视线应对准房门");
            yield return Tap(Key.E);
            Assert.That(House.FrontDoor.IsOpen, Is.True);
            yield return Wait(.66f);
            yield return CaptureView("11-front-door");
            Queue(Key.W);
            yield return Wait(.81f);
            Queue();
            Assert.That(Player.transform.position.z, Is.LessThan(-.18f));
            Queue(Key.S);
            yield return Wait(.78f);
            Queue();
            Assert.That(Player.transform.position.z, Is.GreaterThan(.17f));
        }

        public static void RunInGameView()
        {
            EditorSceneManager.OpenScene(Scene);
            EditorApplication.playModeStateChanged += BeginGameViewRun;
            EditorApplication.EnterPlaymode();
        }

        static void BeginGameViewRun(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= BeginGameViewRun;
            var scene = Object.FindAnyObjectByType<RepairmanResidenceExperience>();
            scene.StartCoroutine(new RepairmanResidencePlayTests().RunWindowed());
        }

        IEnumerator RunWindowed()
        {
            SetUp();
            yield return Load(reload: false);
            yield return Walkthrough();
            TearDown();
            Debug.Log("[RepairmanResidence] Live Game View route passed.");
            EditorApplication.ExitPlaymode();
        }

        [UnityTest]
        public IEnumerator TranslatedAndRotatedResidenceKeepsItsLocalCollisionsAndControls()
        {
            yield return Load();
            House.transform.SetPositionAndRotation(new Vector3(20, 0, 11), Quaternion.Euler(0, 43, 0));
            Physics.SyncTransforms();
            Vector3 entry = House.transform.TransformPoint(new Vector3(.69f, .02f, 1.05f));
            Place(entry, 223, House.transform.TransformPoint(new Vector3(.69f, 1.08f, .03f)));
            Assert.That(experience.Interactor.Scan(), Is.True);
            Assert.That(experience.Interactor.Target, Is.SameAs(House.FrontDoor));
            yield return Tap(Key.E);
            yield return Wait(.67f);
            Assert.That(House.FrontDoor.IsOpen, Is.True);
            Assert.That(Physics.CheckBox(House.transform.TransformPoint(new Vector3(.69f, 1.08f, .02f)),
                Vector3.one * .06f), Is.False, "旋转后的门扇应该让出原门洞");
            Assert.That(Physics.Raycast(House.Spawn.position + Vector3.up, Vector3.down, 2), Is.True, "地面碰撞随建筑移动");
            var lamp = House.GetComponentsInChildren<ResidenceFixture>().Single(fixture => fixture.Lamp);
            Assert.That(lamp.Lamp.transform.IsChildOf(House.transform), Is.True);
            AimAt(lamp, 6.20f);
            Assert.That(lamp.Lamp.enabled, Is.True);
            yield return Tap(Key.E);
            Assert.That(lamp.Lamp.enabled, Is.False);
            yield return Tap(Key.E);
            Assert.That(lamp.Lamp.enabled, Is.True);
            var phone = House.Phone;
            AimAt(phone, 6.04f);
            yield return Tap(Key.E);
            yield return Wait(.59f);
            Assert.That(phone.Active, Is.True);
            Assert.That(Vector3.Distance(View.transform.position, phone.CloseView.position), Is.LessThan(.006f));
            yield return Tap(Key.Escape);
            yield return Settle(() => !phone.Active, "Esc 后应退回探索视角");
        }

        IEnumerator Load(bool reload = true)
        {
            if (reload || SceneManager.GetActiveScene().path != Scene)
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            experience = Object.FindAnyObjectByType<RepairmanResidenceExperience>();
            Assert.IsNotNull(experience);
            Assert.That(experience.Game.Mode, Is.EqualTo(GameplayMode.Explore));
            if (!Application.isBatchMode)
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        }

        void AimAt(Component part, float z)
        {
            var collider = part.GetComponentInChildren<Collider>();
            Assert.IsNotNull(collider, part.name);
            var target = collider.bounds.center;
            var local = House.transform.InverseTransformPoint(target);
            foreach (float side in new[] { 0f, .20f, -.20f, .35f, -.35f, .52f, -.52f })
            {
                var position = House.transform.TransformPoint(new Vector3(local.x + side, .021f, z));
                Vector3 direction = target - position;
                float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                Place(position, yaw, target);
                if (experience.Interactor.Scan() && ReferenceEquals(experience.Interactor.Target, part)) return;
            }
            Assert.Fail($"无遮挡的第一人称视线应能对准 {part.name}");
        }

        void Place(Vector3 position, float yaw, Vector3 target)
        {
            Player.Place(position, yaw);
            Vector3 dir = target - View.transform.position;
            Player.RestoreLook(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
        }

        IEnumerator Dial(int digit, bool capture = false)
        {
            var phone = House.Phone;
            Vector3 center = phone.Wheel.position, axis = phone.Wheel.up;
            var hole = Vector3.ProjectOnPlane(phone.Holes[digit].position - center, axis);
            var stop = Vector3.ProjectOnPlane(phone.StopPoint - center, axis);
            var first = Vector3.ProjectOnPlane(phone.Holes[1].position - center, axis);
            float sign = Mathf.Sign(Vector3.SignedAngle(first, stop, axis));
            float angle = Mathf.Repeat(Vector3.SignedAngle(hole, stop, axis) * sign, 360);
            Vector2 start = View.WorldToScreenPoint(center + hole);
            Pointer(start, false);
            yield return null;
            Pointer(start, true);
            yield return null;
            Assert.That(phone.Dragging, Is.True, $"未选中 {digit} 号指孔");
            int count = Mathf.CeilToInt(angle / 13);
            for (int i = 1; i <= count; i++)
            {
                var offset = Quaternion.AngleAxis(sign * angle * i / count, axis) * hole;
                Pointer(View.WorldToScreenPoint(center + offset), true);
                yield return null;
            }
            if (capture) yield return CaptureView("09a-dial-at-stop");
            // 真实拖拨是停在挡片上松手；在起始孔位松手会被“从丢失捕获的释放”判为无效。
            var stopOffset = Quaternion.AngleAxis(sign * angle, axis) * hole;
            Pointer(View.WorldToScreenPoint(center + stopOffset), false);
            yield return null;
            float deadline = Time.realtimeSinceStartup + 2;
            while (phone.Returning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(phone.Returning, Is.False);
            if (capture) yield return CaptureView("09b-dial-back-home");
        }

        void Pointer(Vector2 at, bool pressed)
        {
            var input = new MouseState { position = at };
            InputSystem.QueueStateEvent(mouse, pressed ? input.WithButton(MouseButton.Left) : input);
        }

        void Queue(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        IEnumerator Tap(Key key)
        {
            Queue(key);
            yield return null;
            Queue();
            yield return null;
        }

        static IEnumerator Settle(Func<bool> done, string what, float seconds = 3)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(done(), Is.True, what);
        }

        static IEnumerator Wait(float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline) yield return null;
        }

        IEnumerator Shoot(Transform pose, string name)
        {
            Vector3 before = View.transform.position;
            Quaternion rotation = View.transform.rotation;
            Player.enabled = false;
            View.transform.SetPositionAndRotation(pose.position, pose.rotation);
            // 批量出图时视线交互和 HUD 要各走一帧才跟上新机位。马上拍的话，提示文字是上一处机位留下的。
            yield return null;
            yield return null;
            yield return CaptureView(name);
            View.transform.SetPositionAndRotation(before, rotation);
            Player.enabled = true;
        }

        IEnumerator CaptureView(string name)
        {
            Capture(View, name);
            if (Application.isBatchMode) yield break;
            yield return new WaitForEndOfFrame();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/RepairmanResidence/GameView"));
            Directory.CreateDirectory(folder);
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.IsNotNull(frame, "应能读取 Game View 完成的一帧");
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), frame.EncodeToPNG());
            Object.Destroy(frame);
        }

        static void Capture(Camera camera, string name)
        {
            const int width = 1920, height = 1080;
            var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/RepairmanResidence"));
            Directory.CreateDirectory(directory);
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
            }
        }
    }
}
#endif
