using NUnit.Framework;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    /// <summary>#90 09:42 复审：会话所有者语义（新游戏/场景接管/返回标题）的纯逻辑验证。</summary>
    public sealed class AlphaRuntimeTests
    {
        sealed class Owner : MonoBehaviour { }

        [TearDown]
        public void Cleanup()
        {
            AlphaPuzzleRuntime.ResetSession();
        }

        [Test]
        public void A_NewSessionCreatesState_AndAdoptReusesIt()
        {
            var first = new GameObject("owner-a").AddComponent<Owner>();
            var created = AlphaPuzzleRuntime.BeginSession(first);
            Assert.IsNotNull(created, "新会话应创建状态");
            created.MarkSolved("phone.19810");

            // 场景接管传入全新的默认状态，不能覆盖已有进度。
            var second = new GameObject("owner-b").AddComponent<Owner>();
            var adopted = AlphaPuzzleRuntime.AdoptSession(second, new AlphaPuzzleState());
            Assert.AreSame(created, adopted, "接管场景必须复用当前会话，不得覆盖");
            Assert.IsTrue(adopted.IsSolved("phone.19810"));

            AlphaPuzzleRuntime.EndSession(first);
            Assert.AreSame(created, AlphaPuzzleRuntime.Current, "旧所有者销毁不得清空新会话");
            Object.DestroyImmediate(first.gameObject);
            Object.DestroyImmediate(second.gameObject);
        }

        [Test]
        public void B_EndSessionClearsState_ForNextRun()
        {
            var owner = new GameObject("owner").AddComponent<Owner>();
            AlphaPuzzleRuntime.BeginSession(owner).MarkSolved("grid.clock");
            AlphaPuzzleRuntime.EndSession(owner);
            Assert.IsNull(AlphaPuzzleRuntime.Current, "返回标题后不应保留上一局状态");
            Object.DestroyImmediate(owner.gameObject);
        }

        [Test]
        public void C_ReplaceStateKeepsCurrentSessionObject()
        {
            var owner = new GameObject("owner").AddComponent<Owner>();
            AlphaPuzzleRuntime.BeginSession(owner);
            var loaded = new AlphaPuzzleState { Day = 3 };
            AlphaPuzzleRuntime.ReplaceState(loaded);
            Assert.AreSame(loaded, AlphaPuzzleRuntime.Current);
            Assert.AreEqual(3, AlphaPuzzleRuntime.Current.Day);
            Object.DestroyImmediate(owner.gameObject);
        }

        [Test]
        public void D_AdoptWithoutSessionUsesProposed()
        {
            var owner = new GameObject("owner").AddComponent<Owner>();
            var proposed = new AlphaPuzzleState { Chapter = "bell" };
            var adopted = AlphaPuzzleRuntime.AdoptSession(owner, proposed);
            Assert.AreSame(proposed, adopted);
            Object.DestroyImmediate(owner.gameObject);
        }

        [Test]
        public void E_AdoptWithSession_IgnoresInvalidProposed()
        {
            var first = new GameObject("owner-a").AddComponent<Owner>();
            var created = AlphaPuzzleRuntime.BeginSession(first);
            created.MarkSolved("phone.19810");

            // 坏数据（非法日程）传入时，更不能让它替换掉有效的会话状态。
            var second = new GameObject("owner-b").AddComponent<Owner>();
            var bad = new AlphaPuzzleState { Day = 0 };
            var adopted = AlphaPuzzleRuntime.AdoptSession(second, bad);
            Assert.AreSame(created, adopted, "无效的传入状态不得覆盖当前会话");
            Assert.IsTrue(adopted.IsSolved("phone.19810"), "已有进度必须保留");
            Assert.AreEqual(1, adopted.Day);
            Object.DestroyImmediate(first.gameObject);
            Object.DestroyImmediate(second.gameObject);
        }

        [Test]
        public void F_AdoptWithoutSession_InvalidProposedGetsFreshDefault()
        {
            var owner = new GameObject("owner").AddComponent<Owner>();
            var bad = new AlphaPuzzleState { Day = 99 };
            var adopted = AlphaPuzzleRuntime.AdoptSession(owner, bad);
            Assert.AreNotSame(bad, adopted, "无会话时坏数据也不能直接成为会话状态");
            Assert.IsTrue(adopted.Validate());
            Assert.AreEqual(1, adopted.Day);
            Object.DestroyImmediate(owner.gameObject);
        }

        [Test]
        public void G_AdoptWithoutSession_NullProposedGetsFreshDefault()
        {
            var owner = new GameObject("owner").AddComponent<Owner>();
            var adopted = AlphaPuzzleRuntime.AdoptSession(owner, null);
            Assert.IsNotNull(adopted);
            Assert.IsTrue(adopted.Validate());
            Assert.AreSame(owner, AlphaPuzzleRuntime.Owner, "接管者成为会话所有者");
            Object.DestroyImmediate(owner.gameObject);
        }
    }
}
