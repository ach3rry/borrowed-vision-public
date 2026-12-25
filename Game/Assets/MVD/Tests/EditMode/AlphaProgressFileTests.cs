using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// Q03 存档契约：缺档/坏档/I/O 错误分开返回；写档保留上一份有效备份；
    /// 临时文件清理失败不能覆盖主结果。全部在临时目录里跑，不碰玩家真实存档。
    /// </summary>
    public sealed class AlphaProgressFileTests
    {
        string originalPath;
        string directory;

        [SetUp]
        public void SetUp()
        {
            originalPath = AlphaProgressFile.Path;
            directory = Path.Combine(Path.GetTempPath(), "bv-progress-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "alpha_progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            AlphaProgressFile.Path = originalPath;
            try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
            catch (System.Exception error) { Debug.LogWarning("测试临时目录清理失败：" + error.Message); }
        }

        static AlphaPuzzleState State(string solved, params string[] items)
        {
            var state = new AlphaPuzzleState();
            state.MarkSolved(solved);
            foreach (var item in items) state.AddItem(item);
            return state;
        }

        [Test]
        public void SaveThenLoad_RoundTripsAndMissingIsDistinct()
        {
            Assert.IsNull(AlphaProgressFile.Load(out var missing));
            Assert.AreEqual(AlphaProgressStatus.Missing, missing);

            var first = State("phone.19810", "item.letter");
            Assert.IsTrue(AlphaProgressFile.Save(first, out var saved));
            Assert.AreEqual(AlphaProgressStatus.Success, saved);

            var loaded = AlphaProgressFile.Load(out var status);
            Assert.AreEqual(AlphaProgressStatus.Success, status);
            Assert.IsNotNull(loaded);
            Assert.IsTrue(loaded.IsSolved("phone.19810"));
            Assert.IsTrue(loaded.HasItem("item.letter"));
        }

        [Test]
        public void SecondSave_KeepsPreviousValidFileAsBackup()
        {
            Assert.IsTrue(AlphaProgressFile.Save(State("day1")));
            Assert.IsTrue(AlphaProgressFile.Save(State("day2")));

            var current = AlphaProgressFile.Load(out var currentStatus);
            Assert.AreEqual(AlphaProgressStatus.Success, currentStatus);
            Assert.IsTrue(current.IsSolved("day2"));

            var backup = AlphaProgressFile.LoadBackup(out var backupStatus);
            Assert.AreEqual(AlphaProgressStatus.Success, backupStatus);
            Assert.IsTrue(backup.IsSolved("day1"), "上一份有效档应保留在 .bak");
        }

        [Test]
        public void CorruptFile_ReportsCorruptAndIsNotOverwrittenAsBackup()
        {
            Assert.IsTrue(AlphaProgressFile.Save(State("day1")));
            Assert.IsTrue(AlphaProgressFile.Save(State("day2")));
            string backupPath = AlphaProgressFile.BackupOf(AlphaProgressFile.Path);
            byte[] goodBackup = File.ReadAllBytes(backupPath);

            File.WriteAllText(AlphaProgressFile.Path, "this is not json {{{");
            Assert.IsNull(AlphaProgressFile.Load(out var corrupt));
            Assert.AreEqual(AlphaProgressStatus.Corrupt, corrupt);

            // 坏档上再保存：正式文件换成新档，但最后一份有效备份必须原样保留。
            Assert.IsTrue(AlphaProgressFile.Save(State("day3"), out var saved));
            Assert.AreEqual(AlphaProgressStatus.Success, saved);
            CollectionAssert.AreEqual(goodBackup, File.ReadAllBytes(backupPath), "坏档不能覆盖最后一份有效备份");
            Assert.IsTrue(AlphaProgressFile.Load().IsSolved("day3"));
        }

        [Test]
        public void InvalidState_IsRejectedBeforeTouchingDisk()
        {
            var invalid = new AlphaPuzzleState();
            invalid.Solved.Add("dup");
            invalid.Solved.Add("dup");
            Assert.IsFalse(AlphaProgressFile.Save(invalid, out var status));
            Assert.AreEqual(AlphaProgressStatus.ValidationError, status);
            Assert.IsFalse(File.Exists(AlphaProgressFile.Path), "校验失败不应写出正式文件");
            Assert.IsEmpty(Directory.GetFiles(directory, "*.writing"), "校验失败不应留下临时文件");
        }

        [Test]
        public void IOError_LeavesNoTemporaryFileBehind()
        {
            // 让正式档路径本身是一个目录：File.Move 会失败，走 I/O 错误分支。
            Directory.CreateDirectory(AlphaProgressFile.Path);
            LogAssert.Expect(LogType.Error, new Regex("α 进度保存失败"));
            Assert.IsFalse(AlphaProgressFile.Save(State("day1"), out var status));
            Assert.AreEqual(AlphaProgressStatus.IOError, status);
            Assert.IsEmpty(Directory.GetFiles(directory, "*.writing"), "失败路径必须清理临时文件");
        }

        [Test]
        public void ManualSlots_AreIsolatedFromTheMainFile()
        {
            Assert.IsTrue(AlphaProgressFile.Save(State("main")));
            Assert.IsTrue(AlphaProgressFile.SaveSlot(1, State("slot1")));
            Assert.IsTrue(AlphaProgressFile.SaveSlot(2, State("slot2")));

            Assert.IsTrue(AlphaProgressFile.Load().IsSolved("main"));
            Assert.IsTrue(AlphaProgressFile.LoadSlot(1).IsSolved("slot1"));
            Assert.IsTrue(AlphaProgressFile.LoadSlot(2).IsSolved("slot2"));
            Assert.IsFalse(AlphaProgressFile.LoadSlot(1).IsSolved("slot2"));
        }

        [Test]
        public void LeaveToTitleOnNormalSession_DoesNotClearIt()
        {
            var story = new AlphaPuzzleState();
            story.MarkSolved("story.keep");
            AlphaPuzzleRuntime.ReplaceState(story);
            try
            {
                AlphaObserverMode.LeaveToTitle();   // 非观察者：必须是空操作
                Assert.AreSame(story, AlphaPuzzleRuntime.Current, "普通会话不能在回标题辅助方法里被清空");
                Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("story.keep"));
            }
            finally
            {
                AlphaPuzzleRuntime.ResetSession();
            }
        }
    }
}
