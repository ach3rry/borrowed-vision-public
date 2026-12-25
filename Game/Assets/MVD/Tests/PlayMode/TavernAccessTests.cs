using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class TavernAccessTests
    {
        [UnityTest]
        public IEnumerator PlayerWalksFromPlazaToBarAndReturns()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var player = game.Player;
            game.SetMode(GameplayMode.Explore);
            var plaza = new Vector2(-20.15f, -15.7f);
            player.Place(new Vector3(plaza.x, .15f, plaza.y), 0f);
            string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/TavernAccess",
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(evidence);

            var westApproach = new Vector2(-20.15f, -20.60f);
            var topLanding = new Vector2(-18f, -20.60f);
            var passage = new Vector2(-18f, -15.78f);
            var aisle = new Vector2(-16.45f, -15.78f);
            var besideCounter = new Vector2(-16.45f, -10.5f);
            yield return Walk(player, westApproach);
            yield return Walk(player, topLanding);
            Snap(player.View, evidence, "01-street-to-stairs.png", new Vector3(-18f, -1.6f, -16.55f));
            yield return Walk(player, passage);
            Snap(player.View, evidence, "04-room-from-door.png", new Vector3(-18.4f, -1.6f, -9.7f));
            Snap(player.View, evidence, "13-room-wide.png", new Vector3(-18.2f, -1.5f, -9.6f), 82);
            Snap(player.View, evidence, "14-east-seating.png", new Vector3(-14.1f, -1.6f, -13.2f), 74);
            yield return Walk(player, aisle);
            yield return Walk(player, besideCounter);
            Assert.That(player.transform.position.y, Is.EqualTo(-2.7f).Within(.12f));
            yield return new WaitUntil(() => Time.unscaledTime > game.MessageUntil);
            Snap(player.View, evidence, "02-bar.png", new Vector3(-18f, -1.4f, -8.7f));
            Snap(player.View, evidence, "09-guest-counter.png", new Vector3(-17.46f, -1.49f, -9.3f));
            var eastTurn = new Vector2(-15.26f, -10.5f);
            var serviceEntry = new Vector2(-15.26f, -8.96f);
            yield return Walk(player, eastTurn);
            yield return Walk(player, serviceEntry);
            Snap(player.View, evidence, "05-service-lane.png", new Vector3(-18.1f, -1.61f, -9.00f));
            yield return Walk(player, new Vector2(-17.85f, -8.96f));
            Snap(player.View, evidence, "06-bottle-detail.png", new Vector3(-17.85f, -1.17f, -8.21f));
            Snap(player.View, evidence, "10-wash-and-dry.png", new Vector3(-17.98f, -1.62f, -8.23f), 56);
            Snap(player.View, evidence, "11-mixing-station.png", new Vector3(-18.04f, -1.57f, -9.64f), 54);
            yield return Walk(player, new Vector2(-17.07f, -8.96f));
            Snap(player.View, evidence, "12-glassware.png", new Vector3(-16.69f, -.96f, -8.25f), 64);
            yield return Walk(player, serviceEntry);
            yield return Walk(player, new Vector2(-13.20f, -8.96f));
            yield return Walk(player, serviceEntry);
            yield return Walk(player, eastTurn);
            yield return Walk(player, besideCounter);
            var turnView = new Vector2(-20.55f, -10.56f);
            yield return Walk(player, turnView);
            Snap(player.View, evidence, "08-counter-return.png", new Vector3(-19.64f, -1.52f, -9.10f));
            Snap(player.View, evidence, "07-west-booth.png", new Vector3(-22.71f, -1.80f, -11.05f));
            yield return Walk(player, besideCounter);
            yield return Walk(player, aisle);
            yield return Walk(player, passage);
            Snap(player.View, evidence, "03-return.png", new Vector3(-18f, .1f, -20.65f));
            yield return Walk(player, topLanding);
            Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.12f));
            yield return Walk(player, westApproach);
            yield return Walk(player, plaza);
            Debug.Log($"[TavernAccess] 玩家从广场往返吧台。截图：{evidence}");
        }

        static IEnumerator Walk(FirstPersonController player, Vector2 target)
        {
            const float step = 1f / 60f;
            for (int frame = 0; frame < 600; frame++)
            {
                var position = player.transform.position;
                var delta = target - new Vector2(position.x, position.z);
                if (delta.magnitude <= .09f) yield break;
                var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                player.MoveInput(new Vector2(local.x, local.z), step);
                yield return null;
            }
            Assert.Fail($"未到达 {target:F2}，实际脚点 {player.transform.position:F3}。");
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
