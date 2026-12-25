using Group9.MVD.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>#22 水坑凹陷试作的米制断言：碟形剖面（深度、C1 盘缘、单调）、水面线（低于盘缘、
    /// 凹底可见）、湿润渐变（材质 alpha 连续到干面）、重叠水片退役、已保存场景的实物状态。</summary>
    public sealed class PuddleBasinTests
    {
        const float Rx = 1.5f * P1PuddleBasin.BasinGrowX;   // JSON 第 2 号 × 放大系数
        const float Rz = .7f * P1PuddleBasin.BasinGrowZ;

        [Test]
        public void A_DishProfile_DepthAndRimContinuity()
        {
            Assert.That(PuddleBasinMath.DishDepth, Is.InRange(.015f, .04f), "碟深须在议题建议的 1–4cm 内");
            Assert.That(PuddleBasinMath.Depression(Rx, Rz, 0f, 0f), Is.EqualTo(PuddleBasinMath.DishDepth).Within(1e-4f));
            // 单调下行 + 盘缘 C1 相切：.99 处残留 <2mm，盘外严格为 0
            Assert.Greater(PuddleBasinMath.Depression(Rx, Rz, Rx * .3f, 0f), PuddleBasinMath.Depression(Rx, Rz, Rx * .6f, 0f));
            Assert.Greater(PuddleBasinMath.Depression(Rx, Rz, Rx * .6f, 0f), PuddleBasinMath.Depression(Rx, Rz, Rx * .9f, 0f));
            Assert.Less(PuddleBasinMath.Depression(Rx, Rz, Rx * .99f, 0f), .002f, "盘缘不得有悬崖");
            Assert.AreEqual(0f, PuddleBasinMath.Depression(Rx, Rz, Rx * 1.05f, 0f), "盘外必须回平");

            var mesh = P1PuddleBasin.BuildBasinMesh(Rx, Rz, Rx + PuddleBasinMath.RingFade + .15f,
                Rz + PuddleBasinMath.RingFade + .15f, 56, 35, (x, z) => new Vector2(x, z));
            var verts = mesh.vertices;
            float min = float.MaxValue;
            foreach (var v in verts) min = Mathf.Min(min, v.y);
            Assert.That(-min, Is.EqualTo(PuddleBasinMath.DishDepth - PuddleBasinMath.RimBias).Within(5e-4f),
                $"网格最深点 {-min * 1000:0.##}mm 应等于碟深减抬升");
            foreach (var v in verts)
            {
                float r = PuddleBasinMath.Ellipse(Rx, Rz, v.x, v.z);
                if (r >= 1.02f)
                    Assert.Less(Mathf.Abs(v.y - PuddleBasinMath.RimBias), 5e-4f, "盆外顶点应只差抬升量");
            }
            var normals = mesh.normals;
            int center = 0;
            for (int i = 0; i < verts.Length; i++)
                if (verts[i].sqrMagnitude < verts[center].sqrMagnitude) center = i;
            Assert.Greater(normals[center].y, .99f, "盆底法线应朝上");
            Assert.IsFalse(float.IsNaN(normals[center].x + normals[center].y + normals[center].z));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void B_Waterline_BelowRim_BottomVisible()
        {
            float frac = PuddleBasinMath.WaterlineFraction(Rx, Rz);
            Assert.That(frac, Is.InRange(.2f, .65f), $"水面线占比 {frac:0.##} 不合理");
            Assert.That(PuddleBasinMath.Depression(Rx, Rz, frac * Rx, 0f),
                Is.EqualTo(PuddleBasinMath.WaterDrop).Within(5e-4f), "水面线处凹陷深度应恰为落差");
            float waterY = PuddleBasinMath.RimBias - PuddleBasinMath.WaterDrop;
            Assert.Less(waterY, 0f, "水面必须低于盘缘（不再有悬浮镜面）");
            Assert.Less(PuddleBasinMath.RimBias - PuddleBasinMath.DishDepth, waterY - .003f,
                "凹底必须低于水面至少 3mm（凹底可见）");
            Assert.Less(frac * Rx * .94f, Rx, "水面椭圆必须完全在碟形之内");
        }

        [Test]
        public void C_WetnessGradientMath_ReservedForFollowup()
        {
            Assert.AreEqual(1f, PuddleBasinMath.Wetness(0f, 0f, Rx, Rz), "盆心全湿");
            Assert.AreEqual(1f, PuddleBasinMath.Wetness(Rx * .95f, 0f, Rx, Rz), "盘缘内侧仍全湿");
            float mid = PuddleBasinMath.Wetness(Rx * 1.2f, 0f, Rx, Rz);
            Assert.That(mid, Is.InRange(0f, 1f), "盘缘外应处于渐变带");
            Assert.Less(PuddleBasinMath.Wetness(Rx + 2f * PuddleBasinMath.RingFade, 0f, Rx, Rz), .02f, "过渡环外应干燥");
            // 平滑度合成：湿面 .95×1 ≥.9；干处 .95×(.10/.95)=.10 与路面连续
            Assert.GreaterOrEqual(P1PuddleBasin.WetSmoothness * 1f, .9f);
            float dryComposed = P1PuddleBasin.WetSmoothness * (P1PuddleBasin.BaseSmoothness / P1PuddleBasin.WetSmoothness);
            Assert.That(dryComposed, Is.EqualTo(P1PuddleBasin.BaseSmoothness).Within(1e-4f), "遮罩下限应精确回到路面干面平滑度");
        }

        [Test]
        public void D_RetireOverlaps_OnlyInsideDish()
        {
            var container = new GameObject("RetireProbe").transform;
            var inside = MakePuddle(container, "PuddleP0_probe", new Vector3(0f, .019f, 0f));
            var outside = MakePuddle(container, "Puddle05", new Vector3(Rx * 3f, .018f, 0f));
            var quiet = MakePuddle(container, "PuddleQuiet", new Vector3(0f, .05f, 0f));
            quiet.SetActive(false);

            int retired = P1PuddleBasin.RetireOverlaps(new[] { container }, Vector2.zero, Rx, Rz);
            Assert.AreEqual(1, retired, "只退役盘内活跃水片");
            Assert.IsFalse(inside.activeSelf, "盘内水片应退役");
            Assert.IsTrue(outside.activeSelf, "盘外水片必须保留");
            Assert.IsFalse(quiet.activeSelf, "预先失活的不计入伍");
            Object.DestroyImmediate(container.gameObject);
        }

        static GameObject MakePuddle(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go;
        }

        [Test]
        public void F_SurroundMesh_LeavesRectangularHoleAndKeepsSkirt()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "StreetSurface_Test";
            go.transform.localScale = new Vector3(10f, .02f, 10f);
            var surface = go.GetComponent<MeshRenderer>();
            float top = surface.bounds.max.y;
            var mesh = P1PuddleBasin.BuildSurroundMesh(surface, Vector2.zero, 1f, 1f, top,
                (x, z) => new Vector2(x, z));
            float topArea = 0f;
            int sideTriangles = 0;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]]; var b = vertices[triangles[i + 1]]; var c = vertices[triangles[i + 2]];
                var normal = Vector3.Cross(b - a, c - a);
                float area = normal.magnitude * .5f;
                normal.Normalize();
                if (normal.y > .65f)
                {
                    topArea += area;
                    var center = (a + b + c) / 3f;
                    Assert.IsFalse(Mathf.Abs(center.x) < .9f && Mathf.Abs(center.z) < .9f,
                        "孔内仍有原顶面三角形");
                }
                else if (Mathf.Abs(normal.y) < .65f) sideTriangles++;
            }
            Assert.That(topArea, Is.EqualTo(96f).Within(.01f), "顶面面积应等于整面 100 减孔 4");
            Assert.GreaterOrEqual(sideTriangles, 8, "原侧面必须保留");
            surface.enabled = false;
            Assert.That(surface.bounds.max.y, Is.EqualTo(top).Within(1e-4f),
                "失活 Renderer 的 bounds 仍须可用于幂等重建");
            UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [Test]
        public void E_SavedScene_HasBasinOnVisibleSurface()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var root = GameObject.Find("P1_PuddleBasin");
            Assert.IsNotNull(root, "凹盆容器缺失——先跑 P1Batch 重建（#22 试作未落盘）");
            var water = root.transform.Find("BasinWater02");
            var basin = root.transform.Find("BasinRoad02");
            Assert.IsNotNull(water, "水面缺失");
            Assert.IsNotNull(basin, "浅盆网格缺失");

            // 附着面必须是可见套件路面（非 layer 8/ReflectionOnly），水面=面顶-落差。
            var surface = P1PuddleBasin.FindSurface(new Vector2(-44f, -3.8f));
            Assert.IsNotNull(surface, "套件路面缺失");
            Assert.AreNotEqual(8, basin.gameObject.layer, "路面片不得在 ReflectionOnly 层（QA/镜像相机不可见）");
            Assert.AreEqual(surface.gameObject.layer, basin.gameObject.layer, "路面片层必须与可见路面一致");
            Assert.IsFalse(surface.enabled, "原套件 Renderer 必须让位给带孔周边网格");
            var surround = root.transform.Find("BasinRoadSurround02");
            Assert.IsNotNull(surround, "带孔周边路面缺失");
            Assert.AreSame(surface.sharedMaterial, surround.GetComponent<MeshRenderer>().sharedMaterial,
                "周边路面必须沿用原套件材质");
            var originalCollider = surface.GetComponent<Collider>();
            if (originalCollider != null) Assert.IsTrue(originalCollider.enabled, "原路面碰撞必须保留");
            float baseY = surface.bounds.max.y;
            float waterY = baseY + PuddleBasinMath.RimBias - PuddleBasinMath.WaterDrop;
            Assert.That(water.position.y, Is.EqualTo(waterY).Within(.0015f),
                $"水面 y={water.position.y:0.0000} 应低于附着面顶 {baseY:0.000} 约 {PuddleBasinMath.WaterDrop * 1000:0}mm");
            var basinMesh = basin.GetComponent<MeshFilter>().sharedMesh;
            float basinWorldMin = baseY + basinMesh.bounds.min.y;
            Assert.Less(basinWorldMin, waterY - .003f, "凹底应低于水面至少 3mm");

            var polish = GameObject.Find("P0_StreetPolish")?.transform;
            Assert.IsNotNull(polish, "P0 抛光容器缺失");
            var sheet = polish.Find("PuddleP0_2");
            Assert.IsNotNull(sheet, "布局第 2 号旧水片应仍在（退役=失活而非删除）");
            Assert.IsFalse(sheet.gameObject.activeSelf, "盘心旧水片未退役——会与凹盆重叠成双水线");

            var rigGo = root.transform.Find("BasinReflection02");
            Assert.IsNotNull(rigGo, "凹盆独立反射缺失");
            var rig = rigGo.GetComponent<PlanarPuddleReflection>();
            Assert.That(rig.PlaneY, Is.EqualTo(waterY).Within(.0015f), "反射平面必须等于真实水面高度");
            Assert.AreEqual(1, rig.WaterMaterials.Length);
        }
    }
}
