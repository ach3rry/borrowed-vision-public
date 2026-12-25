using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>2026-12-17 用户反馈补丁：家门前街灯型壁灯移除，以及新的一天回家时把前一天打开的门合上。</summary>
    public sealed class UserReport20261217PlayTests
    {
        const string SceneName = "Town";
        string previousSavePath;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            var dir = Path.Combine(Application.dataPath, "../Logs/UserReport20261217");
            Directory.CreateDirectory(dir);
            AlphaProgressFile.Path = Path.Combine(dir, "userfix_" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return FinishNarrative(Flow);
        }

        [TearDown]
        public void Cleanup()
        {
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
        }

        static AlphaMainlineFlow Flow => Object.FindAnyObjectByType<AlphaMainlineFlow>();

        static IEnumerator FinishNarrative(AlphaMainlineFlow flow)
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (flow.Story != null && flow.Story.Busy && Time.realtimeSinceStartup < deadline)
            {
                var d = flow.Story.Dialogue;
                if (flow.Input.TopOwner == "dialogue") d.Advance();
                if (flow.Input.TopOwner == "dialogue" && d.WaitingChoice)
                {
                    if (d.CanContinue) d.ChooseContinue();
                    else d.Choose(d.Current.Choices.Length - 1);
                }
                if (d.Hud.PageShown) d.Hud.RequestPageTurn();
                yield return null;
            }
            Assert.That(flow.Story == null || !flow.Story.Busy, Is.True, $"叙事应能走完：stage={flow.Story?.StageId} top={flow.Input.TopOwner}");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HomeWallStreetLamp_AndCompanionLight_AreRemoved()
        {
            var house = GameObject.Find("Alpha_RepairmanHouse");
            Assert.IsNotNull(house);
            var leftover = house.GetComponentsInChildren<Transform>(true).Where(t => t.name == "street_lamp_02").ToArray();
            Assert.IsEmpty(leftover, "截图里的壁挂街灯型灯具不应再出现在住所立面：" + string.Join(",", leftover.Select(t => t.position)));
            Assert.IsNull(GameObject.Find("Door gas lamp"), "移除灯具后不能留悬空点光源");
            // 户内照明和真正的落地路灯不在此次删除范围。
            Assert.IsNotEmpty(house.GetComponentsInChildren<Transform>(true).Where(t => t.name == "hanging_industrial_lamp").ToArray());
            Assert.IsNotEmpty(Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.name == "street_lamp_01_1k").ToArray());
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator NewDay_ClosesDoorsOpenedYesterday_AndKeepsLockState()
        {
            var flow = Flow;
            var state = AlphaPuzzleRuntime.Current;
            Assert.AreEqual("day1", flow.Story.StageId);
            var houseDoors = Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.GreaterOrEqual(houseDoors.Length, 4);
            foreach (var door in houseDoors) door.RestoreOpen(true);
            Assert.IsTrue(houseDoors.All(door => door.IsOpen));
            // 先正常解锁（会让桥接记录 locked=false），再模拟玩家推开门；锁着与开着同时存在是非法状态。
            flow.TavernDoor.Unlock();
            bool tavernLocked = flow.TavernDoor.Locked;
            flow.TavernDoor.Restore(tavernLocked, true);
            state.RecordDoor(flow.DoorId, tavernLocked, true);
            Assert.IsTrue(flow.TavernDoor.IsOpen);

            state.MarkSolved("grid.day1");
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (flow.Story.StageId != "day2" && Time.realtimeSinceStartup < deadline)
            {
                yield return FinishNarrative(flow);
                yield return null;
            }
            Assert.AreEqual("day2", flow.Story.StageId, "修完第一天巨钟应进入第二天住所");

            foreach (var door in houseDoors)
                Assert.IsFalse(door.IsOpen, "新的一天回到家，前一天开的门应自动关上：" + door.name);
            Assert.IsFalse(flow.TavernDoor.IsOpen, "酒馆门也应在换日黑场中合上");
            Assert.AreEqual(tavernLocked, flow.TavernDoor.Locked, "自动关门不得改变门锁进度");
            var tavernState = state.GetDoor(flow.DoorId);
            Assert.IsNotNull(tavernState);
            Assert.IsFalse(tavernState.Open, "存档里的门状态也要是关");
        }
    }
}