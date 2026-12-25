using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>巨钟本体的表现。日期、正式时间和何时报时由场景装配者持有。</summary>
    public sealed class TownClockLandmark : MonoBehaviour
    {
        public Transform HourHand, MinuteHand, DriveWheel, Pinion, Pendulum, Hammer, ServiceHatch;
        public Transform EscapementWheel, EscapementFork, WindingDrum, DistributionShaft, StrikeFly;
        public Transform[] AuxiliaryHourHands = Array.Empty<Transform>();
        public Transform[] AuxiliaryMinuteHands = Array.Empty<Transform>();
        public Transform PanelAnchor, PlayerStand, PanelView;
        public AudioSource Mechanism, Bell;
        public bool Running { get; private set; } = true;
        public int DisplayMinutes { get; private set; } = 480;
        public int StrikesRemaining { get; private set; }

        float phase, alive, secondsToStrike, hammerTime, flyAngle;
        Joint hour, minute, drive, pinion, pendulum, hammer, hatch;
        Joint escapement, fork, drum, distribution, fly;
        Joint[] auxiliaryHours = Array.Empty<Joint>(), auxiliaryMinutes = Array.Empty<Joint>();

        readonly struct Joint
        {
            readonly Transform part;
            readonly Quaternion rest;
            readonly Vector3 axis;

            internal Joint(Transform part, Vector3 worldAxis)
            {
                this.part = part;
                rest = part != null ? part.localRotation : Quaternion.identity;
                axis = part != null ? part.InverseTransformDirection(worldAxis) : Vector3.forward;
            }

            /// <summary>缺零件时静默跳过：装配层可能把整组机芯换成简化版，不能因此每帧抛 NRE。</summary>
            internal void Set(float degrees)
            {
                if (part == null) return;
                part.localRotation = rest * Quaternion.AngleAxis(degrees, axis);
            }
        }

        void Awake()
        {
            hour = new Joint(HourHand, transform.forward);
            minute = new Joint(MinuteHand, transform.forward);
            auxiliaryHours = Array.ConvertAll(AuxiliaryHourHands, DialJoint);
            auxiliaryMinutes = Array.ConvertAll(AuxiliaryMinuteHands, DialJoint);
            drive = new Joint(DriveWheel, transform.forward);
            pinion = new Joint(Pinion, transform.forward);
            pendulum = new Joint(Pendulum, transform.forward);
            hammer = new Joint(Hammer, transform.forward);
            hatch = new Joint(ServiceHatch, transform.up);
            escapement = new Joint(EscapementWheel, transform.forward);
            fork = new Joint(EscapementFork, transform.forward);
            drum = new Joint(WindingDrum, transform.forward);
            distribution = new Joint(DistributionShaft, transform.up);
            fly = new Joint(StrikeFly, transform.forward);
            SetDialTime(8, 0);
        }

        void OnEnable()
        {
            if (Running && Mechanism != null) Mechanism.Play();
        }

        void OnDisable() => Silence();

        public void SetDialTime(int hourOfDay, int minutes)
        {
            DisplayMinutes = ((hourOfDay % 12 * 60 + minutes % 720) % 720 + 720) % 720;
            float hourAngle = -DisplayMinutes * .5f;
            float minuteAngle = -(DisplayMinutes % 60) * 6f;
            hour.Set(hourAngle);
            minute.Set(minuteAngle);
            foreach (var hand in auxiliaryHours) hand.Set(hourAngle);
            foreach (var hand in auxiliaryMinutes) hand.Set(minuteAngle);
        }

        Joint DialJoint(Transform part)
        {
            // 各钟面都沿自己的朝内轴旋转，外侧看过去方向一致。
            Vector3 inward = part != null
                ? Vector3.ProjectOnPlane(transform.position - part.position, transform.up).normalized
                : transform.forward;
            return new Joint(part, inward);
        }

        public void SetRunning(bool running)
        {
            if (Running == running) return;
            Running = running;
            if (!running)
            {
                Silence();
                return;
            }
            if (isActiveAndEnabled && Mechanism != null) Mechanism.Play();
        }

        public void SetHatchOpen(bool open) => hatch.Set(open ? 0 : -90);

        /// <summary>本次报时由调用方显式发出。恢复时间和运行状态不会重放钟声。</summary>
        public void StrikeThree()
        {
            if (!Running || !isActiveAndEnabled || StrikesRemaining != 0 || secondsToStrike > 0) return;
            StrikesRemaining = 3;
            Strike();
        }

        void Update()
        {
            if (!Running) return;
            var dt = Time.deltaTime;
            phase = Mathf.Repeat(phase + dt, 30);
            alive += dt;
            drive.Set(phase * 12);
            pinion.Set(-phase * 24);
            pendulum.Set(Mathf.Sin(phase * Mathf.PI) * 8);
            hammerTime = Mathf.Max(0, hammerTime - dt);
            hammer.Set(-Mathf.Sin(hammerTime / .28f * Mathf.PI) * 21);
            escapement.Set(phase * 12);
            fork.Set(Mathf.Sin(phase * Mathf.PI) * 4.5f);
            drum.Set(Mathf.Repeat(alive * 3f, 360f));
            distribution.Set(Mathf.Repeat(alive * .6f, 360f));
            if (hammerTime > 0) flyAngle = Mathf.Repeat(flyAngle + dt * 900, 360);
            fly.Set(flyAngle);
            secondsToStrike = Mathf.Max(0, secondsToStrike - dt);
            if (StrikesRemaining > 0 && secondsToStrike == 0) Strike();
        }

        void Strike()
        {
            StrikesRemaining--;
            secondsToStrike = 1.65f;
            hammerTime = .28f;
            if (Bell != null && Bell.clip != null) Bell.PlayOneShot(Bell.clip);
        }

        void Silence()
        {
            StrikesRemaining = 0;
            secondsToStrike = 0;
            hammerTime = 0;
            flyAngle = 0;
            hammer.Set(0);
            fly.Set(0);
            if (Mechanism != null) Mechanism.Stop();
            if (Bell != null) Bell.Stop();
        }
    }
}
