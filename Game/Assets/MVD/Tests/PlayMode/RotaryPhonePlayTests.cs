#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class RotaryPhonePlayTests
    {
        const string Workshop = "Assets/MVD/Scenes/Examples/RotaryPhoneWorkshop.unity";
        Mouse mouse;
        Keyboard keyboard;
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editorInput;
        RotaryPhoneExample workshop;
        RotaryPhone Phone => workshop.Phone;
        Camera View => workshop.View;

        [SetUp]
        public void RouteInput()
        {
            background = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>();
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
        }

        [UnityTest]
        public IEnumerator WalkReadFourCarriersAndTurnTheRegisterPages()
        {
            yield return OpenWorkshop();
            Capture(View, "01-exploration.png");
            var initialPosition = View.transform.position;
            var initialRotation = View.transform.rotation;
            var initialFov = View.fieldOfView;
            View.transform.position = new Vector3(0, 1.49f, -1.18f);
            View.transform.LookAt(new Vector3(0, .990f, .04f));
            View.fieldOfView = 45;
            Capture(View, "00-comparison-camera.png", 1440, 900);
            View.transform.SetPositionAndRotation(initialPosition, initialRotation);
            View.fieldOfView = initialFov;
            var before = workshop.Game.Player.transform.position;
            QueueKeys(Key.W);
            yield return Wait(.22f);
            QueueKeys();
            Assert.That(Vector3.Distance(before, workshop.Game.Player.transform.position), Is.GreaterThan(.15f));
            Assert.That(workshop.Clues.Select(clue => clue.Id).Distinct().Count(), Is.EqualTo(4));

            foreach (var clue in workshop.Clues)
            {
                Assert.That(clue.Chart, Is.Not.Null, clue.Caption);
                var print = clue.GetComponentsInChildren<MeshRenderer>(true)
                    .Single(r => r.name == clue.Chart.name);
                Assert.That(print.sharedMaterial.GetTexture("_BaseMap"), Is.SameAs(clue.Chart.texture));
                var collider = clue.GetComponent<Collider>();
                Aim(collider.bounds.center);
                yield return Tap(Key.E);
                Assert.That(clue.Reading, Is.True, clue.Caption);
                yield return Wait(.32f);
                Capture(View, clue.Chart.name + "-reading.png");
                if (clue == workshop.Clues.Last())
                {
                    Assert.That(clue.Pages.Length, Is.EqualTo(2));
                    yield return Tap(Key.RightArrow);
                    Assert.That(clue.VisiblePage, Is.EqualTo(1));
                    yield return Wait(.26f);
                    Capture(View, "Register-rules.png");
                    yield return Tap(Key.RightArrow);
                    Assert.That(clue.VisiblePage, Is.EqualTo(2));
                    yield return Wait(.26f);
                    Capture(View, "Register-directory.png");
                    yield return Tap(Key.LeftArrow);
                    Assert.That(clue.VisiblePage, Is.EqualTo(1));
                }
                yield return Tap(Key.Escape);
                Assert.That(clue.Reading, Is.False);
                Assert.That(workshop.Game.Mode, Is.EqualTo(GameplayMode.Explore));
            }
        }

        [UnityTest]
        public IEnumerator ReadableAtThreeResolutionsAndAllHolesDeliverTheCorrectPulseCount()
        {
            yield return OpenWorkshop();
            yield return EnterPhone();
            int pulses = 0, digits = 0, lastDigit = -1, stops = 0;
            Phone.OnPulse += () => pulses++;
            Phone.OnStopReached += () => stops++;
            Phone.OnDigitCommitted += digit => { digits++; lastDigit = digit; };
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(3840, 2160), new Vector2Int(1600, 1000) })
            {
                View.aspect = (float)size.x / size.y;
                foreach (var hole in Phone.Holes)
                {
                    Assert.AreSame(Phone.Wheel,hole.parent);
                    var rim=hole.Find("Rim").GetComponent<MeshRenderer>();
                    Assert.That(rim.bounds.size.magnitude,Is.InRange(.012f,.025f));
                    var number=hole.Find("Digit "+System.Array.IndexOf(Phone.Holes,hole)).GetComponent<MeshRenderer>();
                    Assert.That(Vector3.Distance(number.bounds.center,hole.position),Is.LessThan(.002f));
                    Vector3 point = View.WorldToViewportPoint(hole.position);
                    Assert.That(point.z, Is.GreaterThan(View.nearClipPlane));
                    Assert.That(point.x, Is.InRange(.05f, .95f));
                    Assert.That(point.y, Is.InRange(.05f, .95f));
                }
                Capture(View, $"Dial-{size.x}x{size.y}.png", size.x, size.y);
            }
            View.ResetAspect();
            CaptureDetails(View, Phone);
            var original = Phone.Wheel.localRotation;
            yield return Turn(9, .36f);
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.That(pulses + digits + stops, Is.Zero);
            for (int digit = 0; digit <= 9; digit++)
            {
                if (digit > 0)
                {
                    yield return Tap(Key.R);
                    yield return Wait(.30f);
                    yield return Tap(Key.R);
                    yield return Wait(.34f);
                }
                int before = pulses;
                yield return Turn(digit, 1, withCenterGap: digit == 9, holdDuringReturn: digit == 0);
                yield return WaitForState(RotaryPhone.LineState.Ready);
                Assert.That(pulses - before, Is.EqualTo(digit == 0 ? 10 : digit));
                Assert.That(lastDigit, Is.EqualTo(digit));
                Assert.That(digits, Is.EqualTo(digit + 1));
                Assert.That(stops, Is.EqualTo(digit + 1));
                Assert.That(Quaternion.Angle(original, Phone.Wheel.localRotation), Is.LessThan(.01f));
            }
        }

        [UnityTest]
        public IEnumerator ReturnKeepsItsPulseCountAtThreeFrameRateTargets()
        {
            int previousRate = Application.targetFrameRate;
            int previousVSync = QualitySettings.vSyncCount;
            try
            {
                QualitySettings.vSyncCount = 0;
                yield return OpenWorkshop();
                yield return EnterPhone();
                int pulseCount = 0;
                Phone.OnPulse += () => pulseCount++;
                foreach (int target in new[] { 30, 60, 120 })
                {
                    Application.targetFrameRate = target;
                    yield return Wait(.20f);
                    int before = pulseCount;
                    var stamps = new System.Collections.Generic.List<float>();
                    void Listen() => stamps.Add(Time.realtimeSinceStartup);
                    Phone.OnPulse += Listen;
                    yield return Turn(0);
                    // 回程一起步就打第一个脉冲（0 号孔正对着挡杆），所以从第一个脉冲起算时间。
                    float began = stamps.Count > 0 ? stamps[0] : Time.realtimeSinceStartup;
                    int frames = 0;
                    float deadline = Time.realtimeSinceStartup + 2;
                    while (Phone.Returning && Time.realtimeSinceStartup < deadline)
                    {
                        frames++;
                        yield return null;
                    }
                    Phone.OnPulse -= Listen;
                    float duration = Time.realtimeSinceStartup - began;
                    Assert.That(Phone.State, Is.EqualTo(RotaryPhone.LineState.Ready));
                    Assert.That(pulseCount - before, Is.EqualTo(10));
                    // 匀速回盘：十个脉冲每 0.1 秒一个（每秒 10 个），整段约 340° 在 1.13 秒上下走完。
                    Assert.That(stamps.Count, Is.EqualTo(10));
                    Assert.That(stamps[9] - stamps[0], Is.EqualTo(.9f).Within(.05f), "脉冲应随角度均匀发出");
                    Assert.That(duration, Is.InRange(1.05f, 1.28f));
                    Debug.Log($"[RotaryRate] target {target} / observed {frames / duration:F1} Hz / return {duration:F3}s / pulses {pulseCount - before}");
                    yield return Tap(Key.R);
                    yield return Wait(.31f);
                    yield return Tap(Key.R);
                    yield return Wait(.33f);
                }
            }
            finally
            {
                Application.targetFrameRate = previousRate;
                QualitySettings.vSyncCount = previousVSync;
            }
        }

        [UnityTest]
        public IEnumerator WrongCallHangupGatedCallAndCorrectCallAreDistinct()
        {
            yield return OpenWorkshop();
            int calls = 0;
            Phone.OnConnected.AddListener(() => calls++);
            Vector3 originalPosition = View.transform.localPosition;
            float originalFov = View.fieldOfView;
            yield return EnterPhone();
            Capture(View, "02-off-hook.png");
            yield return Turn(1);
            yield return Tap(Key.Escape);
            yield return Wait(.50f);
            Assert.That(Phone.Active || Phone.Returning || Phone.Handset.Lifted, Is.False);
            Assert.That(Phone.Dialed, Is.Empty);
            Assert.That(Vector3.Distance(originalPosition, View.transform.localPosition), Is.LessThan(.001f));
            Assert.That(View.fieldOfView, Is.EqualTo(originalFov));
            yield return EnterPhone();
            yield return Dial("11111");
            yield return WaitForState(RotaryPhone.LineState.Busy);
            Assert.That(Phone.Feedback, Is.EqualTo("号码未接通"));
            Capture(View, "05-busy.png");
            yield return RestartAttempt();

            workshop.WorkshopClockStopped = false;
            yield return Dial("19810");
            yield return WaitForState(RotaryPhone.LineState.Busy);
            Assert.That(Phone.Feedback, Is.EqualTo("镇中心暂时无法接通"));
            Assert.That(calls, Is.Zero);
            yield return RestartAttempt();

            workshop.WorkshopClockStopped = true;
            yield return Dial("19810", true);
            yield return WaitForState(RotaryPhone.LineState.Connected);
            Capture(View, "08-connected.png");
            Assert.That(calls, Is.EqualTo(1));
            yield return Tap(Key.Escape);
            yield return Wait(.50f);
            Capture(View, "09-exited.png");
            Phone.RestoreSolved(true);
            yield return EnterPhone();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(Phone.State, Is.EqualTo(RotaryPhone.LineState.Connected));
        }

        /// <summary>
        /// 限位按模型自己的锚点量（孔心顺时针转到挡片接触点），再用真实鼠标拖过头去验：
        /// 拨盘只往顺时针转、停在限位上，孔心落在挡片接触点上，挡片自己不动。网格层面的同心、孔序由
        /// RotaryPhoneGeometryTests 在 EditMode 里验。
        /// </summary>
        [UnityTest]
        public IEnumerator DraggedHoleStopsOnTheBladeAndTheWheelOnlyTurnsClockwise()
        {
            yield return OpenWorkshop();
            Assert.That(Phone.FingerStop.IsChildOf(Phone.Wheel) || Phone.FingerStopContact.IsChildOf(Phone.Wheel), Is.False,
                "挡片和它的接触点都挂在固定盘面上");
            var blade = Phone.FingerStop.rotation;
            yield return EnterPhone();
            var rest = Phone.Wheel.localRotation;
            Vector3 center = Phone.Wheel.position, axis = Phone.Wheel.up;
            Vector3 Radial(Vector3 point) => Vector3.ProjectOnPlane(point - center, axis);
            var contact = Radial(Phone.StopPoint);
            var travel = new Dictionary<int, float>();
            foreach (int digit in new[] { 1, 5, 9, 0 })
            {
                var hole = Radial(Phone.Holes[digit].position);
                // 行程按模型自己的锚点量：孔心顺时针转到挡片接触点。
                travel[digit] = Mathf.Repeat(Vector3.SignedAngle(hole, contact, axis), 360f);
                Assert.That(travel[digit], Is.InRange(30f, 359f), $"{digit} 号孔的行程");
                Debug.Log($"[PhoneTravel] {digit}: {travel[digit]:F2}°");
                Vector2 Point(float turned) => View.WorldToScreenPoint(center + Quaternion.AngleAxis(turned, axis) * hole);
                SetMouse(Point(0f), false);
                yield return null;
                SetMouse(Point(0f), true);
                yield return null;
                Assert.That(Phone.Dragging, Is.True, $"孔位 {digit} 必须能用实际镜头射线选中");
                const float Overrun = 8f;
                int steps = Mathf.CeilToInt((travel[digit] + Overrun) / 15f);
                for (int i = 1; i <= steps; i++)
                {
                    SetMouse(Point((travel[digit] + Overrun) * i / steps), true);
                    yield return null;
                }
                float turnedNow = (Quaternion.Inverse(rest) * Phone.Wheel.localRotation).eulerAngles.y;
                Assert.That(turnedNow, Is.EqualTo(travel[digit]).Within(.25f),
                    $"{digit} 号孔应停在挡片上，拖过头也越不过去");
                Assert.That(Quaternion.Angle(rest * Quaternion.AngleAxis(travel[digit], Vector3.up), Phone.Wheel.localRotation), Is.LessThan(.25f),
                    "拨盘只往顺时针转");
                var docked = Radial(Phone.Holes[digit].position);
                Assert.That(Vector3.Angle(docked, contact), Is.LessThan(.3f), "限位上孔心要落在挡片接触点");
                Assert.That(Quaternion.Angle(blade, Phone.FingerStop.rotation), Is.LessThan(.01f), "挡片不能跟着拨盘转");
                SetMouse(Point(travel[digit] + Overrun), false);
                yield return null;
                yield return WaitForState(RotaryPhone.LineState.Ready);
                Assert.That(Quaternion.Angle(rest, Phone.Wheel.localRotation), Is.LessThan(.01f), "回盘后拨盘回到原位");
            }
            Assert.That(Phone.Dialed, Is.EqualTo("1590"));
            Assert.That(travel[5] - travel[1], Is.EqualTo(120f).Within(1f), "从 1 到 5 多拨四格");
            Assert.That(travel[9] - travel[5], Is.EqualTo(120f).Within(1f), "从 5 到 9 多拨四格");
            Assert.That(travel[0] - travel[9], Is.EqualTo(30f).Within(1f), "0 号孔比 9 号再多拨一格，行程最长");

            var third = Radial(Phone.Holes[3].position);
            float full = Mathf.Repeat(Vector3.SignedAngle(third, contact, axis), 360f);
            Vector2 At(float turned) => View.WorldToScreenPoint(center + Quaternion.AngleAxis(turned, axis) * third);
            SetMouse(At(0f), false);
            yield return null;
            SetMouse(At(0f), true);
            yield return null;
            Assert.That(Phone.Dragging, Is.True);
            for (int i = 1; i <= 4; i++)
            {
                SetMouse(At(-12f * i), true);
                yield return null;
            }
            Assert.That(Quaternion.Angle(rest, Phone.Wheel.localRotation), Is.LessThan(.01f), "逆时针拖不动拨盘");
            SetMouse(At(-48f), false);
            yield return null;
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.That(Phone.Dialed, Is.EqualTo("1590"), "逆时针空拖不计数字");

            SetMouse(At(0f), true);
            yield return null;
            Assert.That(Phone.Dragging, Is.True);
            for (int i = 1; i <= 6; i++)
            {
                SetMouse(At(full * .6f * i / 6), true);
                yield return null;
            }
            SetMouse(At(full * .6f), false);
            yield return null;
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.That(Phone.Dialed, Is.EqualTo("1590"), "没拨到挡片就松手不计数字");
            Assert.That(Quaternion.Angle(rest, Phone.Wheel.localRotation), Is.LessThan(.01f));
        }

        [UnityTest]
        public IEnumerator ReceiverCordRunsFromTheBaseToTheHandsetInBothPoses()
        {
            yield return OpenWorkshop();
            var handset = Phone.Handset;
            var cord = handset.Cord;
            Assert.That(handset.ReceiverPort.IsChildOf(handset.Handset), Is.True, "听筒出线点应挂在听筒下面，随听筒移动");
            Vector3 seated = handset.ReceiverPort.position;
            float desk = Phone.transform.position.y;
            void EndsFollow(string when)
            {
                var mesh = cord.sharedMesh;
                var vertices = mesh.vertices;
                float baseError = Vector3.Distance(cord.transform.TransformPoint(vertices[0]), handset.BasePort.position);
                float receiverError = Vector3.Distance(cord.transform.TransformPoint(vertices[vertices.Length - 1]), handset.ReceiverPort.position);
                Assert.That(baseError, Is.LessThan(.004f), when + " base=" + baseError);
                Assert.That(receiverError, Is.LessThan(.004f), when + " receiver=" + receiverError);
                Bounds grip = handset.Handset.GetComponent<Renderer>().bounds;
                grip.Expand(.03f);
                Assert.That(grip.SqrDistance(handset.ReceiverPort.position), Is.Zero, when);
                foreach (var vertex in vertices)
                    Assert.That(cord.transform.TransformPoint(vertex).y, Is.GreaterThanOrEqualTo(desk - .0005f), when);
            }
            EndsFollow("听筒在叉簧上时");
            yield return EnterPhone();
            float settleDeadline = Time.realtimeSinceStartup + 2f;
            while (!handset.Settled && Time.realtimeSinceStartup < settleDeadline) yield return null;
            yield return null;
            EndsFollow("听筒搁到桌上后");
            Assert.That(Vector3.Distance(seated, handset.ReceiverPort.position), Is.GreaterThan(.10f), "拿起听筒，出线点要跟着走");
        }

        [UnityTest]
        public IEnumerator OutsideRingCannotSelectAndLostCaptureCannotCommit()
        {
            yield return OpenWorkshop();
            yield return EnterPhone();
            var center = Phone.Wheel.position;
            var axis = Phone.Wheel.up;
            var hole = Phone.Holes[9].position - center;
            var radial = Vector3.ProjectOnPlane(hole, axis);
            Vector2 At(float degrees, float radiusScale = 1f) => View.WorldToScreenPoint(
                center + Quaternion.AngleAxis(degrees, axis) * radial * radiusScale);
            int digits = 0, pulses = 0;
            Phone.OnDigitCommitted += _ => digits++;
            Phone.OnPulse += () => pulses++;
            SetMouse(At(0, 2f), false); yield return null;
            SetMouse(At(0, 2f), true); yield return null;
            Assert.IsFalse(Phone.Dragging, "same angle outside finger-hole ring is not a hit");
            SetMouse(At(0), false); yield return null;
            SetMouse(At(0), true); yield return null;
            Assert.IsTrue(Phone.Dragging);
            SetMouse(At(15), true); yield return null;
            float before = Phone.DialAngle;
            SetMouse(At(30, 2f), true); yield return null;
            SetMouse(At(45, 2f), true); yield return null;
            Assert.AreEqual(before, Phone.DialAngle, .01f);
            Assert.IsFalse(Phone.PointerCaptured);
            SetMouse(At(45), true); yield return null;
            Assert.IsFalse(Phone.PointerCaptured, "cannot recapture a different angular position");
            SetMouse(At(45), false); yield return null;
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.AreEqual(0, digits + pulses);
            Assert.IsEmpty(Phone.Dialed);
        }

        [UnityTest]
        public IEnumerator FastSingleMoveDragStillReachesTheStop()
        {
            yield return OpenWorkshop();
            yield return EnterPhone();
            var badge=Phone.Wheel.Find("Printed centre card").GetComponent<MeshRenderer>();
            Assert.AreEqual("MVD/Nazar Enamel",badge.sharedMaterial.shader.name);
            Assert.IsTrue(badge.isVisible);
            const int digit = 1;
            var center = Phone.Wheel.position;
            var axis = Phone.Wheel.up;
            var hole = Vector3.ProjectOnPlane(Phone.Holes[digit].position - center, axis);
            var stop = Vector3.ProjectOnPlane(Phone.StopPoint - center, axis);
            float travel = Mathf.Repeat(Vector3.SignedAngle(hole, stop, axis), 360f);
            Vector2 At(float angle) => View.WorldToScreenPoint(center + Quaternion.AngleAxis(angle, axis) * hole);
            SetMouse(At(0f), false); yield return null;
            SetMouse(At(0f), true); yield return null;
            Assert.That(Phone.Dragging, Is.True);
            // 一帧内直接甩到挡片，不能被当成“指针跳变”丢掉。
            SetMouse(At(travel), true); yield return null;
            Assert.That(Phone.AtMechanicalStop, Is.True, "快速甩到挡片也应到位");
            Assert.That(Phone.DialAngle, Is.EqualTo(travel).Within(.5f));
            SetMouse(At(travel), false); yield return null;
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.That(Phone.Dialed, Is.EqualTo(digit.ToString()));
        }

        [UnityTest]
        public IEnumerator StopLatchesAndZeroEmitsTenPulsesOnlyAfterRelease()
        {
            yield return OpenWorkshop();
            yield return EnterPhone();
            var center = Phone.Wheel.position;
            var axis = Phone.Wheel.up;
            var offset = Vector3.ProjectOnPlane(Phone.Holes[0].position - center, axis);
            float travel = Mathf.Repeat(Vector3.SignedAngle(Vector3.ProjectOnPlane(offset, axis),
                Vector3.ProjectOnPlane(Phone.StopPoint - center, axis), axis), 360f);
            Vector2 At(float angle) => View.WorldToScreenPoint(center + Quaternion.AngleAxis(angle, axis) * offset);
            int stops = 0, digits = 0, pulses = 0;
            Phone.OnStopReached += () => stops++;
            Phone.OnDigitCommitted += _ => digits++;
            Phone.OnPulse += () => pulses++;
            SetMouse(At(0), false); yield return null;
            SetMouse(At(0), true); yield return null;
            Assert.AreEqual(0, Phone.CapturedDigit);
            var secondary=InputSystem.AddDevice<Mouse>();
            try
            {
                InputSystem.QueueStateEvent(secondary,new MouseState { position=At(90) });
                yield return null;
                Assert.AreEqual(0,Phone.CapturedDigit);
            }
            finally { InputSystem.RemoveDevice(secondary); }
            int steps = Mathf.CeilToInt(travel / 10f);
            for (int i = 1; i <= steps; i++)
            {
                SetMouse(At(travel * i / steps), true); yield return null;
            }
            Assert.IsTrue(Phone.AtMechanicalStop);
            Capture(View, "05-dial-at-stop.png");
            SetMouse(At(travel - 6f), true); yield return null;
            Assert.AreEqual(travel, Phone.DialAngle, .25f);
            Assert.AreEqual(1, stops);
            Assert.AreEqual(0, digits + pulses);
            SetMouse(At(travel - 6f), false); yield return null;
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.AreEqual(10, pulses);
            Assert.AreEqual(1, digits);
            Assert.AreEqual("0", Phone.Dialed);
        }

        IEnumerator OpenWorkshop()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Workshop, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            workshop = Object.FindAnyObjectByType<RotaryPhoneExample>();
            Assert.That(workshop, Is.Not.Null);
            yield return Tap(Key.E);
            Assert.That(workshop.Game.Mode, Is.EqualTo(GameplayMode.Explore));
        }

        void Aim(Vector3 target)
        {
            var player = workshop.Game.Player;
            Vector3 z = target + Vector3.back * (target.y > 1 ? 1.05f : .48f);
            player.Place(new Vector3(z.x, 0, z.z), 0);
            Vector3 eye = player.transform.position + Vector3.up * player.EyeHeight;
            float pitch = Mathf.Atan2(eye.y - target.y, target.z - eye.z) * Mathf.Rad2Deg;
            player.RestoreLook(pitch);
            Physics.SyncTransforms();
        }

        IEnumerator EnterPhone()
        {
            Aim(Phone.GetComponent<BoxCollider>().bounds.center);
            yield return Tap(Key.E);
            Assert.That(Phone.Active, Is.True);
            float deadline=Time.realtimeSinceStartup+3f;
            while(!(Phone.Framed && Phone.Handset.Lifted && Phone.Handset.Settled) && Time.realtimeSinceStartup<deadline)
                yield return null;
            Assert.That(Phone.Framed && Phone.Handset.Lifted && Phone.Handset.Settled, Is.True);
        }

        IEnumerator RestartAttempt()
        {
            Assert.That(Phone.Dialed, Is.Empty);
            yield return Tap(Key.R);
            Assert.That(Phone.State, Is.EqualTo(RotaryPhone.LineState.OnHook));
            yield return Wait(.31f);
            Capture(View, "06-hung-up.png");
            yield return Tap(Key.R);
            yield return Wait(.34f);
        }

        IEnumerator Dial(string number, bool capture = false)
        {
            for (int i = 0; i < number.Length; i++)
            {
                yield return Turn(number[i] - '0', capture: capture && i == 0);
                yield return WaitForState(i == number.Length - 1
                    ? RotaryPhone.LineState.Connecting : RotaryPhone.LineState.Ready);
            }
        }

        IEnumerator WaitForState(RotaryPhone.LineState state)
        {
            float deadline = Time.realtimeSinceStartup + 2.7f;
            while (Phone.State != state && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Phone.State, Is.EqualTo(state));
            yield return null;
        }

        IEnumerator Turn(int digit, float fraction = 1, bool withCenterGap = false,
            bool holdDuringReturn = false, bool capture = false)
        {
            var center = Phone.Wheel.position;
            var axis = Phone.Wheel.up;
            var current = Vector3.ProjectOnPlane(Phone.Holes[digit].position - center, axis);
            var stop = Vector3.ProjectOnPlane(Phone.StopPoint - center, axis);
            // 行程按模型自己的锚点量：孔心顺时针（从玩家一侧看）转到挡片接触点。
            float total = Mathf.Repeat(Vector3.SignedAngle(current, stop, axis), 360) * fraction;
            Vector2 StartAt() => View.WorldToScreenPoint(center + current);
            SetMouse(StartAt(), false);
            yield return null;
            SetMouse(StartAt(), true);
            yield return null;
            Assert.That(Phone.Dragging, Is.True, $"孔位 {digit} 必须能用实际镜头射线选中");
            if (withCenterGap)
            {
                SetMouse(View.WorldToScreenPoint(center), true);
                yield return null;
                SetMouse(StartAt(), true);
                yield return null;
            }
            int steps = Mathf.CeilToInt(total / 15);
            for (int i = 1; i <= steps; i++)
            {
                var moved = Quaternion.AngleAxis(total * i / steps, axis) * current;
                SetMouse(View.WorldToScreenPoint(center + moved), true);
                yield return null;
            }
            if (capture) Capture(View, "03-stop.png");
            SetMouse(View.WorldToScreenPoint(center + Quaternion.AngleAxis(total, axis) * current), false);
            yield return null;
            if (capture)
            {
                yield return Wait(.15f);
                Capture(View, "04-return.png");
            }
            if (!holdDuringReturn) yield break;
            SetMouse(StartAt(), true);
            yield return WaitForState(RotaryPhone.LineState.Ready);
            Assert.That(Phone.Dragging, Is.False);
            SetMouse(StartAt(), false);
            yield return null;
        }

        static IEnumerator Wait(float duration)
        {
            float deadline = Time.realtimeSinceStartup + duration;
            while (Time.realtimeSinceStartup < deadline) yield return null;
        }

        static void CaptureDetails(Camera view, RotaryPhone phone)
        {
            Vector3 previousPosition = view.transform.position;
            Quaternion previousRotation = view.transform.rotation;
            float previousFov = view.fieldOfView;
            Vector3 center = phone.Wheel.position;
            Vector3 front = Vector3.ProjectOnPlane(phone.Wheel.up, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, front);
            try
            {
                view.transform.position = center + front * .37f + right * .43f + Vector3.up * .30f;
                view.transform.LookAt(center);
                Capture(view, "Phone-side.png");
                view.transform.position = center + phone.Wheel.up * .235f + front * .08f;
                view.transform.LookAt(center);
                view.fieldOfView = 35;
                Capture(view, "Phone-nameplate.png");
                Vector3 port = phone.Handset.BasePort.position;
                Vector3 receiver = phone.Handset.ReceiverPort.position;
                Vector3 focus = (port + receiver) * .5f;
                view.transform.position = focus + front * .32f + Vector3.up * .24f;
                view.transform.LookAt(focus);
                Capture(view, "Phone-cord.png");
            }
            finally
            {
                view.transform.SetPositionAndRotation(previousPosition, previousRotation);
                view.fieldOfView = previousFov;
            }
        }

        IEnumerator Tap(Key key)
        {
            QueueKeys(key);
            yield return null;
            QueueKeys();
            yield return null;
        }

        void QueueKeys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        void SetMouse(Vector2 position, bool held)
        {
            var input = new MouseState { position = position };
            InputSystem.QueueStateEvent(mouse, held ? input.WithButton(MouseButton.Left) : input);
        }

        internal static void Capture(Camera view, string file, int width = 1920, int height = 1080)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/RotaryV2"));
            Directory.CreateDirectory(folder);
            var target = RenderTexture.GetTemporary(width, height, 24);
            var prior = view.targetTexture;
            var active = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                view.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = prior;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }
    }
}
#endif
