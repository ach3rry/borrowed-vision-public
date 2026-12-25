using NUnit.Framework;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// α0.1 新版谜题状态验证（#71/#90 复审）：旧档兼容、ID 幂等、门三态、序列化往返、
    /// 有效性校验和回滚副本独立。纯逻辑，不依赖谜题场景，也不读写玩家真实存档。
    /// </summary>
    public sealed class AlphaPuzzleStateTests
    {
        [Test]
        public void LegacyPhoneIdMigratesWithoutLosingProgress()
        {
            var state = new AlphaPuzzleState();
            state.Solved.Add("phone.1980");
            state.Solved.Add("phone.19810");
            state.Skipped.Add("phone.1980");
            Assert.IsTrue(state.Validate());
            CollectionAssert.AreEqual(new[] { "phone.19810" }, state.Solved);
            CollectionAssert.AreEqual(new[] { "phone.19810" }, state.Skipped);
            Assert.IsTrue(state.IsSolved("phone.19810"));
            Assert.IsFalse(state.MarkSolved("phone.19810"));
        }

        const string OldSaveWithoutAlpha =
            "{\"Version\":1,\"Scene\":\"Town_MVD\",\"Core\":{\"ActivePerspective\":0}," +
            "\"Progress\":{\"Evidence\":[],\"People\":[],\"Places\":[]}," +
            "\"Options\":{\"Sensitivity\":0.1,\"Fov\":70,\"Width\":1920,\"Height\":1080}," +
            "\"Position\":{\"x\":0,\"y\":0,\"z\":0},\"Yaw\":0,\"Pitch\":0}";

        [Test]
        public void A_OldSaveWithoutAlpha_GetsUsableDefault()
        {
            var save = JsonUtility.FromJson<ImmersiveSave>(OldSaveWithoutAlpha);
            Assert.IsNotNull(save);
            // 实测：JsonUtility 对缺失的 [Serializable] 字段创建默认实例，而不是 null。
            Assert.IsNotNull(save.Alpha, "旧档缺字段时 JsonUtility 补默认实例，不应拒绝旧档");
            if (save.Alpha.Solved == null) save.Alpha.Solved = new System.Collections.Generic.List<string>();
            if (save.Alpha.Doors == null) save.Alpha.Doors = new System.Collections.Generic.List<AlphaDoorState>();
            Assert.IsFalse(save.Alpha.IsSolved("phone.19810"));
            Assert.IsNull(save.Alpha.GetDoor("door.tavern"));
            Assert.IsTrue(save.Alpha.Validate());
        }

        [Test]
        public void B_MarkSolvedIsIdempotent()
        {
            var s = new AlphaPuzzleState();
            Assert.IsTrue(s.MarkSolved("phone.19810"));
            Assert.IsFalse(s.MarkSolved("phone.19810"), "重复完成不应重发奖励");
            Assert.IsTrue(s.IsSolved("phone.19810"));
            Assert.IsTrue(s.RevertSolved("phone.19810"));
            Assert.IsFalse(s.IsSolved("phone.19810"));
        }

        [Test]
        public void C_DoorThreeStates_RoundTrip()
        {
            var s = new AlphaPuzzleState();
            s.RecordDoor("door.tavern", true, false);
            var locked = s.GetDoor("door.tavern");
            Assert.IsTrue(locked.Locked);
            Assert.IsFalse(locked.Open);

            s.RecordDoor("door.tavern", false, false);   // 已解锁但关门
            var closed = s.GetDoor("door.tavern");
            Assert.IsFalse(closed.Locked, "解锁关门不能与仍锁着混淆");
            Assert.IsFalse(closed.Open);

            s.RecordDoor("door.tavern", false, true);
            var open = s.GetDoor("door.tavern");
            Assert.IsFalse(open.Locked);
            Assert.IsTrue(open.Open);

            var json = JsonUtility.ToJson(new ImmersiveSave { Version = 1, Alpha = s });
            var back = JsonUtility.FromJson<ImmersiveSave>(json);
            var restored = back.Alpha.GetDoor("door.tavern");
            Assert.IsNotNull(restored);
            Assert.IsFalse(restored.Locked);
            Assert.IsTrue(restored.Open);
        }

        [Test]
        public void D_ClosedDoorAfterUnlock_SurvivesSaveLoad()
        {
            var s = new AlphaPuzzleState();
            s.RecordDoor("door.tavern", false, false);
            var back = JsonUtility.FromJson<ImmersiveSave>(JsonUtility.ToJson(new ImmersiveSave { Version = 1, Alpha = s }));
            var door = back.Alpha.GetDoor("door.tavern");
            Assert.IsFalse(door.Locked);
            Assert.IsFalse(door.Open, "关门状态必须能保存和读回");
        }

        [Test]
        public void E_Validate_RejectsBadData()
        {
            var s = new AlphaPuzzleState();
            Assert.IsTrue(s.Validate());
            s.MarkSolved("puzzle.a");
            s.MarkSolved("puzzle.a");
            Assert.IsTrue(s.Validate(), "MarkSolved 自身不应产生重复");
            s.Solved.Add("puzzle.a");
            Assert.IsFalse(s.Validate(), "重复 ID 必须拒绝");
            s.Solved.Remove("puzzle.a");
            s.Day = 0;
            Assert.IsFalse(s.Validate(), "非法日程必须拒绝");
            s.Day = 4;
            Assert.IsTrue(s.Validate());
            s.RecordDoor("door.tavern", false, false);
            s.Solved.Add("door.tavern");
            Assert.IsFalse(s.Validate(), "谜题与门不能共用 ID");
        }

        [Test]
        public void F_Clone_IsIndependent()
        {
            var s = new AlphaPuzzleState { Day = 2, Chapter = "bell" };
            s.MarkSolved("piano.bass");
            s.RecordDoor("door.tavern", false, true);
            var copy = s.Clone();
            copy.RevertSolved("piano.bass");
            copy.GetDoor("door.tavern").Locked = true;
            Assert.IsTrue(s.IsSolved("piano.bass"), "回滚副本不得共享列表");
            Assert.IsFalse(s.GetDoor("door.tavern").Locked, "回滚副本不得共享门对象");
        }

        [Test]
        public void G_NullAndEmptyIds_AreIgnored()
        {
            var s = new AlphaPuzzleState();
            Assert.IsFalse(s.MarkSolved(null));
            Assert.IsFalse(s.MarkSolved(""));
            Assert.IsNull(s.RecordDoor(null, false, true));
            Assert.AreEqual(0, s.Solved.Count);
            Assert.AreEqual(0, s.Doors.Count);
        }

        [Test]
        public void I_OwnedDocument_IsNotRead_AndLegacyReadMigrates()
        {
            var s = new AlphaPuzzleState();
            Assert.IsTrue(s.AddOwnedDocument("doc.bible"));
            Assert.IsFalse(s.AddOwnedDocument("doc.bible"), "拥有列表应按 ID 去重");
            Assert.IsTrue(s.HasOwnedDocument("doc.bible"));
            Assert.IsFalse(s.HasRead("doc.bible"), "拿到资料不应等于已读");
            Assert.IsTrue(s.Validate(), "拥有与已读分开后状态仍应合法");

            var copy = s.Clone();
            copy.OwnedDocuments.Clear();
            Assert.IsTrue(s.HasOwnedDocument("doc.bible"), "回滚副本不得共享拥有列表");
            var roundTrip = JsonUtility.FromJson<AlphaPuzzleState>(JsonUtility.ToJson(s));
            Assert.IsTrue(roundTrip.Validate());
            Assert.IsTrue(roundTrip.HasOwnedDocument("doc.bible"));
            Assert.IsFalse(roundTrip.HasRead("doc.bible"));

            var legacy = JsonUtility.FromJson<AlphaPuzzleState>("{\"Day\":1,\"Chapter\":\"\",\"Read\":[\"doc.bible\"]}");
            Assert.IsTrue(legacy.Validate(), "旧档只有 Read 也应能校验");
            Assert.IsTrue(legacy.HasOwnedDocument("doc.bible"), "旧档 Read 要迁移成拥有，避免读档丢书");
            Assert.IsTrue(legacy.HasRead("doc.bible"));
        }

        [Test]
        public void H_Door_LockedAndOpen_IsRejectedOnWriteAndOnLoad()
        {
            var s = new AlphaPuzzleState();
            Assert.IsNull(s.RecordDoor("door.tavern", true, true), "既锁着又开着必须拒绝写入");
            Assert.AreEqual(0, s.Doors.Count);

            s.RecordDoor("door.tavern", false, true);          // 已解锁、开着
            Assert.IsNull(s.RecordDoor("door.tavern", true, true), "非法组合不得登记");
            var door = s.GetDoor("door.tavern");
            Assert.IsFalse(door.Locked, "非法写入不得改动已有记录");
            Assert.IsTrue(door.Open);
            Assert.IsTrue(s.Validate());

            door.Locked = true;                                  // 模拟坏存档
            Assert.IsFalse(s.Validate(), "坏存档里 locked&&open 的门必须拒绝");
        }
    }
}
