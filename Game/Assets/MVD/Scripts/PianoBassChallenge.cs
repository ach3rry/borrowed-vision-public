using System;
using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    public sealed class PianoBassChallenge : MonoBehaviour
    {
        [Serializable]
        public struct Note
        {
            public float At;
            public float Duration;
            public int Midi;
            [Range(0, 1)] public float Velocity;

            public Note(float at, float duration, int midi, float velocity)
                => (At, Duration, Midi, Velocity) = (at, duration, midi, velocity);
        }

        [Serializable]
        public struct Target
        {
            public float At;
            public int Midi;

            public Target(float at, int midi) => (At, Midi) = (at, midi);
        }

        public enum Attempt { Idle, CountIn, Playing, Retry, Complete }

        public UprightPiano Piano;
        public Note[] Accompaniment;
        public Target[] Bass;
        [Tooltip("真实钢琴伴奏录音（不含玩家低音）。留空时从 Resources 载入《沉没的教堂》30 秒片段。")]
        public AudioClip RecordedAccompaniment;
        [Tooltip("自动化 DSP 计时测试可关掉录音，走原来的合成声部路径。")]
        public bool UseRecordedAccompaniment = true;
        [Min(0)] public float RoundDuration;
        [Min(.5f)] public float CountIn = 2.4f;
        [Range(.06f, .5f)] public float Tolerance = .35f;
        public UnityEvent OnCompleted;

        public Attempt State { get; private set; }
        public int Matched { get; private set; }
        public string Feedback { get; private set; }
        public string LiveFeedback => AudioSettings.dspTime < feedbackUntil ? Feedback : "";
        public bool LastBeatHit { get; private set; }
        public bool IsRunning => State == Attempt.CountIn || State == Attempt.Playing;
        public double StartDsp { get; private set; }
        public bool InTimingWindow { get; private set; }
        public int NextTarget { get; private set; }
        /// <summary>正式谱面按伴奏时钟持续推进，漏音不打断演奏。</summary>
        public bool TimedTargets => RoundDuration > 0;
        /// <summary>真实伴奏录音已排进 DSP 时钟（批次里未必有声卡，不能只查 isPlaying）。</summary>
        public bool RecordedAccompanimentScheduled { get; private set; }
        /// <summary>这些声源属于钢琴本身；演奏时静音其他场景音源不能把它们一起关掉。</summary>
        public bool OwnsAudio(AudioSource source) => source != null && (source == recordedSource || source == hitSource);
        public bool HitAt(int index) => index >= 0 && index < hits.Length && hits[index];
        public float SecondsLeft => Mathf.Max(0, RoundDuration - (float)(AudioSettings.dspTime - StartDsp));
        public const float GuideLead = 1.12f;

        [Serializable]
        sealed class Score
        {
            public float Duration;
            public Target[] Bass;
            public Note[] Accompaniment;
            public Note[] VisualNotes;
        }

        public void UseTavernScore()
        {
            var source = Resources.Load<TextAsset>("AlphaStory/TavernBassScore");
            if (!source) throw new InvalidOperationException("缺少酒馆钢琴谱。");
            var score = JsonUtility.FromJson<Score>(source.text);
            RoundDuration = score.Duration;
            Bass = score.Bass;
            Accompaniment = score.Accompaniment;
            visualNotes = score.VisualNotes;
            CountIn = 2.4f;
            Tolerance = .22f;
            ValidateScore();
        }

        const double LookAhead = .19;
        const double ReleaseTail = .14;
        const int NoNote = -1;
        static readonly int Tinted = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        readonly double[] keyUntil = new double[UprightPiano.KeyCount];
        bool[] hits = Array.Empty<bool>();
        AudioSource recordedSource;
        AudioSource hitSource;
        bool usingRecording;
        Note[] visualNotes;
        int nextSound, nextVisual, guide = NoNote;
        Renderer guideRenderer;
        MaterialPropertyBlock savedGuide, guideBlock;
        double finishAt, feedbackUntil;

        /// <summary>调用方取得演奏输入和相机后开始独立一轮，重试重新使用同一谱面。</summary>
        public bool Begin()
        {
            if (IsRunning || !isActiveAndEnabled || !Piano || !Piano.IsReady) return false;
            ValidateScore();
            if (!float.IsFinite(CountIn) || CountIn < .5f)
                throw new InvalidOperationException("补奏倒计时至少半秒。");
            Piano.StopPerformance();
            Array.Clear(keyUntil, 0, keyUntil.Length);
            if (hits.Length != Bass.Length) hits = new bool[Bass.Length];
            else Array.Clear(hits, 0, hits.Length);
            nextSound = nextVisual = Matched = NextTarget = 0;
            Feedback = "";
            feedbackUntil = 0;
            finishAt = Bass[^1].At + .42;
            foreach (var note in Accompaniment)
                finishAt = Math.Max(finishAt, note.At + note.Duration + ReleaseTail);
            if (RoundDuration > 0) finishAt = RoundDuration;
            usingRecording = false;
            if (RecordedAccompaniment == null)
                RecordedAccompaniment = Resources.Load<AudioClip>("Audio/Piano/LaCathedrale_NoBass_30s");
            StartDsp = AudioSettings.dspTime + CountIn;
            if (UseRecordedAccompaniment && RecordedAccompaniment != null)
            {
                if (recordedSource == null) recordedSource = gameObject.AddComponent<AudioSource>();
                recordedSource.Stop();
                recordedSource.clip = RecordedAccompaniment;
                recordedSource.loop = false;
                recordedSource.playOnAwake = false;
                recordedSource.spatialBlend = 0f;
                recordedSource.volume = .82f;
                recordedSource.PlayScheduled(StartDsp);
                usingRecording = true;
                RecordedAccompanimentScheduled = true;
            }
            State = Attempt.CountIn;
            if (!TimedTargets) Piano.ManualNotePressed += Hear;
            return true;
        }

        void ValidateScore()
        {
            if (Bass == null || Bass.Length == 0 || Accompaniment == null ||
                !float.IsFinite(Tolerance) || Tolerance < .06f || Tolerance > .5f)
                throw new InvalidOperationException("补奏需要低音目标、自动声部和有效的判定窗。");
            float last = -10;
            int highestBass = 0;
            foreach (var target in Bass)
            {
                if (!float.IsFinite(target.At) || target.At < .35f || target.At - last <= 2 * Tolerance || !InRange(target.Midi))
                    throw new InvalidOperationException("低音目标必须按时间排序、错开判定窗，且落在琴域内。");
                last = target.At;
                highestBass = Math.Max(highestBass, target.Midi);
            }
            if (!float.IsFinite(RoundDuration) || RoundDuration < 0 ||
                (RoundDuration > 0 && last + Tolerance >= RoundDuration))
                throw new InvalidOperationException("所有低音判定必须在乐句时长以内。");
            last = 0;
            foreach (var note in Accompaniment)
            {
                if (!float.IsFinite(note.At) || note.At < last || !float.IsFinite(note.Duration) || note.Duration <= 0 ||
                    !InRange(note.Midi) || note.Midi <= highestBass ||
                    !float.IsFinite(note.Velocity) || note.Velocity <= 0 || note.Velocity > 1)
                    throw new InvalidOperationException("自动声部须按时间排序，音区高于低音目标，时长和力度有效。");
                last = note.At;
            }
        }

        static bool InRange(int midi) => (uint)(midi - UprightPiano.FirstNote) < UprightPiano.KeyCount;

        void Update()
        {
            if (!IsRunning) return;
            if (!Piano.IsReady) { Abort(); return; }
            double now = AudioSettings.dspTime;
            double elapsed = now - StartDsp;
            if (soundingBass != NoNote && now >= releaseBassAt)
            {
                Piano.SetAccompanimentKey(soundingBass, false);
                soundingBass = NoNote;
            }
            if (usingRecording)
            {
                float gain = .82f * Mathf.Clamp01((float)(finishAt - elapsed) / .45f);
                recordedSource.volume = gain;
            }
            if (elapsed >= 0) State = Attempt.Playing;
            if (NextTarget < Bass.Length && elapsed > Bass[NextTarget].At + Tolerance)
            {
                if (RoundDuration <= 0)
                {
                    Finish(Attempt.Retry, "漏拍");
                    return;
                }
                do { NextTarget++; }
                while (NextTarget < Bass.Length && elapsed > Bass[NextTarget].At + Tolerance);
                ReportBeat("失误", false);
            }
            // 有真实伴奏录音时不再用琴体合成声部，避免双层伴奏；琴键视觉仍按同一时间轴下压。
            if (!usingRecording)
            {
                while (nextSound < Accompaniment.Length && Accompaniment[nextSound].At <= elapsed + LookAhead)
                {
                    var note = Accompaniment[nextSound++];
                    double start = StartDsp + note.At;
                    double end = start + note.Duration;
                    if (end <= now) continue;
                    if (!Piano.ScheduleAccompaniment(note.Midi, note.Velocity, Math.Max(now + .005, start), end + ReleaseTail))
                    {
                        Finish(Attempt.Retry, "声部已满");
                        return;
                    }
                }
            }
            for (int i = 0; i < keyUntil.Length; i++)
            {
                if (keyUntil[i] == 0 || elapsed < keyUntil[i]) continue;
                Piano.SetAccompanimentKey(i + UprightPiano.FirstNote, false);
                keyUntil[i] = 0;
            }
            var visual = visualNotes ?? Accompaniment;
            while (nextVisual < visual.Length && visual[nextVisual].At <= elapsed)
            {
                var note = visual[nextVisual++];
                double end = note.At + note.Duration;
                if (end <= elapsed) continue;
                int key = note.Midi - UprightPiano.FirstNote;
                keyUntil[key] = Math.Max(keyUntil[key], end);
                Piano.SetAccompanimentKey(note.Midi, true);
            }
            if (NextTarget < Bass.Length && elapsed >= Bass[NextTarget].At - GuideLead)
                SetGuide(Bass[NextTarget].Midi, elapsed >= Bass[NextTarget].At - Tolerance);
            else SetGuide(NoNote);
            if ((RoundDuration > 0 || Matched == Bass.Length) && elapsed >= finishAt)
            {
                bool complete = Matched == Bass.Length;
                Finish(complete ? Attempt.Complete : Attempt.Retry,
                    $"{Matched} / {Bass.Length}");
                if (complete) OnCompleted?.Invoke();
            }
        }

        int soundingBass = NoNote;
        double releaseBassAt;

        public bool TryHitSpace()
        {
            if (!IsRunning || !TimedTargets || NextTarget >= Bass.Length) return false;
            double now = AudioSettings.dspTime;
            var note = Bass[NextTarget];
            double offset = now - StartDsp - note.At;
            if (now < StartDsp || offset < -GuideLead || offset > Tolerance) return false;
            if (offset < -Tolerance)
            {
                ReportBeat("过早", false);
                return false;
            }
            // 12-20：玩家补的低音用同一版 SFZ 演奏渲染的低音分轨（起音已裁到文件开头），缺资源再回退。
            if (!(usingRecording && PlayBassStem(NextTarget, note.Midi)) && !Piano.PlayBassTarget(note.Midi))
                return false;
            if (soundingBass != NoNote) Piano.SetAccompanimentKey(soundingBass, false);
            Piano.SetAccompanimentKey(note.Midi, true);
            soundingBass = note.Midi;
            releaseBassAt = now + .45;
            ReportBeat(Math.Abs(offset) <= .09 ? "完美" : "成功", true);
            hits[NextTarget++] = true;
            Matched++;
            SetGuide(NoNote);
            return true;
        }

        void Hear(int midi, double when)
        {
            if (!IsRunning || NextTarget >= Bass.Length || when < StartDsp) return;
            var target = Bass[NextTarget];
            double offset = when - StartDsp - target.At;
            if (midi != target.Midi) Finish(Attempt.Retry, "按错了琴键");
            else if (Math.Abs(offset) > Tolerance) Finish(Attempt.Retry, offset < 0 ? "进早了" : "进晚了");
            else
            {
                hits[NextTarget] = true;
                Matched++;
                NextTarget++;
                SetGuide(NoNote);
            }
        }

        void ReportBeat(string message, bool hit)
        {
            Feedback = message;
            LastBeatHit = hit;
            feedbackUntil = AudioSettings.dspTime + 1.05;
        }

        bool PlayBassStem(int index, int midi)
        {
            var clip = Resources.Load<AudioClip>("Audio/Piano/LaCathedrale_Bass" + index + "_MIDI" + midi);
            if (clip == null) return false;
            if (hitSource == null)
            {
                hitSource = gameObject.AddComponent<AudioSource>();
                hitSource.playOnAwake = false;
                hitSource.spatialBlend = 0f;
                hitSource.loop = false;
            }
            hitSource.Stop();
            hitSource.clip = clip;
            hitSource.volume = .82f;
            hitSource.Play();
            return true;
        }

        void SetGuide(int midi, bool active = false)
        {
            if (midi == guide && InTimingWindow == active) return;
            if (midi != guide)
            {
                if (guideRenderer) guideRenderer.SetPropertyBlock(savedGuide);
                guideRenderer = null;
                guide = midi;
            }
            InTimingWindow = active;
            if (midi == NoNote) return;
            if (!guideRenderer)
            {
                guideRenderer = Piano.Key(midi).GetComponentInChildren<Renderer>();
                if (!guideRenderer) throw new InvalidOperationException("提示琴键缺少 Renderer。");
                savedGuide ??= new MaterialPropertyBlock();
                guideBlock ??= new MaterialPropertyBlock();
                guideRenderer.GetPropertyBlock(savedGuide);
                guideRenderer.GetPropertyBlock(guideBlock);
            }
            guideBlock.SetColor(Tinted, active ? new Color(.96f, .70f, .29f) : new Color(.61f, .43f, .22f));
            guideBlock.SetColor(Emission, active ? new Color(.18f, .09f, .022f) : Color.black);
            guideRenderer.SetPropertyBlock(guideBlock);
        }

        void Finish(Attempt result, string feedback)
        {
            StopRecording();
            soundingBass = NoNote;
            SetGuide(NoNote);
            if (Piano)
            {
                Piano.ManualNotePressed -= Hear;
                Piano.StopPerformance();
            }
            State = result;
            Feedback = feedback;
        }

        /// <summary>离开、暂停或解绑定前调用。可重复调用，乐器的音源和键位即刻复位。</summary>
        public void Abort()
        {
            if (IsRunning) Finish(Attempt.Idle, "");
            else if (State != Attempt.Complete)   // 持久完成态不因单轮演奏中止而倒退（#90 复审）
            {
                State = Attempt.Idle;
                Feedback = "";
            }
        }

        /// <summary>#71 读档恢复：只把完成态置回，不触发 OnCompleted、不播放演奏、不发奖励。</summary>
        void StopRecording()
        {
            if (recordedSource != null) recordedSource.Stop();
            if (hitSource != null) hitSource.Stop();
            usingRecording = false;
            RecordedAccompanimentScheduled = false;
        }

        public void RestoreSolved(bool solved)
        {
            Abort();
            if (solved) Finish(Attempt.Complete, "补奏完成");
            else { State = Attempt.Idle; Matched = 0; Feedback = ""; }
        }

        void OnApplicationFocus(bool focused) { if (!focused) Abort(); }
        void OnApplicationPause(bool paused) { if (paused) Abort(); }
        void OnDisable() => Abort();
    }
}
