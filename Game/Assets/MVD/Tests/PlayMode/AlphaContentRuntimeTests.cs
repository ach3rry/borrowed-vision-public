using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#78 组件级验收：真实建 uGUI、真实点击路径调用的公开方法、事件次数、关闭与读档恢复。
    /// 不依赖正式地图，避免被地图装配进度阻塞。</summary>
    public sealed class AlphaContentRuntimeTests
    {
        GameObject cameraObject;
        Camera view;

        [SetUp]
        public void SetUp()
        {
            cameraObject = new GameObject("AlphaContentTestCamera");
            cameraObject.transform.position = Vector3.zero;
            cameraObject.transform.rotation = Quaternion.identity;
            view = cameraObject.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
        }

        [TearDown]
        public void TearDown()
        {
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        }

        static GameObject PuzzleObject()
        {
            var go = new GameObject("SudokuTest");
            var puzzle = go.AddComponent<SudokuPuzzle>();
            puzzle.Givens = "1004041020030320";
            puzzle.Solution = "1234341221434321";
            return go;
        }

        [UnityTest]
        public IEnumerator Sudoku_OpenFillAndClose_FiresSolvedOnce()
        {
            var go = PuzzleObject();
            var puzzle = go.GetComponent<SudokuPuzzle>();
            int solved = 0, closed = 0;
            puzzle.OnSolved.AddListener(() => solved++);
            puzzle.OnClosed.AddListener(() => closed++);

            Assert.IsTrue(puzzle.Open(view), "取得相机后应能打开");
            Assert.IsTrue(puzzle.IsOpen);
            Assert.IsFalse(puzzle.Open(view), "重复打开返回 false");

            const string answer = "1234341221434321";
            for (int i = 0; i < SudokuBoard.CellCount; i++)
            {
                if (puzzle.Board.IsGiven(i)) continue;
                puzzle.Select(i);
                Assert.IsTrue(puzzle.EnterDigit(answer[i] - '0'), "落子应改变盘面：" + i);
            }
            yield return null;

            Assert.IsTrue(puzzle.Solved);
            Assert.AreEqual(1, solved, "解开事件只发一次");
            puzzle.Solve();
            Assert.AreEqual(1, solved, "重复 Solve 不再发事件");

            puzzle.Close();
            Assert.IsFalse(puzzle.IsOpen);
            Assert.AreEqual(1, closed);

            puzzle.RestoreSolved(true);
            Assert.IsTrue(puzzle.Open(view), "读档后仍可打开查看");
            Assert.AreEqual(1, solved, "恢复不得重发奖励");
            puzzle.Close();
            Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Sudoku_GivenCellRejectsInputWithoutSideEffects()
        {
            var go = PuzzleObject();
            var puzzle = go.GetComponent<SudokuPuzzle>();
            Assert.IsTrue(puzzle.Open(view));
            string before = puzzle.Board.Snapshot();
            puzzle.Select(0);
            Assert.IsFalse(puzzle.EnterDigit(4), "固定格写入必须被拒");
            Assert.AreEqual(before, puzzle.Board.Snapshot());
            StringAssert.Contains("刻死", puzzle.Feedback);
            puzzle.Close();
            Object.DestroyImmediate(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator KnowledgeLock_ChooseWrongThenRight_FiresOnce()
        {
            var go = new GameObject("LockTest");
            var knowledgeLock = go.AddComponent<KnowledgeLock>();
            knowledgeLock.OptionIds = new[] { "job.a", "job.b", "job.c" };
            knowledgeLock.OptionLabels = new[] { "册页一", "册页二", "册页三" };
            knowledgeLock.CorrectOptionId = "job.b";
            int solved = 0;
            knowledgeLock.OnSolved.AddListener(() => solved++);

            Assert.IsTrue(knowledgeLock.Open(view));
            Assert.IsTrue(knowledgeLock.Choose(0));
            Assert.IsFalse(knowledgeLock.Solved);
            Assert.IsTrue(knowledgeLock.Choose(1));
            Assert.IsTrue(knowledgeLock.Solved);
            Assert.AreEqual(1, solved);
            Assert.IsFalse(knowledgeLock.Choose(2), "解开后不再接受作答");
            Assert.AreEqual(1, solved);

            knowledgeLock.Close();
            knowledgeLock.RestoreSolved(true);
            Assert.IsTrue(knowledgeLock.Open(view));
            Assert.AreEqual(1, solved, "读档恢复不得重发");
            knowledgeLock.Close();
            Object.DestroyImmediate(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Comic_AdvancesToEndFiresFinishedOnceAndRestoresQuietly()
        {
            var go = new GameObject("ComicTest");
            var comic = go.AddComponent<EndingComic>();
            comic.PlaceholderPages = 3;
            int finished = 0, closed = 0;
            comic.OnFinished.AddListener(() => finished++);
            comic.OnClosed.AddListener(() => closed++);

            Assert.IsTrue(comic.Open(view));
            Assert.AreEqual(0, comic.Sequence.Page);
            Assert.IsFalse(comic.UsesLayeredVision, "没有五镜资源时应保留占位/静态页回退");
            comic.Next();
            comic.Next();
            Assert.AreEqual(2, comic.Sequence.Page);
            comic.Next();
            Assert.IsTrue(comic.Sequence.Finished);
            Assert.AreEqual(1, finished);
            comic.Next();
            Assert.AreEqual(1, finished, "放完后继续按不重发");
            comic.Back();
            comic.Next();
            comic.Next();
            Assert.IsTrue(comic.Finished);
            Assert.AreEqual(1, finished, "回看后再次播完不能重复触发结局");

            comic.Skip();
            Assert.AreEqual(1, finished, "跳过已结束的分镜不重发");
            Assert.IsFalse(comic.IsOpen);
            Assert.AreEqual(1, closed);

            comic.RestoreFinished(true);
            Assert.IsFalse(comic.Open(view), "已看完的存档不能重播");
            Assert.AreEqual(1, finished, "读档恢复后不重发结束事件");
            comic.Close();
            Object.DestroyImmediate(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator VisionComic_UsesLayersAndAutoAdvancesAfterFirstShot()
        {
            var go = new GameObject("VisionComicTest");
            var comic = go.AddComponent<EndingComic>();
            comic.PlaceholderPages = 5;
            comic.Captions = new string[5];
            comic.Pages = new Sprite[5];
            for (int i = 0; i < 5; i++)
            {
                comic.Pages[i] = Resources.Load<Sprite>("UI/Vision/Panel" + i);
                Assert.IsNotNull(comic.Pages[i], "缺少新的 Vision 整图 Panel" + i);
            }

            Assert.IsTrue(comic.Open(view));
            Assert.IsTrue(comic.UsesLayeredVision, "五张整图存在时应启用三层视差播放");
            var audio = GameObject.Find("VisionEndingAudio").GetComponents<AudioSource>();
            Assert.AreEqual(1, audio.Length);
            Assert.AreEqual(Resources.Load<AudioClip>("Audio/MenuNocturne"), audio[0].clip);
            Assert.AreEqual(0, comic.Sequence.Page);
            Assert.IsFalse(comic.Finished);
            yield return new WaitForSecondsRealtime(10.25f);
            Assert.AreEqual(1, comic.Sequence.Page, "第一镜 10 秒后应自动叠化到第二镜");
            Assert.IsFalse(comic.Finished);
            comic.Close();
            Object.DestroyImmediate(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReadableNote_FiresReadOncePerLoadCycle()
        {
            var go = new GameObject("NoteTest");
            var note = go.AddComponent<ReadableNote>();
            note.ContentId = "note.test";
            note.Body = new string('字', 400);
            int read = 0;
            note.OnRead.AddListener(() => read++);

            Assert.IsTrue(note.Open(view));
            Assert.AreEqual(1, read);
            note.Close();
            Assert.IsTrue(note.Open(view));
            Assert.AreEqual(1, read, "同一进度内重复打开不重发");
            note.Close();

            note.RestoreRead(false);
            Assert.IsTrue(note.Open(view));
            Assert.AreEqual(2, read, "恢复为未读后可以重新记录");
            note.Close();
            Object.DestroyImmediate(go);
            yield return null;
        }
    }
}
