#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>入户门开着时，玩家必须能真的走进玄关；补碰撞体不能把门洞堵死。</summary>
    public sealed class AnthonyEntryPlayTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator OpenFrontDoorLetsThePlayerInside()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/MVD/Scenes/Examples/AnthonyResidenceLab.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var door = Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(item => item.name == "FrontDoor");
            Assert.IsNotNull(player, "实验室缺玩家");
            Assert.IsNotNull(door, "实验室缺 FrontDoor");
            door.Latch = null;   // 本测试只验证门开后的通行，不重复连线锁玩法
            Assert.IsTrue(door.SetOpen(true), "前门应能打开");
            for (int i = 0; i < 60; i++) yield return null;
            Assert.IsTrue(door.IsOpen);

            // 门外 1.4 m，正面朝内；用 CharacterController 连续前进，不能靠瞬移。
            Vector3 feet = new Vector3(2.85f, .05f, -.75f);
            player.Place(feet, 0f);
            Physics.SyncTransforms();
            var body = player.Body;
            Assert.IsNotNull(body);
            for (int i = 0; i < 160; i++)
            {
                body.Move(Vector3.forward * .035f);
                yield return null;
            }
            Assert.That(player.transform.position.z, Is.GreaterThan(.9f),
                "门开着也应能进入玄关；现在被 " + Blockers(player.transform.position) + " 挡住");
        }

        static string Blockers(Vector3 position)
        {
            var hits = Physics.OverlapSphere(position + Vector3.up * .9f, .35f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return string.Join(", ", hits.Select(hit => hit.name).Distinct().Take(8));
        }
    }
}
#endif
