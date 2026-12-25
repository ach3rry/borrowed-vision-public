using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Group9.MVD;
using Group9.MVD.ProceduralFire;

namespace Group9.MVD.Tests
{
    /// <summary>#11 视觉证据：α0.1 主线三处代表机位的真实玩家相机截图。
    /// 只输出少量精选 JPG 到 Deliverables/Media，不提交海量 QA 图。</summary>
    public sealed class AlphaMainlineCaptureTests
    {
        const string SceneName = "Town";
        const string Folder = "AlphaMainline";
        string previousSavePath;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            string scratch = Path.Combine(Application.dataPath, "../Logs/Alpha98");
            Directory.CreateDirectory(scratch);
            AlphaProgressFile.Path = Path.Combine(scratch, "capture-" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
        }

        [TearDown]
        public void RestoreSavePath()
        {
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest]
        public IEnumerator SelectedResidenceOpensToFlatStreet()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            Assert.IsNotNull(home);
            Assert.AreEqual(home.Spawn.position, flow.Game.RespawnPoint);
            Assert.AreEqual(home.Spawn.position, Object.FindAnyObjectByType<AlphaStoryDirector>().SpawnPoint.position);
            Vector3 besideBed = home.Spawn.position - home.BedView.position;
            besideBed.y = 0f;
            Assert.Less(besideBed.magnitude, .35f, "开局应在床侧通道。");
            Assert.Greater(Vector3.Distance(home.Spawn.position, home.Entry.position), 3f);
            Assert.AreEqual(4, home.Clues.Length);
            Assert.IsNotNull(home.GetComponentInChildren<HearthCombustionController>());
            foreach (var item in home.GetComponentsInChildren<Transform>(true))
                Assert.That(item.name, Is.Not.EqualTo("Door plates").And.Not.EqualTo("Door number").And.Not.EqualTo("Trade plate lettering"));
            foreach (var renderer in home.GetComponentsInChildren<MeshRenderer>())
                foreach (var material in renderer.sharedMaterials)
                    Assert.IsTrue(material && material.shader && material.shader.isSupported &&
                        material.shader.name != "Hidden/InternalErrorShader", renderer.name);

