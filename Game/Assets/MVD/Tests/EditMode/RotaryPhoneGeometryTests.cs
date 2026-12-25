using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 电话拨盘的几何：锚点和行程都拿模型自己的网格来验（挡片网格、指孔轮上真正开出来的孔），
    /// 不拿电话算出来的 StopPoint 自己证自己。角度在拨盘的局部坐标里量：从玩家一侧看，盘的上方是 0°，顺时针为正。
    /// </summary>
    public sealed class RotaryPhoneGeometryTests
    {
        const string Prefab = "Assets/Art/Props/RotaryPhone/RotaryPhone.prefab";

        struct Polar
        {
            public float Theta, Radius, Height;
            /// <summary>从自己顺时针转到另一个点要走的角度，带符号，范围 (-180, 180]。</summary>
            public float Gap(Polar other) => Mathf.Repeat(other.Theta - Theta + 180f, 360f) - 180f;
        }

        struct Opening
        {
            public Polar Centre;
            public float HalfWidth;
        }

        static Polar Measure(Transform wheel, Vector3 world)
        {
            Vector3 local = wheel.InverseTransformPoint(world);
            return new Polar
            {
                Theta = Mathf.Repeat(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, 360f),
                Radius = new Vector2(local.x, local.z).magnitude * 1000f,
                Height = local.y * 1000f
            };
        }

        static Vector3 Point(Transform wheel, float theta, float radius) => wheel.TransformPoint(new Vector3(
            Mathf.Sin(theta * Mathf.Deg2Rad) * radius, 0f, Mathf.Cos(theta * Mathf.Deg2Rad) * radius));

        static MeshFilter Part(Transform root, string name) =>
            root.GetComponentsInChildren<MeshFilter>(true).Single(part => part.name == name);

        /// <summary>指孔轮上真正开出来的孔：从盘面上方沿法线往轮子网格上打一圈射线，没打到的格子连成块就是孔。</summary>
        static List<Opening> Openings(Transform wheel)
        {
            var source = Part(wheel, "GEO-FingerWheel");
            var probe = new GameObject("Finger wheel probe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                probe.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                probe.transform.localScale = source.transform.lossyScale;
                probe.AddComponent<MeshCollider>().sharedMesh = source.sharedMesh;
                Physics.SyncTransforms();
                var collider = probe.GetComponent<MeshCollider>();
                const float StepT = .5f, StepR = .25f, Inner = 15f;
                const int Slices = (int)(360f / StepT), Rings = (int)(21f / StepR);
                var covered = new bool[Slices * Rings];
                var ray = new Ray();
                for (int slice = 0; slice < Slices; slice++)
                    for (int ring = 0; ring < Rings; ring++)
                    {
                        ray.origin = Point(wheel, slice * StepT, (Inner + ring * StepR) / 1000f) + wheel.up * .05f;
                        ray.direction = -wheel.up;
                        covered[slice * Rings + ring] = collider.Raycast(ray, out _, .1f);
                    }
                var openings = new List<Opening>();
                var seen = new bool[covered.Length];
                var queue = new Queue<int>();
                for (int start = 0; start < covered.Length; start++)
                {
                    if (covered[start] || seen[start]) continue;
                    queue.Clear();
                    queue.Enqueue(start);
                    seen[start] = true;
                    double area = 0, sumSin = 0, sumCos = 0, sumRadius = 0;
                    var cells = new List<int>();
                    while (queue.Count > 0)
                    {
                        int cell = queue.Dequeue();
                        cells.Add(cell);
                        int slice = cell / Rings, ring = cell % Rings;
                        float radius = Inner + ring * StepR, theta = slice * StepT;
                        float cellArea = radius * StepR * StepT * Mathf.Deg2Rad;
                        area += cellArea;
                        sumSin += System.Math.Sin(theta * Mathf.Deg2Rad) * cellArea;
                        sumCos += System.Math.Cos(theta * Mathf.Deg2Rad) * cellArea;
                        sumRadius += radius * cellArea;
                        for (int side = 0; side < 4; side++)
                        {
                            int nextSlice = side == 0 ? (slice + 1) % Slices : side == 1 ? (slice + Slices - 1) % Slices : slice;
                            int nextRing = side == 2 ? ring + 1 : side == 3 ? ring - 1 : ring;
                            if (nextRing < 0 || nextRing >= Rings) continue;
                            int next = nextSlice * Rings + nextRing;
                            if (covered[next] || seen[next]) continue;
                            seen[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                    if (area < 60 || area > 130) continue;
                    float centre = Mathf.Repeat(Mathf.Atan2((float)sumSin, (float)sumCos) * Mathf.Rad2Deg, 360f);
                    // 孔可能跨过 0°，角宽按相对孔心的偏移量。
                    var offsets = cells.Select(cell => Mathf.Repeat(cell / Rings * StepT - centre + 180f, 360f) - 180f).ToArray();
                    float width = offsets.Max() - offsets.Min() + StepT;
                    if (width > 40) continue;
                    openings.Add(new Opening
                    {
                        Centre = new Polar { Theta = centre, Radius = (float)(sumRadius / area) },
                        HalfWidth = width * .5f
                    });
                }
                return openings;
            }
            finally { Object.DestroyImmediate(probe); }
        }

        /// <summary>挡片悬在指孔轮上方的那段弯臂，取落在指孔圈半径附近的顶点。</summary>
        static Polar[] BladeArm(Transform wheel, float ring, Transform stop)
        {
            var filter = stop.GetComponentInChildren<MeshFilter>(true);
            return filter.sharedMesh.vertices.Select(vertex => Measure(wheel, filter.transform.TransformPoint(vertex)))
                .Where(polar => System.Math.Abs(polar.Radius - ring) < 4f).ToArray();
        }

        static Polar[] Anchors(RotaryPhone phone) =>
            phone.Holes.Select(hole => Measure(phone.Wheel, hole.position)).ToArray();

        [Test]
        public void HoleAnchorsAreConcentricWithTheOpeningsAndOrderedLikeARotaryDial()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var phone = root.GetComponent<RotaryPhone>();
                var anchors = Anchors(phone);
                var openings = Openings(phone.Wheel);
                Assert.That(openings.Count, Is.EqualTo(10), "指孔轮上应开出来十个孔");
                foreach (var opening in openings)
                    Assert.That(opening.HalfWidth, Is.EqualTo(11.3f).Within(1f), "孔在指孔圈上的半角宽");
                for (int digit = 0; digit < 10; digit++)
                {
                    var nearest = openings.OrderBy(opening => Mathf.Abs(opening.Centre.Gap(anchors[digit]))).First().Centre;
                    Assert.That(nearest.Gap(anchors[digit]), Is.EqualTo(0f).Within(.5f), $"{digit} 号孔的锚点应和开出来的孔同心");
                    Assert.That(nearest.Radius, Is.EqualTo(anchors[digit].Radius).Within(.6f), $"{digit} 号孔的锚点半径");
                }
                float ring = anchors.Average(anchor => anchor.Radius);
                Assert.That(anchors.All(anchor => System.Math.Abs(anchor.Radius - ring) < .1f), Is.True, "十个孔应在同一圈上");
                var clockwise = Enumerable.Range(0, 10).OrderBy(digit => anchors[digit].Theta).ToArray();
                Assert.That(clockwise, Is.EqualTo(new[] { 8, 7, 6, 5, 4, 3, 2, 1, 0, 9 }),
                    "从盘的上方顺时针数过去应是 8 到 1、0、9，1 和 0 之间留给挡片");
                var gaps = clockwise.Select((digit, index) => anchors[digit].Gap(anchors[clockwise[(index + 1) % 10]])).ToArray();
                Assert.That(gaps.OrderBy(gap => gap).Take(9), Is.All.EqualTo(30f).Within(.5f), "相邻孔距 30°");
                Assert.That(gaps.Max(), Is.EqualTo(90f).Within(.5f), "1 号和 0 号之间空出三个孔距");
                Assert.That(anchors[1].Gap(anchors[0]), Is.EqualTo(90f).Within(.5f), "顺时针从 1 号孔到 0 号孔");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void StopContactLiesOnTheBladeArmInsideTheHoleRingAndNeverTurnsWithTheWheel()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var phone = root.GetComponent<RotaryPhone>();
                var wheel = phone.Wheel;
                Assert.That(phone.FingerStopContact, Is.Not.Null, "电话要有一个挡片接触点锚点");
                Assert.That(phone.FingerStopContact.IsChildOf(wheel) || phone.FingerStop.IsChildOf(wheel), Is.False,
                    "挡片和它的接触点都挂在固定盘面上，不能随拨盘转");
                var anchors = Anchors(phone);
                float ring = anchors.Average(anchor => anchor.Radius);
                var contact = Measure(wheel, phone.FingerStopContact.position);
                Assert.That(contact.Radius, Is.EqualTo(ring).Within(.3f), "接触点在指孔圈上");
                Assert.That(contact.Height, Is.EqualTo(0f).Within(.1f), "接触点落在盘面上");
                var arm = BladeArm(wheel, ring, phone.FingerStop);
                Assert.That(arm.Length, Is.GreaterThan(20), "挡片应有一段落在指孔圈里");
                Assert.That(arm.All(part => part.Height > 1f), Is.True, "这一段挡片悬在指孔轮上方，不穿进轮面");
                float low = arm.Min(part => part.Theta), high = arm.Max(part => part.Theta);
                Assert.That(high - low, Is.InRange(3f, 20f), "弯臂在指孔圈上只占很窄的一段角");
                Assert.That(contact.Theta, Is.InRange(low + 1.5f, high - 1.5f), "接触点在弯臂正中，孔转到这儿挡片整段含在孔里");
                Assert.That((high - low) * .5f, Is.LessThan(11.3f - 2f), "挡片要比孔窄，孔才罩得住它");
                Assert.That(low - anchors[1].Theta, Is.GreaterThan(60f), "挡片逆时针一侧隔一段空档是 1 号孔");
                Assert.That(anchors[0].Theta - high, Is.InRange(6f, 20f), "挡片顺时针一侧紧挨着 0 号孔");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void TravelGrowsFromOneThroughNineToZeroAndMatchesTheHolePitch()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var phone = root.GetComponent<RotaryPhone>();
                var contact = Measure(phone.Wheel, phone.FingerStopContact.position);
                // 行程 = 孔心顺时针转到接触点的带符号角差，规范到 [0, 360)。
                var travel = Anchors(phone).Select(anchor => Mathf.Repeat(anchor.Gap(contact), 360f)).ToArray();
                Assert.That(travel, Is.All.GreaterThan(0f).And.LessThan(360f));
                for (int digit = 2; digit < 10; digit++)
                    Assert.That(travel[digit] - travel[digit - 1], Is.EqualTo(30f).Within(.5f), $"{digit} 号孔比 {digit - 1} 号多拨一格");
                Assert.That(travel[0] - travel[9], Is.EqualTo(30f).Within(.5f), "0 号孔比 9 号再多拨一格");
                Assert.That(travel[0] - travel[1], Is.EqualTo(270f).Within(1f), "0 号孔要越过其余九个孔");
                Assert.That(travel[0], Is.EqualTo(travel.Max()), "0 的行程最长");
                Assert.That(travel[1], Is.EqualTo(travel.Min()), "1 的行程最短");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
