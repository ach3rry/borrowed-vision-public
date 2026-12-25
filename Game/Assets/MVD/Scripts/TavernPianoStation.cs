using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 地下酒馆钢琴第一人称交互站：
    /// - 玩家靠近按 E 平滑过渡（0.45s）至钢琴局部坐姿演奏视角（无广角畸变、不露踏板）；
    /// - 支持自由弹奏与 Space 启动《沉没的教堂》低音补奏，完成触发本地模拟伊万记忆事件；
    /// - Esc 退出后平滑恢复玩家原位置、视角、光标与行走控制。
    /// </summary>
    public sealed class TavernPianoStation : MonoBehaviour, IInteractable
    {
        public UprightPiano Piano;
        public UprightPianoPractice Practice;
        public PianoBassChallenge Challenge;
        public PrototypeGameManager Game;
        public FirstPersonController Player;
        public UnityEvent OnMemoryTriggered = new UnityEvent();

        public string Prompt => "弹奏钢琴";
        public bool IsPlaying { get; private set; }

        Transform camTransform;
        Vector3 savedCamLocalPos;
        Quaternion savedCamLocalRot;
        float savedFov;
        Vector3 targetWorldPos;
        Quaternion targetWorldRot;
        float blend;
        bool transitioningIn;
        bool completedOnce;
        struct SavedSource { public AudioSource Source; public bool Muted; }
        readonly List<SavedSource> silencedSources = new List<SavedSource>();
        float nextAudioSweep;

        void Awake()
        {
            if (Challenge != null)
                Challenge.OnCompleted.AddListener(HandleChallengeCompleted);
        }

        void OnDestroy()
        {
            if (Challenge != null)
                Challenge.OnCompleted.RemoveListener(HandleChallengeCompleted);
        }

        public void Interact()
        {
            if (IsPlaying || Player == null || Player.View == null || Piano == null) return;
            var cam = Player.View;
            camTransform = cam.transform;
            savedCamLocalPos = camTransform.localPosition;
            savedCamLocalRot = camTransform.localRotation;
            savedFov = cam.fieldOfView;

            // 钢琴局部坐标坐姿视点：自然眼高 1.18m、柔和俯角 ~26°、50° FOV，聚焦琴键与谱架
            var bench = Piano.transform.Find("Model/Bench");
            float front = bench != null ? Mathf.Sign(Piano.transform.InverseTransformPoint(bench.position).z) : -1f;
            targetWorldPos = Piano.transform.TransformPoint(new Vector3(0f, 1.18f, front * 0.92f));
            var lookTarget = Piano.transform.TransformPoint(new Vector3(0f, 0.80f, front * 0.22f));
            targetWorldRot = Quaternion.LookRotation(lookTarget - targetWorldPos, Vector3.up);

            IsPlaying = true;
            transitioningIn = true;
            blend = 0f;
            if (Game != null) Game.SetMode(GameplayMode.Inspect);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (Practice != null)
            {
                Practice.View = cam;
                Practice.enabled = true;
            }
            SuppressOtherAudio();
            Game?.Notify("自由弹奏 · 按 Space 开始《沉没的教堂》低音补奏 · Esc 离开");
        }

        public void ExitPlaying()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            transitioningIn = false;
            if (Challenge != null && Challenge.IsRunning) Challenge.Abort();
            if (Practice != null) Practice.enabled = false;
            if (Piano != null) Piano.StopPerformance();
            RestoreOtherAudio();
            if (camTransform != null)
            {
                camTransform.localPosition = savedCamLocalPos;
                camTransform.localRotation = savedCamLocalRot;
                if (Player != null && Player.View != null) Player.View.fieldOfView = savedFov;
            }
            if (Game != null) Game.SetMode(GameplayMode.Explore);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (!IsPlaying) return;
            if (Time.unscaledTime >= nextAudioSweep)
            {
                nextAudioSweep = Time.unscaledTime + .5f;
                SuppressOtherAudio();
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                ExitPlaying();
                return;
            }
            if (kb != null && kb.spaceKey.wasPressedThisFrame && Challenge != null && !Challenge.IsRunning)
            {
                if (Challenge.Begin())
                    Game?.Notify("《沉没的教堂》低音补奏开始 · 跟随金色琴键");
            }
            if (transitioningIn && camTransform != null && Player != null && Player.View != null)
            {
                blend = Mathf.MoveTowards(blend, 1f, Time.unscaledDeltaTime / 0.45f);
                float ease = Mathf.SmoothStep(0f, 1f, blend);
                var startPos = Player.transform.TransformPoint(savedCamLocalPos);
                var startRot = Player.transform.rotation * savedCamLocalRot;
                camTransform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, targetWorldPos, ease),
                    Quaternion.Slerp(startRot, targetWorldRot, ease));
                Player.View.fieldOfView = Mathf.Lerp(savedFov, 50f, ease);
                if (blend >= 1f) transitioningIn = false;
            }
        }

        void HandleChallengeCompleted()
        {
            if (completedOnce)
            {
                Game?.Notify("《沉没的教堂》练习完成");
                return;
            }
            completedOnce = true;
            Game?.Notify("伊万的记忆浮现……（模拟事件已触发，预留正式圣经与教堂线索接口）");
            OnMemoryTriggered.Invoke();
        }

        // 12-20 用户：弹琴时环境底噪、滴水、脚步、远处音乐和其他效果音都让位，只留琴声。
        void SuppressOtherAudio()
        {
            if (Piano == null) return;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source == null || source.mute || source.transform.IsChildOf(Piano.transform)) continue;
                if (Challenge != null && Challenge.OwnsAudio(source)) continue;
                silencedSources.Add(new SavedSource { Source = source, Muted = source.mute });
                source.mute = true;
            }
        }

        void RestoreOtherAudio()
        {
            foreach (var saved in silencedSources)
                if (saved.Source != null) saved.Source.mute = saved.Muted;
            silencedSources.Clear();
        }

        void OnDisable()
        {
            if (IsPlaying) ExitPlaying();
            else RestoreOtherAudio();
        }
    }
}
