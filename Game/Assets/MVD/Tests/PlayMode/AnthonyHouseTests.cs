using System;
using System.Collections;
using System.Linq;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#76B 安东尼住宅的可进入性验收：门能开合、屋里能走、两件内容能开。</summary>
    public sealed class AnthonyHouseTests
    {
        const string Scene = "Assets/MVD/Scenes/Examples/AnthonyResidenceLab.unity";

        [UnityTest]
        public IEnumerator House_DoorOpensAndClosesWithoutTrapping()
        {
            yield return Load();
            var door = UnityEngine.Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(d => d.name == "FrontDoor") ?? UnityEngine.Object.FindAnyObjectByType<HouseDoor>();
            Assert.IsNotNull(door, "住宅缺前门");
            Assert.IsFalse(door.IsOpen, "门应初始关闭");
            // 正式装法里前门接着连线锁；先解锁，再验门扇开合本身。
            if (door.Latch != null) door.Latch.RestoreSolved(true);

            Assert.IsTrue(door.SetOpen(true));
            yield return new WaitForSecondsRealtime(.8f);
            Assert.IsTrue(door.IsOpen);

            Assert.IsTrue(door.SetOpen(false), "玩家不在门扇里时应能关门");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.IsFalse(door.IsOpen);
        }

        [UnityTest]
        public IEnumerator House_DoorwayIsClearBetweenRooms()
        {
            yield return Load();
            // 玄关→客厅门洞在 x 2.55–3.55、z 2.05：站一个人（半径 .3、身高 1.75）不该有阻挡。
            var hits = Physics.OverlapBox(new Vector3(3.05f, 1.0f, 2.05f), new Vector3(.35f, .85f, .35f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, hits.Length, "门洞被挡：" + hits.Length + " 个碰撞体");
        }

        [UnityTest]
        public IEnumerator House_ContentOpensInsideTheRoom()
        {
            // 正式内容装在 LayoutB 的 Alpha_AnthonyHouse 里；独立 AnthonyHouse.unity 只是场景样板，
            // 不重复接内容，免得两套装配漂移。
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            game.SetMode(GameplayMode.Explore);
            var house = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name == "Alpha_AnthonyHouse");
            Assert.IsNotNull(house, "正式图缺 Antony 住宅");
            var box = house.GetComponentInChildren<BoxProjectionPuzzle>(true);
            Assert.IsNotNull(box, "住宅缺积木盒");
            Assert.That(box.PuzzleId, Is.EqualTo("box.anthony"));
            Assert.IsNotNull(box.transform.Find("MechanicalBlockBox"));
            Assert.IsNotNull(box.Lift);
            var desk=house.GetComponentsInChildren<BoxCollider>().Single(c=>c.name=="Desk base");
            Assert.AreEqual(desk.bounds.max.y,box.transform.position.y,.003f);
            var lantern=house.Find("Dressing/lantern");
            var table=house.Find("Furniture").GetComponentsInChildren<Transform>().Single(t=>t.name.StartsWith("living_coffee "));
            float top=table.GetComponentsInChildren<MeshRenderer>().Max(r=>r.bounds.max.y);
            Assert.AreEqual(top,lantern.GetComponentsInChildren<MeshRenderer>().Min(r=>r.bounds.min.y),.008f);
            // 和主线一样先占住输入层再打开：面板只在自己是输入所有者时才推进动画。
            var input = UnityEngine.Object.FindAnyObjectByType<AlphaInputCoordinator>();
            Assert.That(input.Push("box.anthony", GameplayMode.Inspect, null, box), Is.True);
            Assert.IsTrue(box.Open(game.Player.View));
            Assert.IsFalse(box.TrayOpened, "第一次按 E 只是合着的盒子的近景。");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return null;
                Assert.IsFalse(box.TrayOpened);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            // 托盘和镜头推进一起升起，不是瞬间到位。
            float raised = Time.realtimeSinceStartup + 3f;
            while (Vector3.Distance(box.Lift.localPosition,box.LiftRaisedPosition) > .001f && Time.realtimeSinceStartup < raised)
                yield return null;
            Assert.Less(Vector3.Distance(box.Lift.localPosition,box.LiftRaisedPosition),.001f);
            Assert.IsTrue(box.TrayOpened);
            Assert.IsTrue(game.Player.View.orthographic);
            Assert.That(game.Player.View.transform.forward.y, Is.EqualTo(0f).Within(.001f));
            box.Close();
            input.Pop();
            Assert.IsFalse(game.Player.View.orthographic);
            var diary = house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Alpha_Diary");
            Assert.IsNotNull(diary, "住宅缺日记");
            Assert.IsNotNull(diary.GetComponent<ItemExamine>(), "日记没接 ItemExamine");
        }

        static IEnumerator Load()
        {
            Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../" + Scene)),
                "缺住宅场景 " + Scene);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
        }
    }

    /// <summary>住宅的玩家视角取证。只有带 -alphaShots 才跑。</summary>
    public sealed class AnthonyHouseShotTests
    {
        const string Scene = "Assets/MVD/Scenes/AnthonyHouse.unity";

        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-alphaShots") >= 0;
        static string Round
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-alphaShotsRound");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : "AnthonyHouse_Dev";
            }
        }
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/AnthonyHouse", Round));

        [UnityTest, Timeout(300000)]
        public IEnumerator Z_AnthonyHouse_Shots()
        {
            if (!Requested) { Assert.Ignore("未带 -alphaShots，跳过取证。"); yield break; }
            Assert.IsTrue(System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../" + Scene)),
                "缺住宅场景 " + Scene);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 8; i++) yield return null;
            var camera = game.Player.View;
            game.SetMode(GameplayMode.Explore);
            yield return new WaitForSecondsRealtime(.4f);

            // 01 进门第一眼：客厅、沙发、矮桌
            Pose(game, new Vector3(-1.9f, .06f, .75f), new Vector3(-1.5f, 1.15f, 3.6f));
            yield return null;
            Snap(camera, "01_entry");

            // 02 客厅里看北墙的巨钟草图
            Pose(game, new Vector3(-1.15f, .06f, 2.5f), new Vector3(-2.35f, 1.62f, 4.17f));
            yield return null;
            Snap(camera, "02_living_sketch");

            // 03 从门洞看卧室
            Pose(game, new Vector3(.05f, .06f, 2.85f), new Vector3(2.6f, 1.0f, 1.8f));
            yield return null;
            Snap(camera, "03_bedroom");

            // 04 书桌与积木盒
            Pose(game, new Vector3(1.95f, .06f, 3.05f), new Vector3(1.95f, .88f, 3.86f));
            yield return null;
            Snap(camera, "04_desk_box");

            // 05 日记面板
            var room = UnityEngine.Object.FindAnyObjectByType<AlphaContentRoom>();
            Assert.IsNotNull(room);
            Pose(game, new Vector3(1.55f, .06f, 1.35f), new Vector3(1.55f, .58f, .7f));
            room.OpenNote();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(room.Note.IsOpen);
            Snap(camera, "05_diary");
            room.Note.Close();

            // 06 开门后的门口：门扇朝屋里开
            var door = UnityEngine.Object.FindAnyObjectByType<HouseDoor>();
            Assert.IsNotNull(door);
            Pose(game, new Vector3(-1.9f, .06f, 1.4f), new Vector3(-1.9f, 1.1f, 0f));
            door.SetOpen(true);
            yield return new WaitForSecondsRealtime(.9f);
            Snap(camera, "06_door_open");

            Debug.Log("[AnthonyHouse] shots -> " + Folder);
        }

        static void Pose(PrototypeGameManager game, Vector3 position, Vector3 lookAt)
        {
            var flat = new Vector3(lookAt.x, position.y, lookAt.z);
            float yaw = flat == position ? 0f : Quaternion.LookRotation(flat - position).eulerAngles.y;
            game.Player.Place(position, yaw);
            var view = game.Player.View.transform;
            Vector3 direction = lookAt - view.position;
            game.Player.RestoreLook(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg);
        }

        static void Snap(Camera camera, string id)
        {
            Directory.CreateDirectory(Folder);
            const int width = 1920, height = 1080;
            var target = new RenderTexture(width, height, 24);
            var before = RenderTexture.active;
            var previous = camera.targetTexture;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                camera.targetTexture = previous;
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
            }
            File.WriteAllText(Path.Combine(Folder, id + ".txt"),
                "AnthonyHouse shot " + id + "\nScene " + Scene + "\nUnity " + Application.unityVersion +
                "\n" + width + "x" + height + ", FOV " + camera.fieldOfView.ToString("F0") + ", eye height 1.5m, 暖点光 2 盏 + 窗口冷光，无后期");
            Debug.Log("[AnthonyHouse] CAPTURED " + id);
        }
    }
}
