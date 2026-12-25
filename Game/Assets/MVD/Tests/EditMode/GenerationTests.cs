using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Group9.MVD.Editor;

namespace Group9.MVD.Tests
{
    public sealed class GenerationTests
    {
        [OneTimeTearDown]
        public void RestoreOriginalSceneAfterLegacyGeneration()
        {
            // 本类会真实重建并保存 Town_MVD（旧生成器的回归测试）。
            // 跑完必须从 V03 纠偏前的备份恢复原场景，否则下一轮
            // CorrectionGenerationTests.A_Original 会因文件漂移误报（测试间污染）。
            var backup = "Documentation/Backups/BeforeSceneCorrectionV03/Scenes/Town_MVD.unity";
            if (File.Exists(backup))
                File.Copy(backup, TownMVDGenerator.MvdScene, overwrite: true);
        }

        [Test, Explicit("需要本机归档的 Town_MVD 场景")]
        public void T28_RebuildPreservesManualObjectsAndCounts()
        {
            EditorSceneManager.OpenScene(TownMVDGenerator.MvdScene);
            int count = GameObject.Find("GeneratedTown").GetComponentsInChildren<Transform>(true).Length;
            var manual = new GameObject("ManualPreservationProbe");
            manual.transform.SetParent(GameObject.Find("ArtOverrides").transform);
            manual.transform.position = new Vector3(88, 3, 22);
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            TownMVDGenerator.GenerateMvd();
            Assert.AreEqual(count, GameObject.Find("GeneratedTown").GetComponentsInChildren<Transform>(true).Length);
            Assert.AreEqual(new Vector3(88, 3, 22), GameObject.Find("ManualPreservationProbe").transform.position);
            Object.DestroyImmediate(GameObject.Find("ManualPreservationProbe"));
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
        [Test, Explicit("需要本机归档的 Town_World_Blockout 场景")]
        public void TownLayoutHasTwelveConnectedRegionsAndTwoLoops()
        {
            var layout = TownLayout.Load();
            var seen = new System.Collections.Generic.HashSet<string> { "01" };
            for (int i = 0; i < 12; i++)
                foreach (var edge in layout.roadNetwork)
                {
                    if (seen.Contains(edge.from)) seen.Add(edge.to);
                    if (seen.Contains(edge.to)) seen.Add(edge.from);
                }
            Assert.AreEqual(12, seen.Count);
            Assert.GreaterOrEqual(layout.roadNetwork.Length - layout.regions.Length + 1, 2);
            EditorSceneManager.OpenScene(TownMVDGenerator.WorldScene);
            Assert.AreEqual(12, Object.FindObjectsByType<Transform>().Count(t => t.name.StartsWith("Region_")));
            Assert.IsNotNull(GameObject.Find("TownAnchor_MVD_Reserved"));
            Physics.SyncTransforms();
            foreach (var road in layout.roadNetwork)
            {
                Vector3 a = layout.Node(road.from) + Vector3.up * .9f;
                Vector3 b = layout.Node(road.to) + Vector3.up * .9f;
                Assert.IsFalse(Physics.SphereCast(a, .31f, (b - a).normalized, out var hit, Vector3.Distance(a, b), 1 << 9, QueryTriggerInteraction.Ignore),
                    $"道路被障碍堵塞：{road.from}->{road.to}, {hit.collider}");
            }
        }
        [Test, Explicit("需要本机归档的 Town_MVD 场景")]
        public void T01_MvdContainsRealGapAndWiredReferences()
        {
            EditorSceneManager.OpenScene(TownMVDGenerator.MvdScene);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game.Player);
            Assert.IsNotNull(game.Perspectives.Bridge);
            Assert.IsNotNull(game.Door);
            Assert.IsNotNull(QualitySettings.renderPipeline);
            Physics.SyncTransforms();
            Assert.IsFalse(Physics.Raycast(new Vector3(33, 2, 0), Vector3.down, 5, 1 << 8));
            Assert.IsTrue(Physics.Raycast(new Vector3(18, 2, 0), Vector3.down, 5, 1 << 8));
        }
    }
}
