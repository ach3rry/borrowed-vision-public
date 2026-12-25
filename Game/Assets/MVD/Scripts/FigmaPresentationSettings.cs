using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Group9.MVD
{
    internal sealed class FigmaPresentationSettings : MonoBehaviour
    {
        readonly List<(FloatParameter exposure, float original)> grades = new();
        readonly Dictionary<AudioSource, float> unrouted = new();
        readonly Dictionary<string, float> busLevels = new();
        bool titleContext;
        Material titleBrightnessMaterial;
        readonly List<(Image image, Material original)> titleBrightnessImages = new();
        AudioSource music;
        AudioMixer mixer;
        AudioMixerGroup interaction;
        VolumeProfile extraProfile;
        float nextAudioRefresh;

        internal AudioSource PauseWorldScore()
        {
            if (titleContext || !music || !music.isPlaying) return null;
            music.Pause();
            return music;
        }

        /// <summary>标题美术是固定曝光；世界才吃亮度设置。监听器/音乐/世界曝光的分支由这个上下文决定。</summary>
        internal static void AttachTitle(Transform owner)
        {
            owner.gameObject.AddComponent<FigmaPresentationSettings>().titleContext = true;
        }

        internal static void AttachWorld(Transform owner)
        {
            owner.gameObject.AddComponent<FigmaPresentationSettings>().titleContext = false;
        }

        // 标题背景是 ScreenSpaceOverlay 的图，不吃相机 postExposure；改给背景版画材质做曝光乘法，而不是盖一层白纱。
        // “屏幕亮度”应读作曝光：白蒙版只会把版画洗灰，乘法保持黑位与对比度，跟世界 postExposure 同一 EV 映射。
        void BindTitleBrightness()
        {
            var shader = Resources.Load<Shader>("Shaders/TitleBrightnessUI");
            if (shader == null) throw new System.InvalidOperationException("缺少标题亮度 Shader：Resources/Shaders/TitleBrightnessUI。");
            titleBrightnessMaterial = new Material(shader) { name = "Title brightness (runtime)" };
            var background = transform.Find("Background");
            if (background == null) throw new System.InvalidOperationException("标题缺少 Background，无法绑定亮度。");
            foreach (var image in background.GetComponentsInChildren<Image>(true))
            {
                if (image == null) continue;
                titleBrightnessImages.Add((image, image.material));
                image.material = titleBrightnessMaterial;
            }
            if (titleBrightnessImages.Count == 0) throw new System.InvalidOperationException("标题 Background 没有可绑定亮度的 Image。");
        }

        void Start()
        {
            if (!titleContext) BindWorld();
            else
            {
                if (!FindAnyObjectByType<AudioListener>()) gameObject.AddComponent<AudioListener>();
                BindTitleBrightness();
            }
            music = gameObject.AddComponent<AudioSource>();
            const string track = "Audio/ExplorationNocturne";
            music.clip = Resources.Load<AudioClip>(track);
            if (!music.clip) throw new System.InvalidOperationException($"缺少背景音乐 {track}。");
            music.loop = true;
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            Apply();
            music.Play();
            AlphaPlayerSettings.Changed += Apply;
        }

        void BindWorld()
        {
            foreach (var volume in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (volume.gameObject.scene != gameObject.scene || !volume.sharedProfile ||
                    !volume.sharedProfile.TryGet<ColorAdjustments>(out _)) continue;
                if (volume.profile.TryGet<ColorAdjustments>(out var color) && color.postExposure.overrideState)
                    grades.Add((color.postExposure, color.postExposure.value));
            }
            if (grades.Count == 0)
            {
                var volume = gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                extraProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.profile = extraProfile;
                var color = extraProfile.Add<ColorAdjustments>();
                color.postExposure.Override(0f);
                grades.Add((color.postExposure, 0f));
            }

            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var group = source.outputAudioMixerGroup;
                if (!group || group.audioMixer.name != "TownSoundscape") continue;
                mixer = group.audioMixer;
                var groups = mixer.FindMatchingGroups("Interaction");
                if (groups.Length > 0) interaction = groups[0];
                foreach (var bus in new[] { "InteractionVolume", "EnvironmentVolume", "MusicVolume" })
                    if (mixer.GetFloat(bus, out float level)) busLevels.Add(bus, level);
                break;
            }
        }

        void Apply()
        {
            AudioListener.volume = AlphaPlayerSettings.Volume;
            if (music) music.volume = AlphaPlayerSettings.Music * .81f;
            // 世界用曝光；标题是纯 UI，用同值的压暗/提亮层，让「屏幕亮度」在两个界面都生效。
            float brightness = AlphaPlayerSettings.Brightness * 2f - 1f;
            foreach (var (exposure, original) in grades) exposure.value = original + brightness * 1.25f;
            // 与世界同一条曝光映射：EV = (brightness*2 - 1) * 1.25；仅是背景版画材质乘这个曝光，不碰菜单 UI。
            if (titleBrightnessMaterial != null)
                titleBrightnessMaterial.SetFloat("_Brightness", Mathf.Pow(2f, brightness * 1.25f));
            foreach (var (bus, original) in busLevels)
            {
                float value = bus == "MusicVolume" ? AlphaPlayerSettings.Music : AlphaPlayerSettings.Effects;
                mixer.SetFloat(bus, value <= .0001f ? -80f : Mathf.Max(-80f, original + 20f * Mathf.Log10(value)));
            }
            foreach (var (source, original) in unrouted)
                if (source) source.volume = original * AlphaPlayerSettings.Effects;
        }

        void Update()
        {
            if (titleContext || Time.unscaledTime < nextAudioRefresh) return;
            nextAudioRefresh = Time.unscaledTime + .8f;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source == music || source.gameObject.scene != gameObject.scene || source.outputAudioMixerGroup) continue;
                if (source.TryGetComponent<UnityEngine.Playables.PlayableDirector>(out var director) &&
                    director.playableAsset is UnityEngine.Timeline.TimelineAsset) continue;
                if (interaction) source.outputAudioMixerGroup = interaction;
                else if (unrouted.TryAdd(source, source.volume)) source.volume *= AlphaPlayerSettings.Effects;
            }
        }

        void OnDestroy()
        {
            AlphaPlayerSettings.Changed -= Apply;
            foreach (var (bus, original) in busLevels) mixer.SetFloat(bus, original);
            if (extraProfile) Destroy(extraProfile);
            if (titleBrightnessMaterial != null)
            {
                foreach (var (image, original) in titleBrightnessImages)
                    if (image != null && original != null) image.material = original;
                titleBrightnessImages.Clear();
                Destroy(titleBrightnessMaterial);
                titleBrightnessMaterial = null;
            }
        }
    }
}
