using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// #64/#71/#90：LayoutB 上 α0.1 主线的真实接线验证——冷启动会话、E 入口链、完成记账与落盘、
    /// 下一次冷启动读档、真实酒馆门、阶段规则不写死。
    /// 物理按键无法在批处理注入：按 E 的作用等价于 PlayerInteractor.TryInteract（E 在 Update 里调的正是它），
    /// ESC 退出等价于协调器 Pop()。存档路径先指到临时目录，测试不读写玩家真实存档。
    /// </summary>
    public sealed class AlphaMainlineTests
    {
        const string SceneName = "Town";
        string previousSavePath;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            var directory = Path.Combine(Application.dataPath, "../Logs/AlphaTour");
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "alpha_test_" + Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest]
        public IEnumerator StreetHouseWallsAreOpaqueAndSolid()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            yield return new WaitForSecondsRealtime(flow.Story.FadeInSeconds * 1.3f + .2f);
            Assert.Less(flow.Story.Dialogue.Hud.Fade, .01f);
            var view = flow.Player.View;
            foreach (var id in new[] { "Edge_W3", "Edge_S5", "Edge_E3" })
            {
                var house = GameObject.Find("AlphaTownEdge/" + id).transform;
                var wall = house.Find("FacadeBacking");
                Assert.That(wall.GetComponent<Renderer>().sharedMaterial.renderQueue, Is.LessThanOrEqualTo(2500), id);
                var collider = wall.GetComponent<Collider>();
                var from = house.position + house.forward * 10 + Vector3.up * 1.6f;
                Assert.IsFalse(collider.isTrigger);
                Assert.IsTrue(collider.Raycast(new Ray(from, -house.forward), out _, 20f), id);
                view.transform.position = from;
                view.transform.LookAt(house.position + Vector3.up * 6.5f);
                RotaryPhonePlayTests.Capture(view, "Town-" + id + ".png", 1280, 720);
            }
        }

        [UnityTest]
        public IEnumerator A_ColdStart_OwnsSession_WithRealTavernDoorAndSinglePiano()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "场景应由 P1AlphaMainline 装配");
            Assert.AreSame(flow, AlphaPuzzleRuntime.Owner, "冷启动必须由地图上的流程组件持有会话，不靠测试手工建会话");
            Assert.IsNotNull(AlphaPuzzleRuntime.Current);
            Assert.IsTrue(AlphaPuzzleRuntime.Current.Validate());

            Assert.IsNotNull(flow.TavernDoor, "正式图必须有真实的酒馆门（PlaceAlpha）");
            Assert.AreEqual(1, Object.FindObjectsByType<TavernDoor>(FindObjectsSortMode.None).Length, "酒馆门应恰好一扇");
            Assert.IsTrue(flow.TavernDoor.Locked, "初始门应是闩着的");
            Assert.IsNotNull(flow.TavernDoor.Game, "门需要 Game 引用才能提示");
            Assert.AreEqual(2, flow.TavernDoor.Hinges.Length, "双扇门各一只铰链");
            var stateDoor = AlphaPuzzleRuntime.Current.GetDoor("door.tavern");
            Assert.IsNotNull(stateDoor, "门的初始状态应进入会话状态");
            Assert.IsTrue(stateDoor.Locked && !stateDoor.Open);

            Assert.AreEqual(1, Object.FindObjectsByType<UprightPiano>(FindObjectsSortMode.None).Length, "酒馆自带琴体，不得重复放琴");
            Assert.IsNotNull(flow.PianoPractice);
            Assert.AreSame(flow.PianoPractice.GetComponent<UprightPiano>(), flow.PianoPractice.Piano);
            Assert.IsNotNull(flow.PianoPractice.BassChallenge);
            Assert.That(flow.PianoPractice.BassChallenge.RoundDuration, Is.EqualTo(30f));
            Assert.That(flow.PianoPractice.BassChallenge.Bass.Length, Is.EqualTo(5));
            Assert.IsNotNull(flow.PianoPractice.View, "演奏驱动需要玩家相机");
            Assert.IsNotNull(flow.PianoUse, "琴体需要 E 入口中继");
            Assert.That(flow.StageRules.Exists(rule => rule.OnSolved == "grid.tavern" && rule.DoorId == "door.tavern" && rule.Unlock));
            yield break;
        }

        [UnityTest]
        public IEnumerator DrawerFixtureCyclesTwentyTimesWithoutDrift()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var slot = Array.Find(home.Fixtures, item => item.Part is ResidenceFixture fixture && fixture.Moving &&
                fixture.LocalOffset.x > .3f);
            var drawer = (ResidenceFixture)slot.Part;
            Vector3 closed = drawer.Moving.localPosition;
            for (int i = 0; i < 20; i++)
            {
                drawer.Interact();
                yield return new WaitForSecondsRealtime(.12f);
            }
            Assert.IsFalse(drawer.Open, "偶数次切换后应回到关闭");
            drawer.Interact();
            yield return new WaitForSecondsRealtime(.45f);
            Assert.IsTrue(drawer.Open);
            Vector3 open = drawer.Moving.localPosition;
            Assert.That(Vector3.Distance(open, closed), Is.GreaterThan(.2f), "抽屉应真的拉出");
            drawer.Interact();
            yield return new WaitForSecondsRealtime(.45f);
            Assert.IsFalse(drawer.Open);
            Assert.That(Vector3.Distance(drawer.Moving.localPosition, closed), Is.LessThan(.001f), "20 次开关后不应漂移");
        }

        [UnityTest]
        public IEnumerator ResidenceFixturesKeepTheirStateAndStopForPlayer()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            Assert.AreEqual(16, home.Fixtures.Length);
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var slot in home.Fixtures) Assert.IsTrue(ids.Add(slot.Id), slot.Id);

            var lightSlot = Array.Find(home.Fixtures, slot => slot.Part is ResidenceFixture fixture && fixture.Lamp);
            var light = (ResidenceFixture)lightSlot.Part;
            bool defaultLight = light.Open;
            light.Interact();
            Assert.AreNotEqual(defaultLight, light.Open);
            Assert.IsTrue(AlphaProgressFile.Load().HasEvent(lightSlot.Id));
            Assert.IsNotNull(light.GetComponent<AudioSource>()?.outputAudioMixerGroup);

            var curtainSlot = Array.Find(home.Fixtures, slot => slot.Part is LabCurtain);
            var curtain = (LabCurtain)curtainSlot.Part;
            bool defaultCurtain = curtain.Closed;
            curtain.Interact();
            Assert.IsTrue(AlphaProgressFile.Load().HasEvent(curtainSlot.Id));

            var drawerSlot = Array.Find(home.Fixtures, slot => slot.Part is ResidenceFixture fixture && fixture.Moving &&
                fixture.LocalOffset.x > .3f);
            var drawer = (ResidenceFixture)drawerSlot.Part;
            var movingCollider = drawer.Moving.GetComponentInChildren<Collider>();
            Assert.IsNotNull(movingCollider);
            Vector3 travel = drawer.Moving.parent.TransformVector(drawer.LocalOffset);
            var bodyAt = movingCollider.bounds.center + travel;
            bodyAt.y = home.Entry.position.y;
            flow.Player.enabled = false;
            flow.Player.Place(bodyAt, 0f);
            Physics.SyncTransforms();
            drawer.Interact();
            Assert.IsFalse(drawer.Open, "抽屉不能伸进玩家身体。");
            flow.Player.Place(home.Spawn.position, 0f);
            drawer.Interact();
            Assert.IsTrue(drawer.Open);
            yield return new WaitForSecondsRealtime(.42f);

            var wardrobeSlot = Array.Find(home.Fixtures, slot => slot.Part is ResidenceFixture fixture && fixture.Yaw > 70f);
            var wardrobe = (ResidenceFixture)wardrobeSlot.Part;
            var doorCollider = wardrobe.Moving.GetComponentInChildren<Collider>();
            Assert.IsNotNull(doorCollider);
            Vector3 doorLocal = wardrobe.Moving.InverseTransformPoint(doorCollider.bounds.center);
            Vector3 midSwing = wardrobe.Moving.TransformPoint(Quaternion.AngleAxis(wardrobe.Yaw * .5f, Vector3.up) * doorLocal);
            midSwing.y = home.Entry.position.y;
            flow.Player.Place(midSwing, 0f);
            Physics.SyncTransforms();
            wardrobe.Interact();
            Assert.IsFalse(wardrobe.Open, "柜门摆动时不能扫进玩家身体。");
            flow.Player.Place(home.Spawn.position, 0f);
            wardrobe.Interact();
            Assert.IsTrue(wardrobe.Open);

            var windowSlot = Array.Find(home.Fixtures, slot => slot.Part is ResidenceFixture fixture &&
                fixture.LocalOffset.y > .6f);
            var window = (ResidenceFixture)windowSlot.Part;
            window.Interact();
            Assert.IsTrue(window.Open);

            var saved = AlphaProgressFile.Load();
            flow.NewGame();
            yield return null;
            Assert.AreEqual(defaultLight, light.Open);
            Assert.AreEqual(defaultCurtain, curtain.Closed);
            Assert.IsFalse(drawer.Open);
            Assert.IsFalse(wardrobe.Open);
            Assert.IsFalse(window.Open);
            AlphaPuzzleRuntime.ReplaceState(saved);
            yield return null;
            yield return null;
            Assert.AreNotEqual(defaultLight, light.Open);
            Assert.AreNotEqual(defaultCurtain, curtain.Closed);
            Assert.IsTrue(drawer.Open);
            Assert.IsTrue(wardrobe.Open);
            Assert.IsTrue(window.Open);
            flow.Player.enabled = true;
        }

        [UnityTest]
        public IEnumerator ResidenceToolboxOpensSavesAndResets()
        {
            const string id = "doc.toolbox";
            bool coldReload = Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-residenceColdReload");
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            yield return new WaitForSecondsRealtime(.55f);
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var lid = home.GetComponentInChildren<ResidenceToolbox>()
                .GetComponentsInChildren<InteractRelay>(true);
            var lidRelay = Array.Find(lid, part => part.name == "Toolbox lid interaction");
            var pickup = Array.Find(lid, part => part.name == "Toolbox pickup");
            var pickupHit = pickup.GetComponent<BoxCollider>();
            var engraving = Array.Find(lid, part => part.PromptText == "查看窗玻璃");
            Assert.IsNotNull(engraving);
            var glass = Array.Find(home.GetComponentsInChildren<Renderer>(), r => r.name == "WW1_LowerGlass");
            Assert.IsTrue(flow.PhoneClues[2].EngravingAnchor.IsChildOf(glass.transform));
            Assert.AreEqual(.42f, flow.PhoneClues[2].EngravingAnchor.parent.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, .001f);
            var location = flow.PhoneClues[2].EngravingAnchor.position;
            Assert.Less(Vector3.Distance(glass.bounds.ClosestPoint(location), location), .002f);
            Assert.IsFalse(pickupHit.enabled);
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            var view = flow.Player.View;
            flow.Player.enabled = false;

            Aim(lidRelay);
            yield return null;
            Capture("closed");
            Assert.IsTrue(interactor.TryInteract());
            yield return new WaitForSecondsRealtime(.56f);
            Assert.IsTrue(pickupHit.enabled);
            Assert.IsTrue(AlphaProgressFile.Load().HasEvent("residence.toolbox.open"));
            Aim(pickup);
            yield return null;
            Capture("open");
            Assert.IsTrue(interactor.TryInteract());
            Assert.IsFalse(pickup.gameObject.activeInHierarchy);
            Assert.IsTrue(engraving.gameObject.activeInHierarchy);
            Aim(engraving);
            var sash = Array.Find(home.GetComponentsInChildren<ResidenceFixture>(), f => f.Moving && glass.transform.IsChildOf(f.Moving));
            Assert.IsNotNull(sash);
            bool previous = sash.Open;
            var offset = location - glass.bounds.center;
            sash.Restore(!previous);
            Assert.Greater(Vector3.Distance(location, flow.PhoneClues[2].EngravingAnchor.position), .15f);
            Assert.Less(Vector3.Distance(offset, flow.PhoneClues[2].EngravingAnchor.position - glass.bounds.center), .001f);
            Aim(engraving);
            sash.Restore(previous);
            Assert.That(flow.Inventory.OfCategory(ItemCategory.Toolbox).Count, Is.EqualTo(1));
            Assert.That(flow.Inventory.OfCategory(ItemCategory.Toolbox)[0].Pages[0], Does.Not.Contain("天秤"));
            Assert.IsNotNull(flow.Inventory.OfCategory(ItemCategory.Toolbox)[0].PageImages[0]);
            yield return null;
            Capture("receipt");
            flow.ToggleBag();
            Assert.IsTrue(flow.Bag.IsOpen);
            yield return null;
            Capture("inventory");
            var slot = GameObject.Find("Slot 1").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(slot.interactable);
            slot.onClick.Invoke();
            var read = GameObject.Find("Read").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(read.interactable);
            read.onClick.Invoke();
            Assert.That(GameObject.Find("PageBody").GetComponent<UnityEngine.UI.Text>().text, Does.Contain("螺丝刀"));
            yield return null;
            Capture("read");
            flow.Input.Pop();
            Assert.IsTrue(flow.SaveToSlot(1));
            var manual = AlphaProgressFile.LoadSlot(1);
            Assert.IsTrue(manual.HasRead(id));
            Assert.AreEqual(1, manual.Read.FindAll(item => item == id).Count);
            if (coldReload)
            {
                Assert.IsTrue(AlphaProgressFile.Save(manual));
                AlphaPuzzleRuntime.ResetSession();
                yield return SceneManager.LoadSceneAsync(SceneName);
                yield return null;
                flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
                var restoredBox = flow.Phone.GetComponentInParent<ResidenceToolbox>();
                pickup = Array.Find(restoredBox.GetComponentsInChildren<InteractRelay>(true),
                    part => part.name == "Toolbox pickup");
                pickupHit = pickup.GetComponent<BoxCollider>();
                Assert.IsFalse(pickup.gameObject.activeInHierarchy);
                Assert.That(flow.Inventory.OfCategory(ItemCategory.Toolbox).Count, Is.EqualTo(1));
            }
            flow.NewGame();
            yield return null;
            Assert.That(flow.Inventory.OfCategory(ItemCategory.Toolbox), Is.Empty);
            Assert.IsTrue(pickup.gameObject.activeInHierarchy);
            Assert.IsFalse(pickupHit.enabled);
            flow.Player.enabled = true;
            File.Delete(AlphaProgressFile.Path.Replace(".json", ".slot-1.json"));

            void Capture(string shot)
            {
                if (!coldReload) RotaryPhonePlayTests.Capture(view, "Residence-toolbox-" + shot + ".png");
            }

            void Aim(InteractRelay relay)
            {
                Physics.SyncTransforms();
                Vector3 at = relay.GetComponent<BoxCollider>().bounds.center;
                foreach (var side in new[] { home.transform.right, home.transform.forward, -home.transform.forward })
                {
                    Vector3 eye = at + side * .55f + home.transform.up * .45f;
                    view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                    if (interactor.Scan() && ReferenceEquals(interactor.Target, relay)) return;
                }
                Assert.Fail("玩家视线未能进入交互部位：" + relay.name);
            }
        }

        [UnityTest]
        public IEnumerator ResidenceLampChimneySurvivesSwitch()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var lamp = Array.Find(home.GetComponentsInChildren<LabLamp>(), l => l.Light.name=="Desk oil lamp");
            var shell = lamp.Fire.transform.Find("Chimney").GetComponent<MeshRenderer>();
            var view = flow.Player.View;
            var at = lamp.Fire.transform.position;
            flow.Game.SetMode(GameplayMode.Explore);
            foreach(bool lit in new[]{false,true})
            {
                if(lamp.Lit!=lit) lamp.Interact();
                yield return new WaitForSecondsRealtime(.55f);
                Assert.IsTrue(shell.enabled && shell.gameObject.activeInHierarchy);
                Assert.AreEqual(lit,lamp.Light.enabled);
                Assert.AreEqual(lit,lamp.Fire.Volume.enabled);
                view.transform.position = at + home.transform.TransformVector(-.32f,.09f,-.43f);
                view.transform.LookAt(at-Vector3.up*.044f);
                RotaryPhonePlayTests.Capture(view,lit?"Oil-on.png":"Oil-off.png");
            }
            var panes = Array.FindAll(home.GetComponentsInChildren<MeshRenderer>(),
                r=>r.name=="WS1_UpperGlass" || r.name=="WS1_LowerGlass");
            Assert.AreEqual(2,panes.Length);
            Assert.AreEqual("MVD/Residence Glass",panes[0].sharedMaterial.shader.name);
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var activeProbes=Array.FindAll(probes,p=>p.enabled && p.bounds.Contains(panes[1].bounds.center));
            Debug.Log("Window reflection probes "+activeProbes.Length);
            view.transform.position = home.transform.TransformPoint(4.82f,1.49f,6.97f);
            view.transform.LookAt(home.transform.TransformPoint(5.04f,1.18f,7.97f));
            RotaryPhonePlayTests.Capture(view,"Window-lit.png");
            lamp.Light.enabled=false;
            RotaryPhonePlayTests.Capture(view,"Window-no-direct.png");
            lamp.Light.enabled=true;
            foreach(var probe in activeProbes) probe.enabled=false;
            RotaryPhonePlayTests.Capture(view,"Window-no-probes.png");
            foreach(var probe in activeProbes) probe.enabled=true;
            foreach(var pane in panes) pane.enabled=false;
            RotaryPhonePlayTests.Capture(view,"Window-open-glazing.png");
            foreach(var pane in panes) pane.enabled=true;
        }

        [UnityTest]
        public IEnumerator ResidenceDirectoryAndFourEtchingsUseThePlacedProps()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var directory = flow.PhoneClues[3];
            Assert.That(directory.ResidenceDirectory, Is.True);
            Assert.That(directory.ExtraClue, Is.Not.Null);
            flow.Game.SetMode(GameplayMode.Explore);
            yield return new WaitForSecondsRealtime(.5f);
            var phone = flow.Phone.transform;
            var cable = phone.GetComponentInChildren<LineRenderer>();
            Assert.That(Vector3.Distance(cable.GetPosition(cable.positionCount - 1),
                phone.Find("WallLineEnd").position), Is.LessThan(.001f));
            var cover = System.Array.Find(directory.GetComponentsInChildren<MeshRenderer>(true),
                part => part.name == "GEO-DirectoryCoverLabel");
            Assert.IsFalse(cover.enabled);
            var deskFocus = Vector3.Lerp(phone.position, directory.transform.position, .5f);
            flow.Player.View.transform.SetPositionAndRotation(deskFocus + phone.forward * .57f + Vector3.up * .62f,
                Quaternion.LookRotation(-phone.forward * .57f - Vector3.up * .56f));
            RotaryPhonePlayTests.Capture(flow.Player.View, "LayoutB-telephone-desk.png");
            flow.Player.View.transform.position = deskFocus + phone.forward*.78f + Vector3.up*.81f;
            flow.Player.View.transform.LookAt(deskFocus+Vector3.up*.28f);
            RotaryPhonePlayTests.Capture(flow.Player.View,"Town-window.png");
            directory.Interact();
            Assert.That(directory.ExtraClue.Reading, Is.True);
            Assert.That(directory.Reading, Is.False);
            yield return new WaitForSecondsRealtime(.35f);
            directory.ExtraClue.OpenDirectory();
            Assert.That(directory.Reading, Is.True);
            Assert.That(flow.Inventory.OfCategory(ItemCategory.PhoneBook).Count, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(3.8f);
            RotaryPhonePlayTests.Capture(flow.Player.View, "LayoutB-directory.png");
            flow.Input.Pop();
            Assert.That(directory.Reading, Is.False);

            yield return new WaitForSecondsRealtime(.35f);
            var captions = new[] { "查看桌面", "查看墙面", "查看窗玻璃", "查看封面" };
            var clues = new[] { flow.PhoneClues[0], flow.PhoneClues[1], flow.PhoneClues[2], directory.ExtraClue };
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            var residence = flow.Phone.GetComponentInParent<RepairmanResidence>().transform;
            for (int i = 0; i < clues.Length; i++)
            {
                var target = GameObject.Find(captions[i]);
                Assert.That(target, Is.Not.Null, captions[i]);
                Assert.That(target.GetComponent<BoxCollider>().enabled, Is.True);
                Vector3 direction = -target.transform.forward - .18f*target.transform.up;
                Vector3 eye = target.transform.position + direction * .45f + Vector3.up * .10f;
                flow.Player.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target.transform.position - eye));
                Physics.SyncTransforms();
                Assert.That(interactor.Scan(), Is.True, captions[i]);
                Assert.That(interactor.Target.Prompt, Is.EqualTo(captions[i]), captions[i]);
                var view = flow.Player.View;
                var startRotation = view.transform.rotation;
                var startFov = view.fieldOfView;
                Assert.That(interactor.TryInteract(), Is.True, captions[i]);
                Assert.That(clues[i].Reading, Is.True, captions[i]);
                yield return new WaitForSecondsRealtime(.35f);
                Canvas.ForceUpdateCanvases();
                var canvas = GameObject.Find("Read " + captions[i]).transform;
                Assert.IsNull(canvas.Find("Transcription"));
                Assert.IsNull(canvas.Find("Document"));
                var mark = clues[i].EngravingAnchor;
                Assert.IsNotNull(clues[i].InspectionView);
                var mesh=mark.parent.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(i == 1 || i == 2 ? 1 : 2,mesh.subMeshCount);
                var groove=mark.parent.GetComponent<MeshRenderer>().sharedMaterials[mesh.subMeshCount-1];
                Assert.AreEqual("MVD/Incision",groove.shader.name);
                Assert.That(groove.GetFloat("_Depth"),Is.InRange(.0009f,.002f));
                RotaryPhonePlayTests.Capture(view,$"Mark-{i}.png");
                var inspection=new Pose(view.transform.position,view.transform.rotation);
                view.transform.SetPositionAndRotation(mark.TransformPoint(.13f,.035f,-.17f),
                    Quaternion.LookRotation(mark.TransformDirection(new Vector3(-.13f,-.035f,.17f)),mark.up));
                RotaryPhonePlayTests.Capture(view,$"Oblique-{i}.png");
                view.transform.SetPositionAndRotation(inspection.position,inspection.rotation);
                Assert.IsTrue(mark.transform.IsChildOf(residence));
                Assert.IsEmpty(clues[i].Inscription);
                var center = view.WorldToViewportPoint(i==3 ? mark.parent.position : mark.position);
                Assert.Greater(center.z, view.nearClipPlane);
                Assert.That(center.x, Is.InRange(.45f, .55f));
                Assert.That(center.y, Is.InRange(.45f, .55f));
                Assert.That(flow.Inventory.HasClue(clues[i].Id), Is.True);
                flow.Input.Pop();
                Assert.Less(Vector3.Distance(eye, view.transform.position), .001f);
                Assert.Less(Quaternion.Angle(startRotation, view.transform.rotation), .05f);
                Assert.AreEqual(startFov, view.fieldOfView, .01f);
                yield return new WaitForSecondsRealtime(.25f);
            }
        }

        [UnityTest]
        public IEnumerator B_InteractPhone_OpensOverlay_MovesCamera_AndExitRestores()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            var view = flow.Player.View;
            flow.Game.SetMode(GameplayMode.Explore);

            // 把玩家摆到电话跟前。电话朝向未知，绕一圈试，直到交互器真的射线命中它。
            // 控制器在 Explore 每帧会按自己的视角状态回写，所以摆位与射线判定必须在同一帧完成。
            bool aimed = false;
            var phoneAt = flow.Phone.transform.position;
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f, 45f, 135f, 225f, 315f })
            {
                var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var floorPoint = phoneAt - dir * 1.1f;
                floorPoint.y = flow.Game.RespawnPoint.y - .13f;
                flow.Player.Place(floorPoint, yaw);
                var target = phoneAt + Vector3.up * .10f;
                var sight = target - view.transform.position;
                flow.Player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
                Physics.SyncTransforms();
                if (interactor.Scan() && ReferenceEquals(interactor.Target, flow.Phone)) { aimed = true; break; }
            }
            Assert.IsTrue(aimed, "玩家应能隔 1.1 米用视线对准电话");

            var beforeLocal = view.transform.localPosition;
            var beforeFov = view.fieldOfView;
            Assert.IsTrue(interactor.TryInteract(), "按 E 等价于 TryInteract");
            Assert.IsTrue(flow.Phone.Active, "E 之后电话近景应打开");
            Assert.IsTrue(flow.Input.InOverlay);
            Assert.AreEqual("phone", flow.Input.TopOwner);
            Assert.AreEqual(GameplayMode.Inspect, flow.Game.Mode);
            yield return new WaitForSecondsRealtime(flow.Phone.ViewBlend + flow.Phone.Handset.MoveTime + .15f);
            Assert.Less(Vector3.Distance(flow.Phone.CloseView.position, view.transform.position), .001f, "相机应移到电话取景锚点");
            Assert.AreEqual(flow.Phone.ViewFov, view.fieldOfView, .01f, "电话近景使用 Prefab 取景参数");
            Assert.IsTrue(AlphaInputCoordinator.InputAllowed(flow.Phone), "电话层是栈顶，应拥有输入");
            Assert.IsTrue(flow.Landmark.Running, "第一天巨钟正常走时");
            Assert.IsFalse(flow.Phone.CanConnect(), "第一天可以查看电话，但线路不能触发正式上报");
            Assert.IsTrue(flow.Phone.Handset.ReceiverPort.IsChildOf(flow.Phone.Handset.Handset), "正式图里的电话：听筒出线点应挂在听筒下面");
