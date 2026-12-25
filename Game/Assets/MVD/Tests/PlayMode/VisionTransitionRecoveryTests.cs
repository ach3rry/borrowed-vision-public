using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#49 评审②的定向验证：借眼过渡协程中途抛异常时，最小解锁（Busy 释放、
    /// Mode 回探索）必须仍然发生，不得把玩家锁死在过渡态。故障注入：RequestSwitch 成功
    /// 交接后立刻清空 Profiles，下一帧 Environment 的 Profile 查找必抛——协程异常中止，
    /// 只能靠 Animate 的最小解锁 finally 兜住（旧写法里兜底提交先抛，解锁行永远到不了）。
    /// 正常完成的切换由 V03WalkthroughTests / SoundscapeBehaviorTests 覆盖，这里不重复。
    /// 与 SoundscapeBehaviorTests 相同，借眼段在 ResetDemo 出生点做，安全落脚点有保证。</summary>
    public sealed class VisionTransitionRecoveryTests
    {
        static IEnumerator Settle(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TransitionExceptionStillUnlocksBusyAndMode()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(1f);
            var vision = game.Perspectives.Immersion;
            Assert.IsNotNull(vision, "PerspectiveManager 未接 ImmersiveVision");

            game.UnlockPerspective(PerspectiveId.StationMaster);
            LogAssert.ignoreFailingMessages = true;   // 注入的异常会以 Exception 进日志，属预期
            try
            {
                Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster),
                    "出生点 RequestSwitch 被拒，提示：" + game.Message);
                Assert.IsTrue(game.Perspectives.Busy, "交接给过渡协程后应处于 Busy");
                Assert.AreEqual(GameplayMode.Transition, game.Mode, "交接后应处于过渡态");
                vision.Profiles = new VisionProfile[0];   // 注入：下一帧 Profile 查找必抛
                float deadline = Time.unscaledTime + 8f;
                while (game.Perspectives.Busy && Time.unscaledTime < deadline) yield return null;
                Assert.IsFalse(game.Perspectives.Busy, "协程中途抛错后 Busy 未释放（解锁被吞）");
                Assert.AreEqual(GameplayMode.Explore, game.Mode, "协程中途抛错后 Mode 卡在过渡态");
                yield return null;
                Assert.AreEqual(GameplayMode.Explore, game.Mode, "解锁后一帧不应回跳过渡态");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
        [UnityTest, Timeout(240000)]
        public IEnumerator FallResetAndDisableRestoreTransitionOwnership()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(1f);
            var vision = game.Perspectives.Immersion;
            game.UnlockPerspective(PerspectiveId.StationMaster);

            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            Assert.AreEqual(GameplayMode.Transition, game.Mode);
            game.Player.transform.position = new Vector3(18f, -7f, 0f);
            yield return null;   // 真实 Update 的 y<-6 路径触发 FallReset
            Assert.IsFalse(game.Perspectives.Busy, "FallReset 后 Busy 未释放");
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "FallReset 中断过渡后 Mode 卡死");
            Assert.AreEqual(PerspectiveId.Reality, game.State.ActivePerspective);
            Assert.IsNull(game.Player.View.targetTexture, "FallReset 后主相机仍指向残影 RT");
            foreach (var renderer in game.Perspectives.Bridge.GetComponentsInChildren<Renderer>(true))
                Assert.IsFalse(renderer.enabled, "FallReset 后旧桥仍显现在 Reality");

            yield return Settle(.2f);
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster), "复位后不能再次借眼");
            vision.enabled = false;
            Assert.IsFalse(game.Perspectives.Busy, "OnDisable 后 Busy 未释放");
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "OnDisable 中断过渡后 Mode 卡死");
            Assert.IsNull(game.Player.View.targetTexture, "OnDisable 后主相机仍指向残影 RT");
            vision.enabled = true;
        }
    }
}
