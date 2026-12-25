using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Audio;

[assembly: InternalsVisibleTo("Group9.MVD.PlayTests")]

namespace Group9.MVD
{
    public sealed class UprightPiano : MonoBehaviour
    {
        public const int FirstNote = 21;
        public const int KeyCount = 88;
        public enum InputSource { Keyboard = 1, Pointer = 2 }
        const int AutomaticSource = 4;
        const int AccompanimentSource = 8;
        const int ManualSources = (int)(InputSource.Keyboard | InputSource.Pointer);

        [Serializable]
        public struct Sample
        {
            public int Midi;
            public AudioClip Clip;
        }

        [SerializeField] Transform[] keys;
        [SerializeField] BoxCollider[] hitboxes;
        [SerializeField] Transform soundOrigin;
        [SerializeField] Transform bench;
        [SerializeField] Sample[] samples;
        [SerializeField] AudioMixerGroup musicGroup;

        readonly int[] held = new int[KeyCount];
        readonly double[] automaticRelease = new double[KeyCount];
        readonly Quaternion[] rest = new Quaternion[KeyCount];
        readonly Quaternion[] down = new Quaternion[KeyCount];
        readonly Voice[] voices = new Voice[32];
        bool sustain;
        int nextCue;
        double startDsp;
        bool automatic;
        bool ready;

        sealed class Voice
        {
            public AudioSource Source;
            public int Midi = -1;
            public double Started;
            public bool Releasing;
            public double ReservedUntil;
        }

        // 为酒馆样板写的短句。伴奏留空，让最后一组音自然收尾。
        static readonly (float At, float Duration, int Midi, float Velocity)[] Cues =
        {
            (0f, 1.38f, 45, .47f), (0f, .69f, 64, .67f), (.72f, .58f, 67, .62f),
            (1.43f, 1.12f, 69, .67f), (1.43f, 1.15f, 48, .49f), (2.63f, .44f, 72, .56f),
            (3.15f, 1.20f, 43, .50f), (3.15f, .74f, 71, .59f), (3.93f, .54f, 67, .52f),
            (4.48f, .91f, 64, .59f), (4.48f, 1.03f, 41, .48f), (5.89f, 1.70f, 45, .43f),
            (5.89f, 1.72f, 60, .50f), (6.25f, 1.43f, 64, .46f), (6.64f, 1.48f, 69, .43f)
        };

        public bool IsReady => ready && isActiveAndEnabled;
        public bool IsAutomatic => automatic;
        public bool IsSustained => sustain;
        public event Action<int, double> ManualNotePressed;
        public Transform Key(int midi) => keys[KeyIndex(midi)];
        public bool IsPressed(int midi) => held[KeyIndex(midi)] != 0;
        public int SoundingVoices
        {
            get
            {
                int count = 0;
                foreach (var voice in voices)
                    if (voice != null && voice.Source && voice.Source.isPlaying) count++;
                return count;
            }
        }

        public void Configure(Transform[] keyTransforms, BoxCollider[] colliders, Transform audioAnchor,
            Transform benchAnchor, Sample[] recordings, AudioMixerGroup output = null)
        {
            keys = keyTransforms;
            hitboxes = colliders;
            soundOrigin = audioAnchor;
            bench = benchAnchor;
            samples = recordings;
            musicGroup = output;
        }

        void Awake()
        {
            ValidateBindings();
            float forward = Mathf.Sign(transform.InverseTransformPoint(bench.position).z);
            for (int i = 0; i < keys.Length; i++)
            {
                var key = keys[i];
                rest[i] = key.localRotation;
                var axis = key.InverseTransformDirection(transform.right);
                int pitch = (i + FirstNote) % 12;
                float throwAngle = pitch is 1 or 3 or 6 or 8 or 10 ? 2.55f : 1.75f;
                down[i] = rest[i] * Quaternion.AngleAxis(forward * throwAngle, axis);
            }
            for (int i = 0; i < voices.Length; i++)
            {
                var source = soundOrigin.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.outputAudioMixerGroup = musicGroup;
                source.spatialBlend = .90f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.25f;
                source.maxDistance = 14f;
                source.dopplerLevel = 0;
                voices[i] = new Voice { Source = source };
            }
            ready = true;
        }

        void ValidateBindings()
        {
            if (keys?.Length != KeyCount || hitboxes?.Length != KeyCount || samples == null || samples.Length == 0 ||
                !soundOrigin || !bench || !soundOrigin.IsChildOf(transform) || !bench.IsChildOf(transform))
                throw new InvalidOperationException("立式琴需要 88 组键与碰撞器、琴音采样，以及琴体下的琴凳和音源锚点。");
            for (int i = 0; i < KeyCount; i++)
            {
                if (!keys[i] || !hitboxes[i] || hitboxes[i].transform != keys[i] ||
                    !keys[i].IsChildOf(transform) || keys[i].name != $"Key_{i + FirstNote:000}")
                    throw new InvalidOperationException($"琴键 Key_{i + FirstNote:000} 或其碰撞器绑定错误。");
            }
            var recordedNotes = new HashSet<int>();
            foreach (var sample in samples)
                if (!sample.Clip || sample.Midi < FirstNote || sample.Midi >= FirstNote + KeyCount ||
                    !recordedNotes.Add(sample.Midi))
                    throw new InvalidOperationException($"MIDI {sample.Midi} 的录音缺失、重复或超出琴域。");
        }

