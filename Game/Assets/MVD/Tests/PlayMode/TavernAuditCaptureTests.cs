using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// #20 酒馆资产质量专项加强：在综合地图 Town 中使用第一人称玩家相机，
    /// 固定 6 个代表机位拍摄修改前/修改后对照图（进厅全景、顾客吧台视角、吧台背侧、背柜瓶群、瓶杯特写、水槽与调酒区）。
    /// 仅在命令行带 -tavernAuditRound &lt;before|after&gt; 时运行。
    /// </summary>
    public sealed class TavernAuditCaptureTests
    {
        const string SceneName = "Town";

        static string Round
        {
            get
            {
                foreach (var arg in Environment.GetCommandLineArgs())
                    if (arg.StartsWith("-tavernAuditRound=", StringComparison.Ordinal))
                        return arg.Substring("-tavernAuditRound=".Length);
                return null;
            }
        }

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/Tavern20", Round ?? "dev"));

        [UnityTest, Timeout(300000)]
        public IEnumerator CaptureTavernBeforeAfter()
        {
            if (string.IsNullOrEmpty(Round)) { Assert.Ignore("未带 -tavernAuditRound，跳过酒馆专项取证。"); yield break; }
            AlphaObserverMode.RequestedFromTitle = true;
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 12; i++) yield return null;

            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "缺少 AlphaMainlineFlow");
            var cam = flow.Player.View;
            flow.Game.SetMode(GameplayMode.Explore);

            // 以酒馆内伊万锚点为参考原点，定位 6 个固定机位。
            var ivan = GameObject.Find("Anchor_Ivan");
            Assert.IsNotNull(ivan, "缺少 Anchor_Ivan");
            Vector3 o = ivan.transform.position; // 吧台后工作区地面

            // 1. 进厅全景
            SnapAt(flow, cam, o + new Vector3(-2.6f, 0.05f, -4.6f), o + new Vector3(0.4f, 1.3f, 0.2f), "01_hall_overview");
            // 2. 顾客吧台正面
            SnapAt(flow, cam, o + new Vector3(-0.3f, 0.05f, -2.5f), o + new Vector3(0.0f, 1.25f, 0.4f), "02_bar_customer");
            // 3. 吧台背侧与工作动线
            SnapAt(flow, cam, o + new Vector3(1.9f, 0.05f, -0.2f), o + new Vector3(-1.2f, 1.1f, 0.1f), "03_bar_behind");
            // 4. 背柜瓶群
            SnapAt(flow, cam, o + new Vector3(-0.2f, 0.05f, -1.2f), o + new Vector3(-0.2f, 1.55f, 1.2f), "04_back_cabinet");
            // 5. 瓶杯近读特写（吧台台面）
            SnapAt(flow, cam, o + new Vector3(-0.8f, 0.05f, -1.65f), o + new Vector3(-0.55f, 1.15f, -0.75f), "05_bottles_glasses_closeup");
            // 6. 水槽 / 冰桶 / 调酒区
            SnapAt(flow, cam, o + new Vector3(-1.2f, 0.05f, -0.2f), o + new Vector3(-0.2f, 0.95f, -0.6f), "06_sink_mix_station");

            Debug.Log("[TavernAudit] 6 shots saved to " + Folder);
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
        }

        static void SnapAt(AlphaMainlineFlow flow, Camera cam, Vector3 feet, Vector3 lookAt, string id)
        {
            Vector3 delta = lookAt - feet;
            flow.Player.Place(feet, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            Vector3 sight = lookAt - cam.transform.position;
            flow.Player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();

            Directory.CreateDirectory(Folder);
            const int width = 1920, height = 1080;
            var target = new RenderTexture(width, height, 24);
            var before = RenderTexture.active;
            var previous = cam.targetTexture;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                cam.targetTexture = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
            Debug.Log("[TavernAudit] CAPTURED " + id);
        }
    }
}
