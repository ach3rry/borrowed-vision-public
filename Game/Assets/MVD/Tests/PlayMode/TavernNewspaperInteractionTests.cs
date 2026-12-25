using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 报纸数独从柜台对客面能不能真正交互（IN105/IN106 的站位前提）。AlphaContentTests.B 里同一条检查会被
    /// 前面的内容站状态影响，这里单独验一次，排除布局因素。
    /// </summary>
    public sealed class TavernNewspaperInteractionTests
    {
        [UnityTest]
        public IEnumerator NewspaperIsScannableFromTheGuestSideOfTheCounter()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            // 主线导演进场黑场约 1 s，期间模式是 Inspect；等它落定再设 Explore 摆位。
            yield return new WaitForSecondsRealtime(1.2f);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.That(game, Is.Not.Null);
            game.SetMode(GameplayMode.Explore);
            var player = game.Player;
            var paper = Object.FindAnyObjectByType<Sudoku4x4Puzzle>();
            Assert.That(paper, Is.Not.Null, "场景里应有报纸数独");
            var collider = paper.GetComponent<Collider>();
            Assert.That(collider, Is.Not.Null, "报纸数独应有碰撞体");

            var guest = paper.transform.TransformPoint(0f, 0f, -.88f);
            guest.y = -2.7f;                                  // 酒馆地面
            var eye = guest + Vector3.up * 1.65f;
            var dir = collider.bounds.center - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Place(guest, yaw);
            player.RestoreLook(pitch);
            Physics.SyncTransforms();
            yield return null;

            var interactor = player.GetComponent<PlayerInteractor>();
            bool hit = Physics.Raycast(player.View.transform.position, player.View.transform.forward, out var result, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.That(hit && result.collider.GetComponentInParent<IInteractable>() == paper, Is.True,
                "对客面视线应命中报纸数独，实际 " + (hit ? result.collider.name : "无"));
            Assert.That(interactor.Scan(), Is.True, "对客面应能交互报纸数独（mode " + game.Mode + "）");
            Assert.That(interactor.Target, Is.SameAs(paper));
        }
    }
}
