#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests.PlayMode
{
    public sealed class EndingBookTests
    {
        EndingPreview player;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInputRoute;

        [UnitySetUp]
        public IEnumerator Load()
        {
            // 批处理 PlayMode 里没焦点时 Keyboard 事件会被丢掉：和 AlphaContentTests / AlphaStoryPlayTests 一样，
            // 显式让 InputSystem 的设备事件始终送进 Game View（否则空格的 wasPressedThisFrame 永远为 false）。
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInputRoute = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/MVD/Scenes/EndingPreview.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            player = Object.FindAnyObjectByType<EndingPreview>();
            Assert.NotNull(player.Book);
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInputRoute;
        }

        static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        static RawImage Illustration() => GameObject.Find("Illustration").GetComponent<RawImage>();

        [UnityTest]
        public IEnumerator NoPause_ClickSuspend_SkipAndReplay()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            try
            {
                yield return new WaitForSecondsRealtime(.45f);
                var first = player.Book;
                Assert.Greater(first.Time, 0);

                // 用户 2026-12-19 第 7 条：结尾不再有暂停。旧 Toggle / Paused 与「暂停」按钮都应消失。
                Assert.IsNull(typeof(EndingIllustration).GetMethod("Toggle"), "不应再有 Toggle 暂停入口");
                Assert.IsNull(typeof(EndingIllustration).GetProperty("Paused"), "不应再有 Paused 状态");
                Assert.IsNull(GameObject.Find("Play"), "旧「暂停」按钮不应再创建");
                foreach (var label in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Assert.AreNotEqual("暂停", label.text, "结尾不应再出现暂停文案");
                Assert.NotNull(GameObject.Find("Next"), "箭头下一句仍在");
                Assert.NotNull(GameObject.Find("Skip"), "跳过仍在");
                var surface = GameObject.Find("Advance");
                Assert.NotNull(surface, "点画面任意处应推进");

                // 点画面任意处：进入下一句（第二幕从 13 秒开始）。
                surface.GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(1, player.Line, "点画面应推进到下一句");
                Assert.AreEqual(13, first.Time, .15);

                // 已无暂停状态：继续只能由点按/下一格/跳过推进（合成键盘事件在 batch TestRunner
                // 里 Keyboard.current 不稳定，这里用真实按钮路径验证；空格在 Tick 中同属推进，不会再暂停）。
                GameObject.Find("Next").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(2, player.Line, "下一格按钮应推进到第三幕");
                Assert.AreEqual(28, first.Time, .2);

                // 只剩系统挂起（上层叠层占住输入）：时间线停住、点击关闭；松开后从原时刻继续。
                var raycast = GameObject.Find("EndingNarrative").GetComponent<GraphicRaycaster>();
                first.Suspend(true);
                Assert.IsTrue(first.Suspended, "Suspend(true) 应标记为挂起");
                Assert.IsFalse(raycast.enabled, "挂起时应关闭点击");
                double held = first.Time;
                yield return new WaitForSecondsRealtime(.25f);
                Assert.AreEqual(held, first.Time, .002, "挂起期间时间线不应前进");
                first.Suspend(false);
                Assert.IsFalse(first.Suspended);
                Assert.IsTrue(raycast.enabled);
                yield return new WaitForSecondsRealtime(.25f);
                Assert.Greater(first.Time, held, "解除挂起后应从原时刻继续");

                // 跳过仍直接结束这段绘本。
                GameObject.Find("Skip").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.IsNull(player.Book, "跳过应结束绘本");
                Assert.AreEqual(2, player.Line, "跳过不推进到下一句");

                // 重放：新绘本、从第一幕开始、只有一个时间线导演。
                player.Replay();
                yield return null;
                Assert.AreNotSame(first, player.Book);
                Assert.AreEqual(0, player.Line);
                Assert.AreEqual(1, Object.FindObjectsByType<UnityEngine.Playables.PlayableDirector>(FindObjectsSortMode.None).Length);

                // 箭头按钮仍可点击推进；到最后一幕后点箭头应自然结束。
                GameObject.Find("Next").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(1, player.Line);
                Assert.AreEqual(13, player.Book.Time, .15);
                GameObject.Find("Advance").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.AreEqual(2, player.Line);
                GameObject.Find("Next").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.IsNull(player.Book, "最后一幕后继续应自然结束绘本");
                Assert.AreEqual(3, player.Line);
            }
            finally
            {
                player?.Stop();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator OriginalColorsAndFrame_AcrossAllThreeShots()
        {
            yield return new WaitForSecondsRealtime(.25f);
            var ink = Illustration().material;
            foreach (var key in new[] { "_Desaturate", "_Sepia", "_Contrast", "_Vignette", "_Grain" })
                Assert.IsFalse(ink.HasProperty(key), "插画应保留原稿颜色 " + key);
            float border = ink.GetFloat("_Border");
            Assert.Greater(border, 0f, "应有统一内框线");
            var size = ((RectTransform)Illustration().rectTransform).sizeDelta;
            Assert.AreEqual(0, ink.GetFloat("_Shot"), .001f);
            Assert.AreEqual(size.x, ink.GetVector("_Window").x, .01f, "内框按每幕画幅计算");
            float aspect = size.x / size.y;
            Assert.Greater(aspect, 2f, "三幕应保持同一宽画幅");
            var narration = GameObject.Find("Narration").GetComponent<Text>();
            Assert.AreEqual(34, narration.fontSize, "三幕共用同一套字幕字样");
            Assert.AreEqual(TextAnchor.MiddleLeft, narration.alignment);

            for (int shot = 1; shot < 3; shot++)
            {
                player.Next();
                yield return null;
                Assert.AreEqual(shot, player.Line);
                Assert.AreEqual(shot, ink.GetFloat("_Shot"), .001f);
                Assert.AreSame(ink, Illustration().material);
                Assert.AreEqual(border, ink.GetFloat("_Border"), .0001f, "三幕共用同一内框线");
                var window = ink.GetVector("_Window");
                Assert.Greater(window.x, 0f);
                Assert.AreEqual(aspect, window.x / window.y, .01f, "三幕画幅比例一致");
                Assert.AreEqual(((RectTransform)Illustration().rectTransform).sizeDelta.x, window.x, .01f);
                Assert.AreSame(narration, GameObject.Find("Narration").GetComponent<Text>(), "三幕共用同一字幕对象");
            }
            player.Stop();
            yield return null;
        }

        [UnityTest,Timeout(120000)]
        public IEnumerator FullPlayback()
        {
            var canvas = GameObject.Find("EndingNarrative").GetComponent<Canvas>();
            var caption = GameObject.Find("Narration").GetComponent<Text>();
            var cam = Camera.main;
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/Storybook"));
            Directory.CreateDirectory(folder);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.GetComponent<CanvasScaler>().enabled = false;
            RenderTexture rt = null;
            Texture2D frame = null;
            void Size(int w,int h)
            {
                cam.targetTexture=null;
                if (rt) { rt.Release(); Object.Destroy(rt); Object.Destroy(frame); }
                rt = new RenderTexture(w,h,24);
                frame = new Texture2D(w,h,TextureFormat.RGB24,false);
                cam.targetTexture=rt;
                canvas.scaleFactor=Mathf.Min(w/1920f,h/1080f);
            }
            void Render()
            {
                Canvas.ForceUpdateCanvases();
                var previous=RenderTexture.active;
                cam.Render();
                RenderTexture.active=rt;
                frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                frame.Apply();
                RenderTexture.active=previous;
            }
            Size(1280,720);
            int next=0, frames=0, shots=0;
            double deadline=Time.realtimeSinceStartupAsDouble+75;
            Assert.AreEqual(AudioSpeakerMode.Stereo,AudioSettings.GetConfiguration().speakerMode);
            using var mix = File.Create(Path.Combine(folder,"unity-mix.f32"));
            float peak=0;
            float priorVolume=AudioListener.volume;
            AudioRenderer.Start();
            try
            {
                // 离线渲染只写文件，不改玩家保存的主音量。
                AudioListener.volume=1f;
                Debug.Log($"Offline capture {AudioListener.volume}, previous listener level {priorVolume}");
                Debug.Log($"Ending audio settings: music={AlphaPlayerSettings.Music}, effects={AlphaPlayerSettings.Effects}");
                Debug.Log("Ending audio at start: " + player.Book.DescribeAudio());
                // 开场 5 秒内 Town wind 音量必须为 0：用户 2026-12-19 第 2 条「一开始那一声刷不要」。
                if (player.Book.Time < 5) Assert.Less(player.Book.TrackVolume("Town wind"), .001f, "开场不应有起风那一声");
                bool windHeard = false;
                while (player.Book != null)
                {
                    Assert.Less(Time.realtimeSinceStartupAsDouble,deadline);
                    double time=player.Book.Time;
                    int samples=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                    using(var buffer=new Unity.Collections.NativeArray<float>(samples,Unity.Collections.Allocator.Temp))
                    {
                        Assert.IsTrue(AudioRenderer.Render(buffer));
                        var floats=buffer.ToArray();
                        var bytes=new byte[samples*sizeof(float)];
                        System.Buffer.BlockCopy(floats,0,bytes,0,bytes.Length);
                        mix.Write(bytes,0,bytes.Length);
                        foreach(float v in floats) peak=Mathf.Max(peak,Mathf.Abs(v));
                    }
                    if (!windHeard && time > 8.8 && time < 11.5)
                    {
                        Assert.Greater(player.Book.TrackVolume("Town wind"), .001f, "第一幕后段应淡入环境风声");
                        windHeard = true;
                    }
                    int n=(int)(time*24);
                    if(n>=next && n<1080)
                    {
                        Render();
                        byte[] jpg=frame.EncodeToJPG(94);
                        while(next<=n) File.WriteAllBytes(Path.Combine(folder,$"frame{next++:D4}.jpg"),jpg);
                        frames++;
                        if(shots==player.Line && time>=new[]{5,19,35}[shots])
                        {
                            Assert.AreEqual(player.Script.Lines[shots].Text,caption.text);
                            Debug.Log("Ending audio at shot " + shots + ": " + player.Book.DescribeAudio());
                            var output = new float[1024];
                            foreach(var source in canvas.GetComponents<AudioSource>())
                            {
                                source.GetOutputData(output,0);
                                Debug.Log($"Track volume {source.volume}, peak {Mathf.Max(output)}, dsp {AudioSettings.dspTime}");
                            }
                            if (shots == 0) Assert.Less(player.Book.TrackVolume("Town wind"), .001f, "第一幕 5 秒处风声仍未起（开场静音）");
                            if (shots == 1)
                            {
                                Assert.Greater(player.Book.TrackVolume("Factory"), .001f, "第二幕应淡入工厂底噪");
                                Assert.Less(player.Book.TrackVolume("Town wind"), .001f, "风声应在 15 秒前淡出");
                            }
                            if (shots == 2)
                            {
                                Assert.Less(player.Book.TrackVolume("Factory"), .001f, "第三幕不应还留着工厂底噪");
                                Assert.Greater(player.Book.TrackVolume("Music"), .001f, "第三幕背景音乐仍在");
                            }
                            Assert.Greater(frame.GetPixel(640,480).maxColorComponent,.035f);
                            foreach(var size in new[]{new Vector2Int(1920,1080),new Vector2Int(1600,1200)})
                            {
                                Size(size.x,size.y);
                                Render();
                                File.WriteAllBytes(Path.Combine(folder,$"shot{shots}-{size.x}.png"),frame.EncodeToPNG());
                            }
                            Size(1280,720);
                            shots++;
                        }
                    }
                    yield return null;
                }
                Debug.Log($"Storybook captured {frames} distinct samples, {next} frames.");
                Debug.Log($"Ending mix {mix.Length/8} stereo frames at {AudioSettings.outputSampleRate} Hz, peak {peak}");
                Assert.IsTrue(windHeard, "第一幕后段应能听到淡入的风声");
                Assert.Greater(peak,.0001f,"录制的 Unity 混音全程静音");
                Assert.AreEqual(3,shots);
                Assert.Greater(next,1070);
                Assert.AreEqual(3,player.Line);
            }
            finally
            {
                AudioListener.volume=priorVolume;
                AudioRenderer.Stop();
                cam.targetTexture=null;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(frame);
            }
        }
    }
}
#endif
