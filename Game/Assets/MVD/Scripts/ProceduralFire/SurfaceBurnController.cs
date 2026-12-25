using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD.ProceduralFire
{
    /// <summary>
    /// 表面传播燃烧（衔尾蛇门楣）：Dormant → Igniting → Holding → Cooling → Dormant。
    /// 几何不裁切，Progress 与 Heat 独立；冷却完才把传播进度归零，所以能反复点燃。
    /// 只负责表现，不发剧情事件；谁触发由场景/剧情层决定。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SurfaceBurnController : MonoBehaviour
    {
        public Renderer[] Targets = new Renderer[0];
        public Light Glow;
        public Light[] FillLights = new Light[0];
        public ParticleSystem Sparks;
        public AudioSource Sound;
        [Tooltip("0.25 秒火种之后的整段传播时间。")]
        [Min(.1f)] public float IgniteSeconds = 3f;
        [Min(0f)] public float HoldSeconds = 2f;
        [Min(.1f)] public float CoolSeconds = 2.4f;
        [Min(.1f)] public float CharCoolSeconds = 3.2f;
        [Range(.005f, .2f)] public float EdgeWidth = .035f;
        [Min(0f)] public float Intensity = 5f;
        [Min(0f)] public float LightIntensity = 2.1f;
        [Min(0f)] public float LightRange = 2.6f;
        [Range(0f, 1f)] public float SoundVolume = .22f;
        [Tooltip("开场自动点一次；正式游戏由剧情/门禁触发时保持关闭。")]
        public bool AutoPlay;

        public UnityEvent OnIgnited = new UnityEvent();
        public UnityEvent OnExtinguished = new UnityEvent();

        public enum Stage { Dormant, Igniting, Holding, Cooling }
        public Stage State { get; private set; } = Stage.Dormant;
        public float Progress => progress;
        public float Heat => heat;

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly int HeatId = Shader.PropertyToID("_Heat");
        static readonly int CharId = Shader.PropertyToID("_CharFade");
        static readonly int TimeId = Shader.PropertyToID("_TimeValue");
        static readonly int EdgeId = Shader.PropertyToID("_EdgeWidth");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        MaterialPropertyBlock block;
        float progress, heat, charFade, hold;
        float[] fillBase;
        bool wasBurning;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            fillBase = new float[FillLights?.Length ?? 0];
            for (int i = 0; i < fillBase.Length; i++) if (FillLights[i]) fillBase[i] = FillLights[i].intensity;
            Apply();
        }

        void Start()
        {
            if (AutoPlay) Play();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            switch (State)
            {
                case Stage.Igniting:
                    heat = Mathf.MoveTowards(heat, 1f, dt / .16f);
                    charFade = Mathf.MoveTowards(charFade, 1f, dt / .35f);
                    progress = Mathf.MoveTowards(progress, 1f, dt / Mathf.Max(.1f, IgniteSeconds));
                    if (progress >= 1f) { State = Stage.Holding; hold = 0f; }
                    break;
                case Stage.Holding:
                    hold += dt;
                    if (hold >= HoldSeconds) State = Stage.Cooling;
                    break;
                case Stage.Cooling:
                    heat = Mathf.MoveTowards(heat, 0f, dt / Mathf.Max(.1f, CoolSeconds));
                    charFade = Mathf.MoveTowards(charFade, 0f, dt / Mathf.Max(.1f, CharCoolSeconds));
                    if (heat <= 0f && charFade <= 0f)
                    {
                        progress = 0f;
                        State = Stage.Dormant;
                        OnExtinguished.Invoke();
                    }
                    break;
                default:
                    return;
            }
            Apply();
        }

        /// <summary>从头点燃；燃烧中再次调用不叠加。</summary>
        public void Play()
        {
            if (State == Stage.Igniting || State == Stage.Holding) return;
            State = Stage.Igniting;
            progress = 0f;
            if (heat < .05f) heat = 0f;
            charFade = Mathf.Max(charFade, 0f);
            OnIgnited.Invoke();
        }

        /// <summary>立刻复位（调试、读档、离开），不播冷却。</summary>
        public void ResetEffect()
        {
            State = Stage.Dormant;
            progress = heat = charFade = hold = 0f;
            if (Sparks) Sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (Sound) Sound.Stop();
            Apply();
        }

        void Apply()
        {
            if (Targets == null) return;
            float w = Mathf.Max(.001f, EdgeWidth);
            float mapped = Mathf.Lerp(-w, 1f + 4f * w, progress);
            foreach (var target in Targets)
            {
                if (!target) continue;
                target.GetPropertyBlock(block);
                block.SetFloat(ProgressId, mapped);
                block.SetFloat(HeatId, heat);
                block.SetFloat(CharId, charFade);
                block.SetFloat(TimeId, Time.unscaledTime);
                block.SetFloat(EdgeId, w);
                block.SetFloat(IntensityId, Intensity);
                target.SetPropertyBlock(block);
            }

            float flicker = .86f + .08f * Mathf.Sin(Time.unscaledTime * 4.6f) + .06f * Mathf.Sin(Time.unscaledTime * 9.1f);
            if (Glow)
            {
                Glow.enabled = heat > .001f;
                Glow.intensity = LightIntensity * heat * flicker;
                Glow.range = LightRange;
            }
            for (int i = 0; i < fillBase.Length; i++)
                if (FillLights[i]) { FillLights[i].intensity = fillBase[i] * heat; FillLights[i].enabled = heat > .001f; }
            if (Sparks)
            {
                var emission = Sparks.emission;
                emission.rateOverTime = Mathf.Lerp(8f, 42f, heat);
                bool emit = heat > .02f;
                if (emit && !Sparks.isEmitting) Sparks.Play();
                else if (!emit && Sparks.isEmitting) Sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (Sound)
            {
                Sound.volume = SoundVolume * heat;
                if (Sound.volume > .001f && !Sound.isPlaying && Sound.clip) Sound.Play();
                if (Sound.volume <= .001f && Sound.isPlaying) Sound.Stop();
            }
            wasBurning = heat > .001f;
        }
    }
}