        /// <summary>在调用方拥有演奏相机和输入时，检查射线命中的琴键。场景遮挡由调用方检查。</summary>
        public bool TryHit(Ray ray, out int midi) => TryHit(ray, out midi, out _);

        /// <summary>同 TryHit，并返回最近琴键命中距离，供调用方与场景遮挡比较。</summary>
        public bool TryHit(Ray ray, out int midi, out float distance)
        {
            midi = -1;
            distance = float.MaxValue;
            if (!IsReady) return false;
            float closest = 3.25f;
            for (int i = 0; i < hitboxes.Length; i++)
            {
                if (!hitboxes[i] || !hitboxes[i].Raycast(ray, out RaycastHit hit, closest)) continue;
                closest = hit.distance;
                midi = FirstNote + i;
                distance = hit.distance;
            }
            return midi >= 0;
        }

        /// <summary>这个碰撞体是不是 88 个琴键的选择代理（不当作场景遮挡）。</summary>
        public bool IsKeyCollider(Collider collider)
        {
            if (!collider || hitboxes == null) return false;
            foreach (var hitbox in hitboxes)
                if (hitbox == collider) return true;
            return false;
        }

        public void Press(int midi, InputSource source, float velocity = .74f)
        {
            int key = KeyIndex(midi);
            int mask = ManualSource(source);
            if (!IsReady) return;
            if (automatic) StopAutomatic();
            bool firstManualPress = (held[key] & ManualSources) == 0;
            PressKey(key, mask, velocity);
            if (firstManualPress) ManualNotePressed?.Invoke(midi, AudioSettings.dspTime);
        }

        /// <summary>判定命中时只发这一枚目标低音，不走 Press/ManualNotePressed 的普通弹奏路径。</summary>
        public bool PlayBassTarget(int midi, float velocity = .78f)
        {
            if (!IsReady || midi < FirstNote || midi >= FirstNote + KeyCount) return false;
            PlaySample(midi, velocity);
            return true;
        }

        public void Release(int midi, InputSource source)
        {
            int key = KeyIndex(midi);
            int mask = ManualSource(source);
            if (IsReady) ReleaseKey(key, mask);
        }

        static int KeyIndex(int midi)
        {
            int key = midi - FirstNote;
            if ((uint)key >= KeyCount) throw new ArgumentOutOfRangeException(nameof(midi));
            return key;
        }

        static int ManualSource(InputSource source) => source switch
        {
            InputSource.Keyboard or InputSource.Pointer => (int)source,
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };

        void PressKey(int key, int mask, float velocity)
        {
            if ((held[key] & mask) != 0) return;
            bool trigger = held[key] == 0;
            held[key] |= mask;
            if (trigger) PlaySample(FirstNote + key, velocity);
        }

        void ReleaseKey(int key, int mask)
        {
            if ((held[key] & mask) == 0) return;
            held[key] &= ~mask;
            if (held[key] == 0 && !sustain) ReleaseVoices(FirstNote + key);
        }

        public void SetSustain(bool heldPedal)
        {
            if (!IsReady || sustain == heldPedal) return;
            sustain = heldPedal;
            if (sustain) return;
            double now = AudioSettings.dspTime;
            foreach (var voice in voices)
                if (voice != null && voice.Midi >= FirstNote && voice.ReservedUntil <= now &&
                    held[voice.Midi - FirstNote] == 0)
                    voice.Releasing = true;
        }

        /// <summary>使用 DSP 时钟启动自动乐句。正在自动演奏或有手动琴键按下时保持当前状态。</summary>
        public void StartAutomatic() => StartAutomaticAt(AudioSettings.dspTime + .10);

        internal void StartAutomaticAt(double startTime)
        {
            if (!IsReady || automatic) return;
            foreach (int sources in held)
                if ((sources & ManualSources) != 0) return;
            automatic = true;
            startDsp = startTime;
            nextCue = 0;
        }

        /// <summary>停止自动调度并抬起自动琴键，保留手动来源和当前踏板状态。</summary>
        public void StopAutomatic()
        {
            automatic = false;
            for (int i = 0; i < KeyCount; i++)
            {
                automaticRelease[i] = 0d;
                ReleaseKey(i, AutomaticSource);
            }
        }

