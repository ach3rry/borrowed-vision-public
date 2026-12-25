using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>照片模式 v1 冒烟（#30/#47）：运行时注册、幂等、进出恢复相机、拍摄藏 HUD、
    /// 截图落盘按 PNG 签名验收。截图用假实现——批处理下 ScreenCapture/WaitForEndOfFrame
    /// 会挂（经验录 #39）；真实截图与键鼠手感待实际 Play 验证。</summary>
    public sealed class PhotoModeTests
    {
        const string TestFolder = "BVPhotoTest";

        [UnityTest, Timeout(240000)]
        public IEnumerator PhotoMode_RegisteredIdempotent_RoundTripShootsValidPng()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            for (int i = 0; i < 10; i++) yield return null;

            // ① 运行时注册：ImmersiveExperience.Start 应已挂 PhotoMode（存量场景免重建）。
            var photo = game.GetComponent<PhotoMode>();
            Assert.IsNotNull(photo, "运行时注册未挂 PhotoMode（ImmersiveExperience.Start）");
            // ② 幂等：重复注册/挂载后仍恰好一个。
            game.gameObject.AddComponent<PhotoMode>();   // DisallowMultipleComponent 下 Unity 拒绝第二次
            Assert.AreEqual(1, game.GetComponents<PhotoMode>().Length, "PhotoMode 重复挂载未被拒");

            var viewCamera = game.Player.View;
            var cam = viewCamera.transform;
            Vector3 beforePos = cam.position;
            Quaternion beforeRot = cam.rotation;
            float beforeFov = viewCamera.fieldOfView;

            var exploreCanvas = GameObject.Find("ExploreHud") != null
                ? GameObject.Find("ExploreHud").GetComponent<Canvas>() : null;
            Assert.IsTrue(exploreCanvas != null && exploreCanvas.enabled, "探索态 ExploreHud 应显示（前置条件）");

            string folder = Path.Combine(Path.GetTempPath(), TestFolder + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            photo.FolderOverride = folder;

            photo.Enter();
            Assert.AreEqual(GameplayMode.Photo, game.Mode, "未进入照片模式");
            yield return null;   // ExploreHud 的 canvas 开关在其 Update 里刷，让一帧再断言
            Assert.IsFalse(exploreCanvas.enabled, "照片模式 ExploreHud 应自动隐藏（Mode 门控）");
            var photoHud = GameObject.Find("PhotoHud");
            Assert.IsNotNull(photoHud, "照片 HUD 未建立");
            var photoHudCanvas = photoHud.GetComponent<Canvas>();

            // ③ 拍摄有效 PNG：假实现用 EncodeToPNG 写真实可解码 PNG → 成功通知；等待期间 HUD 隐藏。
            photo.CaptureImpl = path => File.WriteAllBytes(path, RealPngBytes());
            photo.Shoot();
            Assert.IsTrue(photo.HasPendingShot, "拍摄未进入待核实状态");
            yield return null; yield return null;
            Assert.IsFalse(photoHudCanvas.enabled, "等待落盘期间照片 HUD 应隐藏（否则会被拍进去）");
            for (int i = 0; i < 2000 && photo.HasPendingShot; i++) yield return null;
            Assert.IsFalse(photo.HasPendingShot, "截图未在期限内核实");
            string[] shots = Directory.GetFiles(folder, "BV_*.png");
            Assert.AreEqual(1, shots.Length, "应恰好一张照片");
            Assert.IsTrue(game.Message != null && game.Message.Contains("照片已保存"),
                "有效 PNG 未得到成功通知，当前消息：" + game.Message);
            yield return null;
            Assert.IsTrue(photoHudCanvas.enabled, "落盘核实后照片 HUD 未恢复");

            // ④ 无效内容按失败处理：假实现写入非 PNG 字节 → 失败通知。
            photo.CaptureImpl = path => File.WriteAllText(path, "definitely not a png");
            photo.Shoot();
            for (int i = 0; i < 2000 && photo.HasPendingShot; i++) yield return null;
            Assert.IsFalse(photo.HasPendingShot, "无效截图未在期限内核实");
            Assert.IsTrue(game.Message != null && game.Message.Contains("保存失败"),
                "非 PNG 内容未被判失败，当前消息：" + game.Message);

            photo.Exit();
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "退出后应回探索态");
            Assert.AreEqual(beforePos, cam.position, "相机位置未恢复");
            Assert.AreEqual(beforeRot, cam.rotation, "相机朝向未恢复");
            Assert.AreEqual(beforeFov, viewCamera.fieldOfView, "FOV 未恢复");
            yield return null;
            Assert.IsNull(GameObject.Find("PhotoHud"), "照片 HUD 未拆除");
            Directory.Delete(folder, true);   // 每轮唯一目录，直接清理
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PhotoMode_ShootGuardsNonPhotoState_CaptureExceptionRecovers()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            for (int i = 0; i < 10; i++) yield return null;
            var photo = game.GetComponent<PhotoMode>();
            Assert.IsNotNull(photo, "运行时注册未挂 PhotoMode（ImmersiveExperience.Start）");

            string folder = Path.Combine(Path.GetTempPath(), TestFolder + "_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            photo.FolderOverride = folder;
            int captureCalls = 0;
            photo.CaptureImpl = path => { captureCalls++; File.WriteAllBytes(path, RealPngBytes()); };

            // ① 非摄影态 Shoot 直接拒绝：组件 enabled 但未进入照片模式，不进待核实、不触达捕获实现。
            photo.Shoot();
            Assert.IsFalse(photo.HasPendingShot, "非摄影态 Shoot 不应进入待核实");
            Assert.AreEqual(0, captureCalls, "非摄影态 Shoot 不应触达捕获实现");

            // ② P 退出当帧再拍被拒；退出前那次 pending 不作废，仍由 Update 限期核实（明确完成）。
            photo.Enter();
            Assert.AreEqual(GameplayMode.Photo, game.Mode, "未进入照片模式");
            photo.Shoot();
            Assert.IsTrue(photo.HasPendingShot, "摄影态 Shoot 未进入待核实");
            photo.Exit();
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "退出后应回探索态");
            photo.Shoot();   // 模拟 P 退出当帧残余的 F/左键：应被摄影态守卫拒绝
            Assert.AreEqual(1, captureCalls, "退出后 Shoot 不应再触达捕获实现");
            for (int i = 0; i < 2000 && photo.HasPendingShot; i++) yield return null;
            Assert.IsFalse(photo.HasPendingShot, "退出后 pending 截图未在期限内核实");
            Assert.AreEqual(1, Directory.GetFiles(folder, "BV_*.png").Length, "退出前那次拍摄应照常落盘");

            // ③ 捕获实现抛错：清 pending、恢复照片 HUD、保持摄影态，随后能再拍（一次失败不卡死循环）。
            photo.Enter();
            var photoHud = GameObject.Find("PhotoHud");
            Assert.IsNotNull(photoHud, "照片 HUD 未建立");
            var photoHudCanvas = photoHud.GetComponent<Canvas>();
            photo.CaptureImpl = path => { captureCalls++; throw new System.InvalidOperationException("boom"); };
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            photo.Shoot();
            Assert.IsFalse(photo.HasPendingShot, "捕获抛错后 pending 未清");
            Assert.IsTrue(photoHudCanvas.enabled, "捕获抛错后照片 HUD 未恢复显示");
            Assert.AreEqual(GameplayMode.Photo, game.Mode, "捕获抛错不应退出摄影态");
            photo.CaptureImpl = path => { captureCalls++; File.WriteAllBytes(path, RealPngBytes()); };
            photo.Shoot();
            Assert.IsTrue(photo.HasPendingShot, "一次抛错后拍照循环不应卡死");
            for (int i = 0; i < 2000 && photo.HasPendingShot; i++) yield return null;
            Assert.IsFalse(photo.HasPendingShot, "恢复后拍摄未在期限内核实");
            Assert.AreEqual(2, Directory.GetFiles(folder, "BV_*.png").Length, "恢复后应能再落一张");

            photo.Exit();
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "收尾退出应回探索态");
            Directory.Delete(folder, true);   // 每轮唯一目录，直接清理
        }

        static byte[] RealPngBytes()
        {
            var tex = new Texture2D(192, 192, TextureFormat.RGB24, false);
            var pixels = new Color32[192 * 192];
            var rng = new System.Random(7);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            var bytes = tex.EncodeToPNG();
            Object.Destroy(tex);
            return bytes;   // 噪声 PNG 实际 >10KB，> 1KB 阈值且可解码
        }
    }
}
