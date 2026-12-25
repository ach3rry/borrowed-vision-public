using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Group9.MVD.Editor;

namespace Group9.MVD.Tests
{
    public sealed class CorrectionGenerationTests
    {
        [Test, Explicit("需要本机归档的 Town_MVD 场景")]
        public void A_OriginalSceneUnchangedAndBackupExists()
        {
            Assert.IsTrue(File.ReadAllBytes(TownMVDGenerator.MvdScene).SequenceEqual(File.ReadAllBytes("Documentation/Backups/BeforeSceneCorrectionV03/Scenes/Town_MVD.unity")), "原可玩场景不得被纠偏生成器覆盖。");
            Assert.IsTrue(File.Exists("Documentation/Backups/BeforeSceneCorrectionV03/Editor/TownMVDGenerator.cs"));
        }
        [Test]
        public void B_RegenerationKeepsGameplayIdsManualObjectsAndStableCounts()
        {
            EditorSceneManager.OpenScene(SceneCorrectionGenerator.CorrectedScene);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            string doorId = GlobalObjectId.GetGlobalObjectIdSlow(game.Door).ToString();
            string bridgeId = GlobalObjectId.GetGlobalObjectIdSlow(game.Perspectives.Bridge).ToString();
            var manual = new GameObject("V03ManualPreservationProbe");
            manual.transform.SetParent(GameObject.Find("ArtOverrides").transform);
            manual.transform.position = new Vector3(-92, 4, -27);
            try
            {
                // P0 会清理天井上方的生成物，稳定性应比较两次相同的 V03 生成。
                SceneCorrectionGenerator.GenerateInOpenScene(4);
                int count = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length;
                SceneCorrectionGenerator.GenerateInOpenScene(4);
                game = Object.FindAnyObjectByType<PrototypeGameManager>();
                Assert.AreEqual(doorId, GlobalObjectId.GetGlobalObjectIdSlow(game.Door).ToString());
                Assert.AreEqual(bridgeId, GlobalObjectId.GetGlobalObjectIdSlow(game.Perspectives.Bridge).ToString());
                Assert.AreEqual(count, Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length);
                Assert.IsTrue(manual != null, "ArtOverrides 中的物件必须保留");
                Assert.AreEqual(new Vector3(-92, 4, -27), manual.transform.position);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
        [Test]
        public void C_StreetFrontagesStationEntranceAndArchiveGeometry()
        {
            EditorSceneManager.OpenScene(SceneCorrectionGenerator.CorrectedScene);
            var layout = BlockLayout.Load();
            Assert.AreEqual(4, layout.shops.Count(b => b.z > 0));
            Assert.AreEqual(3, layout.shops.Count(b => b.z < 0));
            var environment = GameObject.Find("GeneratedEnvironment").transform;
            Assert.AreEqual(7, layout.shops.Count(b => environment.Find(b.id) != null));
            Assert.GreaterOrEqual(environment.Find("ArchiveArticulatedFacade").GetComponentsInChildren<Transform>().Count(t => t.name == "ArchivePilaster"), 7);
            Assert.AreEqual(12, environment.Find("ArchiveArticulatedFacade").GetComponentsInChildren<Transform>().Count(t => t.name == "WindowBay"));
            Physics.SyncTransforms();
            Assert.IsFalse(Physics.SphereCast(new Vector3(-80, .9f, 0), .31f, Vector3.right, out var hit, 98, 1 << 9), "8米主路中心被堵塞：" + hit.collider);
            Assert.IsFalse(Physics.Raycast(new Vector3(-74, 1.2f, -5), Vector3.back, 8, 1 << 9), "车站须有真正的入口。");
        }
        [Test]
        public void D_AlcoveAndDoorOpeningsRemainClearAndNoWorldClueText()
        {
            EditorSceneManager.OpenScene(SceneCorrectionGenerator.CorrectedScene);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var experience = Object.FindAnyObjectByType<ImmersiveExperience>();
            Assert.IsNotNull(experience, "V03 必须接入现行的玩法");
            Assert.IsNotNull(experience.ArchiveDoor, "V03 档案馆必须接入可开合的门");
            game.Perspectives.Apply(PerspectiveId.Archivist);
            game.Door.SetActive(false);
            try
            {
                Assert.IsTrue(experience.ArchiveDoor.SetOpen(true, immediate: true));
                Assert.IsFalse(Physics.Raycast(new Vector3(61.5f, 1.2f, 8), Vector3.right, out var alcoveHit, 4.5f, 1 << 9),
                    $"新增立面挡住 B 入口：{alcoveHit.collider}");
                Assert.IsFalse(Physics.Raycast(new Vector3(61, 1.3f, 0), Vector3.right, out var doorHit, 7, 1 << 9),
                    $"档案门完全开启后正门走廊仍有障碍物：{doorHit.collider}");
                foreach (var text in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
                    foreach (string forbidden in new[] { "维护登记", "钟体档案缺失", "钟楼安装记录", "未安装", "clue_", "X=" })
                        Assert.IsFalse(text.text.Contains(forbidden), "外墙仍然泄露线索：" + text.text);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
        [Test]
        public void F_WindowModuleDataControlsRealGeometry()
        {
            var root = new GameObject("WindowConfigurationProbe").transform;
            try
            {
                var module = new WindowModuleData { width = 1.8f, height = 1.2f, frame = .12f, recess = .24f };
                var geometry = new BlockGeometry(root, 4, module);
                geometry.Window(root, Vector3.zero, 1.5f, 1.5f);
                var jambs = root.GetComponentsInChildren<Transform>().Where(t => t.name == "WindowJamb").ToArray();
                Assert.AreEqual(2, jambs.Length);
                Assert.AreEqual(module.width, Mathf.Abs(jambs[0].localPosition.x - jambs[1].localPosition.x), .001f);
                Assert.AreEqual(module.frame, jambs[0].localScale.x, .001f);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        [Test]
        public void E_PlazaClearAreaAndSixDistinctMaterials()
        {
            EditorSceneManager.OpenScene(SceneCorrectionGenerator.CorrectedScene);
            Physics.SyncTransforms();
            int clear = 0, total = 0;
            for (int x = -21; x <= 23; x += 2)
                for (int z = -27; z <= 27; z += 2)
                {
                    total++;
                    if (!Physics.CheckBox(new Vector3(x, 1, z), new Vector3(.3f, .7f, .3f), Quaternion.identity, 1 << 9, QueryTriggerInteraction.Ignore)) clear++;
                }
            Assert.GreaterOrEqual((float)clear / total, .6f, "广场必须保留60%以上的可读留白。");
            foreach (string mat in new[] { "Pavement", "ConcreteWarm", "ConcreteCool", "Plaster", "MetalDark", "GlassDark" })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>(BlockGeometry.ArtPath + "Materials/" + mat + ".mat"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(BlockGeometry.ArtPath + "Prefabs/WindowModule.prefab"));
            Assert.IsNotNull(RenderSettings.skybox);
        }
    }
}
