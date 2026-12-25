using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>V03 上的完整玩法线（计划 A 验收）。按剧情顺序分段，每段一个测试——哪段断了，测试名直接指出。
    /// 坐标：书店段为 V03 实测（门洞 x=-46.38、临街面 z=11、书台贴西墙）；站台/广场/桥/档案馆沿用与 Town_Immersive 相同的布局。
    /// 存档落 Logs/ 下（不写进 Assets）。不依赖 WaitForEndOfFrame（批处理下会挂，经验录 #39）。</summary>
    public sealed class V03WalkthroughTests
    {
        const string Scene = "Town_MVD_V03";
        static readonly string SaveFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Walkthrough/v03-save.json"));
        ImmersiveExperience e;
        PrototypeGameManager game;
        FirstPersonController player;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Scene), "构建场景列表缺 " + Scene);
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null; yield return null;
            e = Object.FindAnyObjectByType<ImmersiveExperience>();
            Assert.IsNotNull(e, Scene + " 没有 ImmersiveExperience（先跑 Tools/Group 9/P1/Wire Gameplay）");
            game = e.Game; player = game.Player;
            for (int i = 0; i < 10; i++) yield return null;
            e.NewGame();
            for (int i = 0; i < 5; i++) yield return null;
            Directory.CreateDirectory(Path.GetDirectoryName(SaveFile));
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        IEnumerator Walk(Vector3 target, int budget = 3000)
        {
            while (Vector2.Distance(Flat(player.transform.position), Flat(target)) > .13f)
            {
                Assert.Greater(--budget, 0, "角色被阻挡：玩家=" + player.transform.position + " 目标=" + target);
                var direction = target - player.transform.position; direction.y = 0;
                player.transform.rotation = Quaternion.LookRotation(direction);
                player.MoveInput(Vector2.up, .025f);
                yield return null;
                Assert.Greater(player.transform.position.y, -1, "路线不应跌落：" + player.transform.position);
            }
            for (int i = 0; i < 12; i++) { player.MoveInput(Vector2.zero, .025f); yield return null; }
        }

        void LookTo(Vector3 point)
        {
            Vector3 direction = point - player.View.transform.position;
            player.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, 0);
            player.RestoreLook(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg);
        }

        void Use(string name, bool inactive = false)
        {
            Transform target = null;
            foreach (var t in Object.FindObjectsByType<Transform>(inactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name == name) { target = t; break; }
            Assert.IsNotNull(target, "找不到交互物 " + name);
            var collider = target.GetComponent<Collider>();
            Assert.IsNotNull(collider, name + " 缺 Collider");
            LookTo(collider.bounds.center);
            Assert.IsTrue(e.Interactor.TryInteract(), "射线交互未命中：" + name + " 玩家=" + player.transform.position + " 距离=" + Vector3.Distance(player.View.transform.position, collider.bounds.center).ToString("F2"));
        }

        IEnumerator Switch(PerspectiveId id)
        {
            Assert.IsTrue(game.Perspectives.RequestSwitch(id), "RequestSwitch 被拒：" + id + "（Busy=" + game.Perspectives.Busy + " Mode=" + game.Mode + "）");
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(game.Perspectives.Busy, "视角过渡未在 1.2s 内结束");
            Assert.AreEqual(GameplayMode.Explore, game.Mode);
            Assert.AreEqual(id, game.State.ActivePerspective, "视角未切换到 " + id);
        }

        void Borrow(string npc)
        {
            Use(npc);
            Assert.AreEqual(GameplayMode.Dialogue, game.Mode);
            Assert.IsFalse(e.CanBorrow, "对话第一步不应能借眼");
            e.AcceptBorrow(); Assert.AreEqual(GameplayMode.Dialogue, game.Mode, "未走到最后一句不应能借眼");
            e.AdvanceDialogue(); e.AdvanceDialogue();
            Assert.IsTrue(e.CanBorrow);
            e.AcceptBorrow();
            Assert.AreEqual(GameplayMode.Explore, game.Mode);
        }

        // ———— 第 1 段：站前告示 → 书店（推门、读书、看照片、开关收音机）————
        [UnityTest, Timeout(240000)]
        public IEnumerator S1_NoticeThenBookshop()
        {
            yield return Walk(new Vector3(-60, 0, 1.8f)); Use("RainNotice");
            Assert.AreEqual(GameplayMode.Read, game.Mode);
            Assert.Contains("notice", e.Progress.Evidence);
            e.CloseReading();

            // V03 书店门洞在 x=-46.38；从门前 z=8.5 走到门口，推门，入内
            yield return Walk(new Vector3(-46.38f, 0, 8.5f));
            Use(e.BookDoor.Leaf.name);
            Assert.IsTrue(e.BookDoor.IsOpen, "书店门未打开");
            yield return new WaitForSeconds(.9f);
            yield return Walk(new Vector3(-46.38f, 0, 12.5f));
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual("wood", e.Sound.CurrentSurface, "进店后应为木地板音（BookshopZone 未覆盖玩家位置？）");
            Assert.Greater(e.Sound.CurrentIndoorBlend, .8f, "室内混音未淡入");
            Assert.Less(e.Sound.RainSource.volume, .18f, "室内雨声应压低");

            // 书台三件贴西墙（x≈-52）；站位在书台前 1.3m
            yield return Walk(new Vector3(-50.6f, 0, 14.0f)); Use("HistoryBook");
            Assert.AreEqual(GameplayMode.Inspect, game.Mode);
            Assert.IsNotNull(e.Inspection.Display);
            var feet = player.transform.position;
            player.MoveInput(Vector2.up, .5f);
            Assert.AreEqual(feet, player.transform.position, "检视中不应能走动");
            e.Inspection.Rotate(new Vector2(80, 25)); e.Inspection.Zoom(.1f);
            e.Inspection.End();
            Assert.Contains("town_book", e.Progress.Evidence);

            yield return Walk(new Vector3(-50.6f, 0, 14.9f)); Use("OldPhotograph");
            Assert.AreEqual(GameplayMode.Inspect, game.Mode);
            e.Inspection.End();
            Assert.Contains("old_photo", e.Progress.Evidence);

            yield return Walk(new Vector3(-50.6f, 0, 15.6f)); Use("OldRadio");
            Assert.IsTrue(e.Sound.RadioOn, "收音机未打开");
            Assert.IsTrue(e.Sound.IsBroadcasting, "广播声源未响");
            Use("OldRadio");
            Assert.IsFalse(e.Sound.RadioOn);
            Assert.IsTrue(e.Sound.RadioSuppressed);
            Assert.Contains("broadcast", e.Progress.Evidence);
            Debug.Log("[V03Walk] S1 完成，玩家在 " + player.transform.position);
        }

        // ———— 第 2 段：出店 → 向站长借眼 ————
        [UnityTest, Timeout(240000)]
        public IEnumerator S2_BorrowStationMasterVision()
        {
            Assert.IsTrue(e.BookDoor.SetOpen(true, true));    // 本段只验借眼；门的状态由 S1 验
            yield return Walk(new Vector3(-46.38f, 0, 8.5f));
            yield return Walk(new Vector3(-60, 0, 3f));
            yield return Walk(new Vector3(-64, 0, 5.9f));
            Borrow("npc_station_master");
            Assert.IsTrue(game.State.UnlockedStationMaster);
            Assert.IsFalse(game.State.UnlockedArchivist);
            yield return Walk(new Vector3(-58, 0, 0));
            yield return Switch(PerspectiveId.StationMaster);
            Debug.Log("[V03Walk] S2 完成：已借到站长视角");
        }

        // ———— 第 3 段：站长视角 → 旧印记 → 桥上线索 A ————
        [UnityTest, Timeout(240000)]
        public IEnumerator S3_StationVisionMarkAndClueA()
        {
            game.UnlockPerspective(PerspectiveId.StationMaster);
            yield return Walk(new Vector3(-58, 0, 0));
            yield return Switch(PerspectiveId.StationMaster);
            yield return Walk(new Vector3(-42, 0, 4.8f));
            Use("StationMemoryMark", inactive: true);
            Assert.Contains("station_mark", e.Progress.Evidence, "站长视角下应能读到旧印记");
            e.CloseReading();
            yield return Walk(new Vector3(-20, 0, 0));
            yield return Walk(new Vector3(18, 0, 0));
            yield return Walk(new Vector3(31, 0, 0));
            Use("clue_a");
            Assert.IsTrue(game.State.ClueACollected);
            Assert.AreEqual(PerspectiveId.StationMaster, game.State.ActivePerspective);
            Debug.Log("[V03Walk] S3 完成：线索 A 到手");
        }

        // ———— 第 4 段：向档案员借眼 → 管理员视角 → 旧印记 → 壁龛线索 B ————
        [UnityTest, Timeout(240000)]
        public IEnumerator S4_BorrowArchivistVisionAndClueB()
        {
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.CollectClue("clue_a");
            // V03 的档案员在广场边 (1,0,-15)（不是 Immersive 版的档案馆门口）
            yield return Walk(new Vector3(-20, 0, 0));
            yield return Walk(new Vector3(-2, 0, -12f));
            Borrow("npc_archivist");
            Assert.IsTrue(game.State.UnlockedArchivist);
            yield return Walk(new Vector3(-8, 0, -4f));
            yield return Switch(PerspectiveId.Archivist);
            yield return Walk(new Vector3(57, 0, -5));
            Use("ArchiveMemoryMark", inactive: true);
            Assert.Contains("past_mark", e.Progress.Evidence);
            e.CloseReading();
            yield return Walk(new Vector3(60, 0, 0));
            yield return Walk(new Vector3(60, 0, 8));
            yield return Walk(new Vector3(65.3f, 0, 8));
            Use("clue_b");
            Assert.IsTrue(game.State.ClueBCollected);
            Debug.Log("[V03Walk] S4 完成：线索 B 到手");
        }

        // ———— 第 5 段：回到自己的眼睛 → 开档案门 → 抽屉 → 通关 → 存档 → 读档 ————
        [UnityTest, Timeout(240000)]
        public IEnumerator S5_ArchiveFinishAndReload()
        {
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.UnlockPerspective(PerspectiveId.Archivist);
            game.CollectClue("clue_a"); game.CollectClue("clue_b");
            game.CommitPerspective(PerspectiveId.StationMaster);
            yield return Walk(new Vector3(60, 0, 8));
            yield return Switch(PerspectiveId.Reality);
            yield return Walk(new Vector3(61.5f, 0, 8));
            yield return Walk(new Vector3(61.8f, 0, 0));
            Use(e.ArchiveDoor.Leaf.name);
            Assert.IsTrue(game.State.ArchiveDoorOpen, "档案门未解锁（需要两份线索 + 自己的眼睛）");
            yield return new WaitForSeconds(.9f);
            yield return Walk(new Vector3(73.2f, 0, 0));
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(game.State.DemoCompleted, "旧终点触发器不应提前结束");
            Assert.AreEqual("concrete", e.Sound.CurrentSurface);
            Use("DrawerFront");
            Assert.IsTrue(e.Progress.DrawerOpen);
            e.Inspection.End();
            Assert.IsTrue(game.State.DemoCompleted, "读完设备清单应通关");
            Assert.AreEqual(GameplayMode.Complete, game.Mode);
            Assert.Contains("archive_final", e.Progress.Evidence);
            Assert.AreEqual(2, e.Progress.People.Count, "应遇见两个人");

            // 存档 → 重载场景 → 读档
            e.SaveTo(SaveFile);
            Assert.IsTrue(File.Exists(SaveFile));
            Vector3 saved = player.transform.position; int count = e.Progress.Evidence.Count;
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null; yield return null;
            e = Object.FindAnyObjectByType<ImmersiveExperience>();
            game = e.Game; player = game.Player;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(game.State.ClueACollected, "重载后应为新局");
            e.LoadFrom(SaveFile);
            Assert.IsTrue(game.State.DemoCompleted && game.State.ArchiveDoorOpen, "读档后通关状态未恢复");
            Assert.AreEqual(count, e.Progress.Evidence.Count, "读档后资料条数不一致");
            Assert.Less(Vector3.Distance(saved, player.transform.position), .01f, "读档后位置不一致");
            Assert.IsTrue(e.BookDoor.IsOpen && e.ArchiveDoor.IsOpen && e.Progress.DrawerOpen, "门/抽屉状态未恢复");
            Debug.Log("[V03Walk] S5 完成：通关 + 存档读档");
        }
    }
}
