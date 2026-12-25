#if UNITY_EDITOR
using Group9.MVD.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>#64 接入前的装配核对：PlaceAlpha 在被搬离原点的壳体上要落对位置。
    /// 门、锚点、吧台碰撞盒都用壳体局部值断言，偏移只许进一次。</summary>
    public sealed class TavernAlphaPlaceTests
    {
        const float FloorY = -2.7f;
        static readonly Vector3 Shift = new Vector3(137f, 0f, -64f);

        [Test]
        public void PlacingOnAShiftedShellCountsTheOffsetOnce()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BasementBarBuilder.Build();
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar").transform;
            Assert.That(hall, Is.Not.Null, "缺酒馆壳体");
            hall.position += Shift; // 模拟正式地图把壳体搬进场景
            var joinery = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Finish_BarJoinery.mat");
            Assert.That(joinery, Is.Not.Null, "缺细木材质");
            P1TavernInterior.PlaceAlpha(hall, joinery, hall.position, P1TavernInterior.AlphaCubemap);

            // 门：门线中点在壳体局部 (-18, FloorY, -15.94)，只偏移一次。
            var door = Object.FindAnyObjectByType<TavernDoor>();
            Assert.That(door, Is.Not.Null, "缺酒馆门");
            Assert.That(door.transform.position, Is.EqualTo(Shift + new Vector3(-18f, FloorY, -15.94f)).Within(.01f),
                "门应落在偏移一次后的门线上，不重复叠加壳体偏移");

            // 厅内锚点：壳体局部值与样板场景一致。
            var anchors = hall.Find(P1TavernInterior.InteriorRootName + "/Anchors");
            Assert.That(anchors, Is.Not.Null, "缺锚点组 TavernInterior/Anchors");
            AssertAnchor(anchors, P1TavernInterior.AnchorIvan, new Vector3(-13.5f, FloorY + .02f, -8.95f), 180f);
            var newspaper = anchors.Find(P1TavernInterior.AnchorNewspaper);
            Assert.That(newspaper, Is.Not.Null, "缺吧台报纸锚点");

            // 琴位锚点挂在钢琴上，面朝琴键（朝厅内、朝南）。
            var piano = hall.GetComponentInChildren<UprightPiano>();
            Assert.That(piano, Is.Not.Null, "缺钢琴");
            var pianoAnchor = FindDeep(piano.transform, P1TavernInterior.AnchorPiano);
            Assert.That(pianoAnchor, Is.Not.Null, "缺琴位锚点 " + P1TavernInterior.AnchorPiano);
            var pianoLocal = hall.InverseTransformPoint(pianoAnchor.position);
            Assert.That(pianoLocal.x, Is.InRange(-23.85f, -12.15f), "琴位锚点应在厅内");
            // 锚点在琴体前沿外 15 cm（琴凳一侧），不在贴墙的琴键处；琴深约 1.4 m，琴背贴北墙（z≈-8.07）。
            Assert.That(pianoLocal.z, Is.InRange(-10.2f, -8.6f), "琴位锚点应落在琴凳一侧的琴前沿");
            Assert.That(pianoAnchor.forward.z, Is.GreaterThan(.9f), "琴位锚点应朝南对着琴凳");

            // 门锁锚点挂在东扇上随门转，扇上局部位固定，+Z 朝门外（朝南）。
            var lockAnchor = FindDeep(door.transform, P1TavernInterior.AnchorDoorLock);
            Assert.That(lockAnchor, Is.Not.Null, "缺门锁锚点 " + P1TavernInterior.AnchorDoorLock);
            Assert.That(lockAnchor.parent.name, Is.EqualTo("HingeE"), "门锁锚点应挂在东扇铰链下");
            Assert.That(lockAnchor.localPosition.x, Is.EqualTo(-.74f).Within(.01f), "门锁锚点扇上局部 x 变了，接面板前先对一下");
            Assert.That(lockAnchor.localPosition.y, Is.EqualTo(.712f).Within(.01f), "门锁锚点扇上局部 y 变了，接面板前先对一下");
            Assert.That(lockAnchor.localPosition.z, Is.EqualTo(-.08f).Within(.01f), "门锁锚点扇上局部 z 变了，接面板前先对一下");
            Assert.That(Vector3.Dot(lockAnchor.forward, Vector3.back), Is.GreaterThan(.99f),
                "闭着的门上，门锁锚点 +Z 应朝门外");

            // 吧台主碰撞盒：壳体局部中心 (-15.4, FloorY+.535, -9.75)（整件已右移 2.6 m）。
            var counter = FindDeep(hall, "pub_service_counter");
            Assert.That(counter, Is.Not.Null, "缺吧台台体");
            var countertop = FindDeep(counter, "GEO-ZincCountertop").GetComponent<Renderer>().bounds;
            Assert.That(newspaper.position.y, Is.EqualTo(countertop.max.y).Within(.002f), "报纸应贴吧台台面");
            Assert.That(newspaper.position.x, Is.InRange(countertop.min.x + .2f, countertop.max.x - .2f));
            Assert.That(newspaper.position.z - countertop.min.z, Is.InRange(.15f, .25f), "报纸应在对客一侧");
            var solid = counter.GetComponent<BoxCollider>();
            Assert.That(solid, Is.Not.Null, "吧台台体要有实体碰撞");
            var expectedCenter = Shift + new Vector3(-15.4f, FloorY + .535f, -9.75f);
            var worldCenter = solid.transform.TransformPoint(solid.center);
            // NUnit 的 Within 对 Vector3 不生效（它不是可转换的数值类型），会退化成逐分量精确比较，
            // 于是"数值一样但浮点误差 1e-5"也判失败。比距离才是想验的东西。
            Assert.That(Vector3.Distance(worldCenter, expectedCenter), Is.LessThan(.02f), "吧台碰撞盒的世界中心偏了");
            Assert.That(Vector3.Distance(solid.size, new Vector3(4.08f, 1.07f, .91f)), Is.LessThan(.01f), "吧台碰撞盒尺寸变了");

            // 反射探针绑定 α 平面自己的立方图。
            var probe = hall.GetComponentInChildren<ReflectionProbe>();
            Assert.That(probe, Is.Not.Null, "缺反射探针");
            Assert.That(AssetDatabase.GetAssetPath(probe.customBakedTexture), Is.EqualTo(P1TavernInterior.AlphaCubemap),
                "探针应绑 α 平面自己的反射");
        }

        static void AssertAnchor(Transform anchors, string name, Vector3 local, float yaw)
        {
            var found = anchors.Find(name);
            Assert.That(found, Is.Not.Null, "缺锚点 " + name);
            Assert.That(found.position, Is.EqualTo(anchors.parent.parent.position + local).Within(.01f),
                name + " 的世界位应只偏移一次");
            Assert.That(Vector3.Dot(found.forward, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward), Is.GreaterThan(.999f),
                name + " 的朝向变了");
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == name) return item;
            return null;
        }
    }
}
#endif
