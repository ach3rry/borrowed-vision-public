using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>五个正式人物 Prefab 的表情通道数据验收：只读资产，不渲染。</summary>
    public sealed class FaceMorphAssetTests
    {
        static readonly string[] Characters = { "Anthony", "Ivan", "Bishop", "Ferryman", "Repairwoman" };

        [TestCaseSource(nameof(Characters))]
        public void PrefabHasCoreFaceMorphs(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/MVD/Characters/{name}/{name}.prefab");
            Assert.IsNotNull(prefab, name + " 缺 Prefab");
            var meshes = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(smr => smr.sharedMesh != null).ToArray();
            Assert.IsNotEmpty(meshes, name + " 没有 SkinnedMeshRenderer");

            var body = meshes.FirstOrDefault(smr => Has(smr, "jawOpen"));
            Assert.IsNotNull(body, name + " 的 body 没有 jawOpen");
            foreach (var key in new[] { "eyeBlinkLeft", "eyeBlinkRight", "mouthSmileLeft", "mouthSmileRight", "browDownLeft" })
                Assert.IsTrue(Has(body, key), $"{name} body 缺 {key}");

            int count = Enumerable.Range(0, body.sharedMesh.blendShapeCount)
                .Select(i => body.sharedMesh.GetBlendShapeName(i))
                .Count(n => n.StartsWith("viseme_") || n == "jawOpen" || n.StartsWith("eye") || n.StartsWith("mouth") || n.StartsWith("brow") || n.StartsWith("cheek") || n.StartsWith("nose") || n == "tongueOut");
            Assert.GreaterOrEqual(count, 45, name + " 的表情 key 不足：" + count);

            var brows = meshes.FirstOrDefault(smr => smr.name.Contains("eyebrow") || smr.name.Contains("eyelash"));
            if (brows != null)
                Assert.Greater(brows.sharedMesh.blendShapeCount, 0, name + " 的眉毛/睫毛没有插值表情 key");
        }

        static bool Has(SkinnedMeshRenderer smr, string key)
        {
            var mesh = smr.sharedMesh;
            for (int i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i) == key) return true;
            return false;
        }
    }
}
