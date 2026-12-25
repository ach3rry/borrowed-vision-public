using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>PR63 复审项：巡检所进出路线。逐网格碰撞后玩家从南脸门洞走进门厅，
    /// 穿隔墙真门洞（CUT_InteriorDoor）进北厅，环视后原路退出回到街面。</summary>
    public sealed class RailhouseAccessTests
    {
        private static readonly System.Collections.Generic.List<string> HitLog = new System.Collections.Generic.List<string>();

        private sealed class HitReporter : MonoBehaviour
        {
            public void OnControllerColliderHit(ControllerColliderHit hit)
            {
                var p = hit.point;
                var ls = hit.transform.lossyScale;
                string line = $"HIT {hit.collider.name} @ ({p.x:F2},{p.y:F2},{p.z:F2}) normal({hit.normal.x:F2},{hit.normal.y:F2},{hit.normal.z:F2}) lossy({ls.x:F2},{ls.y:F2},{ls.z:F2})";
                if (HitLog.Count == 0 || HitLog[HitLog.Count - 1] != line)
                {
                    HitLog.Add(line);
                    Debug.Log("[HitProbe] " + line);
                }
            }
        }

        [UnityTest]
        public IEnumerator PlayerEntersThroughDoorAndReturns()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var player = game.Player;
            game.SetMode(GameplayMode.Explore);
            player.gameObject.AddComponent<HitReporter>();
            HitLog.Clear();

            string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/RailhouseAccess",
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(evidence);

            player.Place(new Vector3(-57.05f, .08f, 13.5f), 0f);
            yield return null;
            Snap(player.View, evidence, "01-approach.png", new Vector3(-57.05f, 2.2f, 20));

            yield return Walk(player, new Vector2(-57.05f, 16.2f));
            yield return Walk(player, new Vector2(-57.05f, 18.2f));
            yield return Walk(player, new Vector2(-57.05f, 20.2f));
            Assert.That(player.transform.position.y, Is.EqualTo(.5f).Within(.3f), "门厅地板高程");
            Snap(player.View, evidence, "02-vestibule.png", new Vector3(-59.65f, 1.6f, 25.3f));
            yield return Walk(player, new Vector2(-58.3f, 20.2f));
            yield return Walk(player, new Vector2(-58.3f, 23f));
            yield return Walk(player, new Vector2(-58.3f, 25.3f));
            Snap(player.View, evidence, "03-main-hall.png", new Vector3(-62f, 1.6f, 26.5f));
            Snap(player.View, evidence, "04-interior-east.png", new Vector3(-56f, 1.6f, 26.5f));

            yield return Walk(player, new Vector2(-58.3f, 20.5f));
            yield return Walk(player, new Vector2(-57.05f, 20.2f));
            yield return Walk(player, new Vector2(-57.05f, 20.2f));
            yield return Walk(player, new Vector2(-57.05f, 18.2f));
            yield return Walk(player, new Vector2(-57.05f, 16.2f));
            yield return Walk(player, new Vector2(-57.05f, 12f));
            Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.2f), "回到街面高程");

            Debug.Log($"[RailhouseAccess] 进出路线走通。截图：{evidence}");
        }

        static IEnumerator Walk(FirstPersonController player, Vector2 target)
        {
            const float step = 1f / 60f;
            var start = player.transform.position;
            var dir0 = target - new Vector2(start.x, start.z);
            if (dir0.sqrMagnitude > .02f)
                player.transform.rotation = Quaternion.LookRotation(new Vector3(dir0.x, 0, dir0.y));
            for (int frame = 0; frame < 1200; frame++)
            {
                var position = player.transform.position;
                var delta = target - new Vector2(position.x, position.z);
                if (delta.magnitude <= .09f) yield break;
                var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                player.MoveInput(new Vector2(local.x, local.z), step);
                yield return null;
            }
            Assert.Fail($"未到达 {target:F2}，实际脚点 {player.transform.position:F3}。最近碰撞：\n" +
                        string.Join("\n", HitLog.Count > 0 ? HitLog.GetRange(HitLog.Count - 4, System.Math.Min(4, HitLog.Count)) : new[] { "（无）" }));
        }

        static void Snap(Camera view, string folder, string file, Vector3 look, float fieldOfView = 0f)
        {
            const int width = 1600;
            const int height = 900;
            var previous = RenderTexture.active;
            var previousRotation = view.transform.localRotation;
            float previousFov = view.fieldOfView;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                view.transform.LookAt(look);
                if (fieldOfView > 0f) view.fieldOfView = fieldOfView;
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.transform.localRotation = previousRotation;
                view.fieldOfView = previousFov;
                view.targetTexture = previous;
                RenderTexture.active = previous;
                Object.Destroy(image);
                Object.Destroy(target);
            }
        }
    }
}
