using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 运行帧时间采样（#17/#64）。这不是基准测试，也不会因为机器慢而失败：
    /// 它只把「编辑器 Play Mode、当前分辨率」下走路的平均帧时间、95 分位、最差帧和图形内存写进日志，
    /// 供交付说明引用。真正的目标机结论要跑 Windows Player，这里只能给编辑器参考值。
    /// </summary>
    public sealed class AlphaPerfProbeTests
    {
        [UnitySetUp]
        public IEnumerator LoadTownForSampling()
        {
            var logs = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/Tests"));
            StringAssert.StartsWith(logs + System.IO.Path.DirectorySeparatorChar, AlphaProgressFile.Path);
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            var deadline = Time.realtimeSinceStartup + 20f;
            while ((flow.Story.Busy || flow.Story.Dialogue.Hud.Fade > 0) && Time.realtimeSinceStartup < deadline)
            {
                if (flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                yield return null;
            }
            Assert.IsFalse(flow.Story.Busy || flow.Input.InOverlay);
            Assert.AreEqual(0, flow.Story.Dialogue.Hud.Fade);
        }

        [UnityTest]
        public IEnumerator WalkSample_LogsFrameTimes()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            var game = flow.Game;
            var player = flow.Player;
            game.SetMode(GameplayMode.Explore);
            player.Place(StandAt(new Vector3(4f, 0f, -2.4f)), 180f);
            for (int i = 0; i < 90; i++) { player.MoveInput(Vector2.up, Time.deltaTime); yield return null; }   // 预热：着色器/阴影图集

            var frames = new List<float>(240);
            for (int i = 0; i < 240; i++)
            {
                // 走一段再转身：转向与阴影刷新都在采样里。
                player.transform.Rotate(0f, Mathf.Sin(i * .05f) * .6f, 0f);
                player.MoveInput(Vector2.up, Time.deltaTime);
                frames.Add(Time.unscaledDeltaTime * 1000f);
                yield return null;
            }
            frames.Sort();
            float avg = frames.Average();
            float p95 = frames[Mathf.Clamp(Mathf.RoundToInt(frames.Count * .95f), 0, frames.Count - 1)];
            float worst = frames[frames.Count - 1];
            float vram = -1f;
            try { vram = Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024f * 1024f); }
            catch (System.Exception) { /* 某些图形后端不提供，忽略 */ }
            // 批处理下 Game view 根本不渲染，逐帧时间会掉到零点几毫秒——那是假数据，不能当结论发布。
            bool rendered = avg >= 1.5f;
            Debug.Log($"[Perf] Editor PlayMode {Screen.width}x{Screen.height} · " +
                      $"平均 {avg:F1} ms ({1000f / Mathf.Max(.01f, avg):F0} fps) · " +
                      $"95% {p95:F1} ms · 最差 {worst:F1} ms · 图形内存 {(vram >= 0 ? vram.ToString("F0") + " MB" : "不可用")} · " +
                      $"批次 {Counter(Unity.Profiling.ProfilerCategory.Render, "Batches")} · " +
                      $"SetPass {Counter(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls")} · " +
                      $"三角面 {Counter(Unity.Profiling.ProfilerCategory.Render, "Triangles")}");
            if (!rendered)
                Debug.LogWarning("[Perf] 本次运行没有真正渲染（批处理模式），上面的帧时间不可用；"
                    + "请用 -Windowed 跑到有 Game view 的会话里再测。");
            Assert.Greater(frames.Count, 0);
            Assert.Less(worst, 500f, "单帧超过 0.5 s 说明有卡死级停顿，需要查");
        }

        /// <summary>取一个渲染计数器最近一帧的值（编辑器/播放器都支持，取不到就返回 0）。</summary>
        static long Counter(Unity.Profiling.ProfilerCategory category, string name)
        {
            try
            {
                using var recorder = Unity.Profiling.ProfilerRecorder.StartNew(category, name, 8);
                long latest = 0;
                int samples = recorder.Count;
                for (int i = 0; i < samples; i++) latest = System.Math.Max(latest, recorder.GetSample(i).Value);
                return latest;
            }
            catch (System.Exception) { return 0; }
        }

        /// <summary>
        /// 720p 离屏渲染成本：批处理下 Game view 不渲染，逐帧时间没有意义；
        /// 这里把玩家相机真的渲染到一张 1280×720 的 RT，并回读一个像素强制 GPU 同步，
        /// 得到「一帧 720p 画面从提交到画完」的实际耗时（含后处理、阴影、反射探针）。
        /// 这不是播放器帧率，但可以横向比较改动前后的代价，也能查出卡顿级尖峰。
        /// </summary>
        [UnityTest]
        public IEnumerator OffscreenRender_MeasuresPerFrameCost()
        {
            const int w = 1280, h = 720;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            flow.Game.SetMode(GameplayMode.Explore);
            var player = flow.Player;
            player.Place(StandAt(new Vector3(4f, 0f, -2.4f)), 180f);
            var camera = player.View;
            var rt = new RenderTexture(w, h, 24) { name = "PerfProbe_RT" };
            var probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var previous = camera.targetTexture;
            var frames = new List<float>(160);
            try
            {
                camera.targetTexture = rt;
                for (int i = 0; i < 80; i++)   // 预热：着色器变体、阴影图集、反射探针
                {
                    camera.Render();
                    yield return null;
                }
                for (int i = 0; i < 120; i++)
                {
                    player.transform.Rotate(0f, Mathf.Sin(i * .05f) * .6f, 0f);
                    player.MoveInput(Vector2.up, Time.deltaTime);
                    float began = Time.realtimeSinceStartup;
                    camera.Render();
                    RenderTexture.active = rt;
                    probe.ReadPixels(new Rect(w * .5f, h * .5f, 1, 1), 0, 0);   // 强制同步，否则测的是提交时间
                    probe.Apply();
                    RenderTexture.active = null;
                    frames.Add((Time.realtimeSinceStartup - began) * 1000f);
                    yield return null;
                }
            }
            finally
            {
                camera.targetTexture = previous;
                Object.DestroyImmediate(probe);
                Object.DestroyImmediate(rt);
            }
            frames.Sort();
            float avg = frames.Average();
            float p95 = frames[Mathf.Clamp(Mathf.RoundToInt(frames.Count * .95f), 0, frames.Count - 1)];
            float worst = frames[frames.Count - 1];
            float vram = -1f;
            try { vram = Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024f * 1024f); }
            catch (System.Exception) { /* 某些图形后端不提供，忽略 */ }
            Debug.Log($"[Perf] 720p 离屏渲染（{Application.unityVersion}，{SystemInfo.graphicsDeviceName}）· " +
                      $"平均 {avg:F2} ms · 95% {p95:F2} ms · 最差 {worst:F2} ms · " +
                      $"图形内存 {(vram >= 0 ? vram.ToString("F0") + " MB" : "不可用")} · " +
                      $"批次 {Counter(Unity.Profiling.ProfilerCategory.Render, "Batches")} · " +
                      $"SetPass {Counter(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls")} · " +
                      $"三角面 {Counter(Unity.Profiling.ProfilerCategory.Render, "Triangles")}");
            Assert.Greater(frames.Count, 0);
            Assert.Less(worst, 1000f, "单帧超过 1 s 说明有卡死级停顿，需要查");
        }

        static Vector3 StandAt(Vector3 planar)
        {
            if (Physics.Raycast(new Vector3(planar.x, 12f, planar.z), Vector3.down, out var hit, 40f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f)
                return hit.point + Vector3.up * .08f;
            return planar + Vector3.up * .08f;
        }
    }
}
