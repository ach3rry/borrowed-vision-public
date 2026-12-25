using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>暂停菜单「保存调查」闭环（#8 审查：Pages 接管暂停后，旧 DrawPause 的保存入口对玩家不可达）。
    /// 按钮走真实 uGUI 点击（EventSystem 射线，同 UIAuditCaptureTests），不依赖键鼠硬件（批处理下 Keyboard.current=null）。
    /// 存档走每次运行独立的临时槽位，不读写玩家真实 persistentDataPath 存档，原生崩溃也无残留风险。</summary>
    public sealed class PauseMenuSaveTests
    {
        const string Scene = "Town_MVD_V03";
        string slotPath;
        PrototypeGameManager game;
        ImmersiveExperience e;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Scene), "构建场景列表缺 " + Scene);
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null; yield return null;
            game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game, "找不到 PrototypeGameManager");
            e = game.Experience;
            Assert.IsNotNull(e, Scene + " 没有 ImmersiveExperience");
            for (int i = 0; i < 10; i++) yield return null;
            slotPath = Path.Combine(Path.GetTempPath(), "BV_PauseSave_" + System.Guid.NewGuid().ToString("N") + ".json");
            e.savePathOverride = slotPath;
        }

        [UnityTearDown]
        public IEnumerator RestoreSlot()
        {
            if (slotPath != null && File.Exists(slotPath)) File.Delete(slotPath);
            yield return null;
        }

        static IEnumerator Settle(int frames = 8)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        static void Click(Camera camera, string name)
        {
            var control = GameObject.Find(name);
            Assert.IsNotNull(control, name);
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, control.transform.position),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, name);
            var target = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.AreSame(control, target, name);
        }

        // ———— 标题态：保存键锁死 ————
        [UnityTest, Timeout(120000)]
        public IEnumerator TitleState_SaveIsLockedOut()
        {
            Assert.AreEqual(GameplayMode.Pause, game.Mode, "开局应停在暂停页");
            yield return Settle();
            var save = GameObject.Find("Save");
            Assert.IsNotNull(save, "暂停页缺「保存调查」按钮");
            Assert.IsFalse(save.GetComponent<Button>().interactable, "开始调查之前不应能保存");
        }

        // ———— 探索后暂停 → 点保存 → 落盘 → LoadFrom 读回 ————
        [UnityTest, Timeout(120000)]
        public IEnumerator PauseSave_WritesSlotNotifiesAndLoadsBack()
        {
            game.ResetDemo();                      // 进入探索态 → entered=true，与玩家真实路径一致
            yield return Settle();
            game.SetMode(GameplayMode.Pause);
            yield return Settle();
            var save = GameObject.Find("Save");
            Assert.IsNotNull(save, "暂停页缺「保存调查」按钮");
            Assert.IsTrue(save.GetComponent<Button>().interactable, "探索开始后保存键应可用");

            Click(game.Player.View, "Save");       // 真实回调：SaveInvestigation → Experience.SaveGame → SaveTo(SavePath)
            Assert.IsTrue(File.Exists(e.SavePath), "存档文件未写出：" + e.SavePath);
            Assert.AreEqual("调查进度已保存。", game.Message, "保存成功应有通知反馈");

            int evidence = e.Progress.Evidence.Count;
            Vector3 saved = game.Player.transform.position;
            e.LoadFrom(e.SavePath);                // 存出的档必须能被 LoadFrom 读回
            Assert.AreEqual(GameplayMode.Explore, game.Mode);
            Assert.AreEqual(evidence, e.Progress.Evidence.Count, "读回后资料条数不一致");
            Assert.Less(Vector3.Distance(saved, game.Player.transform.position), .01f, "读回后位置不一致");
        }

        // ———— 保存被拒（检视未结束）：给原因、不崩溃、状态不动 ————
        [UnityTest, Timeout(120000)]
        public IEnumerator PauseSave_BusyStateReportsReasonWithoutCrash()
        {
            game.ResetDemo();
            yield return Settle();
            // 构造保存会拒绝的状态：检视未结束就切回暂停页（正常键鼠进不去，这里直接摆状态）
            SceneInteraction inspectable = null;
            foreach (var candidate in Object.FindObjectsByType<SceneInteraction>(FindObjectsSortMode.None))
                if (candidate.InspectionModel != null) { inspectable = candidate; break; }
            Assert.IsNotNull(inspectable, "场景缺可检视物");
            e.Inspection.Begin(inspectable);
            game.SetMode(GameplayMode.Pause);
            yield return Settle();
            Click(game.Player.View, "Save");
            StringAssert.StartsWith("保存失败", game.Message, "保存被拒时应在通知里给原因");
            Assert.AreEqual(GameplayMode.Pause, game.Mode, "失败的保存不应改变游戏状态");
            e.Inspection.End();
        }
    }
}
