using NUnit.Framework;

namespace Group9.MVD.Tests
{
    /// <summary>#78 内容的纯规则验收：数独题面、固定格、冲突、快照，知识锁 optionId，漫画分镜状态。
    /// 不加载场景、不建 UI——跑得快，失败时能直接指出是规则还是视图。</summary>
    public sealed class AlphaContentRulesTests
    {
        // #78 候选：4×4，0 为空。已独立穷举确认唯一解（见 Issue 评论）。
        const string Candidate = "1004041020030320";
        const string Answer = "1234341221434321";
        const string Empty = "0000000000000000";

        [Test]
        public void Sudoku_CandidateHasExactlyOneSolution()
        {
            Assert.AreEqual(1, SudokuBoard.CountSolutions(Candidate), "候选数独必须唯一解");
            Assert.AreEqual(Answer, SudokuBoard.Solve(Candidate));
        }

        [Test]
        public void Sudoku_GivensAreLockedAndKeepTheirValue()
        {
            var board = new SudokuBoard(Candidate);
            Assert.IsTrue(board.IsGiven(0));
            Assert.AreEqual(1, board[0]);
            Assert.IsFalse(board.Set(0, 4), "固定格不可改");
            Assert.AreEqual(1, board[0], "被拒绝的写入不能有副作用");
            Assert.IsFalse(board.Clear(0), "固定格也不可清空");
            Assert.IsFalse(board.Set(0, 1), "写入相同值不算改动");
        }

        [Test]
        public void Sudoku_DetectsRowColumnAndBoxConflicts()
        {
            var board = new SudokuBoard(Empty);
            Assert.IsTrue(board.Set(0, 1));
            Assert.IsTrue(board.Set(1, 1));
            Assert.IsTrue(board.HasConflict(0), "同一行重复");
            Assert.IsTrue(board.HasConflict(1));

            board.Clear(1);
            Assert.IsTrue(board.Set(4, 1));       // 第 0 列第 1 行
            Assert.IsTrue(board.HasConflict(0), "同一列重复");

            board.Clear(4);
            Assert.IsTrue(board.Set(5, 1));       // 同宫（左上 2×2）
            Assert.IsTrue(board.HasConflict(0), "同一宫重复");

            board.Clear(5);
            Assert.IsFalse(board.HasConflict(0), "清掉重复后不再冲突");
        }

        [Test]
        public void Sudoku_WouldConflictDoesNotTouchTheBoard()
        {
            var board = new SudokuBoard(Candidate);
            string before = board.Snapshot();
            Assert.IsTrue(board.WouldConflict(5, 1), "第 1 行已有 1");
            Assert.AreEqual(before, board.Snapshot());
        }

        [Test]
        public void Sudoku_IllegalMoveHasNoSideEffects()
        {
            var board = new SudokuBoard(Candidate);
            string before = board.Snapshot();
            Assert.IsFalse(board.Set(16, 1), "越界");
            Assert.IsFalse(board.Set(-1, 1), "越界");
            Assert.IsFalse(board.Set(5, 5), "值越界");
            Assert.AreEqual(before, board.Snapshot());
        }

        [Test]
        public void Sudoku_IsSolvedOnlyWhenFullAndClean()
        {
            var board = new SudokuBoard(Candidate);
            for (int i = 0; i < SudokuBoard.CellCount; i++)
            {
                if (board.IsGiven(i)) continue;
                Assert.IsTrue(board.Set(i, Answer[i] - '0'), "非固定格应可写：" + i);
            }
            Assert.IsTrue(board.IsFull);
            Assert.IsTrue(board.IsSolved);

            Assert.IsTrue(board.Clear(1), "第 1 格不是固定格");
            Assert.IsFalse(board.IsSolved, "少一格不算解开");
        }

        [Test]
        public void Sudoku_ResetRestoresGivensAndClearsProgress()
        {
            var board = new SudokuBoard(Candidate);
            board.Set(1, 2);          // 第 1 格是空位；第 5 格是固定格，写不进去
            board.Reset(Candidate);
            Assert.AreEqual(0, board[1]);
            for (int i = 0; i < SudokuBoard.CellCount; i++)
                Assert.AreEqual(board.IsGiven(i), Candidate[i] != '0', "固定格应与题面一致：" + i);
        }

