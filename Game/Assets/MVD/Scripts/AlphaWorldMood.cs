using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 小镇的三个时期（#71/#16/#9）：巨钟正常走时、停摆、修复之后。
    /// 正常与恢复都用场景里调好的那一套环境；停摆只在它的基础上做相对的加减——
    /// 不另存一套天空和曝光，全局氛围的调校权仍在场景生成器手里。
    /// </summary>
    public sealed class AlphaWorldMood : MonoBehaviour
    {
        [System.Serializable]
        public sealed class StallTint
        {
            [Tooltip("停摆时的雾色 = 场景雾色 × 这个。偏冷一点点，表示压下来的天。")]
            public Color FogTint = new Color(.88f, .92f, .98f, 1f);
            [Tooltip("停摆时雾浓度的倍率。")]
            public float FogScale = 1.18f;
            [Tooltip("停摆时环境光的倍率。")]
            public float AmbientScale = .86f;
            [Tooltip("停摆时主光（月亮或天光）的倍率。")]
            public float SunScale = .82f;
        }

        public TownClockLandmark Clock;
        [Tooltip("八点的三响；挂在巨钟上的空间声源。")]
        public AudioSource Chime;
        [Tooltip("修好之后工厂的汽笛。")]
        public AudioSource Whistle;
        [Tooltip("停摆时收起的东西：窗光、烟囱的烟。留空则按名字与材质自动收集。")]
        public GameObject[] SleepingInStall = System.Array.Empty<GameObject>();
        public StallTint Stalled = new StallTint();
        [Tooltip("修复之后钟面走动的速度：一秒走多少分钟。0 = 不走。")]
        public float RestoredMinutesPerSecond = 1.5f;

        static readonly string[] SleepMarkers = { "WindowGlow", "Emi_SilWindow", "WinGlow_", "WinStreak", "WarmWindow" };

        public AlphaWorldPeriod Period { get; private set; } = AlphaWorldPeriod.Stalled;
        public bool Captured { get; private set; }
        bool applied;

        Color fogColor, skyColor, equatorColor, groundColor, flatColor;
        float fogDensity, fogEnd, ambientIntensity, reflectionIntensity, sunIntensity;
        Color sunColor;
        Light sun;
        int hour = 8, minute;
        float minuteFraction;
        readonly List<AlphaPeriodSound> sounds = new List<AlphaPeriodSound>();
        readonly List<GameObject> sleeping = new List<GameObject>();
        readonly List<(Renderer pane, MaterialPropertyBlock original)> windows = new();
        MaterialPropertyBlock darkGlass;

        /// <summary>把场景里现在的环境记成「正常 / 恢复」的基准。必须在第一次切到停摆之前调。</summary>
        public void Capture()
        {
            if (Captured) return;
            darkGlass = new MaterialPropertyBlock();
            fogColor = RenderSettings.fogColor;
            fogDensity = RenderSettings.fogDensity;
            fogEnd = RenderSettings.fogEndDistance;
            ambientIntensity = RenderSettings.ambientIntensity;
            reflectionIntensity = RenderSettings.reflectionIntensity;
            flatColor = RenderSettings.ambientLight;
            skyColor = RenderSettings.ambientSkyColor;
            equatorColor = RenderSettings.ambientEquatorColor;
            groundColor = RenderSettings.ambientGroundColor;
            sun = RenderSettings.sun;
            if (sun != null) { sunIntensity = sun.intensity; sunColor = sun.color; }
            sleeping.Clear();
            if (SleepingInStall != null)
                foreach (var item in SleepingInStall)
                    if (item != null) sleeping.Add(item);
            if (sleeping.Count == 0) CollectSleepers();
            sounds.Clear();
            sounds.AddRange(FindObjectsByType<AlphaPeriodSound>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Captured = true;
        }

        /// <summary>亮着的窗子：按名字与材质认，认不出来就不动。只收 renderer，不改共享材质。</summary>
        void CollectSleepers()
        {
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.scene.IsValid()) continue;
                // 临街暖窗本身封住窗洞。停摆只熄灭玻璃的自发光，保留深度和遮挡。
                if (renderer.name == "WarmWindow" || (renderer.sharedMaterial &&
                    renderer.sharedMaterial.name.Contains("Emi_SilWindow")))
                {
                    var original = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original);
                    windows.Add((renderer, original.isEmpty ? null : original));
                    continue;
                }
                bool match = false;
                foreach (var marker in SleepMarkers)
                {
                    if (renderer.name.Contains(marker)) { match = true; break; }
                    var material = renderer.sharedMaterial;
                    if (material != null && material.name.Contains(marker)) { match = true; break; }
                }
                if (match) sleeping.Add(renderer.gameObject);
            }
        }

        public void Apply(AlphaWorldPeriod period)
        {
            if (!Captured) Capture();
            bool stalled = period == AlphaWorldPeriod.Stalled;
            RenderSettings.fogColor = stalled ? fogColor * Stalled.FogTint : fogColor;
            RenderSettings.fogDensity = stalled ? fogDensity * Stalled.FogScale : fogDensity;
            RenderSettings.fogEndDistance = stalled ? fogEnd / Mathf.Max(.2f, Stalled.FogScale) : fogEnd;
            float scale = stalled ? Stalled.AmbientScale : 1f;
            RenderSettings.ambientIntensity = ambientIntensity * scale;
            RenderSettings.reflectionIntensity = reflectionIntensity * scale;
            RenderSettings.ambientLight = flatColor * scale;
            RenderSettings.ambientSkyColor = skyColor * scale;
            RenderSettings.ambientEquatorColor = equatorColor * scale;
            RenderSettings.ambientGroundColor = groundColor * scale;
            if (sun != null)
            {
                sun.intensity = sunIntensity * (stalled ? Stalled.SunScale : 1f);
                sun.color = sunColor;
            }
            foreach (var item in sleeping)
                if (item != null) item.SetActive(!stalled);
            foreach (var (pane, original) in windows)
            {
                if (!pane) continue;
                if (stalled)
                {
                    pane.GetPropertyBlock(darkGlass);
                    darkGlass.SetColor("_EmissionColor", Color.black);
                    darkGlass.SetColor("_BaseColor", new Color(.105f, .13f, .16f, 1f));
                    pane.SetPropertyBlock(darkGlass);
                }
                else pane.SetPropertyBlock(original);
            }
            Period = period;
            applied = true;
            foreach (var sound in sounds)
                if (sound != null && sound.Source != null)
                {
                    bool audible = sound.AudibleIn(period);
                    if (audible && !sound.Source.isPlaying) sound.Source.Play();
                    else if (!audible && sound.Source.isPlaying) sound.Source.Stop();
                }
        }

        /// <summary>自由漫游：回到场景原本的样子——正常的环境，钟在走，指着八点。</summary>
        public void FreeRoam()
        {
            Apply(AlphaWorldPeriod.Normal);
            hour = 8;
            minuteFraction = 0f;
            if (Clock != null)
            {
                Clock.SetDialTime(8, 0);
                Clock.SetRunning(true);
            }
        }

        public void SetClock(int hourOfDay, int minutes)
        {
            hour = ((hourOfDay % 12) + 12) % 12;
            minute = Mathf.Clamp(minutes, 0, 59);
            minuteFraction = minute;
            if (Clock != null) Clock.SetDialTime(hour, minute);
        }

        public void SetClockRunning(bool running)
        {
            if (Clock != null) Clock.SetRunning(running);
        }

        /// <summary>八点：钟面拨到八点，连响三下。停摆时期叫它也不响——那一声响不起来正是问题所在。</summary>
        public void StrikeEight()
        {
            SetClock(8, 0);
            if (Clock != null)
            {
                Clock.SetRunning(true);
                Clock.StrikeThree();
            }
            if (Chime != null && Chime.clip != null && !Chime.isPlaying) Chime.Play();
        }

        /// <summary>修复之后工厂的汽笛：只响这一次。</summary>
        public void BlowWhistle()
        {
            if (Whistle != null && Whistle.clip != null) Whistle.Play();
        }

        void Update()
        {
            if (Period != AlphaWorldPeriod.Restored || RestoredMinutesPerSecond <= 0f || Clock == null) return;
            minuteFraction += Time.deltaTime * RestoredMinutesPerSecond;
            while (minuteFraction >= 60f)
            {
                minuteFraction -= 60f;
                hour = (hour + 1) % 12;
            }
            Clock.SetDialTime(hour, Mathf.FloorToInt(minuteFraction));
        }
    }
}
