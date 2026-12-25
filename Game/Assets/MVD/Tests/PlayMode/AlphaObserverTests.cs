using System.Collections;
using System.IO;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 观察者（自由漫游）与照片模式在正式图上的隔离取证（#30/#6/#71）：
    /// 进入后门全部可用、谜题可玩，但存档文件一个字节都不变；退出后正式会话原样回来。
    /// 照片模式要在观察者里也进得去，退出时相机局部姿态与 FOV 必须还原。
    /// </summary>
    public sealed class AlphaObserverTests
    {
        AlphaMainlineFlow flow;
        PrototypeGameManager game;
        string previousSavePath;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            AlphaPuzzleRuntime.ResetSession();
            string directory = Path.Combine(Application.dataPath, "../Logs/Tests");
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "observer-" + System.Guid.NewGuid().ToString("N") + ".json");
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "正式图缺少 AlphaMainlineFlow");
            game = flow.Game;
            game.SetMode(GameplayMode.Explore);
        }

        [TearDown]
        public void LeaveObserver()
        {
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
            AlphaObserverMode.RequestedFromTitle = false;
            AlphaProgressFile.Delete();
            File.Delete(AlphaProgressFile.BackupOf(AlphaProgressFile.Path));
            AlphaPuzzleRuntime.ResetSession();
            AlphaProgressFile.Path = previousSavePath;
        }

        [UnityTest]
        public IEnumerator Observer_JumpToAllStops_DoesNotCreateStorySave()
        {
            game.SetMode(GameplayMode.Pause);
            Assert.IsFalse(AlphaObserverMode.JumpTo(flow, AlphaObserverMode.Stop.Tavern));
            // 开场检查点可能在进入观察者之前已经落过一次正式档；先清掉，再验证观察者期间不再写。
            AlphaProgressFile.Delete();
            flow.EnterObserver();
            yield return null;
            var state = AlphaPuzzleRuntime.Current;
            int solved = state.Solved.Count;
            var stops = (AlphaObserverMode.Stop[])System.Enum.GetValues(typeof(AlphaObserverMode.Stop));
            foreach (var stop in stops)
            {
                game.SetMode(GameplayMode.Pause);
                Assert.IsTrue(AlphaObserverMode.JumpTo(flow, stop), "无法到达观察地点 " + stop);
                Assert.AreEqual(GameplayMode.Explore, game.Mode);
                Assert.AreEqual(solved, state.Solved.Count);
                yield return null;
            }
            Assert.IsFalse(AlphaProgressFile.Exists, "进入或跳转观察者地点不能创建正式存档");
        }

        [UnityTest]
        public IEnumerator Observer_UnlocksDoors_ButNeverWritesTheStorySave()
        {
            flow.Save();   // 先落一次正式档，拿到稳定的比对基准
            string path = AlphaProgressFile.Path;
            byte[] before = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var story = AlphaPuzzleRuntime.Current;

            Assert.IsTrue(flow.TavernDoor.Locked, "正式剧情里酒馆门起初应闩着");
            var innerDoor = FindDoor("item.church_key");
            Assert.IsNotNull(innerDoor, "正式图应有需要钥匙的内室门");
            flow.EnterObserver();
            yield return null;

            Assert.IsTrue(AlphaObserverMode.Active, "应进入观察者会话");
            Assert.IsFalse(flow.TavernDoor.Locked, "观察者里酒馆门应已解锁");
            Assert.IsEmpty(innerDoor.KeyId, "内室门不应再要求钥匙");

            // 观察者里随便解一个谜题、拿一个奖励：都只写在临时副本上。
            AlphaPuzzleRuntime.Current.MarkSolved("observer.probe");
            AlphaPuzzleRuntime.Current.AddItem("item.church_key");
            Assert.IsFalse(flow.Save(), "观察者会话禁止写档");

            byte[] after = File.Exists(path) ? File.ReadAllBytes(path) : null;
            Assert.AreEqual(before == null ? 0 : before.Length, after == null ? 0 : after.Length, "存档文件长度不应变化");
            if (before != null) CollectionAssert.AreEqual(before, after, "观察者里不应改动正式存档内容");

            AlphaObserverMode.LeaveToTitle();
            Assert.IsFalse(AlphaObserverMode.Active);
            Assert.AreSame(story, AlphaPuzzleRuntime.Current, "退出后应回到同一个正式会话对象");
            Assert.IsFalse(AlphaPuzzleRuntime.Current.IsSolved("observer.probe"), "观察者里的完成态不能带回正式档");
        }

        [UnityTest]
        public IEnumerator Observer_SolvesPuzzleVoluntarily_StoryStaysUntouched()
        {
            var story = AlphaPuzzleRuntime.Current;
            int solvedBefore = story != null ? story.Solved.Count : 0;
            flow.EnterObserver();
            yield return null;

            var station = flow.Content.Find(s => s.Id == "grid.tavern");
            Assert.IsNotNull(station?.Grid, "正式图缺少酒馆铜板锁");
            // 等价于玩家在观察者里解开了这道德线：完成态写进临时副本，面板也摆成已解状态。
            AlphaPuzzleRuntime.Current.MarkSolved("grid.tavern");
            station.Grid.RestoreSolved(true);
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("grid.tavern"), "观察者里谜题应可解");
            Assert.IsFalse(flow.Save(), "观察者不落盘");

            AlphaObserverMode.LeaveToTitle();
            Assert.AreEqual(solvedBefore, AlphaPuzzleRuntime.Current.Solved.Count, "正式档的完成数不应变化");
            Assert.IsTrue(ReferenceEquals(story, AlphaPuzzleRuntime.Current));
        }

        [UnityTest]
        public IEnumerator NewGame_FailedBridgeRestoresLiveStateAndLeavesDiskAlone()
        {
            var state = AlphaPuzzleRuntime.Current;
            state.MarkSolved(flow.PhoneId);
            flow.PhoneBridge.Restore();
            Assert.IsTrue(flow.Phone.Solved);
            Assert.IsTrue(flow.Save());
            byte[] before = File.ReadAllBytes(AlphaProgressFile.Path);
            void RejectReset(bool solved)
            {
                if (!solved) throw new System.InvalidOperationException("恢复检查中断");
            }
            flow.PhoneBridge.ApplyRestoredSolved.AddListener(RejectReset);
            try
            {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("状态恢复失败[\\s\\S]*恢复检查中断"));
                flow.NewGame();
                Assert.AreSame(state, AlphaPuzzleRuntime.Current);
                Assert.IsTrue(flow.Phone.Solved);
                CollectionAssert.AreEqual(before, File.ReadAllBytes(AlphaProgressFile.Path));
            }
            finally { flow.PhoneBridge.ApplyRestoredSolved.RemoveListener(RejectReset); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_SavesLastChangeOnce_ThenReleasesOwner()
        {
            AlphaPuzzleRuntime.Current.AddEvent("talk.ivan.1");
            Assert.IsTrue(flow.TryReturnToTitle());
            Assert.IsFalse(flow.TryReturnToTitle());
            Assert.IsNull(AlphaPuzzleRuntime.Current);
            Assert.IsNull(AlphaPuzzleRuntime.Owner);
            yield return null;
            yield return null;
            Assert.AreEqual("Title", SceneManager.GetActiveScene().name);
            Assert.IsTrue(AlphaProgressFile.Load().HasEvent("talk.ivan.1"));
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            Assert.IsTrue(AlphaPuzzleRuntime.Current.HasEvent("talk.ivan.1"));
        }

        [UnityTest]
        public IEnumerator ReturnToTitle_SaveFailure_KeepsSessionAndScene()
        {
            var story = AlphaPuzzleRuntime.Current;
            Assert.IsNotNull(story, "正式图应有剧情会话");
            string goodPath = AlphaProgressFile.Path;
            string blocked = goodPath + ".as-directory";
            Directory.CreateDirectory(blocked);
            AlphaProgressFile.Path = blocked;
            try
            {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("α 进度保存失败"));
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("返回标题前保存失败"));
                Assert.IsFalse(flow.TryReturnToTitle(), "保存失败时不能结束会话");
                yield return null;
                Assert.AreSame(story, AlphaPuzzleRuntime.Current, "失败后应保留原会话");
                Assert.AreEqual("Town", SceneManager.GetActiveScene().name, "失败后不应切场景");
                Assert.IsTrue(flow.isActiveAndEnabled, "失败后主线组件应继续工作");
            }
            finally
            {
                AlphaProgressFile.Path = goodPath;
                try { Directory.Delete(blocked, true); } catch (System.Exception error) { Debug.LogWarning(error.Message); }
            }
        }

        [UnityTest]
        public IEnumerator PhotoMode_WorksInObserver_AndRestoresCamera()
        {
            var photo = game.GetComponent<PhotoMode>();
            Assert.IsNotNull(photo, "正式图应挂 PhotoMode");
            flow.EnterObserver();
            yield return null;
            yield return null;

            game.SetMode(GameplayMode.Explore);
            var cam = flow.Player.View;
            var eye = cam.transform.localPosition;
            float fov = cam.fieldOfView;
            photo.Enter();
            yield return null;
            Assert.IsTrue(photo.IsActive, "观察者里应能进入照片模式");
            Assert.AreEqual(GameplayMode.Photo, game.Mode);

            // 模拟自由取景：把相机抬起来、拉远，再调 FOV。
            cam.transform.position += new Vector3(0f, 4f, 0f);
            cam.fieldOfView = 45f;
            photo.Exit();
            yield return null;

            Assert.IsFalse(photo.IsActive);
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "退出摄影应回到探索态");
            Assert.That(Vector3.Distance(cam.transform.localPosition, eye), Is.LessThan(.001f), "相机局部姿态应还原");
            Assert.That(cam.fieldOfView, Is.EqualTo(fov).Within(.01f), "FOV 应还原");
        }

        [UnityTest]
        public IEnumerator PhotoMode_InStory_KeepsNoclipOff()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaContentTests.FinishNarrative(flow);
            game.SetMode(GameplayMode.Explore);
            var photo = game.GetComponent<PhotoMode>();
            photo.Enter();
            yield return null;
            Assert.IsTrue(photo.IsActive);
            Assert.IsFalse(photo.AllowNoclip, "正式剧情里摄影不应开放开发飞行");
            photo.Exit();
            yield return null;
            Assert.AreEqual(GameplayMode.Explore, game.Mode);
        }

        static HouseDoor FindDoor(string key)
        {
            foreach (var door in Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (door.KeyId == key) return door;
            return null;
        }
    }
}
