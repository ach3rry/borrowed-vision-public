using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>V03 玩法迁移的运行时冒烟（计划 A）。EditMode 的 T61–T64 只证静态接线；
    /// 这里证三件只有跑起来才知道的事：①Experience.Start() 不抛（9 项非空检查）②书店门真的能开
    /// ③门开后玩家能用真实角色移动走进室内。不依赖 WaitForEndOfFrame（批处理下会挂，经验录 #39）。</summary>
    public sealed class GameplayWireSmokeTests
    {
        const string Scene = "Town_MVD_V03";
        ImmersiveExperience e;
        PrototypeGameManager game;
        FirstPersonController player;

        IEnumerator LoadScene()
        {
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Scene), "构建场景列表缺 " + Scene);
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null; yield return null;
            e = Object.FindAnyObjectByType<ImmersiveExperience>();
            Assert.IsNotNull(e, Scene + " 里没有 ImmersiveExperience（先跑 Tools/Group 9/P1/Wire Gameplay）");
            game = e.Game; player = game.Player;
            // 让 Start()/首帧逻辑跑完：Experience 是 [DefaultExecutionOrder(100)]，晚于 Game.Start
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            for (int i = 0; i < 5; i++) yield return null;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>用真实角色移动走向目标（不传送）。被挡住即在预算耗尽时失败并报出位置。</summary>
        IEnumerator Walk(Vector3 target, int budget = 1500)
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

        [UnityTest, Timeout(180000)]
        public IEnumerator A_BootsWithoutErrorAndManagersLive()
        {
            yield return LoadScene();
            LogAssert.NoUnexpectedReceived();       // Start() 若抛异常，测试框架会记为 Error
            Assert.IsTrue(game.Perspectives.Busy == false, "开局不应卡在视角过渡");
            Assert.AreEqual(9, e.Records.Length);
            Assert.IsFalse(game.GetComponent<MVDHUD>().enabled, "旧 HUD 应关闭");
            Assert.IsNotNull(game.GetComponent<ImmersiveHUD>());
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator B_BookshopDoorOpensAndPlayerCanEnter()
        {
            yield return LoadScene();
            var door = e.BookDoor;
            Assert.IsNotNull(door, "BookDoor 未连");
            Assert.IsFalse(door.IsOpen, "门开局应是关的");

            // ① 门真的能开（SwingDoor 开门时会用 LeafCollider 查有没有东西挡门）
            Assert.IsTrue(door.SetOpen(true), "书店门打不开：门扇可能插进了门洞横梁/门墩的碰撞体");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (door.Moving && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(door.IsOpen, "门应在开启态");
            Assert.IsFalse(door.Moving, "门应在 5 秒内停稳");

            // ② 用真实角色移动走进室内：门口外侧 → 门洞 → 室内 1.5m
            Vector3 outside = new Vector3(-46.38f, 0, 8.5f);
            Vector3 doorway = new Vector3(-46.38f, 0, 11.0f);
            Vector3 inside = new Vector3(-46.38f, 0, 12.8f);
            player.Place(outside, 180f);       // 面朝 +z（书店临街面在 z=11）
            for (int i = 0; i < 5; i++) yield return null;
            yield return Walk(doorway);
            yield return Walk(inside);
            Assert.Less(player.transform.position.z, 25f, "进店后不应穿到后墙外");
            Debug.Log("[WireSmoke] 玩家已进入书店室内：" + player.transform.position);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator C_StationMasterIsVisibleHumanoid()
        {
            yield return LoadScene();
            var npc = Object.FindAnyObjectByType<HumanoidNpcBehaviour>();
            Assert.IsNotNull(npc, "站长人形未就位（V03 原为空网格占位）");
            Assert.IsNotNull(npc.Animator, "站长缺 Animator");
            Assert.IsTrue(npc.Animator.avatar != null && npc.Animator.avatar.isHuman, "站长 Avatar 必须是 Humanoid");
            int renderers = npc.GetComponentsInChildren<SkinnedMeshRenderer>(false).Length;   // 仅激活的
            Assert.Greater(renderers, 0, "站长身上没有任何激活的蒙皮网格：玩家看不见他");
            Debug.Log("[WireSmoke] 站长可见：SkinnedMeshRenderer ×" + renderers + " @" + npc.Root.position);
        }
    }
}