        [Test]
        public void Sudoku_SnapshotRoundTripsAndRejectsGivenChange()
        {
            var board = new SudokuBoard(Candidate);
            Assert.IsTrue(board.Set(1, 3));
            string snapshot = board.Snapshot();
            var restored = new SudokuBoard(Candidate);
            restored.RestoreSnapshot(snapshot);
            Assert.AreEqual(snapshot, restored.Snapshot());

            char[] tampered = snapshot.ToCharArray();
            tampered[0] = '4';
            Assert.Throws<System.ArgumentException>(() => restored.RestoreSnapshot(new string(tampered)),
                "快照不能改动固定格");
        }

        [Test]
        public void KnowledgeLock_OnlyTheConfiguredIdSolvesOnce()
        {
            var rules = new KnowledgeLockRules(new[] { "job.a", "job.b", "job.c" },
                new[] { "册页一", "册页二", "册页三" }, "job.b");
            Assert.IsFalse(rules.Solved);
            Assert.IsTrue(rules.Choose("job.a"));
            Assert.IsFalse(rules.Solved);
            Assert.IsFalse(rules.Choose("job.unknown"), "未知 id 不生效");
            Assert.IsTrue(rules.Choose("job.b"));
            Assert.IsTrue(rules.Solved);
            Assert.IsFalse(rules.Choose("job.c"), "已解开后不再改变");
            Assert.AreEqual("job.b", rules.ChosenId);
        }

        [Test]
        public void KnowledgeLock_DoesNotRequireReadingAnythingFirst()
        {
            // #78：允许玩家直接知道答案，不把「先读过」作为前置条件。
            var rules = new KnowledgeLockRules(new[] { "job.a", "job.b" }, new[] { "甲", "乙" }, "job.a");
            Assert.IsTrue(rules.Choose("job.a"));
            Assert.IsTrue(rules.Solved);
        }

        [Test]
        public void KnowledgeLock_RestoreKeepsStateWithoutSolvingAgain()
        {
            var rules = new KnowledgeLockRules(new[] { "job.a", "job.b", "job.c" },
                new[] { "一", "二", "三" }, "job.c");
            rules.Choose("job.a");
            rules.RestoreSolved(false, "job.a");
            Assert.IsFalse(rules.Solved);
            Assert.AreEqual("job.a", rules.ChosenId, "读档保留已选记录");
            rules.RestoreSolved(true);
            Assert.IsTrue(rules.Solved);
            Assert.AreEqual("job.c", rules.ChosenId);
        }

        [Test]
        public void KnowledgeLock_RejectsBadConfiguration()
        {
            Assert.Throws<System.ArgumentException>(() =>
                new KnowledgeLockRules(new[] { "a" }, new[] { "一" }, "a"), "至少两个选项");
            Assert.Throws<System.ArgumentException>(() =>
                new KnowledgeLockRules(new[] { "a", "a" }, new[] { "一", "二" }, "a"), "id 不得重复");
            Assert.Throws<System.ArgumentException>(() =>
                new KnowledgeLockRules(new[] { "a", "b" }, new[] { "一", "二" }, "c"), "答案必须在选项里");
        }

        [Test]
        public void Comic_AdvancesBacksAndFinishesOnce()
        {
            var comic = new ComicSequence(3);
            Assert.IsFalse(comic.Started);
            Assert.IsTrue(comic.Begin());
            Assert.IsFalse(comic.Begin(), "重复开始不重置进度");
            Assert.AreEqual(0, comic.Page);

            Assert.IsTrue(comic.Advance());
            Assert.IsTrue(comic.Advance());
            Assert.IsFalse(comic.Advance(), "最后一格再前进 = 放完，页面不变");
            Assert.IsTrue(comic.Finished);
            Assert.IsFalse(comic.Skip(), "已放完时跳过不重复生效");

            Assert.IsTrue(comic.Back());
            Assert.IsFalse(comic.Finished, "回看后清除放完标记");
            Assert.AreEqual(1, comic.Page);
        }

        [Test]
        public void Comic_SkipMarksFinishedAndRestoreStaysFinished()
        {
            var comic = new ComicSequence(4);
            comic.Begin();
            Assert.IsTrue(comic.Skip());
            Assert.IsTrue(comic.Finished);

            var loaded = new ComicSequence(4);
            loaded.Restore(true);
            Assert.IsTrue(loaded.Finished);
            Assert.AreEqual(3, loaded.Page, "恢复放完状态应停在末格");
        }
    }
}
