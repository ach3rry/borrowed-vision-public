using NUnit.Framework;
using UnityEditor.SceneManagement;
using Group9.MVD.Editor;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>BVBuilder 的容器语义验证（P0 #2）：GetRoot 不清空（连续调用不互毁）、
    /// PointLight 显式 parent 可用、Root 清空语义仍成立。在空场景里验证，不碰 V03。</summary>
    public sealed class BVBuilderTests
    {
        [TearDown]
        public void ResetScene()
        {
            // 恢复 V03，让后续测试的假设（机位、对象）成立。
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
        }

        [Test]
        public void A_ConsecutiveParentlessBoxes_AllSurvive()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var a = BVBuilder.Box("T2_BoxA", Vector3.one, Vector3.zero, BVBuilder.PbrMat("#14161A", .3f));
            var b = BVBuilder.Box("T2_BoxB", Vector3.one, Vector3.one, BVBuilder.PbrMat("#14161A", .3f));
            var c = BVBuilder.PointLight("T2_LightA", Vector3.zero, "#D9A441", 5f, 1f);
            var d = BVBuilder.PointLight("T2_LightB", Vector3.one, "#D9A441", 5f, 1f);
            Assert.IsNotNull(a); Assert.IsNotNull(b); Assert.IsNotNull(c); Assert.IsNotNull(d);
            Assert.IsTrue(a == null ? false : a.activeInHierarchy);   // 第二次调用不得销毁第一次的结果
            var p0 = GameObject.Find("ArtOverrides").transform.Find("P0");
            Assert.AreEqual(4, p0.childCount, "P0 下应有 4 个对象（2 盒 + 2 灯）");
        }

        [Test]
        public void B_PointLightAcceptsExplicitParent()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var container = new GameObject("OwnContainer").transform;
            var light = BVBuilder.PointLight("T2_ParentedLight", Vector3.zero, "#D9A441", 5f, 1f, realtime: true, parent: container);
            Assert.IsTrue(light.transform.IsChildOf(container), "显式 parent 应生效");
        }

        [Test]
        public void C_RootStillClearsForOwnedContainers()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var first = BVBuilder.Root("T2_Owned");
            BVBuilder.Box("T2_Junk", Vector3.one, Vector3.zero, BVBuilder.PbrMat("#14161A", .3f), first);
            Assert.AreEqual(1, first.childCount);
            var again = BVBuilder.Root("T2_Owned");     // 幂等重建语义：清空子级
            Assert.AreEqual(0, again.childCount, "Root 的清空语义应保持（幂等重建）");
        }
    }
}
