using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Group9.MVD
{
    /// <summary>
    /// 修钟后的三幕绘本。没有暂停：只留「跳过」和「下一句」——空格 / E / 回车、点画面任意处或右下箭头都推进，
    /// 走到镜头末尾也会自动翻。上层叠层（背包等）占着输入时由 <see cref="Suspend"/> 暂挂时间线，这不是玩家暂停。
    ///
    /// 结局调色与声音都在这里统一：
    /// - 三幕共用 StoryInk 里的同一套暖褐调色（降饱和、偏暖、暗部略提、暗角、纸纹、内框）；只有曝光与饱和度
    ///   按幕微调，把第三幕较亮、较「动漫」的画面拉回前两幕的版画感。
    /// - Timeline 自己会按 clip 的 easeIn/easeOut 给音轨权重（ScheduleRuntimeClip），但 Wind 开头 0–3 秒是一段强阵风：
    ///   1.8 秒淡入结束时恰好最响，就是用户听到的开场「刷」。这里再叠加一层自己的包络，并把 Town wind 的前
    ///   WindLeadIn 秒整段让掉，之后再淡回环境声；两层权重相乘只会更柔，不会更响。各轨音量仍乘玩家设置。
    /// </summary>
    public sealed class EndingIllustration
    {
        // 音量基准：Music 乘 AlphaPlayerSettings.Music，其余环境声乘 Effects（与设置面板的两条滑杆一致）。
        const float MusicLevel = .30f;
        const float AmbientLevel = .11f;
        const float WindLevel = .06f;
        // 开场「刷」的风声整段让掉：前 5 秒静音，再从 0 淡入（淡入时长取 clip 的 easeInDuration）。
        const float WindLeadIn = 5f;
        const float DefaultFade = .8f;

        sealed class Voice
        {
            public AudioSource Source;
            public string Name;
            public bool Wind;
            public double Start, End;
            public float FadeIn, FadeOut, LeadIn, Level;

            /// <summary>从 0 淡入、到末尾淡出的音量包络；时间用时间线自己的秒数。</summary>
            public float Weight(double time)
            {
                if (time < Start + LeadIn || time >= End) return 0f;
                float rise = FadeIn <= .001f ? 1f :
                    Mathf.SmoothStep(0f, 1f, (float)((time - Start - LeadIn) / FadeIn));
                float fall = FadeOut <= .001f ? 1f :
                    Mathf.SmoothStep(0f, 1f, (float)((End - time) / FadeOut));
                return rise * fall;
            }
        }

        readonly Canvas canvas;
        readonly RawImage image;
        readonly Text caption;
        readonly CanvasGroup print;
        readonly Material ink;
        readonly PlayableDirector director;
        readonly AudioSource worldScore;
        readonly List<Voice> voices = new();
        readonly TimelineClip[] shots;
        readonly Action advance;
        int index;
        bool suspended;

        /// <summary>输入层被上层叠层挡住（不是玩家暂停）。</summary>
        public bool Suspended => suspended;
        public double Time => director.time;
        public double Duration => director.duration;

        public EndingIllustration(Transform parent, Sprite arrow, Action advance, Action skip)
        {
            this.advance = advance;
            canvas = BVUi.CreateCanvas(parent.parent, "EndingNarrative");
            canvas.sortingOrder = 52;
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var bg = BVUi.Img(canvas.transform, "Black", null, Color.black);
            BVUi.Stretch(bg.rectTransform);
            var sheet = BVUi.Place(BVUi.Node(bg.transform, "Sheet"), Vector2.one * .5f, new Vector2(1920,1080), Vector2.zero);
            print = sheet.gameObject.AddComponent<CanvasGroup>();
            var paper = BVUi.Node(sheet, "Paper").gameObject.AddComponent<RawImage>();
            paper.texture = Resources.Load<Texture2D>("UI/Ending/Paper");
            paper.uvRect = new Rect(0,0,1920f/700,1080f/91);
            paper.raycastTarget = false;
            BVUi.Stretch(paper.rectTransform);
            // 点画面任意处 = 下一句；右下箭头只是看得见的提示，跳过按钮叠在它下面。
            var surface = BVUi.Btn(sheet, "Advance", null, null, "", 1, Color.clear, Color.clear);
            surface.transition = Selectable.Transition.None;
            BVUi.Stretch((RectTransform)surface.transform);
            surface.onClick.AddListener(advance.Invoke);
            var rule = BVUi.Img(sheet, "Rule", null, BVUi.Hex("#745B40"));
            BVUi.Place(rule.rectTransform, Vector2.up, new Vector2(1892,1),new Vector2(960,-756));
            image = BVUi.Node(sheet,"Illustration").gameObject.AddComponent<EndingPlate>();
            ink = new Material(Resources.Load<Shader>("UI/Ending/StoryInk"));
            image.material = ink;
            image.raycastTarget = false;
            var gold = BVUi.Hex("#B39770");
            caption = BVUi.Txt(sheet,"Narration","",34,BVUi.Hex("#E8D9BB"),TextAnchor.MiddleLeft);
            caption.font = BVUi.BodyFont();
            caption.lineSpacing = 1.18f;
            BVUi.Place(caption.rectTransform,Vector2.up,new Vector2(1400,146),new Vector2(926,-871));
            var next = BVUi.Btn(sheet,"Next",null,null,arrow ? "" : "›",36,gold,Color.clear);
            BVUi.Place((RectTransform)next.transform,Vector2.up,new Vector2(80,64),new Vector2(1813,-902));
            if (arrow)
            {
                var mark = BVUi.Img(next.transform,"Arrow",arrow,gold);
                mark.color = gold;
                BVUi.Place(mark.rectTransform,Vector2.one*.5f,new Vector2(32,20),Vector2.zero);
            }
            next.onClick.AddListener(advance.Invoke);
            var stop = BVUi.Btn(sheet,"Skip",null,null,"跳过",21,gold,Color.clear);
            BVUi.Place((RectTransform)stop.transform,Vector2.up,new Vector2(116,60),new Vector2(1814,-1026));
            stop.onClick.AddListener(skip.Invoke);
            foreach (var button in sheet.GetComponentsInChildren<Button>())
                button.navigation = new Navigation { mode = Navigation.Mode.None };

            var timeline = Resources.Load<TimelineAsset>("UI/Ending/Storybook");
            shots = timeline.GetOutputTracks().OfType<PlayableTrack>().Single().GetClips().OrderBy(c=>c.start).ToArray();
            director = canvas.gameObject.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
            director.extrapolationMode = DirectorWrapMode.Hold;
            director.playableAsset = timeline;
            foreach (var track in timeline.GetOutputTracks().OfType<AudioTrack>())
            {
                var source = canvas.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                var clips = track.GetClips().OrderBy(c => c.start).ToArray();
                var voice = new Voice { Source = source, Name = track.name };
                if (clips.Length > 0)
                {
                    voice.Start = clips[0].start;
                    voice.End = clips[clips.Length - 1].end;
                    // 烘焙时写进 clip 的 easeIn/easeOut 就是这里的淡入淡出秒数；旧资产缺省时至少 .8 秒。
                    voice.FadeIn = Mathf.Max(DefaultFade, (float)clips[0].easeInDuration);
                    voice.FadeOut = Mathf.Max(DefaultFade, (float)clips[clips.Length - 1].easeOutDuration);
                    var asset = clips[0].asset as AudioPlayableAsset;
                    voice.Wind = track.name == "Town wind" ||
                        (asset != null && asset.clip != null && asset.clip.name == "Wind");
                }
                else
                {
                    voice.Start = 0;
                    voice.End = timeline.duration;
                }
                if (voice.Wind) voice.LeadIn = WindLeadIn;
                voices.Add(voice);
                director.SetGenericBinding(track, source);
            }
            var settings = Object.FindAnyObjectByType<FigmaPresentationSettings>();
            if (settings) worldScore = settings.PauseWorldScore();
            ApplyLevels();
            AlphaPlayerSettings.Changed += ApplyLevels;
            director.Play();
        }

        void ApplyLevels()
        {
            foreach (var voice in voices)
            {
                if (voice.Name == "Narration") voice.Level = 0f;
                else if (voice.Name == "Music") voice.Level = MusicLevel * AlphaPlayerSettings.Music;
                else voice.Level = (voice.Wind ? WindLevel : AmbientLevel) * AlphaPlayerSettings.Effects;
            }
            ApplyVolumes();
        }

        /// <summary>按时间线当前时刻给每条音轨套上淡入淡出包络；设置改变时也会重算。</summary>
        void ApplyVolumes()
        {
            double now = director != null ? director.time : 0;
            foreach (var voice in voices)
                if (voice.Source) voice.Source.volume = voice.Level * voice.Weight(now);
        }

        /// <summary>测试 / 自检：当前时间线时刻某条音轨的 AudioSource 音量；没有这条轨返回 -1。</summary>
        public float TrackVolume(string name)
        {
            foreach (var voice in voices)
                if (voice.Name == name) return voice.Source ? voice.Source.volume : 0f;
            return -1f;
        }

        /// <summary>测试 / 自检：每条音轨的当前状态（档位、起止、淡入淡出、包络权重、实际音量）。</summary>
        public string DescribeAudio()
        {
            double now = director != null ? director.time : 0;
            var parts = new List<string>();
            foreach (var voice in voices)
                parts.Add($"{voice.Name}: level={voice.Level:0.####} t={now:0.###} start={voice.Start:0.##} end={voice.End:0.##} " +
                    $"lead={voice.LeadIn:0.##} fadeIn={voice.FadeIn:0.##} fadeOut={voice.FadeOut:0.##} " +
                    $"w={voice.Weight(now):0.####} vol={(voice.Source ? voice.Source.volume : 0f):0.#####}");
            return string.Join(" | ", parts);
        }

        public void Present(int line)
        {
            index = line;
            var clip = shots[index];
            var shot = (EndingShot)clip.asset;
            BVUi.Place(image.rectTransform,Vector2.up,shot.Window,new Vector2(960,-384));
            ink.SetFloat("_Shot",(int)shot.Scene);
            ink.SetVector("_Window",new Vector4(shot.Window.x,shot.Window.y,0,0));
            for (int i=0;i<3;i++) ink.SetTexture("_Plate"+i,shot.Plates[i]);
            if (Time < clip.start || Time >= clip.end)
            {
                director.time = clip.start;
                director.Evaluate();
            }
            Draw();
        }

        public void Reveal(string text) => caption.text = text;

        /// <summary>上层叠层占住输入（不是玩家暂停）：关掉点按、暂挂时间线；松开后原时刻继续。</summary>
        public void Suspend(bool value)
        {
            if (value == suspended) return;
            suspended = value;
            canvas.GetComponent<GraphicRaycaster>().enabled = !value;
            if (value) director.Pause();
            else director.Resume();
        }

        public void Tick(bool input)
        {
            if (suspended) return;
            var kb = Keyboard.current;
            bool next = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame ||
                kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            Draw();
            if (input && (next || Time >= shots[index].end - .001)) advance();
        }

        void Draw()
        {
            var clip = shots[index];
            var shot = (EndingShot)clip.asset;
            float s = (float)(Time - clip.start), length = (float)clip.duration;
            float t = Mathf.SmoothStep(0,1,s / length);
            for (int i=0;i<3;i++)
            {
                Rect r = shot.At(i,t);
                ink.SetVector("_Frame"+i,new Vector4(shot.Window.x/r.width,shot.Window.y/r.height,
                    -r.x/r.width,1f+(r.y-shot.Window.y)/r.height));
            }
            ink.SetVector("_Motion",new Vector4(s,t,Mathf.Clamp01(s/1.45f),Mathf.Clamp01((length-s)/1.25f)));
            caption.color = new Color(caption.color.r,caption.color.g,caption.color.b,
                Mathf.SmoothStep(0,1,(s-.25f)/.55f)*Mathf.SmoothStep(0,1,(length-s)/.68f));
            print.alpha = Mathf.SmoothStep(0,1,s/.35f)*Mathf.SmoothStep(0,1,(length-s)/(index==2?1.3f:.38f));
            ApplyVolumes();
        }

        public void Close()
        {
            AlphaPlayerSettings.Changed -= ApplyLevels;
            if (worldScore) worldScore.UnPause();
            if (!canvas) return;
            director.Stop();
            canvas.gameObject.SetActive(false);
            Object.Destroy(ink);
            Object.Destroy(canvas.gameObject);
        }
    }
}
