using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Group9.MVD.Tests
{
    public abstract class GameplayTests
    {
        protected virtual string SceneName => "Town_MVD";
        protected virtual string ScreenshotFolder => "Screenshots";
        PrototypeGameManager game;
        FirstPersonController player;
        PlayerInteractor interaction;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            game = Object.FindAnyObjectByType<PrototypeGameManager>();
            player = game.Player;
            interaction = player.GetComponent<PlayerInteractor>();
            game.SetMode(GameplayMode.Explore);
        }
        protected IEnumerator Walk(Vector3 target)
        {
            int remaining = 1800;
            while (Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(target.x, target.z)) > .15f)
            {
                Assert.Greater(--remaining, 0, "真实角色移动被阻挡：" + player.transform.position + " -> " + target);
                Vector3 direction = target - player.transform.position;
                direction.y = 0;
                player.transform.rotation = Quaternion.LookRotation(direction);
                player.MoveInput(Vector2.up, .025f);
                yield return null;
                Assert.Greater(player.transform.position.y, -1, "沿关卡路径意外跌落");
            }
        }
        protected virtual IEnumerator WalkToArchivist()
        {
            yield return Walk(new Vector3(-1, 0, -15));
        }
        void Inspect(string id)
        {
            var go = GameObject.Find(id);
            Assert.IsNotNull(go, id);
            player.View.transform.LookAt(go.GetComponent<Collider>().bounds.center);
            Assert.IsTrue(interaction.TryInteract(), "必须通过3米相机射线命中：" + id);
        }
        void UnlockBoth()
        {
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.UnlockPerspective(PerspectiveId.Archivist);
        }
        void Capture(string id, PerspectiveId view)
        {
            string folder = Path.GetFullPath(ScreenshotFolder);
            Directory.CreateDirectory(folder);
            var marker = GameObject.Find("CameraMarker_" + id).transform;
            var go = new GameObject("ScreenshotCamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(player.View);
            cam.transform.SetPositionAndRotation(marker.position, marker.rotation);
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, id + ".png"), image.EncodeToPNG());
            File.WriteAllText(Path.Combine(folder, id + ".txt"), $"Unity {Application.unityVersion}; Windows; {view}; 1920x1080; FOV 70; position={marker.position}; rotation={marker.eulerAngles}; real Unity camera render");
            RenderTexture.active = old;
            cam.targetTexture = null;
            Object.Destroy(image);
            Object.Destroy(rt);
            Object.Destroy(go);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FullRoute_T03_T07_T08_T09_T12_T13_T15_T16_T20_T21_T22_T29()
        {
            Capture("Station", PerspectiveId.Reality);
            yield return Walk(new Vector3(-66, 0, 7));
            Inspect("npc_station_master");
            Assert.AreEqual(GameplayMode.Dialogue, game.Mode);
            game.AgreeBorrow();
            Assert.IsTrue(game.State.UnlockedStationMaster);
            yield return Walk(new Vector3(-58, 0, 0));
            yield return WalkToArchivist();
            Inspect("npc_archivist");
            game.AgreeBorrow();
            Assert.IsTrue(game.State.UnlockedArchivist);
            yield return Walk(new Vector3(18, 0, 0));
            Capture("Square", PerspectiveId.Reality);
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            yield return Walk(new Vector3(31, 0, 0));
            Inspect("clue_a");
            Inspect("clue_a");
            Assert.IsTrue(game.State.ClueACollected);
            yield return Walk(new Vector3(48, 0, 0));
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.Archivist));
            Capture("EastBank", PerspectiveId.Archivist);
            yield return Walk(new Vector3(60, 0, 8));
            yield return Walk(new Vector3(65.3f, 0, 8));
            Inspect("clue_b");
            Assert.IsTrue(game.State.ClueBCollected);
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.Reality));
            yield return Walk(new Vector3(61.5f, 0, 8));
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.Reality));
            yield return Walk(new Vector3(61.8f, 0, 0));
            game.Complete();
            Assert.IsFalse(game.State.DemoCompleted);
            Inspect("archive_front_door");
            Assert.IsTrue(game.State.ArchiveDoorOpen);
            Assert.IsFalse(game.Door.activeSelf);
            yield return Walk(new Vector3(71, 0, 0));
            for (int i = 0; i < 45 && !game.State.DemoCompleted; i++)
            {
                player.MoveInput(Vector2.up, .025f);
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(game.State.DemoCompleted);
            Assert.AreEqual(GameplayMode.Complete, game.Mode);
        }

        [UnityTest]
        public IEnumerator T06_T10_T11_T14_T23_SwitchTransactions()
        {
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.Archivist));
            UnlockBoth();
            player.Place(new Vector3(18, .03f, 0), 90);
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            yield return Walk(new Vector3(33, 0, 0));
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.Reality));
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.Archivist));
            Assert.IsTrue(game.Perspectives.Bridge.activeSelf);
            Assert.AreEqual(PerspectiveId.StationMaster, game.State.ActivePerspective);
            player.Place(new Vector3(65, .03f, 8), 90);
            game.Perspectives.Apply(PerspectiveId.Archivist);
            game.CommitPerspective(PerspectiveId.Archivist);
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.Reality));
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            Assert.IsTrue(game.Perspectives.Alcove.activeSelf);
            player.Place(new Vector3(48, .03f, 0), 90);
            for (int i = 0; i < 30; i++)
            {
                Assert.IsTrue(game.Perspectives.RequestSwitch((PerspectiveId)(i % 3)));
                Assert.AreEqual(i % 3 == 1, game.Perspectives.Bridge.activeSelf);
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator T17_T18_T19_DoorConditionsAndCluePersistence()
        {
            UnlockBoth();
            game.State.ClueBCollected = true;
            Assert.IsFalse(game.TryOpenArchiveDoor());
            game.State.ClueBCollected = false;
            game.State.ClueACollected = true;
            Assert.IsFalse(game.TryOpenArchiveDoor());
            game.State.ClueBCollected = true;
            player.Place(new Vector3(48, .03f, 0), 90);
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.Archivist));
            Assert.IsFalse(game.TryOpenArchiveDoor());
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.Reality));
            Assert.IsTrue(game.TryOpenArchiveDoor());
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            Assert.IsTrue(game.State.ClueACollected && game.State.ClueBCollected);
            Assert.IsFalse(game.Door.activeSelf);
            yield return null;
        }
        [UnityTest]
        public IEnumerator T02_RealInputSystemKeyboardMovement()
        {
            var otherKeyboards = InputSystem.devices.OfType<Keyboard>().Where(d => d.enabled).ToArray();
            var oldBackground = InputSystem.settings.backgroundBehavior;
            foreach (var device in otherKeyboards) InputSystem.DisableDevice(device);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            System.Action feedInput = () =>
            {
                if (InputState.currentUpdateType == InputUpdateType.Dynamic)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            };
            try
            {
                keyboard.MakeCurrent();
                Vector3 before = player.transform.position;
                // 编辑器和玩家使用不同输入缓冲，在真实 Dynamic 更新前注入持续按键。
                InputSystem.onBeforeUpdate += feedInput;
                float until = Time.time + .25f;
                while (Time.time < until)
                {
                    yield return null;
                    Assert.AreEqual(GameplayMode.Explore, game.Mode);
                    Assert.AreSame(keyboard, Keyboard.current, "输入测试应隔离用户的物理键盘。");
                }
                Assert.Greater(Vector3.Distance(before, player.transform.position), .01f);
            }
            finally
            {
                InputSystem.onBeforeUpdate -= feedInput;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = oldBackground;
                foreach (var device in otherKeyboards) InputSystem.EnableDevice(device);
            }
        }
        [UnityTest]
        public IEnumerator T02_SmallTimeStepsRetainControllerMovement()
        {
            float before = player.transform.position.x;
            for (int i = 0; i < 500; i++) player.MoveInput(Vector2.up, .0001f);
            Assert.Greater(player.transform.position.x - before, .1f, "高帧率的小位移不能被最小移动阈值丢弃。");
            yield return null;
        }
        [UnityTest]
        public IEnumerator T24_T25_T26_T27_ModesFallResetAndFreshScene()
        {
            UnlockBoth();
            game.BeginDialogue("archivist");
            var position = player.transform.position;
            player.MoveInput(Vector2.up, .5f);
            Assert.AreEqual(position, player.transform.position);
            Assert.IsFalse(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster));
            game.AgreeBorrow();
            game.State.ClueACollected = true;
            game.State.EastCheckpoint = true;
            player.Place(new Vector3(33, -7, 0), 90);
            yield return null;
            yield return null;
            Assert.Greater(player.transform.position.x, 42);
            Assert.IsTrue(game.State.ClueACollected);
            game.ResetDemo();
            Assert.IsFalse(game.State.UnlockedStationMaster || game.State.UnlockedArchivist || game.State.ClueACollected || game.State.ClueBCollected || game.State.ArchiveDoorOpen);
            Assert.IsTrue(game.Door.activeSelf);
            Assert.AreEqual(PerspectiveId.Reality, game.State.ActivePerspective);
            Assert.Less(player.transform.position.x, -79);
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsFalse(game.State.ClueACollected || game.State.UnlockedStationMaster);
            Assert.AreEqual(PerspectiveId.Reality, game.State.ActivePerspective);
        }
        [UnityTest]
        public IEnumerator T08_ReverseDialogueOrderAndRepeatedBorrow()
        {
            player.Place(new Vector3(-1, .03f, -15), 90);
            Inspect("npc_archivist");
            game.AgreeBorrow();
            Assert.IsTrue(game.State.UnlockedArchivist);
            Assert.IsFalse(game.State.UnlockedStationMaster);
            player.Place(new Vector3(-66, .03f, 7), 90);
            Inspect("npc_station_master");
            game.AgreeBorrow();
            Inspect("npc_station_master");
            game.AgreeBorrow();
            Assert.IsTrue(game.State.UnlockedStationMaster && game.State.UnlockedArchivist);
            Assert.IsFalse(game.State.ClueACollected || game.State.ClueBCollected);
            yield return null;
        }

        [UnityTest]
        public IEnumerator T04_T05_RealityGapAndBoundaries()
        {
            player.Place(new Vector3(23, .03f, 0), 90);
            for (int i = 0; i < 75; i++) { player.MoveInput(Vector2.up, .025f); yield return null; }
            Assert.Less(player.transform.position.x, 42);
            foreach (float z in new[] { -27f, 27f })
            {
                player.Place(new Vector3(18, .03f, z), z > 0 ? 0 : 180);
                for (int i = 0; i < 30; i++) { player.MoveInput(Vector2.up, .025f); yield return null; }
                Assert.Less(Mathf.Abs(player.transform.position.z), 28);
                Assert.IsFalse(Physics.Raycast(new Vector3(33, 1, z), Vector3.down, 5, 1 << 8));
            }
        }
    }
}
