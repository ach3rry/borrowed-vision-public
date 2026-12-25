using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Group9.MVD.Editor;

namespace Group9.MVD.Tests
{
    /// <summary>酒馆反射落盘前的六面校验（#20 复审事故：六面被读成同一面，而当时只验证了写得进去）。</summary>
    public sealed class TavernReflectionTests
    {
        static Color[][] Faces(string path)
        {
            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            Assert.That(cubemap, Is.Not.Null, "缺反射资产 " + path);
            var faces = new Color[6][];
            for (int face = 0; face < 6; face++) faces[face] = cubemap.GetPixels((CubemapFace)face);
            return faces;
        }

        static Color[][] DistinctFaces()
        {
            var faces = new Color[6][];
            for (int face = 0; face < 6; face++) faces[face] = new[] { new Color(face / 8f, 0f, 0f) };
            return faces;
        }

        [Test]
        public void SixDifferentFacesPass()
        {
            Assert.DoesNotThrow(() => P1TavernInterior.RequireDistinctFaces(DistinctFaces(), "probe"));
        }

        [Test]
        public void TwoIdenticalFacesAreRejectedBeforeWriting()
        {
            var faces = DistinctFaces();
            faces[4] = faces[1];
            var error = Assert.Throws<IOException>(() => P1TavernInterior.RequireDistinctFaces(faces, "probe"));
            StringAssert.Contains("NegativeX", error.Message);
            StringAssert.Contains("PositiveZ", error.Message);
        }

        [Test]
        public void FacesDifferingOnlyInLowBitsAreTreatedAsIdentical()
        {
            var faces = DistinctFaces();
            faces[3][0] = faces[2][0] + new Color(1e-6f, 0f, 0f);
            Assert.Throws<IOException>(() => P1TavernInterior.RequireDistinctFaces(faces, "probe"));
        }

        [TestCase(P1TavernInterior.LayoutBCubemap, Description = "LayoutB 主图的酒馆反射")]
        [TestCase(P1TavernInterior.AlphaCubemap, Description = "α0.1 酒馆样板的反射")]
        public void BakedCubemapOnDiskHasSixDifferentFaces(string path)
        {
            Assert.DoesNotThrow(() => P1TavernInterior.RequireDistinctFaces(Faces(path), path));
        }
    }
}
