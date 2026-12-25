using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 两级帮助与分区跌落恢复的纯逻辑验证（α0.1 遗留项）：
    /// 步骤表的「当前步骤」、罗盘方位/距离措辞、跳过留痕的存档往返，以及跌落样本的回退选取。
    /// 不加载场景，也不读写玩家真实存档。
    /// </summary>
    public sealed class AlphaHelpTests
    {
        static AlphaStep Step(string id, bool done) => new AlphaStep { Id = id, Title = id, Done = () => done };

        [Test]
        public void A_Current_ReturnsFirstUnfinishedStep()
        {
            var steps = new List<AlphaStep> { Step("a", true), Step("b", true), Step("c", false), Step("d", false) };
            Assert.AreEqual("c", AlphaHelpSteps.Current(steps).Id);
            Assert.IsNull(AlphaHelpSteps.Current(new List<AlphaStep> { Step("a", true) }), "全部做完应返回 null");
            Assert.IsNull(AlphaHelpSteps.Current(null));
        }

        [Test]
        public void B_Compass_EightDirections()
        {
            // 世界 +Z 为北、+X 为东。
            Assert.AreEqual("北", AlphaHelpSteps.Compass(new Vector3(0f, 0f, 10f)));
            Assert.AreEqual("东", AlphaHelpSteps.Compass(new Vector3(10f, 0f, 0f)));
            Assert.AreEqual("南", AlphaHelpSteps.Compass(new Vector3(0f, 0f, -10f)));
            Assert.AreEqual("西", AlphaHelpSteps.Compass(new Vector3(-10f, 0f, 0f)));
            Assert.AreEqual("东北", AlphaHelpSteps.Compass(new Vector3(10f, 0f, 10f)));
            Assert.AreEqual("东南", AlphaHelpSteps.Compass(new Vector3(10f, 0f, -10f)));
            Assert.AreEqual("西南", AlphaHelpSteps.Compass(new Vector3(-10f, 0f, -10f)));
            Assert.AreEqual("西北", AlphaHelpSteps.Compass(new Vector3(-10f, 0f, 10f)));
        }

        [Test]
        public void C_Bearing_UsesHorizontalDistance()
        {
            string text = AlphaHelpSteps.Bearing(new Vector3(0f, 0f, 0f), new Vector3(30f, 12f, 40f));
            StringAssert.Contains("东北", text);
            StringAssert.Contains("50", text, "距离应只算水平位移（30/40/50），不把 12 m 高度算进去");
            Assert.AreEqual("就在你站的地方。", AlphaHelpSteps.Bearing(Vector3.zero, new Vector3(.5f, 0f, .5f)));
        }

        [Test]
        public void D_Skipped_RoundTripsThroughJsonAndValidate()
        {
            var state = new AlphaPuzzleState();
            state.MarkSolved("box.anthony");
            state.AddSkipped("box.anthony");
            Assert.IsTrue(state.WasSkipped("box.anthony"));
            Assert.IsTrue(state.IsSolved("box.anthony"), "跳过同时要记完成，主线才会继续推进");

            string json = JsonUtility.ToJson(state);
            var loaded = JsonUtility.FromJson<AlphaPuzzleState>(json);
            Assert.IsTrue(loaded.WasSkipped("box.anthony"), "跳过留痕必须跟着存档走");
            Assert.IsTrue(loaded.Validate());
        }

        [Test]
        public void E_OldSaveWithoutSkipped_GetsEmptyList()
        {
            var old = new AlphaPuzzleState();
            string json = JsonUtility.ToJson(old);
            // 模拟旧档：整个 Skipped 字段都不存在（连同前面的逗号一起去掉，否则 JSON 语法就坏了）。
            json = System.Text.RegularExpressions.Regex.Replace(json, @",?\s*""Skipped""\s*:\s*\[[^\]]*\]", "");
            StringAssert.DoesNotContain("Skipped", json);
            var loaded = JsonUtility.FromJson<AlphaPuzzleState>(json);
            loaded.Normalize();
            Assert.IsNotNull(loaded.Skipped, "旧档没有 Skipped 字段时应补空列表，不能留 null");
            Assert.AreEqual(0, loaded.Skipped.Count);
            Assert.IsTrue(loaded.Validate());
        }

        [Test]
        public void F_DuplicateSkipped_RejectedByValidate()
        {
            var state = new AlphaPuzzleState();
            state.MarkSolved("box.anthony");
            state.Skipped.Add("box.anthony");
            state.Skipped.Add("box.anthony");
            Assert.IsFalse(state.Validate(), "跳过列表里重复 ID 属于坏档");
        }

        [Test]
        public void G_Clone_DoesNotShareSkippedList()
        {
            var state = new AlphaPuzzleState();
            state.MarkSolved("lock.job");
            state.AddSkipped("lock.job");
            var copy = state.Clone();
            copy.AddSkipped("pillar.church");
            Assert.IsFalse(state.WasSkipped("pillar.church"), "回滚副本不能与原状态共用同一个列表");
        }

        [Test]
        public void H_PickRestore_PrefersSampleOlderThanRewind()
        {
            var samples = new List<AlphaRespawnNetwork.Sample>
            {
                new AlphaRespawnNetwork.Sample { Position = Vector3.zero, Time = 8f },
                new AlphaRespawnNetwork.Sample { Position = Vector3.one, Time = 9.9f }
            };
            Assert.IsTrue(AlphaRespawnNetwork.PickRestore(samples, 10f, .45f, out int index));
            Assert.AreEqual(0, index, "10 s 跌落时，9.9 s 那条是刚踩上的崖沿，应退到 8 s 的样本");
        }

        [Test]
        public void I_PickRestore_FallsBackToOldestWhenAllRecent()
        {
            var samples = new List<AlphaRespawnNetwork.Sample>
            {
                new AlphaRespawnNetwork.Sample { Position = Vector3.zero, Time = 9.9f },
                new AlphaRespawnNetwork.Sample { Position = Vector3.one, Time = 9.95f }
            };
            Assert.IsTrue(AlphaRespawnNetwork.PickRestore(samples, 10f, .45f, out int index));
            Assert.AreEqual(0, index, "全都比 rewind 新时用最旧的一条，不能没有落点");
        }

        [Test]
        public void J_PickRestore_EmptyReturnsFalse()
        {
            Assert.IsFalse(AlphaRespawnNetwork.PickRestore(new List<AlphaRespawnNetwork.Sample>(), 10f, .45f, out _));
            Assert.IsFalse(AlphaRespawnNetwork.PickRestore(null, 10f, .45f, out _));
        }
    }
}
