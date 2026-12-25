using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>镜面模块的静态验收：镜片有独立材质槽和组件，镜框材质不被替换；反射矩阵把点投到平面另一侧。</summary>
    public sealed class PlanarMirrorTests
    {
        const string Prefab = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";

        [Test]
        public void WashstandGlassUsesDedicatedPlanarMaterialAndKeepsTheFrame()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            Assert.IsNotNull(root, "缺维修师住宅 Prefab");
            var mirror = root.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(renderer => renderer.name == "Washstand wall mirror");
            Assert.IsNotNull(mirror, "缺洗手镜 Renderer");
            var materials = mirror.sharedMaterials;
            Assert.AreEqual(2, materials.Length, "镜框和镜片应各占一个材质槽");
            Assert.AreNotEqual("Group9/Rendering/PlanarMirror", materials[0].shader.name, "镜框不能变成镜面");
            Assert.AreEqual("Group9/Rendering/PlanarMirror", materials[1].shader.name, "镜片应使用平面反射 Shader");
            Assert.IsTrue(materials[1].HasProperty("_ReflectionTex"));
            var surface = mirror.GetComponent<PlanarReflectionSurface>();
            Assert.IsNotNull(surface, "镜片缺 PlanarReflectionSurface");
        }

        [Test]
        public void ReflectionMatrixMirrorsAcrossThePlane()
        {
            var matrix = PlanarReflectionSurface.ReflectionMatrix(new Vector3(0, .5f, 0), Vector3.up);
            var mirrored = matrix.MultiplyPoint(new Vector3(1f, 2f, 3f));
            Assert.That(mirrored.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(mirrored.y, Is.EqualTo(-1f).Within(1e-4f), "平面 y=.5 上方的点应投到下方");
            Assert.That(mirrored.z, Is.EqualTo(3f).Within(1e-4f));
        }
    }
}
