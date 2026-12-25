using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 石柱顺序机关（#77 石柱 / #18 A）。点柱子的顺序要和配置一致。
    ///
    /// 判定只认 PillarId，不认世界坐标：预制体搬到别处、旋转 90°、甚至换一批柱子，只要 ID 对就仍然成立。
    /// 答错：默认整组复位（可配置保留已对上的前缀）；已按下的柱子不重复计数。
    /// 解开：所有柱子落定，OnSolved + 奖励；读档恢复走 RestoreSolved，不会重复发奖励。
    /// </summary>
    public sealed class PillarSequencePuzzle : PuzzleModule
    {
        public PillarSequenceData Data;
        [Tooltip("留空则自动收集子节点上的 SequencedPillar")]
        public SequencedPillar[] Pillars;
        public AudioSource Speaker;
        public AudioClip PressSound, WrongSound, SolvedSound;
        [Tooltip("答错后停一下再复位，让玩家看清是哪一根")]
        public float ResetDelay = .45f;

        readonly List<string> entered = new List<string>();
        Camera camera;
        PuzzleHud hud;
        float resetAt = -1f;

        public IReadOnlyList<string> Entered => entered;
        public int AnswerLength => Data != null && Data.Answer != null ? Data.Answer.Length : 0;

        void Awake()
        {
            if (Pillars == null || Pillars.Length == 0) Pillars = GetComponentsInChildren<SequencedPillar>(true);
            foreach (var pillar in Pillars)
                if (pillar != null) pillar.Controller = this;
        }

        protected override void OnOpen(Camera view)
        {
            if (Data == null) throw new InvalidOperationException("石柱机关缺少题面数据。");
            if (!Data.Validate(out string error)) throw new InvalidOperationException("石柱题面无效：" + error);
            if (Pillars == null || Pillars.Length == 0) throw new InvalidOperationException("石柱机关没有柱子。");
            foreach (var id in Data.Answer)
                if (Array.FindIndex(Pillars, p => p != null && p.PillarId == id) < 0)
                    throw new InvalidOperationException($"答案里的柱子 ID「{id}」在现场不存在。");

            camera = view;
            entered.Clear();
            resetAt = -1f;
            if (Speaker == null) Speaker = gameObject.AddComponent<AudioSource>();
            Speaker.playOnAwake = false;
            Speaker.spatialBlend = .75f;
            hud = PuzzleHud.Create("PillarHud", transform, view, Data.Title);
            hud.SetControls("点石柱按顺序推下去 · R 复位 · Esc 离开");
            ApplySolvedLook();
            Refresh();
        }

        protected override void OnClose()
        {
            if (hud != null) { hud.Dispose(); hud = null; }
            entered.Clear();
            camera = null;
        }

        public override void RestoreSolved(bool solved)
        {
            Solved = solved;
            if (!IsOpen) return;
            entered.Clear();
            resetAt = -1f;
            ApplySolvedLook();
            Refresh();
        }

        public override void ResetPuzzle()
        {
            if (!IsOpen || Solved) return;
            entered.Clear();
            resetAt = -1f;
            foreach (var pillar in Pillars) pillar?.SetPressed(false);
            if (hud != null) hud.SetFeedback("");
            Refresh();
        }

        /// <summary>柱子的点击入口。重复点同一根不算操作，避免连点把顺序冲掉。</summary>
        public void Click(SequencedPillar pillar)
        {
            if (!IsOpen || Data == null || pillar == null) return;
            if (Solved) { hud?.SetFeedback("石柱已经落定了。"); return; }
            if (resetAt > 0f) return;
            if (entered.Contains(pillar.PillarId)) { hud?.SetFeedback("这根已经推过了。"); return; }

            int index = entered.Count;
            entered.Add(pillar.PillarId);
            pillar.SetPressed(true);
            Play(PressSound, PuzzleAudio.Thud, .55f);

            if (Data.Answer[index] != pillar.PillarId)
            {
                Play(WrongSound, PuzzleAudio.Reject, .6f);
                if (hud != null) hud.SetFeedback(Data.WrongFeedback);
                if (Data.KeepCorrectPrefix)
                {
                    // 保留对上的前缀：把多按的那根抬回去。
                    entered.RemoveAt(entered.Count - 1);
                    pillar.SetPressed(false);
                }
                else
                {
                    resetAt = Time.unscaledTime + ResetDelay;
                    entered.Clear();
                }
                Refresh();
                return;
            }

            if (entered.Count == Data.Answer.Length)
            {
                Complete();
                Play(SolvedSound, PuzzleAudio.Chime, .8f);
                if (hud != null) hud.SetFeedback(Data.SolvedFeedback);
                foreach (var other in Pillars) other?.SetPressed(true);
                Refresh();
                return;
            }
            if (hud != null) hud.SetFeedback("");
            Refresh();
        }

        protected override void Tick()
        {
            if (resetAt > 0f && Time.unscaledTime >= resetAt)
            {
                resetAt = -1f;
                foreach (var pillar in Pillars) pillar?.SetPressed(false);
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) ResetPuzzle();
        }

        void ApplySolvedLook()
        {
            foreach (var pillar in Pillars)
            {
                if (pillar == null) continue;
                if (Solved) pillar.SnapPressed(true);
                else pillar.SnapPressed(false);
            }
        }

        void Refresh()
        {
            hud?.SetTitle(Solved
                ? $"{Data.Title} · 已落定"
                : $"{Data.Title} · 已推 {entered.Count} / {AnswerLength}");
        }

        void Play(AudioClip clip, AudioClip fallback, float volume)
        {
            if (Speaker == null) return;
            if (clip != null) Speaker.PlayOneShot(clip, volume);
            else PuzzleAudio.Play(Speaker, fallback, volume);
        }
    }
}
