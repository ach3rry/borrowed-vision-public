using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace Group9.MVD
{
    public sealed class RainyPerformanceRecorder : MonoBehaviour
    {
        const double WarmupSeconds = 5;
        const double SampleSeconds = 20;
        readonly List<double> samples = new List<double>(4096);
        string outputPath;
        double warmupUntil, sampleUntil, previousFrame, sampleStartedAt;
        bool sampling, finished;
        Camera source;
        RenderTexture measurementTarget, originalTarget;
        int renderedFrames;

        [Serializable]
        sealed class Report
        {
            public string capturedAtUtc, unityVersion, scene, operatingSystem, deviceModel;
            public string processor, graphicsDevice, graphicsApi, quality;
            public int processorCount, systemMemoryMB, graphicsMemoryMB, width, height;
            public int sampleCount, renderedFrameCount, vSyncCount, targetFrameRate;
            public string measurementScope;
            public double warmupSeconds, requestedSampleSeconds, actualSampleSeconds;
            public double averageFrameMs, medianFrameMs, p95FrameMs;
            public double averageFps, medianFps, fpsAtP95FrameTime;
        }

        void Start()
        {
            string[] arguments = Environment.GetCommandLineArgs();
            bool requested = Array.Exists(arguments, argument => string.Equals(argument, "-rainyPerformance", StringComparison.OrdinalIgnoreCase));
            if (!requested) { enabled = false; return; }
            source=GetComponent<RainyWeather>().PlayerCamera;
            if(source==null)throw new InvalidOperationException("性能采样缺少实际玩家相机。");
            // Windows 隐藏窗口会跳过主相机呈现，因此显式执行相同相机的离屏渲染。
            originalTarget=source.targetTexture;
            measurementTarget=new RenderTexture(1920,1080,24);
            if(!measurementTarget.Create())throw new InvalidOperationException("无法创建性能测量渲染目标。");
            source.targetTexture=measurementTarget;
            RenderPipelineManager.endCameraRendering+=Rendered;
            outputPath = Path.Combine(Application.persistentDataPath, "RainyTownPerformance.json");
            for (int i = 0; i < arguments.Length; i++)
            {
                if (!string.Equals(arguments[i], "-rainyPerformanceOutput", StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 >= arguments.Length || arguments[i + 1].StartsWith("-", StringComparison.Ordinal))
                    throw new ArgumentException("-rainyPerformanceOutput 后必须提供 JSON 文件路径。");
                outputPath = arguments[++i];
            }
            outputPath = Path.GetFullPath(outputPath);
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            warmupUntil = Time.realtimeSinceStartupAsDouble + WarmupSeconds;
            Debug.Log("雨镇性能采样已启用：1080p 窗口，热身5秒，采样20秒。输出：" + outputPath);
        }

        void Update()
        {
            if (finished) return;
            source.Render();
            double now = Time.realtimeSinceStartupAsDouble;
            if (!sampling)
            {
                if (now < warmupUntil) return;
                sampling = true;
                sampleStartedAt = now;
                sampleUntil = now + SampleSeconds;
                previousFrame = now;
                return;
            }
            double frameMs = (now - previousFrame) * 1000;
            previousFrame = now;
            if (frameMs <= 0) throw new InvalidOperationException("性能采样出现非正帧间隔。");
            samples.Add(frameMs);
            if (now < sampleUntil) return;
            finished = true;
            WriteReport(now);
            SaveCamera();
            Application.Quit(0);
        }

        void Rendered(ScriptableRenderContext context,Camera camera)
        {
            if(sampling&&!finished&&camera==source)renderedFrames++;
        }
        void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering-=Rendered;
            if(measurementTarget!=null)
            {
                if(source!=null)source.targetTexture=originalTarget;
                measurementTarget.Release();Destroy(measurementTarget);
            }
        }
        void SaveCamera()
        {
            var target=new RenderTexture(1920,1080,24);
            var priorTarget=source.targetTexture;var priorActive=RenderTexture.active;
            source.targetTexture=target;source.Render();RenderTexture.active=target;
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
            File.WriteAllBytes(Path.ChangeExtension(outputPath,"png"),pixels.EncodeToPNG());
            source.targetTexture=priorTarget;RenderTexture.active=priorActive;
            Destroy(pixels);target.Release();Destroy(target);
        }

        void WriteReport(double endedAt)
        {
            if (samples.Count == 0) throw new InvalidOperationException("性能采样没有产生帧数据。");
            if(renderedFrames<samples.Count-1)throw new InvalidOperationException("采样期间主相机未实际渲染，不输出虚假帧率。");
            double sum = 0;
            foreach (double sample in samples) sum += sample;
            samples.Sort();
            int middle = samples.Count / 2;
            double median = samples.Count % 2 == 0 ? (samples[middle - 1] + samples[middle]) * .5 : samples[middle];
            double p95 = samples[(int)Math.Ceiling(samples.Count * .95) - 1];
            double mean = sum / samples.Count;
            var report = new Report
            {
                capturedAtUtc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                scene = SceneManager.GetActiveScene().name, operatingSystem = SystemInfo.operatingSystem,
                deviceModel = SystemInfo.deviceModel, processor = SystemInfo.processorType,
                processorCount = SystemInfo.processorCount, systemMemoryMB = SystemInfo.systemMemorySize,
                graphicsDevice = SystemInfo.graphicsDeviceName, graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                graphicsMemoryMB = SystemInfo.graphicsMemorySize,
                quality = QualitySettings.names[QualitySettings.GetQualityLevel()],
                width = Screen.width, height = Screen.height, sampleCount = samples.Count,
                renderedFrameCount=renderedFrames,
                measurementScope="Standalone startup position; 1920x1080 offscreen actual player-camera render per sample; no automated movement, desktop presentation or HUD; renderedFrameCount verifies rendering. Not a full-route minimum-FPS measurement.",
                vSyncCount = QualitySettings.vSyncCount, targetFrameRate = Application.targetFrameRate,
                warmupSeconds = WarmupSeconds, requestedSampleSeconds = SampleSeconds,
                actualSampleSeconds = endedAt - sampleStartedAt,
                averageFrameMs = mean, medianFrameMs = median, p95FrameMs = p95,
                averageFps = 1000 / mean, medianFps = 1000 / median, fpsAtP95FrameTime = 1000 / p95
            };
            string directory = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrEmpty(directory)) throw new InvalidOperationException("性能输出路径没有父目录。");
            Directory.CreateDirectory(directory);
            File.WriteAllText(outputPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            Debug.Log("雨镇性能采样完成，真实帧数：" + samples.Count + "，输出：" + outputPath);
        }
    }
}
