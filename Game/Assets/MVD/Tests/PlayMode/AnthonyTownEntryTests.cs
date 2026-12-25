#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>正式 Town 里安东尼家门口：必须能选中门锁，解锁后必须能走进玄关。</summary>
    public sealed class AnthonyTownEntryTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator FrontDoorLockIsReachableAndTheDoorOpens()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var house = GameObject.Find("Alpha_AnthonyHouse");
            Assert.IsNotNull(flow, "Town 缺 AlphaMainlineFlow");
            Assert.IsNotNull(house, "Town 缺 Alpha_AnthonyHouse");
            var door = house.transform.Find("Doors/FrontDoor")?.GetComponent<HouseDoor>();
            var panel = house.transform.Find("Interactions/Front door line lock")?.GetComponent<GridLinePanel>();
            Assert.IsNotNull(door, "缺前门");
            Assert.IsNotNull(panel, "缺门口连线锁");

            flow.Input.Clear();
            // 开场剧情可能在加载后把模式切到 Dialogue/Inspect；先走完再测门口视线。
            yield return AlphaContentTests.FinishNarrative(flow);
            flow.Game.SetMode(GameplayMode.Explore);
            yield return null;
            var player = flow.Player;
            var interactor = player.GetComponent<PlayerInteractor>();
            Vector3 feet = house.transform.TransformPoint(new Vector3(2.85f, 0f, -1.35f));
            if (Physics.Raycast(feet + Vector3.up * 3f, Vector3.down, out var ground, 8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                feet.y = ground.point.y + .05f;
            Vector3 look = panel.transform.position;
            Place(player, feet, look);
            yield return null;
            Assert.IsTrue(interactor.Scan(), "门口应能扫描到可交互物");
            Assert.AreSame(panel, interactor.Target,
                "视线应先命中门锁；当前命中的是 " + (interactor.Target != null ? interactor.Target.ToString() : "无"));

            // 解锁物理通行：锁判定归连线测试，这里只验证门开后人能进去。
            door.Latch = null;
            var knob = door.GetComponentsInChildren<Transform>(true).FirstOrDefault(node => node.name == "Knob");
            Assert.IsNotNull(knob, "前门缺把手");
            Assert.IsTrue(knob.IsChildOf(door.Leaf), "门把手必须挂在门扇下，开门时跟着走");
            Assert.IsTrue(door.SetOpen(true), "解锁后前门应能打开");
            for (int i = 0; i < 45; i++) yield return null;
            Vector3 inward = house.transform.TransformPoint(new Vector3(2.85f, 0f, .9f)) - feet;
            inward.y = 0f;
            inward.Normalize();
            for (int i = 0; i < 160; i++)
            {
                player.Body.Move(inward * .035f);
                yield return null;
            }
            Vector3 local = house.transform.InverseTransformPoint(player.transform.position);
            var blockers = Physics.OverlapSphere(player.transform.position + Vector3.up * .9f, .4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var names = string.Join(", ", System.Linq.Enumerable.Distinct(
                System.Linq.Enumerable.Select(blockers, hit => hit.name)));
            var leafCollider = door.Leaf != null ? door.Leaf.GetComponentInChildren<Collider>() : null;
            Assert.That(local.z, Is.GreaterThan(.6f), "门开着时应能走进玄关；当前位置 " + local + "，挡住的是 " + names +
                "，门扇 " + (door.Leaf != null ? door.Leaf.position.ToString() : "无") +
                "，碰撞体 " + (leafCollider != null ? leafCollider.bounds.center + " / " + leafCollider.bounds.size : "无"));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ObserverJumpToAnthonyFindsAClearSpot()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            AlphaObserverMode.Enter(flow, false);
            yield return null;
            flow.Game.SetMode(GameplayMode.Pause);
            yield return null;
            Assert.IsTrue(AlphaObserverMode.JumpTo(flow, AlphaObserverMode.Stop.Anthony),
                "观察者跳到安东尼住宅时落脚点被挡住了");
            var house = GameObject.Find("Alpha_AnthonyHouse");
            Vector3 local = house.transform.InverseTransformPoint(flow.Player.transform.position);
            Assert.That(Mathf.Abs(local.z - .11f), Is.GreaterThan(.4f), "不能落在关闭的门扇里；local=" + local);
        }

        static void Place(FirstPersonController player, Vector3 feet, Vector3 look)
        {
            player.Place(feet, Mathf.Atan2(look.x - feet.x, look.z - feet.z) * Mathf.Rad2Deg);
            Vector3 sight = look - player.View.transform.position;
            player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
        }
    }
}
#endif
