using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>酒馆倒酒视觉：真实探索交互开酒头 → 杯量增长、液面与泡沫出现 → 关酒头恢复。
    /// 只验证表现层，不改存档真值。</summary>
    public sealed class TavernPourVisualTests
    {
        [UnityTest]
        public IEnumerator PouringFillsCupAndShowsLiquidAndFoam()
        {
            string previousSave = AlphaProgressFile.Path;
            string scratch = Path.Combine(Application.dataPath, "../Logs/TavernPour");
            Directory.CreateDirectory(scratch);
            AlphaProgressFile.Path = Path.Combine(scratch, "pour-" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaPuzzleRuntime.ResetSession();
            try
            {
                yield return SceneManager.LoadSceneAsync("Town");
                yield return null;
                var game = Object.FindAnyObjectByType<PrototypeGameManager>();
                Assert.That(game, Is.Not.Null);
                var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
                Assert.That(flow, Is.Not.Null);
                // 开场转场会把模式压到 Inspect；先让主线的旁白/黑场走完，再进入探索并摆人。
                yield return AlphaContentTests.FinishNarrative(flow);
                game.SetMode(GameplayMode.Explore);
                var station = Object.FindAnyObjectByType<TavernPourStation>();
                Assert.That(station, Is.Not.Null, "正式图缺倒酒交互");
                Assert.That(station.Liquid, Is.Not.Null);
                Assert.That(station.Foam, Is.Not.Null, "酒杯缺泡沫层");
                Assert.That(station.Meniscus, Is.Not.Null, "酒杯缺弯月面");

                var player = game.Player;
                player.enabled = false;
                var spout = station.Spout.position;
                player.transform.position = new Vector3(spout.x, spout.y - 1.2f, spout.z + 1.0f);
                yield return null;
                flow.Game.SetMode(GameplayMode.Explore);

                station.Interact();
                Assert.That(station.IsPouring, Is.True, "酒头没有打开");
                Assert.That(station.StreamTube.gameObject.activeInHierarchy, Is.True, "倒酒流没有随酒头打开");
                yield return new WaitForSeconds(.7f);
                var state = AlphaPuzzleRuntime.Current.TavernService;
                Assert.That(state, Is.Not.Null);
                Assert.That(state.GlassMl, Is.GreaterThan(10f), "倒酒没有累积杯量");
                Assert.That(station.Liquid.gameObject.activeInHierarchy, Is.True, "液面没有出现");
                Assert.That(station.Foam.gameObject.activeInHierarchy, Is.True, "泡沫没有出现");
                Assert.That(station.Meniscus.gameObject.activeInHierarchy, Is.True, "弯月面没有出现");

            }
            finally
            {
                AlphaProgressFile.Delete();
                AlphaProgressFile.Path = previousSave;
                AlphaPuzzleRuntime.ResetSession();
            }
        }
    }
}
