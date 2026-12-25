using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    public sealed class LayoutBLoopTests
    {
        [UnityTest]
        public IEnumerator CoreLoopWalksThroughAllLandmarks()
        {
            string previousSave = AlphaProgressFile.Path;
            var evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/LayoutB",
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(evidence);
            AlphaProgressFile.Path = Path.Combine(evidence, "route-save.json");
            AlphaPuzzleRuntime.ResetSession();
            try
            {
                yield return SceneManager.LoadSceneAsync("Town");
                yield return null;
                var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
                Assert.That(flow, Is.Not.Null);
                yield return AlphaContentTests.FinishNarrative(flow);
                var player = flow.Player;
                var home = GameObject.Find("Alpha_RepairmanHouse").GetComponent<RepairmanResidence>();
                Assert.That(Vector3.Distance(player.transform.position, home.Spawn.position), Is.LessThan(.15f),
                    "真实的新档出生点应在维修师床边");

                var footsteps = player.GetComponent<SurfaceFootsteps>();
                Assert.That(footsteps, Is.Not.Null);
                var speaker = player.GetComponent<AudioSource>();
                Assert.That(speaker.outputAudioMixerGroup.name, Is.EqualTo("Interaction"));
                var floors = new HashSet<string>();
                int played = 0;
                var heardWoodAtHome = false;
                footsteps.StepPlayed += (floor, clip) =>
                {
                    floors.Add(floor.name);
                    if (floor.transform.IsChildOf(home.transform) && clip.name.StartsWith("WoodStep")) heardWoodAtHome = true;
                    played++;
                };
                player.enabled = false;

                yield return LeaveBedroom(player, home);

                yield return WalkToTavern(flow, home);
                Assert.That(player.transform.position.y, Is.LessThan(-1.9f), "应下到酒馆门前平台");
                yield return WalkStreet(player, flow.Landmark.PlayerStand.position);
                Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.22f), "正式入口到广场按平面路线连接");
                yield return Walk(player, (29f, 19.4f), (29f, 25.4f), (34f, 26.6f), (34f, 33.2f));
                Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.22f), "应从平面广场走到教堂外");
                var entry = home.Entry.position;
                yield return WalkStreet(player, entry + Vector3.forward * 2);
                yield return Walk(player, (entry.x,entry.z-.18f));
                Assert.That(Vector3.Distance(player.transform.position, home.FrontDoor.transform.position), Is.LessThan(1.5f), "回路应接回住宅");
                Assert.That(heardWoodAtHome, Is.True, "住所内实际行走应播放木板脚步。");
                Assert.That(floors, Does.Contain("Clock square paving"));
                int atStop = played;
                yield return new WaitForSecondsRealtime(.26f);
                Assert.That(played, Is.EqualTo(atStop), "静止时不重复发脚步声");
                yield return Walk(player, (entry.x,entry.z-1.68f));
                Assert.That(played, Is.GreaterThan(atStop));
                flow.Game.SetMode(GameplayMode.Pause);
                yield return null;
                Assert.That(speaker.isPlaying, Is.False);
                File.WriteAllLines(Path.Combine(evidence, "FootstepSurfaces.txt"), floors);
            }
            finally
            {
                AlphaProgressFile.Delete();
                AlphaProgressFile.Path = previousSave;
                AlphaPuzzleRuntime.ResetSession();
            }
        }

        internal static IEnumerator LeaveBedroom(FirstPersonController player, RepairmanResidence home)
        {
            var interactor = player.GetComponent<PlayerInteractor>();
            var bedroomDoor = Array.Find(home.GetComponentsInChildren<HouseDoor>(), door => door != home.FrontDoor);
            Assert.That(bedroomDoor, Is.Not.Null);
            var bedroomOpening = bedroomDoor.GetComponent<BoxCollider>().bounds.center;
            var entry = home.Entry.position;
            yield return Walk(player, (bedroomOpening.x, entry.z-5.95f), (bedroomOpening.x, bedroomOpening.z - .65f));
            yield return OpenDoor(player, interactor, bedroomDoor);
            yield return Walk(player, (bedroomOpening.x, entry.z-3.9f), (entry.x, entry.z-3.5f), (entry.x, entry.z-.18f));
            yield return OpenDoor(player, interactor, home.FrontDoor);
        }

        internal static IEnumerator WalkToTavern(AlphaMainlineFlow flow, RepairmanResidence home)
        {
            var entry = home.Entry.position;
            yield return Walk(flow.Player, (entry.x,entry.z+2f));
            yield return WalkStreet(flow.Player, flow.TavernApproach.TransformPoint(Vector3.up*.5f));
        }

        internal static IEnumerator WalkStreet(FirstPersonController player, Vector3 destination)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            Assert.IsTrue(UnityEngine.AI.NavMesh.CalculatePath(player.transform.position,destination,
                UnityEngine.AI.NavMesh.AllAreas,path), destination.ToString());
            Assert.AreEqual(UnityEngine.AI.NavMeshPathStatus.PathComplete,path.status);
            foreach (var point in path.corners)
                yield return Walk(player, (point.x,point.z));
        }

        static IEnumerator OpenDoor(FirstPersonController player, PlayerInteractor interactor, HouseDoor door)
        {
            Aim(player, door.GetComponentInChildren<BoxCollider>().bounds.center);
            Assert.That(interactor.Scan(), Is.True, $"应能瞄准 {door.name}，实际位置 {player.transform.position:F3}");
            Assert.That(interactor.Target, Is.SameAs(door));
            Assert.That(interactor.TryInteract(), Is.True);
            yield return new WaitForSeconds(.65f);
            Assert.That(door.IsOpen);
        }

        static IEnumerator Walk(FirstPersonController player, params (float X, float Z)[] waypoints)
        {
            foreach (var (x, z) in waypoints)
            {
                var goal = new Vector2(x, z);
                int frame;
                for (frame = 0; frame < 720; frame++)
                {
                    var position = player.transform.position;
                    var delta = goal - new Vector2(position.x, position.z);
                    if (delta.magnitude < .12f) break;
                    var direction = new Vector3(delta.x, 0f, delta.y);
                    player.transform.rotation = Quaternion.LookRotation(direction);
                    player.MoveInput(Vector2.up, 1f / 60f);
                    yield return null;
                }
                Assert.That(frame, Is.LessThan(720), $"未到达 {goal}，实际脚点 {player.transform.position:F3}");
            }
        }

        static void Aim(FirstPersonController player, Vector3 target)
        {
            var direction = target - player.View.transform.position;
            var flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            player.transform.rotation = Quaternion.LookRotation(flat);
            player.RestoreLook(-Mathf.Atan2(direction.y, flat.magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
        }
    }
}
