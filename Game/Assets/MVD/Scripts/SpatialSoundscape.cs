using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Group9.MVD
{
    public sealed class SpatialSoundscape : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public AudioMixer Mixer;
        public AudioMixerGroup EnvironmentGroup, VoiceGroup, InteractionGroup, MusicGroup;
        public AudioClip Rain, Wind, City, Bell, Canopy, Interior, ArchiveAir, Paper, Clock, DistantHorn, Train, Device;
        public AudioClip WetStep, WoodStep, ConcreteStep, Door, Switch, Page, Broadcast;
        public float CurrentIndoorBlend { get; private set; }
        public string CurrentSurface { get; private set; } = "wet_stone";
        public string LastStepSurface { get; private set; }
        public bool RadioOn { get; private set; }
        public bool RadioSuppressed { get; private set; }
        public AudioSource RainSource { get; private set; }
        public AudioSource WindSource { get; private set; }
        public AudioSource CanopySource { get; private set; }
        public AudioSource InteriorSource { get; private set; }
        public AudioSource ArchiveSource { get; private set; }
        public AudioSource FootstepSource { get; private set; }
        public AudioSource BroadcastSource { get; private set; }
        public AudioSource InteractionSource { get; private set; }
        public AudioSource TrainSource { get; private set; }
        public AudioSource PaperSource { get; private set; }
        public bool IsBroadcasting => BroadcastSource != null && BroadcastSource.isPlaying;
        AudioSource city, bell, clock, horn, device;
        AudioLowPassFilter rainFilter;

        // —— 书店声学锚点（2026-11-24 参数化）：默认值 = Town_Immersive 原硬编码值，行为不变。
        //    V03 的书店在 z=18（临街面 z=11），由 P1GameplayWire 改写这三项。——
        [Tooltip("书店「檐下」区域判定 (xMin, xMax, zMin, zMax)：雨棚声、室内混音的开关范围")]
        public Vector4 BookshopZone = new Vector4(-52.5f, -45.5f, 7.2f, 11f);
        [Tooltip("书店雨棚滴水声源的世界坐标")]
        public Vector3 CanopyPosition = new Vector3(-49, 3, 6);
        [Tooltip("旧广播声源的世界坐标（收音机所在处）")]
        public Vector3 BroadcastPosition = new Vector3(-46, 1.2f, 9.8f);
        [Tooltip("降雨可闻：Start 时跟随场景里 RainyWeather 组件的存在与启用状态（#16/#44）")]
        public bool RainAudible { get; private set; }
        [Tooltip("地下酒馆「室内」区域 (xMin, xMax, zMin, zMax)：室内混音与木地板脚步")]
        public Vector4 TavernZone = new Vector4(-23.5f, -12.5f, -16.5f, -8.4f);
        [Tooltip("旅馆二楼客房「室内」区域：室内混音与木地板脚步")]
        public Vector4 HotelRoomZone = new Vector4(-40.3f, -35.7f, -19.8f, -16.2f);
        Vector3 previous;
        float distance, bookBlend, archiveBlend, awningBlend, tavernBlend, hotelBlend, nextBroadcast;
        float gust = 1f, gustTarget = 1f, nextGust;
        PerspectiveId lastPerspective;

        void Start()
        {
            if (Game == null || Game.Player == null || Mixer == null || EnvironmentGroup == null ||
                VoiceGroup == null || InteractionGroup == null || MusicGroup == null)
                throw new InvalidOperationException("空间音景缺少玩家或真实 AudioMixer 分组。");
            RequireClip(WetStep, nameof(WetStep)); RequireClip(WoodStep, nameof(WoodStep));
            RequireClip(ConcreteStep, nameof(ConcreteStep)); RequireClip(Door, nameof(Door));
            RequireClip(Switch, nameof(Switch)); RequireClip(Page, nameof(Page));
            RequireClip(Broadcast, nameof(Broadcast));
            RainSource = Loop("街道细雨", Rain, EnvironmentGroup);
            var weather = FindAnyObjectByType<RainyWeather>();
            RainAudible = weather != null && weather.isActiveAndEnabled;
            rainFilter = RainSource.gameObject.AddComponent<AudioLowPassFilter>();
            WindSource = Loop("街道微风", Wind, EnvironmentGroup);
            city = Loop("远处城市", City, EnvironmentGroup);
            bell = Loop("远钟", Bell, EnvironmentGroup, new Vector3(85, 14, 25), 180);
            CanopySource = Loop("书店雨棚", Canopy, EnvironmentGroup, CanopyPosition, 12);
            InteriorSource = Loop("书店室内", Interior, EnvironmentGroup);
            ArchiveSource = Loop("档案室空气", ArchiveAir, EnvironmentGroup);
            clock = Loop("档案室机械钟", Clock, EnvironmentGroup, new Vector3(78, 2, 10), 28);
            horn = Loop("钟楼方向远鸣", DistantHorn, EnvironmentGroup, new Vector3(85, 5, 25), 180);
            TrainSource = Loop("站长旧列车记忆", Train, EnvironmentGroup, new Vector3(18, 1, -30), 140);
            PaperSource = Loop("管理员纸页记忆", Paper, EnvironmentGroup);
            device = Loop("管理员编号设备", Device, EnvironmentGroup);
            FootstepSource = Source("接地脚步", InteractionGroup);
            InteractionSource = Source("近场交互", InteractionGroup);
            BroadcastSource = Source("旧广播", VoiceGroup);
            BroadcastSource.spatialBlend = 1;
            BroadcastSource.transform.position = BroadcastPosition;
            BroadcastSource.minDistance = 9; BroadcastSource.maxDistance = 100;
            BroadcastSource.rolloffMode = AudioRolloffMode.Linear;
            BroadcastSource.volume = .65f;
            var radioFilter = BroadcastSource.gameObject.AddComponent<AudioHighPassFilter>();
            radioFilter.cutoffFrequency = 340;
            BroadcastSource.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2600;
            previous = Game.Player.transform.position;
            lastPerspective = Game.State.ActivePerspective;
            nextBroadcast = Time.time + 16;
            if (RadioOn) PlayBroadcast();
        }

        static void RequireClip(AudioClip clip, string label)
        {
            if (clip == null) throw new InvalidOperationException("空间音景缺少音频：" + label);
        }

        AudioSource Source(string label, AudioMixerGroup group)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false; source.outputAudioMixerGroup = group;
            source.dopplerLevel = 0; source.volume = 0;
            return source;
        }

        AudioSource Loop(string label, AudioClip clip, AudioMixerGroup group, Vector3? location = null, float range = 40)
        {
            if (clip == null) throw new InvalidOperationException("空间音景缺少音频：" + label);
            AudioSource source = Source(label, group);
            source.clip = clip; source.loop = true;
            if (location.HasValue)
            {
                source.transform.position = location.Value; source.spatialBlend = 1;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 4; source.maxDistance = range;
            }
            source.Play();
            return source;
        }

        void Update()
        {
            if (RainSource == null) return;
            Vector3 p = Game.Player.transform.position;
            // 空间边界先求连续权重，再平滑，门槛处不会逐帧切换音轨。
            float book = Region(p, BookshopZone.x, BookshopZone.y, BookshopZone.z, BookshopZone.w, .6f);
            float archive = Region(p, 65, 86, -15, 15, 1.4f);
            // 地下酒馆与旅馆客房此前不在任何室内判定内（Region 旧 Y 界 [-1,4] 覆盖不到），
            // 玩家在那里一直听街面、踩湿石。Y 界按各自地板高度给定（#16）。
            float tavern = Region(p, TavernZone.x, TavernZone.y, TavernZone.z, TavernZone.w, .6f, -3f, 0f);
            float hotel = Region(p, HotelRoomZone.x, HotelRoomZone.y, HotelRoomZone.z, HotelRoomZone.w, .5f, 3f, 7f);
            // 檐下带 = 书店区外侧、宽 CanopyDepth 的一条（默认值下恰为 z∈[5,7]，与原硬编码完全一致）
            float canopy = Region(p, BookshopZone.x, BookshopZone.y, BookshopZone.z - 2.2f, BookshopZone.z - .2f, .7f) * (1 - book);
            float fade = 1 - Mathf.Exp(-Time.deltaTime * 3.5f);
            bookBlend = Mathf.Lerp(bookBlend, book, fade);
            archiveBlend = Mathf.Lerp(archiveBlend, archive, fade);
            awningBlend = Mathf.Lerp(awningBlend, canopy, fade);
            tavernBlend = Mathf.Lerp(tavernBlend, tavern, fade);
            hotelBlend = Mathf.Lerp(hotelBlend, hotel, fade);
            CurrentIndoorBlend = Mathf.Max(bookBlend, archiveBlend, tavernBlend, hotelBlend);
            float outside = 1 - CurrentIndoorBlend;
            bool square = p.x > -20 && p.x < 24;
            Fade(RainSource, RainAudible ? .45f * outside + .095f * bookBlend + .025f * archiveBlend : 0f);
            rainFilter.cutoffFrequency = Mathf.Lerp(12000, 650, CurrentIndoorBlend);
            // 慢速阵风包络：8~14s 重掷一次目标，平滑逼近——风是起伏的，不是恒定底层（#16）。
            if (Time.time >= nextGust) { gustTarget = UnityEngine.Random.Range(.55f, 1.25f); nextGust = Time.time + UnityEngine.Random.Range(8f, 14f); }
            gust = Mathf.Lerp(gust, gustTarget, fade * .35f);
            Fade(WindSource, (square ? .40f : .19f) * outside * gust + .025f * archiveBlend);
            Fade(city, .17f * outside);
            Fade(bell, .23f * outside);
            Fade(CanopySource, RainAudible ? .64f * awningBlend : 0f);
            Fade(InteriorSource, .30f * bookBlend + .26f * tavernBlend + .24f * hotelBlend);
            Fade(ArchiveSource, .24f * archiveBlend);
            Fade(clock, .35f * archiveBlend);
            Fade(horn, (square ? .30f : .10f) * outside);
            bool station = Game.State.ActivePerspective == PerspectiveId.StationMaster;
            bool archivist = Game.State.ActivePerspective == PerspectiveId.Archivist;
            Fade(TrainSource, station ? .38f * (1 - CurrentIndoorBlend * .8f) : 0);
            Fade(PaperSource, archivist ? .16f + archiveBlend * .14f : .07f * archiveBlend);
            Fade(device, archivist ? .18f : 0);
            if (lastPerspective != Game.State.ActivePerspective)
            {
                lastPerspective = Game.State.ActivePerspective;
                if (station && !RadioSuppressed) { PlayBroadcast(); nextBroadcast = Time.time + 47; }
                else if (!RadioOn) BroadcastSource.Stop();
            }
            if (!RadioSuppressed && (RadioOn || station) && Time.time >= nextBroadcast)
            {
                PlayBroadcast(); nextBroadcast = Time.time + 47;
            }
            CurrentSurface = book > .5f || tavern > .5f || hotel > .5f ? "wood" : archive > .5f ? "concrete" : "wet_stone";
            Vector3 motion = p - previous; previous = p; motion.y = 0;
            bool grounded = Game.Player.Body != null && Game.Player.Body.isGrounded;
            if (Game.Mode != GameplayMode.Explore || !grounded || motion.magnitude > 1)
            { distance = 0; return; }
            distance += motion.magnitude;
            if (distance >= 1.65f)
            {
                distance %= 1.65f;
                LastStepSurface = CurrentSurface;
                AudioClip clip = CurrentSurface == "wood" ? WoodStep : CurrentSurface == "concrete" ? ConcreteStep : WetStep;
                FootstepSource.volume = .54f;
                FootstepSource.pitch = UnityEngine.Random.Range(.94f, 1.06f);
                FootstepSource.PlayOneShot(clip);
            }
        }

        static float Region(Vector3 p, float left, float right, float front, float back, float feather,
                            float yMin = -1f, float yMax = 4f)
        {
            if (p.y < yMin || p.y > yMax) return 0;
            float x = Mathf.Min(p.x - left, right - p.x);
            float z = Mathf.Min(p.z - front, back - p.z);
            return Mathf.SmoothStep(0, 1, Mathf.Clamp01((Mathf.Min(x, z) + feather) / (2 * feather)));
        }

        static void Fade(AudioSource source, float volume)
        {
            source.volume = Mathf.MoveTowards(source.volume, volume, Time.deltaTime * .7f);
            // 目标静音的循环在降到 0 后暂停、省出声道；恢复时从暂停点续播，循环无缝（#16）。
            if (volume <= .001f) { if (source.isPlaying && source.volume <= .001f) source.Pause(); }
            else if (!source.isPlaying) source.UnPause();
        }

        public void PlayInteraction(string kind)
        {
            if (InteractionSource == null) return;
            AudioClip clip = kind == "door" ? Door : kind == "page" || kind == "paper" || kind == "clue" ? Page : Switch;
            InteractionSource.volume = .60f;
            InteractionSource.PlayOneShot(clip);
        }

        public void SetRadio(bool on)
        {
            RadioOn = on;
            RadioSuppressed = !on;
            if (on) { PlayBroadcast(); nextBroadcast = Time.time + 47; }
            else if (BroadcastSource != null) BroadcastSource.Stop();
        }

        public void RestoreRadio(bool on, bool explicitlyOff)
        {
            if (on && explicitlyOff) throw new ArgumentException("收音机开启状态不能同时标记为显式关闭。");
            RadioOn = on;
            RadioSuppressed = explicitlyOff;
            nextBroadcast = Time.time + 16;
            if (BroadcastSource != null) BroadcastSource.Stop();
            if (on) PlayBroadcast();
        }

        public void PlayBroadcast()
        {
            if (BroadcastSource == null || RadioSuppressed) return;
            if (Broadcast == null) throw new InvalidOperationException("缺少旧车站广播录音。");
            if (!BroadcastSource.isPlaying) { BroadcastSource.clip = Broadcast; BroadcastSource.Play(); }
        }

        public void ApplyVolumes(float environment, float voice, float interaction, float music)
        {
            if (Mixer == null) throw new InvalidOperationException("缺少 AudioMixer。");
            SetVolume("EnvironmentVolume", environment); SetVolume("VoiceVolume", voice);
            SetVolume("InteractionVolume", interaction); SetVolume("MusicVolume", music);
        }

        void SetVolume(string parameter, float value)
        {
            float db = value <= .0001f ? -80 : 20 * Mathf.Log10(Mathf.Clamp01(value));
            if (!Mixer.SetFloat(parameter, db)) throw new InvalidOperationException("AudioMixer 未暴露参数：" + parameter);
        }
    }
}