#if UNITY_EDITOR
            RotaryPhonePlayTests.Capture(view, "LayoutB-phone.png");
#endif

            flow.Input.Pop();   // ESC 等价于协调器 Pop：关闭回调关近景，相机/模式/FOV 恢复
            Assert.IsFalse(flow.Phone.Active);
            Assert.IsFalse(flow.Input.InOverlay);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
            Assert.AreEqual(beforeFov, view.fieldOfView, .01f);
            Assert.Less(Vector3.Distance(beforeLocal, view.transform.localPosition), .001f, "相机应回到玩家头部");
            Assert.IsFalse(AlphaInputCoordinator.InputAllowed(flow.Phone), "退出叠层后模块不再拥有输入");
            yield break;
        }

        [UnityTest]
        public IEnumerator C_PianoRelay_StartsPerformance_AndOwnerGateBlocksInputOutsideOverlay()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            var challenge = flow.PianoPractice.BassChallenge;
            var view = flow.Player.View;
            flow.Game.SetMode(GameplayMode.Explore);
            Assert.IsFalse(AlphaInputCoordinator.InputAllowed(flow.PianoPractice), "不在琴区时演奏驱动不得读按键");

            var before = view.transform.position;
            flow.PianoUse.Interact();   // 琴体上的 E 中继
            Assert.IsTrue(challenge.IsRunning, "E 之后补奏挑战应开始");
            Assert.IsTrue(flow.PianoPractice.StoryPracticeOnly, "伊万剧情之前可以练琴");
            Assert.AreEqual("piano", flow.Input.TopOwner);
            Assert.IsTrue(AlphaInputCoordinator.InputAllowed(flow.PianoPractice), "琴区层是栈顶，演奏驱动拥有输入");
            while (flow.Input.ViewGliding) yield return null;
            Assert.Greater(Vector3.Distance(before, view.transform.position), .5f, "相机应离开玩家头部移到键前");
            Assert.IsFalse(AlphaInputCoordinator.InputAllowed(flow.Phone), "琴区打开时电话层不得读输入");
            flow.ToggleBag();
            Assert.AreEqual("piano", flow.Input.TopOwner, "演奏中的背包不能盖住还在进行的判定");
            Assert.IsFalse(flow.Bag.IsOpen);

            flow.Input.Pop();
            Assert.IsFalse(challenge.IsRunning, "退出后挑战应中止");
            Assert.IsFalse(AlphaInputCoordinator.InputAllowed(flow.PianoPractice), "退出后演奏驱动不再响应按键（Enter 不能在街上恢复监听）");
            yield break;
        }

        [UnityTest]
        public IEnumerator D_CompletionIsSaved_AndRestoredOnNextColdStart()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var phone = flow.Phone;
            var director = flow.Story;
            yield return SettleStory(director, "day1");
            var panels = new (string stage, int[] route)[]
            {
                ("day1", new[] { 0, 0, 1, 0, 1, 1, 2, 1, 3, 1, 3, 2, 3, 3 }),
                ("day2", new[] { 0, 3, 1, 3, 2, 3, 2, 2, 2, 1, 1, 1, 1, 0, 2, 0, 3, 0, 3, 1 }),
            };
            var background = InputSystem.settings.backgroundBehavior;
            var input = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                Assert.IsFalse(phone.CanConnect(), "巨钟正常走时不能上报停摆");
                flow.Game.SetMode(GameplayMode.Explore);
                flow.UsePhone();
                Assert.IsTrue(phone.Active, "第一天也能查看电话，只是线路不接上报");
                Assert.That(phone.State, Is.Not.EqualTo(RotaryPhone.LineState.Connected));
                flow.Input.Pop();

                foreach (var (stageId, route) in panels)
                {
                    yield return SettleStory(director, stageId);
                    Assert.IsFalse(phone.CanConnect(), "巨钟还在走时不能上报");
                    string panelId = director.Stage.Require.Id;
                    var panel = flow.Content.Find(station => station.Id == panelId).Grid;
                    director.OpenStation(panelId);
                    Assert.IsTrue(panel.IsOpen, $"{panelId} 应由实际剧情开启检修面板");
                    yield return AlphaContentTests.Drag(mouse, flow.Player.View, panel, route);
                    Assert.IsTrue(panel.Solved, $"{panelId} 应从鼠标连线完成");
                    Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved(panelId));
                    flow.Input.Pop();
                }

                // 第三、四天和停摆是过场：旁白播完自己往下走，一直走到镇中心。
                yield return SettleStory(director, "call");
                Assert.IsFalse(flow.Landmark.Running, "停摆之后巨钟应实际停住");
                Assert.IsTrue(phone.CanConnect(), "镇中心上报阶段开放线路");
                yield return new WaitForSecondsRealtime(.35f);
                Canvas.ForceUpdateCanvases();
                var goal = GameObject.Find("FigmaHud/Explore/Objective").transform;
                var heading = goal.Find("Title").GetComponent<RectTransform>();
                var body = goal.Find("Hint").GetComponent<UnityEngine.UI.Text>();
                Assert.That(-body.rectTransform.anchoredPosition.y, Is.GreaterThan(heading.rect.height));
                Assert.That(body.rectTransform.rect.height, Is.GreaterThanOrEqualTo(body.preferredHeight - .1f));
                StringAssert.DoesNotContain("书桌侧板", body.text);
                Assert.IsNull(goal.Find("Bearing"));
                RotaryPhonePlayTests.Capture(flow.Player.View, "Town-phone-objective.png");
                foreach (string passed in new[] { "stall" })
                    Assert.That(AlphaPuzzleRuntime.Current.HasEvent(AlphaStoryDirector.OutroKey(passed)), Is.True, $"{passed} 的收尾应播过");
                Assert.That(AlphaPuzzleRuntime.Current.HasEvent(AlphaStoryDirector.PagesKey("stall")), Is.True, "停摆后的故事页应翻完");
                int calls = 0;
                phone.OnConnected.AddListener(() => calls++);
                flow.Game.SetMode(GameplayMode.Explore);
                flow.UsePhone();
                Assert.IsTrue(phone.Active);
                var record = !Application.isBatchMode && Array.Exists(Environment.GetCommandLineArgs(), arg=>arg=="-recordDial");
                var movie = record ? phone.StartCoroutine(RecordDial()) : null;
                try { yield return Dial19810(phone, flow.Player.View, mouse); }
                finally { if(movie!=null) phone.StopCoroutine(movie); }
                Assert.IsTrue(phone.Solved, "正式图应从电话连接事件完成谜题");
                Assert.That(calls, Is.EqualTo(1));
                Assert.That(director.StageId, Is.EqualTo("call"), "电话近景还开着时剧情不接管");
                flow.Input.Pop();   // 离开电话近景，剧情才接着播电话收尾
                yield return SettleStory(director, "anthony.door");
                var entrance = flow.Content.Find(s => s.Id == "grid.anthony");
                Assert.AreSame(entrance.Grid, entrance.DoorToUnlock.Latch);
                Assert.IsFalse(entrance.Grid.Solved);
                Assert.IsFalse(entrance.DoorToUnlock.SetOpen(true), "剧情模式必须先解开连线门锁");
                Assert.That(AlphaPuzzleRuntime.Current.HasEvent(AlphaStoryDirector.OutroKey("call")), Is.True,
                    "接通后应播放正式电话收尾并推进主线");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = input;
            }
            Assert.IsTrue(AlphaProgressFile.Exists, "完成后应自动保存");
            StringAssert.Contains("phone.19810", File.ReadAllText(AlphaProgressFile.Path));
            AlphaPuzzleRuntime.ResetSession();   // 模拟进程重启：静态会话为空，只能靠读档恢复
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            var restoredPhone = Object.FindAnyObjectByType<RotaryPhone>();
            var restoredFlow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsTrue(restoredPhone.Solved, "冷启动读档后电话应处于已接通");
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("phone.19810"));
            Assert.AreSame(restoredFlow, AlphaPuzzleRuntime.Owner);

            // 让第二个恢复的机关在新局初始化时失败，旧会话的回滚仍走真实桥接。
            var beforeReset = AlphaPuzzleRuntime.Current;
            var saved = File.ReadAllBytes(AlphaProgressFile.Path);
            int restored = 0;
            void RejectSecond()
            {
                if (AlphaPuzzleRuntime.Current != beforeReset && ++restored == 2)
                    throw new InvalidOperationException("第二个机关初始化失败");
            }
            void Puzzle(bool solved) => RejectSecond();
            void Door(bool locked, bool open) => RejectSecond();
            var bridges = new[] { restoredFlow.PhoneBridge, restoredFlow.ClockBridge,
                restoredFlow.PianoBridge, restoredFlow.DoorBridge };
            foreach (var bridge in bridges)
            {
                bridge.ApplyRestoredSolved.AddListener(Puzzle);
                bridge.ApplyRestoredDoorAtomic.AddListener(Door);
            }
            try
            {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
                    "状态恢复失败：\\s*AlphaPuzzleBridge [^:]+: 第二个机关初始化失败"));
                restoredFlow.NewGame();
                Assert.GreaterOrEqual(restored, 2);
                Assert.AreSame(beforeReset, AlphaPuzzleRuntime.Current);
                Assert.IsTrue(restoredPhone.Solved);
                CollectionAssert.AreEqual(saved, File.ReadAllBytes(AlphaProgressFile.Path));
            }
            finally
            {
                foreach (var bridge in bridges)
                {
                    bridge.ApplyRestoredSolved.RemoveListener(Puzzle);
                    bridge.ApplyRestoredDoorAtomic.RemoveListener(Door);
                }
            }
            restoredFlow.NewGame();
            Assert.IsFalse(restoredPhone.Solved, "新游戏应复位电话");
            Assert.IsFalse(AlphaPuzzleRuntime.Current.IsSolved("phone.19810"), "新游戏应清空进度");
            StringAssert.DoesNotContain("phone.19810", File.ReadAllText(AlphaProgressFile.Path), "新游戏应覆盖存档");
        }

        internal static IEnumerator SettleStory(AlphaStoryDirector director, string stage)
        {
            Assert.IsNotNull(director);
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                if (director.Dialogue.WaitingChoice)
                {
                    if (director.Dialogue.CanContinue) director.Dialogue.ChooseContinue();
                    else director.Dialogue.Choose(director.Dialogue.Current.Choices.Length - 1);
                }
                if (director.Dialogue.Hud.PageShown) director.Dialogue.Hud.RequestPageTurn();
                yield return null;
                if (!director.Busy && director.StageId == stage) yield break;
            }
            Assert.Fail($"剧情应进入 {stage}，当前阶段为 {director.StageId}。");
        }

        static IEnumerator RecordDial()
        {
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/VisualAudit/RotaryV2",DateTime.Now.ToString("yyyyMMdd-HHmmss")));
            Directory.CreateDirectory(folder);
            Debug.Log("Dial recording "+folder);
            var end=new WaitForEndOfFrame();
            while(true)
            {
                yield return end;
                var screen=RenderTexture.GetTemporary(Screen.width,Screen.height,0);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                var target=RenderTexture.GetTemporary(1280,Mathf.RoundToInt(1280f*Screen.height/Screen.width),0);
                var previous=RenderTexture.active;
                if(SystemInfo.graphicsUVStartsAtTop)
                    Graphics.Blit(screen,target,new Vector2(1,-1),Vector2.up);
                else Graphics.Blit(screen,target);
                RenderTexture.active=target;
                var frame=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                RenderTexture.ReleaseTemporary(screen);
                File.WriteAllBytes(Path.Combine(folder,$"{Time.realtimeSinceStartupAsDouble*1000:000000000}.jpg"),frame.EncodeToJPG(94));
                Object.Destroy(frame);
            }
        }

        static IEnumerator Dial19810(RotaryPhone phone, Camera view, Mouse mouse)
        {
            yield return new WaitForSecondsRealtime(phone.ViewBlend + phone.Handset.MoveTime + .18f);
            foreach (char digit in "19810")
            {
                yield return DragToStop(phone, view, mouse, digit - '0');
                Assert.That(phone.Returning, Is.True, $"正式图上应能拨动 {digit} 号孔");
                float deadline = Time.realtimeSinceStartup + 2;
                while (phone.Returning && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsFalse(phone.Returning);
                Debug.Log($"[Dial] {digit} -> dialed='{phone.Dialed}' state={phone.State} feedback='{phone.Feedback}'");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(phone.ConnectDelay + .18f);
        }

        static IEnumerator DragToStop(RotaryPhone phone, Camera view, Mouse mouse, int digit)
        {
            Vector3 center = phone.Wheel.position, axis = phone.Wheel.up;
            Vector3 Radial(Vector3 point) => Vector3.ProjectOnPlane(point - center, axis);
            Vector3 hole = Radial(phone.Holes[digit].position);
            Vector3 stop = Radial(phone.StopPoint);
            // 行程按模型自己的锚点量：孔心顺时针（从玩家一侧看）转到挡片接触点，再多拖 6°，拨盘应停在限位上。
            float total = Mathf.Repeat(Vector3.SignedAngle(hole, stop, axis), 360f) + 6f;
            Vector2 Point(float turned) => view.WorldToScreenPoint(center + Quaternion.AngleAxis(turned, axis) * hole);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Point(0f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Point(0f) }.WithButton(MouseButton.Left));
            yield return null;
            Assert.That(phone.Dragging, Is.True, $"{digit} 号孔应能被按住");
            int steps = Mathf.CeilToInt(total / 10f);
            for (int i = 1; i <= steps; i++)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = Point(total * i / steps) }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Point(total) });
            yield return null;
        }

        [UnityTest]
        public IEnumerator E_ClockCompletion_DoesNotHardcodeDoorUnlock()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            // 走模块的完成事件（而不是直接调桥接），才会经过 AlphaMainlineFlow 的阶段处理。
            flow.ClockPanel.OnSolved.Invoke();
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("grid.clock"));
            Assert.IsTrue(flow.TavernDoor.Locked, "连线完成不得在代码里直接解锁酒馆门（正式顺序见 #18）");

            // 阶段规则由配置驱动：填入规则后，同一完成事件才改门。
            flow.StageRules.Add(new AlphaMainlineFlow.StageRule { OnSolved = "grid.clock", DoorId = "door.tavern", Unlock = true });
            AlphaPuzzleRuntime.Current.RevertSolved("grid.clock");
            flow.ClockPanel.OnSolved.Invoke();
            Assert.IsFalse(flow.TavernDoor.Locked, "配置里的规则应生效");
            Assert.IsFalse(AlphaPuzzleRuntime.Current.GetDoor("door.tavern").Locked, "门变化应进入会话状态");
            yield break;
        }

        [UnityTest]
        public IEnumerator F_RealDoor_ChangesAreRecorded_AndRestoreSnapsWithoutEvents()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var door = flow.TavernDoor;
            int events = 0;
            door.OnLockedChanged.AddListener(value => events++);
            door.OnOpenChanged.AddListener(value => events++);

            door.Unlock();
            door.Interact();
            yield return new WaitForSeconds(.2f);   // 开门动画（0.8s）进行到一半；用实际时间而不是帧数
            Assert.IsTrue(door.IsOpen);
            Assert.AreEqual(2, events, "解锁与开门各触发一次");
            var recorded = AlphaPuzzleRuntime.Current.GetDoor("door.tavern");
            Assert.IsFalse(recorded.Locked, "场景里的门事件应经桥接进入会话状态");
            Assert.IsTrue(recorded.Open);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, door.Hinges[0].localRotation), 1f, "门扇应在动画中途");

            door.Restore(true, false);
            Assert.IsTrue(door.Locked && !door.IsOpen);
            Assert.AreEqual(Quaternion.identity, door.Hinges[0].localRotation, "恢复后门扇应立刻吸附到关闭角度，不等动画");
            Assert.AreEqual(Quaternion.identity, door.Hinges[1].localRotation);
            Assert.AreEqual(2, events, "恢复不触发普通的锁/开变化事件");
        }
    }
}