            var player = flow.Player;
            var camera = player.View;
            string folder = Path.Combine(Application.dataPath, "../Logs/OfficialResidence");
            Directory.CreateDirectory(folder);
            var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int frame = 0; frame < 240 && !story.Dialogue.IsPlaying; frame++) yield return null;
            Assert.IsTrue(story.Dialogue.IsPlaying, "第一天应在住宅里开始旁白。");
            flow.Input.Pop();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
            Assert.Less(Vector3.Distance(player.transform.position, home.Spawn.position), .25f, "开场结束后玩家应在床边。");
            Vector3 viewDirection = home.transform.InverseTransformDirection(camera.transform.forward);
            Assert.Greater(viewDirection.x, .5f, "开局应面向卧室门所在的东侧。");
            Assert.Greater(viewDirection.z, .35f, "开局应往外看，朝向工作间。");
            Vector3 feet = player.transform.position;
            foreach (var collider in Physics.OverlapCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.38f,
                         .22f, ~0, QueryTriggerInteraction.Ignore))
                Assert.IsTrue(collider.transform.IsChildOf(player.transform), "床边出生与物体相撞：" + collider);
            Capture(camera, Path.Combine(folder, "01-spawn.jpg"));

            Assert.IsTrue(home.FrontDoor.SetOpen(true));
            yield return new WaitForSeconds(.75f);
            Physics.SyncTransforms();
            Vector3 inside = home.Entry.position;
            Vector3 outside = inside + Vector3.forward * 3.4f;
            Assert.IsTrue(Physics.Raycast(outside + Vector3.up, Vector3.down, out RaycastHit street, 1.6f,
                ~0, QueryTriggerInteraction.Ignore));
            Assert.Less(Mathf.Abs(street.point.y - inside.y), .25f, "住宅门槛应接近平街高度。");
            var hits = Physics.CapsuleCastAll(inside + Vector3.up * .38f, inside + Vector3.up * 1.32f,
                .23f, Vector3.forward, 3.4f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                Assert.IsTrue(hit.collider.transform.IsChildOf(player.transform), "从门内到街面被挡住：" + hit.collider);
            Place(player, street.point + Vector3.up * .02f, inside);
            yield return null;
            camera.transform.LookAt(home.Entry.position + Vector3.up * 1.9f);
            Capture(camera, Path.Combine(folder, "02-street-entry.jpg"));

            var seat = System.Array.Find(home.GetComponentsInChildren<LabHearthSeat>(), item => !item.NearFire);
            seat.Interact();
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreSame(seat, flow.Input.TopOwnerObject);
            Assert.Less(Vector3.Distance(camera.transform.position, seat.Eye.position), .06f);
            Capture(camera, Path.Combine(folder, "03-hearth.jpg"));
            Assert.IsTrue(seat.CanInspectFire, "坐下看向壁炉时应当可以凑近观察。");
            seat.FireView.Interact();
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreSame(seat.FireView, flow.Input.TopOwnerObject);
            Assert.Less(Vector3.Distance(camera.transform.position, seat.FireView.Eye.position), .06f);
            Capture(camera, Path.Combine(folder, "04-hearth-close.jpg"));
            Vector3 straightOn = camera.transform.position;
            camera.transform.position += camera.transform.right * .29f;
            camera.transform.LookAt(straightOn + seat.FireView.Eye.forward * .74f);
            Capture(camera, Path.Combine(folder, "07-hearth-side.jpg"));
            flow.Input.Pop();
            Assert.AreSame(seat, flow.Input.TopOwnerObject);
            flow.Input.Pop();
        }

        [UnityTest]
        public IEnumerator ResidenceHearthRendersAndClears()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var fire = home.GetComponentsInChildren<ProceduralFireController>()
                .Single(item => item.Profile.Field == FireField.FuelBed);
            Assert.That(fire && fire.StartLit && fire.Burning, Is.True);
            Assert.That(fire.Volume.enabled && fire.Volume.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(fire.Volume.sharedMaterial.shader.name, Is.EqualTo("MVD/Procedural Fire/Volume"));
            Assert.That(fire.FuelAnchors, Has.Length.EqualTo(3));
            Assert.That(fire.Crackle.spatialBlend, Is.GreaterThan(.5f));
            Assert.That(home.GetComponentInChildren<HearthCombustionController>().enabled, Is.False);
            var camera = flow.Player.View;
            yield return AlphaContentTests.FinishNarrative(flow);
            var near = System.Array.Find(home.GetComponentsInChildren<LabHearthSeat>(), item => item.NearFire);
            near.Interact();
            yield return new WaitForSecondsRealtime(.60f);
            Assert.That(flow.Input.TopOwnerObject, Is.SameAs(near));
            string folder = Path.Combine(Application.dataPath, "../Logs/ProceduralFire");
            Directory.CreateDirectory(folder);
            Capture(camera, Path.Combine(folder, "residence-hearth-front.jpg"));
            camera.transform.position += camera.transform.right * .24f;
            camera.transform.LookAt(fire.Volume.bounds.center);
            Capture(camera, Path.Combine(folder, "residence-hearth-angle.jpg"));
            fire.SetBurning(false, false);
            yield return null;
            Assert.That(fire.FlameHeat, Is.Zero);
            Assert.That(fire.FuelHeat, Is.Zero);
            Assert.That(fire.Volume.enabled || fire.Glow.enabled || fire.Crackle.isPlaying, Is.False);
            Assert.That(fire.FuelParticles, Is.Not.Empty);
            Assert.That(fire.FuelParticles.All(system => !system.isEmitting && system.particleCount == 0), Is.True);
            Capture(camera, Path.Combine(folder, "residence-hearth-cold.jpg"));
            flow.Input.Pop();

            var lamps = home.GetComponentsInChildren<LabLamp>().Where(lamp => lamp.Fire).ToArray();
            Assert.That(lamps, Has.Length.EqualTo(2));
            foreach (var lamp in lamps)
            {
                Assert.That(lamp.Fire.Profile.Field, Is.EqualTo(FireField.Wick));
                Assert.That(lamp.Fire.SmokeVolume, Is.Null);
                lamp.Restore(false);
                Assert.That(lamp.Fire.FlameHeat, Is.Zero);
                lamp.Restore(true);
                Assert.That(lamp.Fire.Volume.enabled, Is.True);
            }
        }

        [UnityTest]
        public IEnumerator ChurchCandlesAreLitAtTheirWicksInTheOfficialTown()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaContentTests.FinishNarrative(flow);
            var church = GameObject.Find("Alpha_ChurchNave");
            Assert.That(church, Is.Not.Null);
            var candles = church.GetComponentsInChildren<ProceduralFireController>()
                .Where(fire => fire.Profile.Field == FireField.Wick && fire.name.StartsWith("Church candle fire ")).ToArray();
            Assert.That(candles, Has.Length.EqualTo(4));
            var votives = church.GetComponentsInChildren<ProceduralFireController>()
                .Where(fire => fire.name == "Inner votive fire").ToArray();
            Assert.That(votives, Has.Length.EqualTo(8));
            Assert.That(votives.Select(fire => fire.Seed).Distinct().Count(), Is.EqualTo(8));
            Assert.That(candles.Select(fire => fire.Seed).Distinct().Count(), Is.EqualTo(4));
            var camera = flow.Player.View;
            string folder = Path.Combine(Application.dataPath, "../Logs/ProceduralFire");
            Directory.CreateDirectory(folder);
            foreach (var candle in candles)
            {
                Assert.That(candle.Volume.enabled && candle.Burning, Is.True);
                Assert.That(candle.SmokeVolume || candle.Sparks || candle.Crackle, Is.False);
                var wick = candle.transform.Find("Wick").GetComponent<Renderer>();
                Assert.That(candle.Volume.bounds.min.y, Is.EqualTo(wick.bounds.max.y).Within(.003f));
            }
            var first = candles[0];
            var observer = new GameObject("Church candle evidence").AddComponent<Camera>();
            observer.CopyFrom(camera);
            observer.enabled = false;
            observer.nearClipPlane = .03f;
            var point = first.Volume.bounds.center;
            var eye = point - church.transform.forward * .46f + church.transform.right * .26f + Vector3.up * .12f;
            observer.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(point - eye));
            yield return null;
            Capture(observer, Path.Combine(folder, "church-candle.jpg"));
            Object.Destroy(observer.gameObject);
        }

        [UnityTest]
        public IEnumerator TavernTapFillsDrainsAndRestoresTheServingCup()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaContentTests.FinishNarrative(flow);
            var station = Object.FindAnyObjectByType<TavernPourStation>();
            Assert.That(station, Is.Not.Null);
            var counterSide = station.transform.forward;
            Use(station.GetComponent<Collider>(), counterSide);
            yield return new WaitForSecondsRealtime(.8f);

            var state = AlphaPuzzleRuntime.Current.TavernService;
            Assert.That(station.IsPouring && station.Stream.enabled && station.Liquid.gameObject.activeSelf, Is.True);
            Assert.That(state.GlassMl, Is.InRange(5f, 120f));
            Assert.That(flow.Save(), Is.True);

            string directory = Path.Combine(Application.dataPath, "../Logs/TavernService");
            Directory.CreateDirectory(directory);
            var camera = flow.Player.View;
            var originalEye = camera.transform.position;
            var originalLook = camera.transform.rotation;
            var eye = station.Spout.position - counterSide * .46f + station.transform.right * .20f + Vector3.up * .26f;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(station.Spout.position - Vector3.up * .065f - eye));
            Capture(camera, Path.Combine(directory, "pouring.jpg"));
            camera.transform.SetPositionAndRotation(originalEye, originalLook);

            yield return new WaitForSecondsRealtime(4f);
            Assert.That(state.GlassFull, Is.True);
            Assert.That(station.IsPouring || station.Stream.enabled, Is.False);
            Assert.That(state.KegMl + state.GlassMl + state.DrainedMl, Is.EqualTo(TavernServiceState.KegCapacity).Within(.01f));

            Use(station.CupTarget, counterSide);
            Assert.That(station.DrainTarget.enabled, Is.True);
            Use(station.DrainTarget, Vector3.left);
            Assert.That(state.DrainedMl, Is.EqualTo(TavernServiceState.GlassCapacity).Within(.01f));
            Assert.That(state.GlassMl, Is.Zero);
            Assert.That(station.Liquid.gameObject.activeSelf, Is.False);

            var saved = AlphaProgressFile.Load();
            Assert.That(saved.TavernService.GlassMl, Is.InRange(5f, 120f));
            AlphaPuzzleRuntime.ReplaceState(saved);
            yield return null;
            Assert.That(station.Liquid.gameObject.activeSelf, Is.True);
            Assert.That(station.Stream.enabled || station.PourAudio.isPlaying || station.DrainAudio.isPlaying, Is.False);
            Assert.That(Vector3.Distance(station.Cup.position, station.CupRest.position), Is.LessThan(.001f));

            Use(station.GetComponent<Collider>(), counterSide);
            flow.Game.SetMode(GameplayMode.Pause);
            yield return null;
            Assert.That(station.IsPouring || station.Stream.enabled || station.PourAudio.isPlaying, Is.False);

            void Use(Collider collider, Vector3 approach)
            {
                var target = collider.bounds.center;
                var feet = target + approach * .90f;
                feet.y = -2.7f;
                var horizontal = target - feet;
                flow.Player.Place(feet, Mathf.Atan2(horizontal.x, horizontal.z) * Mathf.Rad2Deg);
                var sight = target - flow.Player.View.transform.position;
                flow.Player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
                Physics.SyncTransforms();
                var interactor = flow.Player.GetComponent<PlayerInteractor>();
                Assert.That(interactor.Scan() ? interactor.Target : null, Is.SameAs(collider.GetComponent<IInteractable>()), collider.name);
                Assert.That(interactor.TryInteract(), Is.True, collider.name);
            }
        }

        [UnityTest]
        public IEnumerator CaptureResidenceLightingAtFixedViews()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int frame = 0; frame < 240 && !story.Dialogue.IsPlaying; frame++) yield return null;
            Assert.IsTrue(story.Dialogue.IsPlaying);
            flow.Input.Pop();
            yield return new WaitForSecondsRealtime(.55f);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);

            var args = System.Environment.GetCommandLineArgs();
            int round = System.Array.IndexOf(args, "-residenceLightingRound");
            if (round < 0 || round + 1 >= args.Length) Assert.Ignore("请指定住宅灯光截图轮次。");
            string label = args[round + 1];
            Assert.That(label, Does.Match("^[a-z0-9-]+$"));
            string folder = Path.Combine(Application.dataPath, "../Logs/ResidenceLighting", label);
            Directory.CreateDirectory(folder);

            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var view = flow.Player.View;
            flow.Player.enabled = false;
            foreach (var shot in new[] {
                ("01-workbench", home.WorkbenchView), ("02-phone", home.DeskView),
                ("03-bedroom", home.BedView), ("04-window", home.WindowView) })
            {
                Assert.IsNotNull(shot.Item2, shot.Item1);
                view.transform.SetPositionAndRotation(shot.Item2.position, shot.Item2.rotation);
                yield return null;
                Capture(view, Path.Combine(folder, shot.Item1 + ".jpg"));
            }
            flow.Player.enabled = true;
        }

        [UnityTest]
        public IEnumerator ChurchApproachIsFlatAndClear()
        {
            var layout = GameObject.Find("ArtOverrides/LayoutB").transform;
            Assert.IsFalse(layout.Find("Ground_Upper").gameObject.activeSelf);
            for (float z = 28f; z <= 34f; z += .5f)
            {
                Assert.IsTrue(Physics.Raycast(new Vector3(34f, .7f, z), Vector3.down,
                    out RaycastHit floor, .9f, ~0, QueryTriggerInteraction.Ignore), $"教堂前地面断开于 z={z}");
                Assert.That(floor.point.y, Is.InRange(-.01f, .12f), $"教堂前地面不平于 z={z}");
            }

            foreach (var name in new[] { "Berm_N", "Berm_N_East" })
            {
                var wall = layout.Find(name).GetComponent<BoxCollider>().bounds;
                Assert.IsFalse(wall.Intersects(new Bounds(new Vector3(34f, 1f, 50f), new Vector3(14f, 2f, 10f))), name);
            }
            var skyline = GameObject.Find("AlphaArtUpgrade/Town_P0_Overhaul/Skyline_N_3").GetComponent<Renderer>();
            Assert.GreaterOrEqual(skyline.bounds.min.z, 60f);

            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int frame = 0; frame < 240 && !story.Dialogue.IsPlaying; frame++) yield return null;
            Assert.IsTrue(story.Dialogue.IsPlaying);
            flow.Input.Pop();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
            var camera = flow.Player.View;
            string folder = Path.Combine(Application.dataPath, "../Logs/OfficialResidence");
            Directory.CreateDirectory(folder);
            Place(flow.Player, new Vector3(29.1f, .08f, 23f), new Vector3(34f, 3.6f, 31f));
            yield return null;
            camera.transform.LookAt(new Vector3(34f, 3.6f, 31f));
            Capture(camera, Path.Combine(folder, "05-church-approach.jpg"));
            Place(flow.Player, new Vector3(34f, .10f, 35.8f), new Vector3(34f, 2f, 54f));
            yield return null;
            camera.transform.LookAt(new Vector3(34f, 2.9f, 54f));
            Capture(camera, Path.Combine(folder, "06-church-interior.jpg"));
        }

        [UnityTest]
        public IEnumerator CaptureSpawnClockAndTavern()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            var player = flow.Player;
            var cam = player.View;

            var dir = Path.Combine(Application.dataPath, "../Deliverables/Media", Folder, "76656cc");
            Directory.CreateDirectory(dir);

            // 1) 出生：真实开局机位，不强制 LookAt。
            yield return null;
            Capture(cam, Path.Combine(dir, "01-spawn.jpg"));

            // 2) 广场钟面板：站到面板前 1.6m 面对它。
            Place(player, flow.ClockPanel.transform.position + new Vector3(0, -1.5f, -1.6f), flow.ClockPanel.transform.position);
            yield return null;
            Capture(cam, Path.Combine(dir, "02-clock-panel.jpg"));

            // 3) 酒馆钢琴：吧间地面 y=-2.7，琴前 1.8m 站立机位。
            var pianoAt = flow.PianoPractice.transform.position;
            Place(player, new Vector3(pianoAt.x, -2.7f + .1f, pianoAt.z + 1.8f), pianoAt + Vector3.up * .9f);
            yield return null;
            Capture(cam, Path.Combine(dir, "03-tavern-piano.jpg"));

            Debug.Log("[AlphaMainlineCapture] 3 张代表机位已写入 " + dir);
        }

        [UnityTest]
        public IEnumerator CaptureAlpha98AtFixedPlayerPoses()
        {
            var args = System.Environment.GetCommandLineArgs();
            int roundArg = System.Array.IndexOf(args, "-alpha98Round");
            if (roundArg < 0 || roundArg + 1 >= args.Length) Assert.Ignore("指定 -alpha98Round 以保存本轮玩家画面。");
            string round = args[roundArg + 1];
            Assert.That(round, Does.Match("^[a-z0-9-]+$"));
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            var dir = Path.Combine(Application.dataPath, "../Logs/Alpha98", round);
            Directory.CreateDirectory(dir);
            flow.Game.SetMode(GameplayMode.Explore);
            var player = flow.Player;
            var camera = player.View;
            var newspaper = flow.Content.Find(station => station.Id == "sudoku.tavern").Panel.transform;
            var toolbox = flow.PhoneClues[2].transform.position;
            var workshopFeet = Vector3.Lerp(flow.Game.RespawnPoint, new Vector3(toolbox.x, flow.Game.RespawnPoint.y, toolbox.z), .64f);
            var anthony = flow.transform.Find("AlphaContentRoot/Alpha_AnthonyHouse");
            var church = flow.transform.Find("AlphaContentRoot/Alpha_ChurchNave");
            var sites = new (string filename, Vector3 feet, Vector3 look)[]
            {
                ("E02-street", new Vector3(-10f, .06f, -4.4f), new Vector3(14f, 3f, -1.3f)),
                ("E03-clock", new Vector3(29f, 4.32f, 15.9f), new Vector3(34f, 8.8f, 22f)),
                ("E04-panel", new Vector3(35f, 4.32f, 19.4f), flow.ClockPanel.Face.position),
                ("E12-toolbox", workshopFeet, toolbox + Vector3.up * .11f),
                ("E17-living", anthony.TransformPoint(new Vector3(-1.15f, .06f, 1.43f)), anthony.TransformPoint(new Vector3(-2.80f, .90f, 1.35f))),
                ("E21-bed", anthony.TransformPoint(new Vector3(.88f, .06f, 2.11f)), anthony.TransformPoint(new Vector3(2.55f, .77f, 1.12f))),
                ("E28-newspaper", newspaper.position + new Vector3(0f, -1.12f, -.85f), newspaper.position),
                ("E40-church-lintel", church.TransformPoint(new Vector3(0f, .06f, 7.4f)), church.TransformPoint(new Vector3(0f, 3.38f, 9.44f)))
            };
            foreach (var site in sites)
            {
                Vector3 flat = site.look - site.feet;
                player.Place(site.feet, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
                yield return null;
                camera.transform.LookAt(site.look);
                Capture(camera, Path.Combine(dir, site.filename + ".jpg"));
            }
        }

        [UnityTest]
        public IEnumerator CaptureAlpha98GameViewWithPuzzleHud()
        {
            if (Application.isBatchMode) Assert.Ignore("Game View 截图需要窗口模式。");
#if UNITY_EDITOR
            var gameViewType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
            Assert.IsNotNull(gameViewType, "Unity Editor 缺少 Game View。");
            UnityEditor.EditorWindow.GetWindow(gameViewType).Focus();
#endif
            yield return new WaitForSecondsRealtime(.5f);
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            flow.Game.SetMode(GameplayMode.Explore);
            flow.Player.Place(new Vector3(35f, 4.32f, 19.4f), 0f);
            yield return null;
            flow.Player.View.transform.LookAt(flow.ClockPanel.Face.position);
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            Assert.IsTrue(interactor.Scan());
            Assert.AreSame(flow.ClockPanel, interactor.Target);
            Assert.IsTrue(interactor.TryInteract());
            yield return new WaitForSecondsRealtime(.5f);
            Assert.IsTrue(flow.ClockPanel.IsOpen);
            Assert.AreEqual(GameplayMode.Inspect, flow.Game.Mode);
            yield return new WaitForEndOfFrame();
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            int pixelsWithColor = System.Array.FindAll(frame.GetPixels32(),
                pixel => pixel.g > pixel.r + 12 && pixel.g > pixel.b + 12).Length;
            Assert.That(pixelsWithColor, Is.GreaterThan(frame.width * frame.height / 40), "Game View 应显示绿色维修题面");
            var directory = Path.Combine(Application.dataPath, "../Logs/Alpha98/game-view");
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, "E04-game-view.jpg"), frame.EncodeToJPG(92));
            Object.Destroy(frame);
        }

        static void Place(FirstPersonController player, Vector3 position, Vector3 lookAt)
        {
            player.Body.enabled = false;
            player.transform.position = position;
            player.transform.LookAt(new Vector3(lookAt.x, position.y, lookAt.z));
            player.Body.enabled = true;
            Physics.SyncTransforms();
        }

        static void Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1280, 720, 24);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            camera.targetTexture = target;
            camera.Render();
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            camera.targetTexture = null;
            RenderTexture.active = before;
            File.WriteAllBytes(path, image.EncodeToJPG(82));
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
    }
}
