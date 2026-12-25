using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// Step13 面部表演：ARKit face units + Meta visemes 的混合驱动。
    /// 只改表情 key，不动 $md / 脸型 key；同名 key 同步写到身体、眉毛、睫毛、眼睛、头发、牙齿、舌头。
    /// 有完整表情通道（jawOpen + 双眼 blink）时才由这里接管下颌，否则保留 CharacterActing 的骨驱动。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterFaceMorphs : MonoBehaviour, ICharacterFace
    {
        public AlphaStoryNpc Npc;
        public Animator Animator;
        public CharacterActing Acting;
        [Tooltip("对白中的开口幅度；没有语音时用音节噪声近似。")]
        public float SpeechAmount = .85f;
        public float BlinkIntervalMin = 2.6f;
        public float BlinkIntervalMax = 6.2f;
        [Tooltip("超过这个距离的 NPC 降频更新面部，远处看不出来。")]
        public float FarUpdateDistance = 16f;

        struct Binding
        {
            public SkinnedMeshRenderer Renderer;
            public int Index;
        }

        static readonly string[] Visemes =
        {
            "viseme_sil", "viseme_aa", "viseme_E", "viseme_I", "viseme_O", "viseme_U",
            "viseme_PP", "viseme_FF", "viseme_DD", "viseme_kk", "viseme_SS", "viseme_nn", "viseme_RR", "viseme_CH", "viseme_TH"
        };

        static readonly ProfilerMarker UpdateMarker = new("CharacterFaceMorphs.Update");

        readonly Dictionary<string, List<Binding>> bindings = new();
        readonly Dictionary<string, float> current = new();
        readonly List<string> controlled = new();
        readonly Dictionary<string, float> targets = new();

        FaceExpression expression = FaceExpression.Neutral;
        float expressionWeight = 1f;
        float nextBlink;
        float blinkUntil;
        float nextViseme;
        float nextFarUpdate;
        float voiceAmplitude = -1f;
        string viseme = "viseme_sil";
        float seed;
        int rebindFrames;

        /// <summary>完整的面部通道：有下颌与双眼才允许接管骨驱动。</summary>
        public bool HasMorphs =>
            bindings.ContainsKey("jawOpen") &&
            bindings.ContainsKey("eyeBlinkLeft") &&
            bindings.ContainsKey("eyeBlinkRight");

        public FaceExpression Expression => expression;
        public float ExpressionWeight => expressionWeight;

        void Awake()
        {
            if (!Npc) Npc = GetComponent<AlphaStoryNpc>();
            if (!Acting) Acting = GetComponent<CharacterActing>();
            seed = Random.value * 100f;
            ApplyPersonality();
            Cache();
        }

        /// <summary>按人物区分眨眼频率、开口幅度与表情强度；未识别的角色用中性参数。</summary>
        public void ApplyPersonality()
        {
            string person = Npc != null ? Npc.PersonId : "";
            switch (person)
            {
                case "anthony": BlinkIntervalMin = 2.4f; BlinkIntervalMax = 5.4f; SpeechAmount = .9f; break;
                case "ivan": BlinkIntervalMin = 3.2f; BlinkIntervalMax = 6.5f; SpeechAmount = .95f; break;
                case "bishop": BlinkIntervalMin = 4.2f; BlinkIntervalMax = 8.5f; SpeechAmount = .7f; break;
                case "ferryman": BlinkIntervalMin = 6.5f; BlinkIntervalMax = 12f; SpeechAmount = .55f; break;
                case "repairwoman": BlinkIntervalMin = 2.8f; BlinkIntervalMax = 6f; SpeechAmount = .8f; break;
            }
        }

        public void Cache()
        {
            if (bindings.Count > 0) return;
            Rebind();
        }

        /// <summary>重新扫描网格并合并绑定；保留已有 current 权重，避免重绑时表情跳变。</summary>
        public void Rebind()
        {
            var found = new Dictionary<string, List<Binding>>();
            if (Animator == null) Animator = GetComponentInChildren<Animator>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0) continue;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string name = mesh.GetBlendShapeName(i);
                    if (!IsFaceKey(name)) continue;
                    if (!found.TryGetValue(name, out var list))
                    {
                        list = new List<Binding>();
                        found[name] = list;
                    }
                    list.Add(new Binding { Renderer = smr, Index = i });
                }
            }
            bindings.Clear();
            foreach (var pair in found) bindings[pair.Key] = pair.Value;
            controlled.Clear();
            foreach (var name in bindings.Keys)
            {
                controlled.Add(name);
                if (!current.ContainsKey(name)) current[name] = 0f;
            }
            var stale = new List<string>();
            foreach (var pair in current)
                if (!bindings.ContainsKey(pair.Key)) stale.Add(pair.Key);
            foreach (var name in stale) current.Remove(name);
        }

        static bool IsFaceKey(string name) =>
            name.StartsWith("viseme_") ||
            name is "jawOpen" or "jawForward" or "jawLeft" or "jawRight"
                or "eyeBlinkLeft" or "eyeBlinkRight" or "eyeSquintLeft" or "eyeSquintRight"
                or "eyeWideLeft" or "eyeWideRight" or "eyeLookUpLeft" or "eyeLookUpRight"
                or "eyeLookDownLeft" or "eyeLookDownRight" or "eyeLookInLeft" or "eyeLookInRight"
                or "eyeLookOutLeft" or "eyeLookOutRight"
                or "browDownLeft" or "browDownRight" or "browInnerUp" or "browOuterUpLeft" or "browOuterUpRight"
                or "cheekPuff" or "cheekSquintLeft" or "cheekSquintRight"
                or "mouthClose" or "mouthFunnel" or "mouthPucker" or "mouthLeft" or "mouthRight"
                or "mouthSmileLeft" or "mouthSmileRight" or "mouthFrownLeft" or "mouthFrownRight"
                or "mouthDimpleLeft" or "mouthDimpleRight" or "mouthStretchLeft" or "mouthStretchRight"
                or "mouthRollLower" or "mouthRollUpper" or "mouthShrugLower" or "mouthShrugUpper"
                or "mouthPressLeft" or "mouthPressRight" or "mouthLowerDownLeft" or "mouthLowerDownRight"
                or "mouthUpperUpLeft" or "mouthUpperUpRight" or "noseSneerLeft" or "noseSneerRight" or "tongueOut";

        /// <summary>表情入口；weight 控制强度，过渡由 SmoothAndWrite 完成。</summary>
        public void SetExpression(FaceExpression value, float weight = 1f)
        {
            expression = value;
            expressionWeight = Mathf.Clamp01(weight);
        }

        /// <summary>未来语音/对白时间轴接口：有真实振幅时优先用它驱动口型。</summary>
        public void SetVoiceAmplitude(float amplitude) => voiceAmplitude = Mathf.Clamp01(amplitude);

        /// <summary>对白说话人标记；非说话人只做倾听表情。</summary>
        public void SetDialogueSpeaker(bool value) => speaker = value;
        bool speaker;

        public void BlinkNow() => blinkUntil = Time.time + .16f;

        public void SetWeight(string name, float weight01)
        {
            if (!bindings.TryGetValue(name, out var list)) return;
            float value = Mathf.Clamp01(weight01) * 100f;
            foreach (var binding in list) binding.Renderer.SetBlendShapeWeight(binding.Index, value);
            current[name] = Mathf.Clamp01(weight01);
        }

        void Update()
        {
            using (UpdateMarker.Auto())
            {
                if (bindings.Count == 0) { Cache(); if (bindings.Count == 0) return; }
                if (++rebindFrames % 240 == 0) Rebind();
                if (Application.isPlaying && !ShouldUpdateThisFrame()) return;

                targets.Clear();
                // 12-20 摆渡人：嘴唇一动不动，但允许眨眼；表情/口型通道其余部分照常走 Neutral。
                bool frozenMouth = Npc != null && Npc.PersonId == "ferryman";
                bool talking = !frozenMouth && (Acting != null ? Acting.Speaking : Npc != null ? Npc.VoicingLine : speaker);
                ApplyExpression(talking);
                if (talking) ApplySpeech();
                ApplyBlink();
                if (Npc != null && Npc.PersonId == "anthony" && expression == FaceExpression.Neutral)
                {
                    // 保留完整眨眼和说话口型，放松待机时的眼睑与嘴角。
                    targets["eyeBlinkLeft"] = targets["eyeBlinkRight"] = Mathf.Max(.12f, targets["eyeBlinkLeft"]);
                    targets["eyeSquintLeft"] = targets["eyeSquintRight"] = .15f;
                    if (!talking)
                    {
                        targets["mouthPressLeft"] = targets["mouthPressRight"] = .45f;
                        targets["mouthSmileLeft"] = targets["mouthSmileRight"] = .20f;
                        targets["browInnerUp"] = .18f;
                    }
                }
                SmoothAndWrite(Time.deltaTime);
            }
        }

        bool ShouldUpdateThisFrame()
        {
            if (Npc != null && Npc.Talking) return true;
            if (Npc == null || Npc.Game == null || Npc.Game.Player == null || Npc.Game.Player.View == null) return true;
            float sqr = (Npc.Game.Player.View.transform.position - transform.position).sqrMagnitude;
            if (sqr < FarUpdateDistance * FarUpdateDistance) return true;
            if (Time.time < nextFarUpdate) return false;
            nextFarUpdate = Time.time + .25f;   // 远处 4Hz
            return true;
        }

        void ApplyExpression(bool talking)
        {
            var mood = expression;
            float strength = expressionWeight;
            void Mouth(string name, float value) =>
                targets[name] = value * strength * (talking ? .3f : 1f);
            if (mood == FaceExpression.Neutral && Npc != null && Npc.Talking)
            {
                mood = Npc.PersonId switch
                {
                    "anthony" => FaceExpression.Worried,
                    "ivan" => Npc.HasLine ? FaceExpression.Warm : FaceExpression.Worried,
                    "bishop" => FaceExpression.Stern,
                    _ => FaceExpression.Neutral
                };
                strength = Npc.HasLine ? .55f : .31f;
                if (Npc.HasLine && Npc.Story.Dialogue.CurrentText.Contains('？'))
                    targets["browOuterUpLeft"] = .23f;
            }
            switch (mood)
            {
                case FaceExpression.Warm:
                    Mouth("mouthSmileLeft", .38f); Mouth("mouthSmileRight", .38f);
                    targets["cheekSquintLeft"] = .22f * strength;
                    targets["cheekSquintRight"] = .22f * strength;
                    targets["browInnerUp"] = .12f * strength; break;
                case FaceExpression.Worried:
                    targets["browInnerUp"] = .55f * strength;
                    Mouth("mouthFrownLeft", .32f); Mouth("mouthFrownRight", .32f);
                    Mouth("mouthPressLeft", .2f); Mouth("mouthPressRight", .2f); break;
                case FaceExpression.Stern:
                    targets["browDownLeft"] = .45f * strength;
                    targets["browDownRight"] = .45f * strength;
                    Mouth("mouthPressLeft", .22f); Mouth("mouthPressRight", .22f); break;
                case FaceExpression.Grief:
                    targets["browInnerUp"] = .62f * expressionWeight;
                    Mouth("mouthFrownLeft", .5f); Mouth("mouthFrownRight", .5f);
                    targets["cheekSquintLeft"] = .25f * expressionWeight;
                    targets["cheekSquintRight"] = .25f * expressionWeight; break;
            }
        }

        void ApplySpeech()
        {
            if (voiceAmplitude >= 0f)
            {
                targets[viseme] = Mathf.Max(targets.TryGetValue(viseme, out var v) ? v : 0f, voiceAmplitude * SpeechAmount);
                targets["jawOpen"] = Mathf.Max(targets.TryGetValue("jawOpen", out var j) ? j : 0f, voiceAmplitude * .35f);
                return;
            }
            float now = Time.time;
            if (now >= nextViseme)
            {
                nextViseme = now + Random.Range(.09f, .16f);
                viseme = Visemes[Random.Range(1, Visemes.Length)];
            }
            float syllable = Mathf.Abs(Mathf.Sin(now * 9.2f + seed + Mathf.PerlinNoise(now * 1.7f, seed) * 4f));
            targets["viseme_sil"] = 0f;
            targets[viseme] = SpeechAmount * (.45f + .55f * syllable);
            // viseme 本身已含下颌形变，只给很小的 jaw 强调，避免双重张开。
            targets["jawOpen"] = .08f * syllable;
        }

        void ApplyBlink()
        {
            float now = Time.time;
            if (now >= nextBlink)
            {
                blinkUntil = now + .13f;
                nextBlink = now + Random.Range(BlinkIntervalMin, BlinkIntervalMax);
            }
            float blink = now < blinkUntil ? 1f : 0f;
            targets["eyeBlinkLeft"] = blink;
            targets["eyeBlinkRight"] = blink;
        }

        void SmoothAndWrite(float dt)
        {
            for (int i = 0; i < controlled.Count; i++)
            {
                string name = controlled[i];
                float target = targets.TryGetValue(name, out var value) ? Mathf.Clamp01(value) : 0f;
                float rate = name.StartsWith("brow") || name.StartsWith("cheek") ? 2.1f : 9f;
                float now = Mathf.MoveTowards(current[name], target, dt * rate);
                current[name] = now;
                if (!bindings.TryGetValue(name, out var list)) continue;
                float weight = now * 100f;
                for (int b = 0; b < list.Count; b++)
                    list[b].Renderer.SetBlendShapeWeight(list[b].Index, weight);
            }
        }
    }
}
