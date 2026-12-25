using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 自动播放五幅「神明视角」分镜，末镜结束后自动关闭。
    /// 五镜画稿带三层透明分层，按各镜时长做推拉、叠化、
    /// 尘埃/细雪与末镜黑场；没有分层资源时退回 Pages 静态图，保持原接口和存档事件不变。
    /// <see cref="OnFinished"/> 每次流程只发一次，已完成的存档不能重播。
    /// </summary>
    public sealed class EndingComic : MonoBehaviour, IInteractable
    {
        public string ComicId = "comic.ending";
        public string Title = "结局分镜（占位）";
        public Sprite[] Pages = new Sprite[0];
        [Tooltip("与 Pages 对应的字幕占位；留空则显示分镜序号。")]
        public string[] Captions = new string[0];
        [Tooltip("没有任何画稿时的占位分镜数量。")]
        public int PlaceholderPages = 4;
        public float FadeSeconds = .45f;
        public bool AutoPlay = true;
        public Camera View;

        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnFinished = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();

        // 12-19 用户：不手动「翻开放映匣」，结尾分镜由剧情自动打开；不再显示交互提示。
        public string Prompt => "";
        public bool IsOpen => canvas != null;
        public bool Finished => Sequence.Finished;
        /// <summary>正式五镜是否已加载到三层资源；无资源时为静态 Pages 回退。</summary>
        public bool UsesLayeredVision => hasVisionLayers;
        /// <summary>分镜状态按播放器配置惰性建立：Prefab 上的页数与画稿在 Awake 之后才配置也能生效。</summary>
        public ComicSequence Sequence
        {
            get
            {
                if (sequence == null) sequence = new ComicSequence(PageCount());
                return sequence;
            }
        }
        ComicSequence sequence;

        Canvas canvas;
        RectTransform frame;
        Image pageImage;
        Text caption;
        Text indicator;
        CanvasGroup group;
        float fade = 1f;
        bool finishedRaised;
        float shotStartedAt;
        int openedFrame;
        bool fastForward;

        // —— 神明视角五镜：由原分层稿与 Motion.js 的节奏移植（1600×900 设计坐标）——
        const int VisionCount = 5;
        const float VisionWidth = 1600f;
        const float VisionHeight = 900f;
        const float VisionShotFade = .86f;
        const float VisionFinalFade = 1.4f;
        const float VisionMusicLevel = .28f;
        // 五镜共 42 秒，末镜收黑。
        static readonly float[] VisionSeconds = { 10f, 9f, 6f, 7f, 10f };
        // 起止缩放、背景横移、前景额外横移、前景额外缩放（与原 Motion.js 逐项一致）。
        static readonly float[][] VisionMoves =
        {
            new[] { 1.015f, 1.096f, -28f, -18f, .052f },
            new[] { 1.120f, 1.023f, -45f, -38f, -.048f },
            new[] { 1.016f, 1.120f, -30f, -14f, .042f },
            new[] { 1.085f, 1.022f, 37f, 29f, -.035f },
            new[] { 1.090f, 1.012f, 30f, 32f, -.055f }
        };
        static readonly string[] VisionLayerNames = { "0_Back", "1_Middle", "2_Front" };

        GameObject visionEffects;
        RectTransform visionRoot;
        readonly RectTransform[] visionSets = new RectTransform[2];
        readonly Image[,] visionImages = new Image[2, 3];
        Sprite[,] visionSprites;
        Image visionBlackout;
        Image[] visionDust;
        Sprite dustDotSprite;
        Texture2D dustDotTexture;
        bool hasVisionLayers;
        GameObject visionAudioRoot;
        AudioSource visionMusic;
        AudioSource pausedWorldScore;
        float visionOpenedAt;

        static readonly Color[] Placeholders =
        {
            new Color(.20f, .22f, .21f), new Color(.26f, .23f, .19f), new Color(.16f, .19f, .22f),
            new Color(.28f, .24f, .20f), new Color(.22f, .19f, .17f)
        };

        int PageCount()
        {
            return Mathf.Max(1, Mathf.Max(PlaceholderPages,
                Mathf.Max(Pages != null ? Pages.Length : 0, Captions != null ? Captions.Length : 0)));
        }

        public void Interact() => OnUse.Invoke();

        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || IsOpen || Sequence.Finished) return false;
            View = view != null ? view : (View != null ? View : Camera.main);
            if (View == null) return false;
            Sequence.Begin();
            openedFrame = Time.frameCount;
            fastForward = false;
            Build();
            fade = 0f;
            shotStartedAt = Time.unscaledTime;
            if (hasVisionLayers) StartVisionAudio();
            ShowPage();
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            StopVisionAudio();
            Destroy(canvas.gameObject);
            canvas = null;
            frame = null;
            pageImage = null;
            caption = null;
            indicator = null;
            group = null;
            visionEffects = null;
            visionBlackout = null;
            visionDust = null;
            visionSprites = null;
            dustDotSprite = null;
            dustDotTexture = null;
            hasVisionLayers = false;
            OnClosed.Invoke();
        }

        /// <summary>读档恢复观看进度，已看完时禁止重新打开。</summary>
        public void RestoreFinished(bool finished, int page = -1)
        {
            _ = Sequence;
            Sequence.Restore(finished, page);
            finishedRaised = finished;
        }

        /// <summary>下一格；在最后一格再按一次 = 放完（只发一次 OnFinished，画面停在末格）。</summary>
        public void Next()
        {
            if (!IsOpen) return;
            if (Sequence.Finished) { Close(); return; }
            if (Sequence.IsLast) { Finish(); return; }
            Sequence.Advance();
            if (!hasVisionLayers) fade = 0f;
            shotStartedAt = Time.unscaledTime;
            ShowPage();
        }

        public void Back()
        {
            if (!IsOpen) return;
            if (!Sequence.Back()) return;
            if (!hasVisionLayers) fade = 0f;
            shotStartedAt = Time.unscaledTime;
            ShowPage();
        }

        /// <summary>跳过：直接结束并收起。已结束时不重复发事件。</summary>
        public void Skip()
        {
            if (!IsOpen) return;
            Finish();
            Close();
        }

        void Finish()
        {
            if (Sequence.Finished) return;
            Sequence.Skip();
            if (!finishedRaised)
            {
                finishedRaised = true;
                OnFinished.Invoke();
            }
            ShowPage();
        }

        void Update()
        {
            if (!IsOpen) return;
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / Mathf.Max(.01f, FadeSeconds));
            if (group != null) group.alpha = Mathf.SmoothStep(0, 1, fade);

            int page = Mathf.Clamp(Sequence.Page, 0, VisionCount - 1);
            float elapsed = Mathf.Max(0f, Time.unscaledTime - shotStartedAt);
            // 进入分镜的那一帧，按键仍属于上一段对白。
            var keys = Keyboard.current;
            bool acceptsInput = Time.frameCount != openedFrame && keys != null;
            if (acceptsInput && keys.escapeKey.wasPressedThisFrame)
            {
                Skip();
                return;
            }
            bool advance = acceptsInput && keys.spaceKey.wasPressedThisFrame;
            fastForward = acceptsInput && keys.spaceKey.isPressed && (advance || fastForward);
            if (!Sequence.Finished && (advance || (fastForward && elapsed >= 1.2f) ||
                (AutoPlay && elapsed >= VisionSeconds[page])))
            {
                if (Sequence.IsLast) Finish();
                else Next();
                elapsed = Mathf.Max(0f, Time.unscaledTime - shotStartedAt);
            }
            if (hasVisionLayers)
            {
                RenderVision(elapsed);
                UpdateVisionAudio(elapsed, Time.unscaledTime);
            }

            if (Sequence.Finished) Close();
        }

        void Build()
        {
            canvas = BVUi.CreateCanvas(null, "EndingComicUI", View);
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.sortingOrder = 60;

            var backdrop = BVUi.Img(canvas.transform, "Backdrop", null, new Color(.012f, .014f, .016f, .98f));
            BVUi.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            frame = BVUi.Node(canvas.transform, "Frame");
            BVUi.Place(frame, new Vector2(.5f, .5f), new Vector2(1344, 756), new Vector2(0, 50));
            group = frame.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = false;
            pageImage = BVUi.Img(frame, "Page", null, Placeholders[0]);
            pageImage.preserveAspect = true;
            pageImage.raycastTarget = false;
            BVUi.Stretch(pageImage.rectTransform);
            var border = BVUi.Img(frame, "Border", null, new Color(.30f, .27f, .22f, 1f));
            BVUi.Stretch(border.rectTransform, -3, -3, -3, -3);
            border.transform.SetAsFirstSibling();
            border.raycastTarget = false;
            BuildVisionLayers();

            caption = BVUi.Txt(canvas.transform, "Caption", "", 34, BVUi.Parchment, TextAnchor.MiddleCenter);
            caption.font = BVUi.BodyFont();
            caption.raycastTarget = false;
            BVUi.Place(caption.rectTransform, new Vector2(.5f, 0f), new Vector2(1480, 74), new Vector2(0, 159));
            indicator = BVUi.Txt(canvas.transform, "Indicator", "", 18, new Color(.62f, .66f, .63f), TextAnchor.MiddleCenter);
            indicator.raycastTarget = false;
            BVUi.Place(indicator.rectTransform, new Vector2(.5f, 0f), new Vector2(760, 28), new Vector2(0, 92));
            var gold = BVUi.Hex("#B39770");
            var surface = BVUi.Btn(canvas.transform, "Advance", null, null, "", 1, Color.clear, Color.clear);
            BVUi.Stretch((RectTransform)surface.transform);
            var next = BVUi.Btn(canvas.transform, "Next", null, null, "", 1, gold, Color.clear);
            BVUi.Place((RectTransform)next.transform, Vector2.right, new Vector2(100, 76), new Vector2(-107, 159));
            var arrow = BVUi.Img(next.transform, "Arrow", AlphaDialogueHud.Chevron(), gold);
            BVUi.Place(arrow.rectTransform, Vector2.one * .5f, new Vector2(32, 20), Vector2.zero);
            next.targetGraphic = arrow;
            var skip = BVUi.Btn(canvas.transform, "Skip", null, null, "跳过", 22, gold, Color.clear);
            BVUi.Place((RectTransform)skip.transform, Vector2.right, new Vector2(116, 64), new Vector2(-107, 58));
            foreach (var button in new[] { surface, next, skip })
                button.navigation = new Navigation { mode = Navigation.Mode.None };
            surface.onClick.AddListener(Next);
            next.onClick.AddListener(Next);
            skip.onClick.AddListener(Skip);
        }

        void BuildVisionLayers()
        {
            visionEffects = BVUi.Node(frame, "VisionMotion").gameObject;
            visionRoot = (RectTransform)visionEffects.transform;
            BVUi.Stretch(visionRoot);
            var mask = visionEffects.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;

            var sets = BVUi.Node(visionRoot, "Layers");
            BVUi.Stretch(sets);
            for (int s = 0; s < 2; s++)
            {
                visionSets[s] = BVUi.Node(sets, "Set" + s);
                BVUi.Stretch(visionSets[s]);
                for (int k = 0; k < 3; k++)
                {
                    var img = BVUi.Img(visionSets[s], "Layer" + k, null, Color.clear);
                    img.preserveAspect = false;
                    img.raycastTarget = false;
                    BVUi.Stretch(img.rectTransform);
                    visionImages[s, k] = img;
                }
            }

            var dust = BVUi.Node(visionRoot, "Dust");
            BVUi.Stretch(dust);
            dustDotTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "VisionDustDot" };
            var pixels = new Color32[16 * 16];
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float dx = (x + .5f - 8f) / 7.5f, dy = (y + .5f - 8f) / 7.5f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * 16 + x] = new Color32(255, 248, 228, (byte)Mathf.RoundToInt(255f * a * a));
            }
            dustDotTexture.SetPixels32(pixels);
            dustDotTexture.Apply(false, true);
            dustDotSprite = Sprite.Create(dustDotTexture, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f));
            visionDust = new Image[122];
            for (int n = 0; n < visionDust.Length; n++)
            {
                var img = BVUi.Img(dust, "Dust" + (n + 1), dustDotSprite, new Color(1f, 1f, 1f, 0f));
                img.preserveAspect = false;
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
                rt.pivot = new Vector2(.5f, .5f);
                rt.sizeDelta = new Vector2(2f, 2f);
                img.gameObject.SetActive(false);
                visionDust[n] = img;
            }

            visionBlackout = BVUi.Img(visionRoot, "Blackout", null, new Color(0f, 0f, 0f, 0f));
            BVUi.Stretch(visionBlackout.rectTransform);
            visionBlackout.raycastTarget = false;
            visionEffects.SetActive(false);

            // 只有正式五镜才启用分层动效；占位测试和旧四格存档继续用 Pages 静态图。
            if (Sequence.Count != VisionCount || Pages == null || Pages.Length != VisionCount) return;
            visionSprites = new Sprite[VisionCount, 3];
            for (int i = 0; i < VisionCount; i++)
            for (int k = 0; k < 3; k++)
            {
                string path = "UI/Vision/Panel" + i + "/" + VisionLayerNames[k];
                visionSprites[i, k] = Resources.Load<Sprite>(path);
                if (visionSprites[i, k] == null)
                {
                    Debug.LogWarning("[EndingComic] 缺少分层画稿 " + path + "，退回 Pages 静态分镜。");
                    visionSprites = null;
                    return;
                }
            }
            hasVisionLayers = true;
        }

        void ShowPage()
        {
            if (!IsOpen) return;
            if (Sequence.Page < 0) Sequence.Begin();
            int page = Mathf.Clamp(Sequence.Page, 0, Sequence.Count - 1);
            bool hasSprite = Pages != null && page < Pages.Length && Pages[page] != null;
            pageImage.enabled = !hasVisionLayers;
            visionEffects.SetActive(hasVisionLayers);
            pageImage.sprite = hasSprite ? Pages[page] : null;
            pageImage.color = hasSprite ? Color.white : Placeholders[page % Placeholders.Length];
            caption.text = Captions != null && page < Captions.Length && !string.IsNullOrEmpty(Captions[page])
                ? Captions[page]
                : "分镜 " + (page + 1) + " · 画稿与字幕槽位（待定稿）";
            indicator.text = $"{page + 1} / {Sequence.Count}      空格 下一幕      长按空格 快进      Esc 跳过";
            if (hasVisionLayers) RenderVision(Mathf.Max(0f, Time.unscaledTime - shotStartedAt));
        }

        /// <summary>
        /// 一镜三层 + 叠化的渲染。纯 UI 变换，不改材质。数值按原 Motion.js：
        /// p=clamp(t/(6+fade))（末镜为 6），u=.55p+.45*ease(p)；中景/前景追加错位量与缩放。
        /// </summary>
        void RenderVision(float elapsed)
        {
            if (!hasVisionLayers) return;
            int page = Mathf.Clamp(Sequence.Page, 0, VisionCount - 1);
            float fw = frame.rect.width > 0 ? frame.rect.width : 1344f;
            float fh = frame.rect.height > 0 ? frame.rect.height : 756f;
            int cur = page & 1, prev = cur ^ 1;
            float incoming = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / VisionShotFade));
            bool cross = page > 0 && elapsed < VisionShotFade;

            if (cross)
            {
                visionSets[prev].gameObject.SetActive(true);
                visionSets[prev].SetAsFirstSibling();
                ApplyVisionShot(prev, page - 1, VisionSeconds[page - 1] + elapsed, 1f, fw, fh);
            }
            else visionSets[prev].gameObject.SetActive(false);

            visionSets[cur].gameObject.SetActive(true);
            visionSets[cur].SetAsLastSibling();
            ApplyVisionShot(cur, page, elapsed, incoming, fw, fh);
            UpdateVisionDust(page, elapsed, incoming, fw, fh);

            float black = 0f;
            if (page == VisionCount - 1)
            {
                float left = VisionSeconds[page] - VisionFinalFade;
                black = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - left) / VisionFinalFade));
            }
            visionBlackout.color = new Color(0f, 0f, 0f, black);

            // 字幕随镜头淡入，提前淡出。
            float capIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - .2f) / .55f));
            float capOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((VisionSeconds[page] - elapsed) / .68f));
            Color cap = caption.color;
            cap.a = capIn * capOut;
            caption.color = cap;
        }

        void ApplyVisionShot(int slot, int page, float t, float shotAlpha, float fw, float fh)
        {
            var m = VisionMoves[page];
            float denom = VisionSeconds[page] + (page == VisionCount - 1 ? 0f : VisionShotFade);
            float p = Mathf.Clamp01(t / denom);
            float u = .55f * p + .45f * Mathf.SmoothStep(0f, 1f, p);
            for (int k = 0; k < 3; k++)
            {
                float d = k == 0 ? 0f : (page == 3 ? 1f : (k == 1 ? .55f : 1f));
                float z = m[0] + (m[1] - m[0]) * u + d * Mathf.Abs(m[4]) * (m[4] < 0f ? 1f - u : u) + d * .018f;
                float shift = (m[2] + d * m[3]) * (u - (m[0] > m[1] ? 1f : 0f));
                var img = visionImages[slot, k];
                img.sprite = visionSprites[page, k];
                img.rectTransform.localScale = new Vector3(z, z, 1f);
                img.rectTransform.anchoredPosition = new Vector2(shift * fw / VisionWidth, -shift * fh / VisionHeight);
                float a = page == 4 && k == 1 ? .36f + .55f * Mathf.Sin(u * 3f) : 1f;
                img.color = new Color(1f, 1f, 1f, Mathf.Max(0f, a) * shotAlpha);
            }
        }

        void UpdateVisionDust(int page, float t, float incoming, float fw, float fh)
        {
            int count = page == 3 ? 122 : 66;
            for (int idx = 0; idx < visionDust.Length; idx++)
            {
                var img = visionDust[idx];
                bool on = idx < count;
                if (img.gameObject.activeSelf != on) img.gameObject.SetActive(on);
                if (!on) continue;
                int n = idx + 1;
                float X = Mod(n * 721.23f + t * (page == 3 ? -6f : 4f), VisionWidth);
                float Y = Mod(n * 217.83f + t * (page == 3 ? 17f : -4f) + VisionHeight, VisionHeight);
                float light = page == 2 ? Mathf.Max(0f, 1f - Mathf.Abs(X + Y * .68f - 1230f) / 230f) : 1f;
                float a = light * (.12f + .12f * Mathf.Sin(n + t)) * incoming;
                float px = (X + 4f * Mathf.Sin(t + n) - VisionWidth * .5f) * fw / VisionWidth;
                float py = (VisionHeight * .5f - Y) * fh / VisionHeight;
                img.rectTransform.anchoredPosition = new Vector2(px, py);
                float radius = .5f + (n % 4) * .34f;
                float diameter = radius * 2f * fw / VisionWidth;
                img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
                img.color = new Color(1f, 239f / 255f, 210f / 255f, Mathf.Max(0f, a));
            }
        }

        static float Mod(float value, float modulus)
        {
            float r = value % modulus;
            return r < 0f ? r + modulus : r;
        }

        void StartVisionAudio()
        {
            if (visionAudioRoot != null) return;
            visionAudioRoot = new GameObject("VisionEndingAudio");
            DontDestroyOnLoad(visionAudioRoot);
            visionMusic = visionAudioRoot.AddComponent<AudioSource>();
            visionMusic.clip = Resources.Load<AudioClip>("Audio/MenuNocturne");
            visionMusic.playOnAwake = false;
            visionMusic.loop = true;
            visionMusic.spatialBlend = 0f;
            if (visionMusic.clip != null) visionMusic.Play();
            var presentation = FindAnyObjectByType<FigmaPresentationSettings>();
            if (presentation != null) pausedWorldScore = presentation.PauseWorldScore();
            visionOpenedAt = Time.unscaledTime;
        }

        void StopVisionAudio()
        {
            if (visionMusic != null) visionMusic.Stop();
            if (visionAudioRoot != null) Destroy(visionAudioRoot);
            visionAudioRoot = null;
            visionMusic = null;
            if (pausedWorldScore != null) pausedWorldScore.UnPause();
            pausedWorldScore = null;
        }

        void UpdateVisionAudio(float elapsed, float now)
        {
            if (visionMusic == null) return;
            float enter = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - visionOpenedAt) / 1.2f));
            int page = Mathf.Clamp(Sequence.Page, 0, VisionCount - 1);
            float leave = page == VisionCount - 1
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((VisionSeconds[page] - elapsed) / VisionFinalFade))
                : 1f;
            visionMusic.volume = VisionMusicLevel * AlphaPlayerSettings.Music * enter * leave;
        }

        void OnDestroy()
        {
            StopVisionAudio();
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
            if (dustDotSprite != null) Destroy(dustDotSprite);
            if (dustDotTexture != null) Destroy(dustDotTexture);
        }
    }
}
