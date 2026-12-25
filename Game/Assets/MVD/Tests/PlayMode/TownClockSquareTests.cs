#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class TownClockSquareTests
    {
        [UnityTest]
        public IEnumerator ClockRunsStopsAndRestartsFromAccessibleSquare()
        {
            const string scene = "Assets/MVD/Scenes/Examples/TownClockSquare.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var clock = Object.FindAnyObjectByType<TownClockLandmark>();
            Assert.That(clock, Is.Not.Null);
            Assert.That(game.Mode, Is.EqualTo(GameplayMode.Explore));
            Assert.That(clock.DisplayMinutes, Is.EqualTo(480));
            Assert.That(clock.StrikesRemaining, Is.Zero, "进入样板不会立即报时");
            Assert.That(clock.Mechanism, Is.Not.SameAs(clock.Bell));
            Assert.That(clock.Mechanism.spatialBlend, Is.EqualTo(1f));
            Assert.That(clock.Bell.spatialBlend, Is.EqualTo(1f));
            foreach (string name in new[] { "Bookshop", "Grocery", "Repairs", "Cafe", "Tailor", "Photo" })
            {
                var frontage = GameObject.Find(name + " street frontage");
                Assert.That(frontage, Is.Not.Null, name);
                var wall = frontage.transform.Find("WallSkin");
                Assert.That(wall, Is.Not.Null, name + " 缺少 V03 实体墙面");
                Assert.That(wall.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null, name);
            }
            var hourBlade = clock.HourHand.Find("HourPivot_Ink").GetComponent<MeshRenderer>();
            Assert.That(hourBlade.bounds.center.x,
                Is.LessThan(clock.HourHand.position.x - .08f), "8 点时针向左偏");
            AssertAuxiliaryDials(clock, atThree: false);

            var player = game.Player;
            player.enabled = false;
            string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/TownClock",
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(evidence);
            Capture(player.View, evidence, "01-square.png", new Vector3(0, 3.85f, 1.3f));

            var drive = clock.DriveWheel.localRotation;
            yield return WaitUntil(() => Quaternion.Angle(drive, clock.DriveWheel.localRotation) > .25f);
            clock.StrikeThree();
            Assert.That(clock.StrikesRemaining, Is.EqualTo(2));
            clock.StrikeThree();
            Assert.That(clock.StrikesRemaining, Is.EqualTo(2), "报时期间同一请求不会叠加");
            yield return WaitUntil(() => clock.StrikesRemaining == 1);
            yield return WaitUntil(() => clock.StrikesRemaining == 0);
            clock.StrikeThree();
            Assert.That(clock.StrikesRemaining, Is.Zero, "第三声开始后仍处于同一次报时");

            yield return Walk(player, new Vector2(1.2f, -3.1f));
            yield return Walk(player, new Vector2(clock.PlayerStand.position.x, clock.PlayerStand.position.z));
            Capture(player.View, evidence, "02-service.png", new Vector3(.06f, 2.33f, -.57f));
            Assert.That(Physics.Raycast(clock.PlayerStand.position + Vector3.up, Vector3.down, 1.2f), Is.True,
                "面板前站位由实际地面承托");
            Assert.That(Vector3.Distance(clock.PanelAnchor.position, clock.PanelView.position), Is.InRange(.7f, 1.2f));
            var openHatch = clock.ServiceHatch.localRotation;
            clock.SetHatchOpen(false);
            Assert.That(Quaternion.Angle(openHatch, clock.ServiceHatch.localRotation), Is.EqualTo(90f).Within(.03f));
            clock.SetHatchOpen(true);

            clock.SetDialTime(3, 0);
            clock.SetRunning(false);
            var stopped = clock.DriveWheel.localRotation;
            clock.StrikeThree();
            Assert.That(clock.StrikesRemaining, Is.Zero);
            yield return null;
            Assert.That(Quaternion.Angle(stopped, clock.DriveWheel.localRotation), Is.LessThan(.02f));
            Assert.That(clock.Mechanism.isPlaying, Is.False);
            Assert.That(hourBlade.bounds.center.x,
                Is.GreaterThan(clock.HourHand.position.x + .08f), "3 点时针向右偏");
            AssertAuxiliaryDials(clock, atThree: true);
            yield return Walk(player, new Vector2(4f, -4.4f));
            Capture(player.View, evidence, "03-stopped.png", new Vector3(0, 4.64f, 0));
            clock.SetRunning(true);
            clock.SetDialTime(8, 1);
            Assert.That(clock.StrikesRemaining, Is.Zero, "恢复机械运行不会补播报时");
            yield return WaitUntil(() => Quaternion.Angle(stopped, clock.DriveWheel.localRotation) > .25f);
            yield return Walk(player, new Vector2(4f, 3.1f));
            Capture(player.View, evidence, "04-rear-approach.png", new Vector3(0, 3.50f, 0));
            yield return Walk(player, new Vector2(4f, -9.6f));
            yield return Walk(player, new Vector2(9.2f, -15.6f));
            Capture(player.View, evidence, "05-south-street.png", new Vector3(.1f, 3.0f, 3.9f));
            yield return Walk(player, new Vector2(11f, -10.35f));
            yield return Walk(player, new Vector2(13.4f, -10.35f));
            yield return Walk(player, new Vector2(13.4f, -6.2f));
            Capture(player.View, evidence, "06-east-street.png", new Vector3(9f, 2.5f, 8.5f));
            clock.gameObject.SetActive(false);
            Assert.That(clock.Mechanism.isPlaying, Is.False);
            Assert.That(clock.Bell.isPlaying, Is.False);
            Debug.Log("[TownClockSquare] Walkthrough and photos: " + evidence);
        }

        static void AssertAuxiliaryDials(TownClockLandmark clock, bool atThree)
        {
            Assert.That(clock.AuxiliaryHourHands, Has.Length.EqualTo(3));
            Assert.That(clock.AuxiliaryMinuteHands, Has.Length.EqualTo(3));
            for (int index = 0; index < 3; index++)
            {
                var hour = clock.AuxiliaryHourHands[index];
                var minute = clock.AuxiliaryMinuteHands[index];
                var outward = Vector3.ProjectOnPlane(hour.position - clock.transform.position, clock.transform.up).normalized;
                var dialRight = Vector3.Cross(outward, clock.transform.up);
                var hourCenter = hour.Find(hour.name + "_Ink").GetComponent<MeshRenderer>().bounds.center;
                var minuteCenter = minute.Find(minute.name + "_Ink").GetComponent<MeshRenderer>().bounds.center;
                float hourOffset = Vector3.Dot(hourCenter - hour.position, dialRight);
                Assert.That(atThree ? hourOffset : -hourOffset, Is.GreaterThan(.08f), hour.name);
                Assert.That(Vector3.Dot(minuteCenter - minute.position, clock.transform.up), Is.GreaterThan(.15f), minute.name);
            }
        }

        static IEnumerator WaitUntil(System.Func<bool> ready)
        {
            float until = Time.realtimeSinceStartup + 4.3f;
            while (!ready() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(ready(), Is.True, "等待巨钟实际运行状态超时");
        }

        static IEnumerator Walk(FirstPersonController player, Vector2 target)
        {
            for (int step = 0; step < 480; step++)
            {
                Vector3 feet = player.transform.position;
                var difference = new Vector3(target.x - feet.x, 0, target.y - feet.z);
                if (difference.sqrMagnitude < .011f) yield break;
                var local = player.transform.InverseTransformDirection(difference);
                player.MoveInput(new Vector2(local.x, local.z), 1f / 60f);
                yield return null;
            }
            Assert.Fail($"未到达广场坐标 {target}，实际 {player.transform.position}");
        }

        static void Capture(Camera view, string folder, string file, Vector3 focus)
        {
            var oldRotation = view.transform.rotation;
            var oldTarget = view.targetTexture;
            var oldActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1600, 900, 24);
            var photograph = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                view.transform.LookAt(focus);
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                photograph.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                photograph.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), photograph.EncodeToPNG());
            }
            finally
            {
                view.transform.rotation = oldRotation;
                view.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(photograph);
            }
        }
    }
}
#endif
