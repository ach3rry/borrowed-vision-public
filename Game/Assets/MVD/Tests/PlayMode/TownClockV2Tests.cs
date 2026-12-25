#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 巨钟 V2：新增传动件真实转动、停摆冻结、报时飞轮、材质接线与三角面预算。
    /// 截图走真实玩家相机，存到 Game/Logs/VisualAudit/TownClockV2。
    /// </summary>
    public sealed class TownClockV2Tests
    {
        [UnityTest]
        public IEnumerator V2MovementMaterialsAndFramesAreLive()
        {
            const string scene = "Assets/MVD/Scenes/Examples/TownClockSquare.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var clock = Object.FindAnyObjectByType<TownClockLandmark>();
            Assert.That(clock, Is.Not.Null);
            Assert.That(clock.EscapementWheel, Is.Not.Null, "缺擒纵轮");
            Assert.That(clock.EscapementFork, Is.Not.Null, "缺擒纵叉");
            Assert.That(clock.WindingDrum, Is.Not.Null, "缺卷筒");
            Assert.That(clock.DistributionShaft, Is.Not.Null, "缺四向分配轴");
            Assert.That(clock.StrikeFly, Is.Not.Null, "缺报时飞轮");

            var renderers = clock.GetComponentsInChildren<MeshRenderer>(true);
            int triangles = renderers.Sum(renderer =>
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                return mesh ? mesh.triangles.Length / 3 : 0;
            });
            Debug.Log($"[TownClockV2] renderers={renderers.Length} triangles={triangles}");
            Assert.That(triangles, Is.InRange(150000, 300000), "近景三角面预算");

            Material Surface(string suffix) =>
                renderers.FirstOrDefault(item => item.name.EndsWith("_" + suffix))?.sharedMaterial;
            Assert.That(Surface("Paint").name, Is.EqualTo("ClockPaintRust"), "漆面未接 GT01");
            Assert.That(Surface("Glass").name, Is.EqualTo("ClockWindowGlass"), "大窗玻璃材质");
            Assert.That(Surface("Bronze").name, Is.EqualTo("ClockBronze"), "钟铃未接 GT03");
            Assert.That(Surface("OilerGlass").name, Is.EqualTo("ClockOilerGlass"), "油杯玻璃单独材质");

            var escapement = clock.EscapementWheel.localRotation;
            var drum = clock.WindingDrum.localRotation;
            var distribution = clock.DistributionShaft.localRotation;
            yield return WaitUntil(() => Quaternion.Angle(escapement, clock.EscapementWheel.localRotation) > .05f);
            yield return WaitUntil(() => Quaternion.Angle(drum, clock.WindingDrum.localRotation) > .05f);
            yield return WaitUntil(() => Quaternion.Angle(distribution, clock.DistributionShaft.localRotation) > .01f);

            var player = game.Player;
            player.enabled = false;
            string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/TownClockV2",
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(evidence);
            yield return Walk(player, new Vector2(3.2f, -7.4f));
            Capture(player.View, evidence, "01-v2-square.png", new Vector3(0, 4.9f, 0));
            yield return Walk(player, new Vector2(1.4f, -4.4f));
            Capture(player.View, evidence, "02-v2-dial.png", new Vector3(0, 5.45f, 0));
            yield return Walk(player, new Vector2(clock.PlayerStand.position.x, clock.PlayerStand.position.z));
            Capture(player.View, evidence, "03-v2-movement.png", new Vector3(.05f, 2.35f, -.55f));
            yield return Walk(player, new Vector2(3.6f, 3.2f));
            Capture(player.View, evidence, "04-v2-rear.png", new Vector3(0, 3.4f, 0));
            Capture(player.View, evidence, "05-v2-dome.png", new Vector3(0, 7.2f, 0));

            clock.SetRunning(false);
            var stoppedEscape = clock.EscapementWheel.localRotation;
            var stoppedDrum = clock.WindingDrum.localRotation;
            yield return new WaitForSeconds(.35f);
            Assert.That(Quaternion.Angle(stoppedEscape, clock.EscapementWheel.localRotation), Is.LessThan(.02f));
            Assert.That(Quaternion.Angle(stoppedDrum, clock.WindingDrum.localRotation), Is.LessThan(.02f));

            clock.SetRunning(true);
            var fly = clock.StrikeFly.localRotation;
            clock.StrikeThree();
            yield return WaitUntil(() => Quaternion.Angle(fly, clock.StrikeFly.localRotation) > 20f);
            yield return WaitUntil(() => clock.StrikesRemaining == 0);
            Debug.Log("[TownClockV2] evidence: " + evidence);
        }

        [UnityTest]
        public IEnumerator V2ClockIsLiveInFormalTown()
        {
            string previousSave = AlphaProgressFile.Path;
            string scratch = Path.Combine(Application.dataPath, "../Logs/TownClockV2");
            Directory.CreateDirectory(scratch);
            AlphaProgressFile.Path = Path.Combine(scratch, "clock-" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaPuzzleRuntime.ResetSession();
            try
            {
                const string scene = "Assets/MVD/Scenes/Town.unity";
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                    scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
                Assert.That(flow, Is.Not.Null, "正式小镇缺少主流程");
                var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
                for (int frame = 0; frame < 240 && !story.Dialogue.IsPlaying; frame++) yield return null;
                if (story.Dialogue.IsPlaying) flow.Input.Pop();
                yield return new WaitForSecondsRealtime(.6f);
                var clock = Object.FindAnyObjectByType<TownClockLandmark>();
                Assert.That(clock, Is.Not.Null, "正式小镇缺少巨钟实例");
                Assert.That((clock.transform.position - new Vector3(34f, .06f, 22f)).magnitude, Is.LessThan(.02f));
                Assert.That(clock.EscapementWheel, Is.Not.Null);
                Assert.That(clock.StrikeFly, Is.Not.Null);
                var paint = clock.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(item => item.name.EndsWith("_Paint"));
                Assert.That(paint, Is.Not.Null);
                Assert.That(paint.sharedMaterial.name, Is.EqualTo("ClockPaintRust"), "正式图仍用旧漆面");
                var player = flow.Player;
                player.enabled = false;
                player.View.enabled = true;
                player.transform.SetPositionAndRotation(new Vector3(34f, .06f, 30f), Quaternion.Euler(0, 180f, 0));
                yield return null;
                string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/TownClockV2",
                    System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(evidence);
                Capture(player.View, evidence, "06-formal-layoutb.png", new Vector3(34f, 4.9f, 22f));
                player.transform.SetPositionAndRotation(new Vector3(34f, .06f, 14f), Quaternion.identity);
                yield return null;
                Capture(player.View, evidence, "06b-formal-south.png", new Vector3(34f, 4.9f, 22f));
                player.transform.SetPositionAndRotation(new Vector3(42f, .06f, 22f), Quaternion.Euler(0, -90f, 0));
                yield return null;
                Capture(player.View, evidence, "06c-formal-east.png", new Vector3(34f, 4.9f, 22f));
                player.transform.SetPositionAndRotation(new Vector3(26f, .06f, 22f), Quaternion.Euler(0, 90f, 0));
                yield return null;
                Capture(player.View, evidence, "06d-formal-west.png", new Vector3(34f, 4.9f, 22f));
                player.transform.SetPositionAndRotation(new Vector3(34.96f, .06f, 19.95f), Quaternion.Euler(0, 0, 0));
                yield return null;
                Capture(player.View, evidence, "07-formal-movement.png", new Vector3(34.05f, 2.35f, 21.45f));
                Debug.Log("[TownClockV2] formal town evidence: " + evidence);
            }
            finally
            {
                AlphaProgressFile.Delete();
                AlphaProgressFile.Path = previousSave;
                AlphaPuzzleRuntime.ResetSession();
            }
        }

        [UnityTest]
        public IEnumerator V2TriangleBudgetIsRecorded()
        {
            const string scene = "Assets/MVD/Scenes/Examples/TownClockSquare.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var clock = Object.FindAnyObjectByType<TownClockLandmark>();
            var renderers = clock.GetComponentsInChildren<MeshRenderer>(true);
            int clockTriangles = renderers.Sum(renderer =>
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                return mesh ? mesh.triangles.Length / 3 : 0;
            });
            Debug.Log($"[TownClockV2] BUDGET clock_triangles={clockTriangles} clock_renderers={renderers.Length} " +
                      $"scene_triangles={UnityStats.triangles} gfx={SystemInfo.graphicsDeviceName}");
            Assert.That(clockTriangles, Is.InRange(150000, 300000));
        }

        static IEnumerator WaitUntil(System.Func<bool> ready)
        {
            float until = Time.realtimeSinceStartup + 4.3f;
            while (!ready() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(ready(), Is.True, "等待巨钟 V2 运动超时");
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
