using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD
{
    /// <summary>
    /// L01 / L02 两套光照：数值取自开发包 LightingAudio.json 的相对权重（不是绝对光强），
    /// 实机映射后只改灯与后处理，不改材质。F5 切换，选择记在 PlayerPrefs，重开实验室沿用。
    /// </summary>
    public sealed class AnthonyLightingPresets : MonoBehaviour
    {
        const string Key = "AnthonyLab.Lighting";
        public Volume Volume;
        public Light Sun;
        public Light[] Lamps;

        ColorAdjustments color;
        Bloom bloom;
        string mode = "L02";

        static readonly (string id, float sky, float window, float lamp, float exposure, float contrast,
            float saturation, float bloom, float fog)[] Presets =
        {
            ("L01", 75, 75, 25, 0f, 5, -8, 8, 5),
            ("L02", 45, 65, 65, -.15f, 15, -12, 15, 8),
        };

        void Start()
        {
            if (!Volume) Volume = FindAnyObjectByType<Volume>();
            if (Volume && Volume.sharedProfile)
                Volume.sharedProfile = Instantiate(Volume.sharedProfile);   // 不改全局共享 profile
            Bind();
            mode = PlayerPrefs.GetString(Key, "L02");
            Apply(mode);
        }

        /// <summary>取得 Volume 里的调色与 Bloom，并补齐灯的引用；编辑模式截图用临时的后期副本调用。</summary>
        public void Bind()
        {
            color = null;
            bloom = null;
            if (Volume && Volume.sharedProfile)
            {
                Volume.sharedProfile.TryGet(out color);
                Volume.sharedProfile.TryGet(out bloom);
            }
            if (!Sun) Sun = RenderSettings.sun;
            if (Lamps == null || Lamps.Length == 0)
                Lamps = FindObjectsByType<Light>(FindObjectsSortMode.None)
                    .Where(l => l.type == LightType.Point).ToArray();
        }

        bool neutral;

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f5Key.wasPressedThisFrame) { neutral = false; Apply(mode == "L02" ? "L01" : "L02"); }
            if (keyboard.f6Key.wasPressedThisFrame) { neutral = !neutral; if (neutral) ApplyNeutral(); else Apply(mode); }
        }

        /// <summary>美术检查：中性白平衡、平坦曝光、关掉雾/Bloom/颗粒，暗部能看清材质；不动保存的 L01/L02。</summary>
        public void ApplyNeutral()
        {
            neutral = true;
            foreach (var lamp in Lamps) if (lamp) lamp.intensity = 1.8f;
            if (Sun) { Sun.intensity = 1.1f; Sun.color = Color.white; }
            if (color)
            {
                color.postExposure.overrideState = true; color.postExposure.value = 0f;
                color.contrast.overrideState = true; color.contrast.value = 0f;
                color.saturation.overrideState = true; color.saturation.value = 0f;
            }
            if (bloom) { bloom.intensity.overrideState = true; bloom.intensity.value = 0f; }
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .57f, .6f);
            RenderSettings.ambientEquatorColor = new Color(.38f, .38f, .38f);
            RenderSettings.ambientGroundColor = new Color(.22f, .2f, .18f);
        }

        public void Apply(string id)
        {
            var preset = Presets.First(p => p.id == id);
            mode = id;
            PlayerPrefs.SetString(Key, id);
            // 以 L02 的 window/lamp 为 1：L01 更靠天光、更暗的灯。
            float windowScale = preset.window / 65f, lampScale = preset.lamp / 65f;
            foreach (var lamp in Lamps)
                if (lamp) lamp.intensity = lamp.name.Contains("window") ? 2.2f * windowScale : 2.2f * lampScale;
            if (Sun)
            {
                Sun.intensity = 1.15f * (preset.sky / 45f);
                Sun.color = Color.Lerp(new Color(1f, .92f, .8f), new Color(.88f, .93f, 1f), id == "L01" ? .55f : 0f);
            }
            if (color)
            {
                color.active = true;
                color.postExposure.overrideState = true;
                color.postExposure.value = preset.exposure;
                color.contrast.overrideState = true;
                color.contrast.value = preset.contrast;
                color.saturation.overrideState = true;
                color.saturation.value = preset.saturation;
            }
            if (bloom)
            {
                bloom.active = true;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = preset.bloom / 100f * .6f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = preset.fog / 1000f;
            RenderSettings.fogColor = new Color(.44f, .46f, .5f);
        }
    }
}