        /// <summary>退出、暂停或失焦时立即停止所有声音并复位琴键及踏板，可重复调用。</summary>
        public void StopPerformance()
        {
            automatic = false;
            sustain = false;
            Array.Clear(held, 0, held.Length);
            Array.Clear(automaticRelease, 0, automaticRelease.Length);
            foreach (var voice in voices)
            {
                if (voice == null || !voice.Source) continue;
                voice.Source.Stop();
                voice.Source.clip = null;
                voice.Midi = -1;
                voice.ReservedUntil = 0;
                voice.Releasing = false;
            }
            if (!ready) return;
            for (int i = 0; i < KeyCount; i++)
                if (keys[i]) keys[i].localRotation = rest[i];
        }

        void Update()
        {
            if (!ready) return;
            if (automatic) AdvanceAutomatic(AudioSettings.dspTime);
            float step = Time.unscaledDeltaTime;
            for (int k = 0; k < keys.Length; k++)
                keys[k].localRotation = Quaternion.RotateTowards(keys[k].localRotation,
                    held[k] == 0 ? rest[k] : down[k], step * (held[k] == 0 ? 84f : 165f));
            foreach (var voice in voices)
            {
                if (!voice.Releasing || !voice.Source.isPlaying) continue;
                voice.Source.volume = Mathf.MoveTowards(voice.Source.volume, 0f, step * 2.5f);
                if (voice.Source.volume <= 0) voice.Source.Stop();
            }
        }

        internal void AdvanceAutomatic(double now)
        {
            if (!automatic) return;
            bool hasPendingRelease = false;
            for (int i = 0; i < automaticRelease.Length; i++)
            {
                double end = automaticRelease[i];
                if (end == 0d) continue;
                if (now < end)
                {
                    hasPendingRelease = true;
                    continue;
                }
                ReleaseKey(i, AutomaticSource);
                automaticRelease[i] = 0d;
            }
            while (nextCue < Cues.Length && startDsp + Cues[nextCue].At <= now)
            {
                var note = Cues[nextCue++];
                double end = startDsp + note.At + note.Duration;
                // 掉帧时只补播现在仍该响的音，过期事件不能重新压键。
                if (end <= now) continue;
                int key = note.Midi - FirstNote;
                PressKey(key, AutomaticSource, note.Velocity);
                automaticRelease[key] = Math.Max(automaticRelease[key], end);
                hasPendingRelease = true;
            }
            if (nextCue == Cues.Length && !hasPendingRelease) automatic = false;
        }

        internal void SetAccompanimentKey(int midi, bool pressed)
        {
            int index = KeyIndex(midi);
            if (pressed) held[index] |= AccompanimentSource;
            else held[index] &= ~AccompanimentSource;
        }

        internal bool ScheduleAccompaniment(int midi, float velocity, double begin, double end)
        {
            if (!IsReady) return false;
            double now = AudioSettings.dspTime;
            var voice = Array.Find(voices, candidate => candidate.ReservedUntil <= now && !candidate.Source.isPlaying);
            if (voice == null) return false;
            PrepareVoice(voice, midi, velocity, begin);
            voice.ReservedUntil = end;
            voice.Source.PlayScheduled(begin);
            voice.Source.SetScheduledEndTime(end);
            return true;
        }

        void PlaySample(int midi, float velocity)
        {
            double now = AudioSettings.dspTime;
            var voice = Array.Find(voices, candidate => candidate.ReservedUntil <= now && !candidate.Source.isPlaying);
            if (voice == null)
            {
                foreach (var candidate in voices)
                {
                    if (candidate.ReservedUntil > now) continue;
                    if (voice == null || candidate.Releasing && !voice.Releasing ||
                        candidate.Releasing == voice.Releasing && candidate.Started < voice.Started)
                        voice = candidate;
                }
                if (voice == null) return;
                voice.Source.Stop();
            }
            PrepareVoice(voice, midi, velocity, now);
            voice.Source.Play();
        }

        void PrepareVoice(Voice voice, int midi, float velocity, double started)
        {
            var sample = samples[0];
            foreach (var choice in samples)
                if (Mathf.Abs(choice.Midi - midi) < Mathf.Abs(sample.Midi - midi))
                    sample = choice;
            voice.Midi = midi;
            voice.Started = started;
            voice.Releasing = false;
            voice.Source.clip = sample.Clip;
            voice.Source.pitch = Mathf.Pow(2f, (midi - sample.Midi) / 12f);
            voice.Source.volume = Mathf.Clamp01(velocity) * .55f;
        }

        void ReleaseVoices(int midi)
        {
            foreach (var voice in voices)
                if (voice != null && voice.Midi == midi && voice.ReservedUntil <= AudioSettings.dspTime) voice.Releasing = true;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) StopPerformance();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) StopPerformance();
        }

        void OnDisable() => StopPerformance();
    }
}
