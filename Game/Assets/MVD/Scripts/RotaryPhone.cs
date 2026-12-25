using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class RotaryPhone : MonoBehaviour, IInteractable
    {
        public enum LineState { OnHook, Ready, Dragging, Returning, Connecting, Connected, Busy }

        public Transform Wheel, FingerStop, CloseView;
        /// <summary>挡片接触点：指孔拨到限位时孔心所在的位置，挂在固定盘面上、不随拨盘转。由编辑器从挡片网格量进 Prefab。</summary>
        public Transform FingerStopContact;
        public Transform[] Holes;
        public RotaryHandset Handset;
        public RotaryPhoneData Data;
        public AudioSource Speaker, Receiver;
        public AudioClip MechanicalTick, Ratchet, StopClick, HomeClick, Lift, Seat, ReadyTone, BusyTone, Ring;
        public bool HandleEscape = true;
        [Min(0)] public float ViewBlend = .48f;
        [Range(20, 85)] public float ViewFov = 42f;
        [Range(.5f, 2f)] public float StopTolerance = 1.6f;
        [Min(1)] public float PulsesPerSecond = 10f;
        [Min(0)] public float ConnectDelay = .78f;
        public bool ReducedMotion;
        public Func<bool> CanConnect { get; set; }

        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnConnected = new UnityEvent();
        public UnityEvent OnExited = new UnityEvent();
        public event Action<int> OnDigitCommitted;
        public event Action OnPulse;
        public event Action OnStopReached;

        public string Prompt => "使用电话";
        /// <summary>指孔拨到限位时孔心所在的位置（世界坐标，落在盘面上）。</summary>
        public Vector3 StopPoint => Wheel.position + Radial(FingerStopContact.position);
        public bool Active => view;
        public bool Returning => State == LineState.Returning;
        public bool Dragging => State == LineState.Dragging;
        public bool Solved { get; private set; }
        public LineState State { get; private set; }
        public string Number { get; private set; }
        public string Dialed { get; private set; } = "";
        // Compatibility API for existing UI. A mechanical dial cannot erase a transmitted digit.
        public bool CanEraseDigit => false;
        public int CapturedDigit => Dragging ? finger : -1;
        public float DialAngle => angle;
        public float DialLimit => Dragging ? limit : 0f;
        public bool AtMechanicalStop => Dragging && stopReached;
        public bool PointerCaptured => Dragging && !pointerLost;
        public Vector3 CapturedHoleWorld => CapturedDigit >= 0 ? Holes[CapturedDigit].position : Wheel.position;
        public string Feedback { get; private set; } = "";
        public bool Framed => blendTime >= blendDuration;
        public string Controls => !Framed || exiting ? "" : State == LineState.OnHook
            ? "R 拿起听筒  ·  Esc 返回"
            : "R 挂机  ·  Esc 返回";

        Camera view;
        Vector3 startPosition, cameraLocalPosition;
        Quaternion startRotation, cameraLocalRotation, rest, fixedPlane;
        float pickRadius = .014f;
        // World-space tolerance, derived from measured finger-hole spacing.
        const float DragBandMultiplier = 2.9f;
        const float RecaptureMultiplier = 1.45f;
        const float MaxPointerStep = 170f;
        float startFov, exitFov, blendTime, blendDuration;
        int finger = -1, pending = -1, pulses, pulseIndex;
        Mouse capturedMouse;
        float angle, limit, elapsed, lastPointer, ratchetAngle, returnSpeed;
        /// <summary>每个指孔从静止拨到挡片要转的角度（度），按指孔和挡片接触点的实际朝向量出来。</summary>
        readonly float[] travel = new float[10];
        AudioSource[] pulseVoices;
        bool armed, pointerLost, stopReached, seatPending;
        bool exiting, entering;

        void Awake()
        {
            if (!Wheel || !FingerStopContact || !FingerStop || Holes?.Length != 10 || Array.Exists(Holes, hole => !hole) ||
                !CloseView || !Speaker || !Receiver || !MechanicalTick || !Data || !Handset)
                throw new InvalidOperationException("旋转电话缺少拨盘、挡片、镜头、听筒、音频或谜题数据。");
            Number = Data.DialNumber();
            rest = Wheel.localRotation;
            MeasureDial();
            // 将孔沿计入命中区，相邻两孔之间仍留有空隙。
            float neighbour = float.MaxValue;
            for (int i = 0; i < 10; i++)
            for (int j = i + 1; j < 10; j++)
                neighbour = Mathf.Min(neighbour, Vector3.Distance(Radial(Holes[i].position), Radial(Holes[j].position)));
            pickRadius = neighbour * .49f;
            pulseVoices = new AudioSource[10];
            for (int i = 0; i < pulseVoices.Length; i++)
            {
                var voice = new GameObject("Return pulse").AddComponent<AudioSource>();
                voice.transform.SetParent(Speaker.transform, false);
                voice.playOnAwake = false;
                voice.outputAudioMixerGroup = Speaker.outputAudioMixerGroup;
                voice.spatialBlend = Speaker.spatialBlend;
                voice.minDistance = Speaker.minDistance;
                voice.maxDistance = Speaker.maxDistance;
                voice.clip = MechanicalTick;
                voice.volume = .42f;
                pulseVoices[i] = voice;
            }
        }

        public void Interact() => OnUse.Invoke();

        public bool Enter(Camera playerView)
        {
            if (!isActiveAndEnabled || !playerView || Active) return false;
            view = playerView;
            startPosition = view.transform.position;
            startRotation = view.transform.rotation;
            cameraLocalPosition = view.transform.localPosition;
            cameraLocalRotation = view.transform.localRotation;
            startFov = view.fieldOfView;
            blendTime = 0;
            blendDuration = ReducedMotion ? 0 : ViewBlend;
            MeasureDial();
            entering = true;
            exiting = false;
            Feedback = Solved ? "线路已接通" : "";
            if (Framed) AdvanceView(0);
            return true;
        }

        public void RestoreSolved(bool solved)
        {
            Leave();
            Solved = solved;
            Dialed = "";
            Feedback = solved ? "线路已接通" : "";
        }

        public void Leave()
        {
            if (ReferenceEquals(view, null)) return;
            if (view)
            {
                view.transform.SetLocalPositionAndRotation(cameraLocalPosition, cameraLocalRotation);
                view.fieldOfView = startFov;
            }
            view = null;
            entering = exiting = false;
            HangUp(false);
            OnExited.Invoke();
        }

        public string DisplayStatus => Feedback;

        public void EraseLastDigit()
        {
            if (!CanEraseDigit) return;
            Dialed = Dialed.Substring(0, Dialed.Length - 1);
            Feedback = "";
        }

        public void RequestExit()
        {
            if (!Active || exiting) return;
            if (ReducedMotion || ViewBlend <= 0)
            {
                Leave();
                return;
            }
            HangUp(true);
            entering = false;
            exiting = true;
            blendTime = 0;
            blendDuration = ViewBlend * .8f;
            startPosition = view.transform.localPosition;
            startRotation = view.transform.localRotation;
            exitFov = view.fieldOfView;
        }

        void Update()
        {
            if (!Active) return;
            if (!AlphaInputCoordinator.InputAllowed(this))
            {
                // A hidden layer must never complete a held gesture on resume.
                armed = false;
                if (Dragging) BeginReturn(false);
                return;
            }
            var keyboard = Keyboard.current;
            if (!AlphaInputCoordinator.OverlayActive && HandleEscape && keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                RequestExit();
                return;
            }
            if (seatPending && Handset.Settled)
            {
                seatPending = false;
                Speaker.PlayOneShot(Seat);
            }
            if (exiting) { AdvanceExit(Time.unscaledDeltaTime); return; }
            if (!Framed)
            {
                AdvanceView(Time.unscaledDeltaTime);
                return;
            }
            if (entering)
            {
                entering = false;
                TakeReceiver();
                return;
            }
            if (keyboard?.rKey.wasPressedThisFrame == true)
            {
                if (State != LineState.OnHook) HangUp(true);
                else if (Handset.Settled) TakeReceiver();
                return;
            }
            if (Returning) { AdvanceReturn(Time.unscaledDeltaTime); return; }
            if (State == LineState.Connecting) { AdvanceConnection(); return; }
            if (State != LineState.Ready && !Dragging) return;
            if (!Handset.Settled) return;

            var mouse = Dragging ? capturedMouse : Mouse.current;
            if (mouse == null || !mouse.added || !mouse.enabled)
            {
                if (Dragging) BeginReturn(false);
                return;
            }
            Vector2 screen = mouse.position.ReadValue();
            if (!mouse.leftButton.isPressed)
            {
                if (Dragging)
                {
                    if (!stopReached && !pointerLost && TryHolePlane(screen, finger, out var releasePoint))
                        MoveFinger(releasePoint);
                    BeginReturn(stopReached);
                }
                else armed = true;
                return;
            }
            if (!armed) return;
            if (!Dragging)
            {
                if (mouse.leftButton.wasPressedThisFrame) PickHole(mouse,screen);
                return;
            }
            if (!TryHolePlane(screen, finger, out Vector3 point))
            {
                pointerLost = true;
                return;
            }
            MoveFinger(point);
        }

        void AdvanceView(float delta)
        {
            blendTime = Mathf.Min(blendTime + delta, blendDuration);
            float t = blendDuration <= 0 ? 1 : Mathf.SmoothStep(0, 1, blendTime / blendDuration);
            Vector3 position = Vector3.Lerp(startPosition, CloseView.position, t);
            // 探索机位可能从桌侧进入，避免过渡路径切进桌面和机身。
            if (t < 1) position.y = Mathf.Max(position.y, CloseView.position.y + .08f * Mathf.Sin(t * Mathf.PI));
            view.transform.SetPositionAndRotation(position, Quaternion.Slerp(startRotation, CloseView.rotation, t));
            view.fieldOfView = Mathf.Lerp(startFov, ViewFov, t);
        }

        void AdvanceExit(float delta)
        {
            blendTime = Mathf.Min(blendTime + delta, blendDuration);
            float t = Mathf.SmoothStep(0, 1, blendTime / blendDuration);
            view.transform.SetLocalPositionAndRotation(Vector3.Lerp(startPosition, cameraLocalPosition, t),
                Quaternion.Slerp(startRotation, cameraLocalRotation, t));
            view.fieldOfView = Mathf.Lerp(exitFov, startFov, t);
            if (Framed) Leave();
        }

        void TakeReceiver()
        {
            State = Solved ? LineState.Connected : LineState.Ready;
            Handset.SetLifted(true, ReducedMotion);
            Speaker.PlayOneShot(Lift);
            if (!Solved) Receiver.PlayOneShot(ReadyTone, .44f);
            Feedback = Solved ? "线路已接通" : "";
        }

        void HangUp(bool play)
        {
            armed = false;
            finger = pending = -1;
            capturedMouse = null;
            angle = 0;
            pointerLost = stopReached = false;
            Wheel.localRotation = rest;
            State = LineState.OnHook;
            Handset.SetLifted(false, !play || ReducedMotion);
            Dialed = "";
            Feedback = "";
            Speaker.Stop();
            Receiver.Stop();
            foreach (var voice in pulseVoices) voice.Stop();
            seatPending = play;
        }

        /// <summary>Pick a real finger-hole disk at its actual plane height.</summary>
        void PickHole(Mouse mouse, Vector2 screen)
        {
            finger = -1;
            Vector3 selectedPoint = default;
            float closest = float.MaxValue;
            // Intersect the actual height of each finger-hole, then test its two-dimensional disk.
            // This is not a broad angular sector; points outside the hole cannot select it.
            for (int digit = 0; digit < Holes.Length; digit++)
            {
                if (!TryHolePlane(screen, digit, out Vector3 point)) continue;
                float distance = Vector3.Distance(point, Radial(Holes[digit].position));
                if (distance > pickRadius || distance >= closest) continue;
                closest = distance;
                finger = digit;
                selectedPoint = point;
            }
            if (finger < 0) return;
            capturedMouse = mouse;
            Receiver.Stop();
            State = LineState.Dragging;
            Feedback = "";
            lastPointer = PointerAngle(selectedPoint);
            limit = travel[finger];
            ratchetAngle = angle;
            stopReached = pointerLost = false;
        }

        bool TryHolePlane(Vector2 screen, int digit, out Vector3 point)
        {
            point = default;
            if (!view || !view.pixelRect.Contains(screen) || digit < 0 || digit >= Holes.Length) return false;
            var holePlane = new Plane(Wheel.up, Holes[digit].position);
            var ray = view.ScreenPointToRay(screen);
            if (!holePlane.Raycast(ray, out float depth) || depth <= 0f) return false;
            point = Radial(ray.GetPoint(depth));
            return true;
        }

        void MoveFinger(Vector3 point)
        {
            if (stopReached) return;
            float pointer = PointerAngle(point);
            float delta = Mathf.DeltaAngle(lastPointer, pointer);
            if (Mathf.Abs(delta) > MaxPointerStep)
            {
                // A single frame spike (window refocus, capture pop) must not teleport the dial.
                lastPointer = pointer;
                return;
            }
            float ring = Radial(Holes[finger].position).magnitude;
            bool inBand = Mathf.Abs(point.magnitude - ring) <= pickRadius * DragBandMultiplier;
            if (!inBand)
            {
                // 远离拨盘时暂停，回到原指孔再继续。
                pointerLost = true;
                lastPointer = pointer;
                return;
            }
            if (pointerLost)
            {
                // 只允许回到仍然被捕获的那枚孔附近再续拖；不能靠换角位越过行程。
                if (Vector3.Distance(point, Radial(Holes[finger].position)) > pickRadius * RecaptureMultiplier) return;
                pointerLost = false;
                lastPointer = pointer;
                return;
            }
            lastPointer = pointer;
            SetAngle(Mathf.Clamp(angle + delta, 0f, limit));
            if (angle >= limit - StopTolerance)
            {
                SetAngle(limit);
                SignalStop();
            }
            if (Mathf.Abs(angle - ratchetAngle) < 8f) return;
            ratchetAngle = angle;
            Speaker.PlayOneShot(Ratchet, .23f);
        }

        void SignalStop()
        {
            if (stopReached) return;
            stopReached = true;
            Speaker.PlayOneShot(StopClick, .8f);
            OnStopReached?.Invoke();
        }

        Vector3 Radial(Vector3 point) => Vector3.ProjectOnPlane(point - Wheel.position, Wheel.up);

        /// <summary>
        /// 盘面基准和行程都按实例当前的姿态量。正式图里的住宅在运行时才转到自己的朝向，Awake 时量到的
        /// 世界朝向到进入交互时已经不对：挡片会被算到盘上别的位置，拨盘还会转成逆时针。所以进入交互时再量一次。
        /// 正方向固定为从玩家一侧看顺时针，行程是孔心到接触点的带符号角差，规范到 [0, 360)。
        /// </summary>
        void MeasureDial()
        {
            fixedPlane = Wheel.parent.rotation * rest;
            Vector3 contact = Radial(FingerStopContact.position);
            for (int digit = 0; digit < 10; digit++)
                travel[digit] = Mathf.Repeat(Vector3.SignedAngle(Radial(Holes[digit].position), contact, Wheel.up), 360f);
            // 回程匀速：每转回一个孔距打一个脉冲，所以速度就是孔距乘每秒脉冲数。
            float step = (travel[9] - travel[1]) / 8f;
            if (step <= 0f || PulsesPerSecond <= 0f || travel[1] <= StopTolerance || travel[0] <= travel[9])
                throw new InvalidOperationException("Invalid rotary dial travel or pulse speed; inspect the baked anchors.");
            for (int digit = 2; digit <= 9; digit++)
                if (travel[digit] <= travel[digit - 1])
                    throw new InvalidOperationException("Rotary dial hole order is not clockwise.");
            returnSpeed = step * PulsesPerSecond;
        }

        float PointerAngle(Vector3 point)
        {
            // 指针角在固定盘面测量，不能把拨盘自身的转动算进下一帧拖动。
            Vector3 local = Quaternion.Inverse(fixedPlane) * point;
            return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        }

        void SetAngle(float value)
        {
            angle = value;
            Wheel.localRotation = rest * Quaternion.AngleAxis(value, Vector3.up);
        }

        void BeginReturn(bool valid)
        {
            pending = valid ? finger : -1;
            capturedMouse = null;
            finger = -1;
            armed = false;
            State = LineState.Returning;
            pulseIndex = 0;
            pulses = pending < 0 ? 0 : pending == 0 ? 10 : pending;
        }

        /// <summary>第 n 个脉冲的角度门限：回程里第 n 个经过挡片的指孔（先是被拨的那个孔，然后 9、8…），它原来的行程。</summary>
        float PulseAngle(int pulse) => travel[((pending - pulse) % 10 + 10) % 10];

        /// <summary>
        /// 回程是匀速的。拨盘每转回一个孔距打一个脉冲（0 号孔要越过全部十个孔，所以是 10 个）：
        /// 计数只看角度越过了哪道门限，一帧越过几道就记几个，帧率再低也不会漏，也不依赖声音播没播出来。
        /// </summary>
        void AdvanceReturn(float delta)
        {
            SetAngle(Mathf.MoveTowards(angle, 0f, returnSpeed * delta));
            while (pulseIndex < pulses && angle <= PulseAngle(pulseIndex))
            {
                pulseVoices[pulseIndex++].Play();
                OnPulse?.Invoke();
            }
            if (angle > 0f) return;
            SetAngle(0);
            Speaker.PlayOneShot(HomeClick, .54f);
            State = LineState.Ready;
            int digit = pending;
            pending = -1;
            if (digit < 0) return;
            Dialed += digit.ToString(CultureInfo.InvariantCulture);
            if (Dialed.Length == Number.Length)
            {
                State = LineState.Connecting;
                Feedback = "正在接线…";
                elapsed = 0;
            }
            OnDigitCommitted?.Invoke(digit);
        }

        void AdvanceConnection()
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < ConnectDelay) return;
            bool lineAvailable = CanConnect?.Invoke() == true;
            if (!lineAvailable || Dialed != Number)
            {
                Dialed = "";
                State = LineState.Busy;
                Feedback = lineAvailable ? "号码未接通" : "镇中心暂时无法接通";
                Receiver.PlayOneShot(BusyTone, .68f);
                return;
            }
            Solved = true;
            State = LineState.Connected;
            Feedback = "线路已接通";
            Receiver.PlayOneShot(Ring, .67f);
            OnConnected.Invoke();
        }

        void OnApplicationFocus(bool focused) { if (!focused) Leave(); }
        void OnApplicationPause(bool paused) { if (paused) Leave(); }
        void OnDisable() => Leave();
    }
}
