using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#77 教堂的可玩性验收：机关柱挡路与放行、内室门要钥匙、演出只播一次、刻字能读。</summary>
    public sealed class ChurchNaveTests
    {
        const string Scene = "ChurchNave";

        static readonly string[] Order = { "col-2", "col-4", "col-3", "col-1" };

        [UnityTest]
        public IEnumerator Church_ColumnsBlockTheScreenUntilSolved()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            game.SetMode(GameplayMode.Explore);

            var puzzle = UnityEngine.Object.FindAnyObjectByType<ColumnOrderPuzzle>();
            Assert.IsNotNull(puzzle, "教堂缺机关");
            Assert.AreEqual(4, puzzle.Columns.Length, "四根烛台（圣杯、圣经、十字架、圣杯）");

            // 圣坛屏开口正中：柱子还站着，人过不去
            float gateZ = puzzle.Barrier.transform.position.z;
            Assert.GreaterOrEqual(Blocked(0f, gateZ), 1, "机关没解开时开口应被圣坛屏的铁栅挡住");

            foreach (var id in Order) puzzle.Press(id);
            Assert.IsTrue(puzzle.Solved, "按对 2-4-3-1 应解开");
            yield return new WaitForSecondsRealtime(2.8f);
            Physics.SyncTransforms();

            var through = Physics.OverlapBox(new Vector3(0f, 1.23f, gateZ), new Vector3(.28f, .85f, .20f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, through.Length, "铁栅升上去以后开口要真的能过：" +
                string.Join(",", System.Array.ConvertAll(through, hit => hit.name + "@" + hit.bounds.center)));
        }

        [UnityTest]
        public IEnumerator Church_WrongPressSendsColumnsBack()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);
            var puzzle = UnityEngine.Object.FindAnyObjectByType<ColumnOrderPuzzle>();

            puzzle.Press("col-2");
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(Column(puzzle, "col-2").Pressed, "第一根圣经应点亮");
            Assert.IsFalse(puzzle.Solved);

            puzzle.Press("col-1"); // 第二步应为 col-4
            yield return null;
            Assert.IsFalse(puzzle.Solved);
            foreach (var column in puzzle.Columns)
                Assert.IsFalse(column.Pressed, "按错后四支火焰必须一起灭：" + column.ColumnId);

            // 按错首柱也不能保留第一步：先点亮圣经，再点十字架（第三步），整排同样熄灭。
            puzzle.Press("col-2");
            puzzle.Press("col-3");
            foreach (var column in puzzle.Columns)
                Assert.IsFalse(column.Pressed, "按错首柱也要回到零：" + column.ColumnId);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Church_FourFlamesBurnFromTheCoalBedInOrder()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);
            var puzzle = UnityEngine.Object.FindAnyObjectByType<ColumnOrderPuzzle>();
            Assert.AreEqual(4, puzzle.Columns.Length, "四根蜡烛柱");
            foreach (var column in puzzle.Columns)
            {
                Assert.IsNotNull(column.Controller, column.ColumnId + " 应接上公共程序化燃烧");
                Assert.IsFalse(column.Controller.StartLit, column.ColumnId + " 初始不应自燃");
                Assert.IsFalse(column.Controller.Volume.enabled, column.ColumnId + " 冷态不应显示火焰体积");
                Assert.That(column.Controller.Profile, Is.Not.Null);
                Assert.That(column.Controller.Profile.Field, Is.EqualTo(Group9.MVD.ProceduralFire.FireField.FuelBed));
                Assert.That(column.Controller.Profile.Shape,
                    Is.EqualTo(Group9.MVD.ProceduralFire.FireShape.LuminousTongues),
                    "v1.4 火盆应使用定向火舌，而不是旧的整团燃料床");
                Assert.That(column.Controller.Volume.bounds.size.y, Is.EqualTo(.30f).Within(.01f), "火盆体积高约 0.30 m");
                Assert.IsNull(column.Flame, "旧的球形火焰不应再挂在柱上");
            }

            var view = game.Player.View;
            float gateZ = puzzle.Barrier.transform.position.z;
            game.Player.Place(new Vector3(0f, .06f, 16.8f), 0f);
            view.transform.LookAt(new Vector3(0f, 1.05f, gateZ));
            yield return null;
            Capture(view, "01-four-flames-cold.png");

            int solved = 0;
            puzzle.OnSolved.AddListener(() => solved++);
            var first = Column(puzzle, "col-2").Controller;
            puzzle.Press("col-2");
            yield return new WaitForSecondsRealtime(.5f);
            Assert.Greater(first.FlameHeat, .2f, "点燃后火焰热量应上升");
            Assert.IsTrue(first.Volume.enabled, "点燃后应显示体积火焰");
            Assert.Greater(first.Glow.intensity, 0f, "点燃后应有暖光");
            Assert.IsTrue(first.Crackle.isPlaying, "点燃后应有燃烧声");
            Capture(view, "02-four-flames-one-lit.png");

            foreach (var id in new[] { "col-4", "col-3", "col-1" }) puzzle.Press(id);
            yield return new WaitForSecondsRealtime(1.4f);
            Assert.IsTrue(puzzle.Solved, "按 2-4-3-1 应解开");
            Assert.That(solved, Is.EqualTo(1), "完成事件只发一次");
            foreach (var column in puzzle.Columns)
            {
                Assert.Greater(column.Controller.FlameHeat, .7f, column.ColumnId + " 火焰应稳定燃烧");
                Assert.IsTrue(column.Controller.Volume.enabled);
            }
            Assert.AreEqual(0, Blocked(0f, gateZ), "解开后铁栅应让开");
            Capture(view, "03-four-flames-all-lit.png");
            view.transform.position = new Vector3(-2.2f, 1.79f, 18.0f);
            view.transform.LookAt(new Vector3(0f, .95f, gateZ));
            yield return null;
            Capture(view, "04-four-flames-angle.png");

            // 熄灭：热量回落、体积与光一起收掉，声音停。
            puzzle.RestoreSolved(false);
            yield return new WaitForSecondsRealtime(1f);
            foreach (var column in puzzle.Columns)
            {
                Assert.Less(column.Controller.FlameHeat, .35f, column.ColumnId + " 熄灭后火焰应回落");
                Assert.IsFalse(column.Controller.Volume.enabled, column.ColumnId + " 熄灭后不应留着火焰体积");
            }
            Capture(view, "05-four-flames-doused.png");
        }

        [UnityTest]
        public IEnumerator Church_InnerDoorStaysLockedWithoutKey()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);

            var door = LockedDoor();
            Assert.IsNotNull(door, "内室门没接上");
            Assert.IsTrue(door.IsLocked, "内室门初始应上锁");
            Assert.IsFalse(door.SetOpen(true), "没钥匙不能开");
            Assert.IsFalse(door.IsOpen);

            var box = UnityEngine.Object.FindAnyObjectByType<BoxProjectionPuzzle>();
            Assert.IsNotNull(box, "缺圣坛钥匙盒");
            Assert.AreEqual(door.KeyId, box.Data.RewardId);
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<KeyItem>(), "入口不能留一把绕过钥匙盒的钥匙");
            // 独立样板只验证门和锁；正式图的积木奖励与背包由 AlphaContentTests 走完整路线。
            var keyring = Keyring.Find();
            Assert.IsNotNull(keyring);
            Assert.IsTrue(keyring.Add(box.Data.RewardId));
            yield return null;

            Assert.IsFalse(door.IsLocked, "拿到钥匙后应能开");
            Assert.IsTrue(door.SetOpen(true));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.IsTrue(door.IsOpen);
        }

        [UnityTest]
        public IEnumerator Church_PerformancePlaysOnceAndDoesNotReplay()
        {
            yield return Load();
            var tableau = UnityEngine.Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau, "内室缺演出");
            Assert.IsFalse(tableau.Finished);

            UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>().SetMode(GameplayMode.Explore);
            tableau.Begin();
            yield return new WaitForSecondsRealtime(9.5f);
            Assert.IsTrue(tableau.Finished, "演出应结束");
            Assert.IsTrue(tableau.Ferryman.gameObject.activeSelf, "摆渡人应现身");
            Assert.IsTrue(tableau.Bishop.gameObject.activeSelf, "用户 12-19：主教不再离场，应站在祷告位");

            tableau.RestoreFinished(true);
            tableau.Begin();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsFalse(tableau.Playing, "读档后不应重播");
        }

        [UnityTest]
        public IEnumerator Church_TriggerStartsPerformanceWhenWalkingIn()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);
            var tableau = UnityEngine.Object.FindAnyObjectByType<InnerRoomTableau>();

            var door = LockedDoor();
            var box = UnityEngine.Object.FindAnyObjectByType<BoxProjectionPuzzle>();
            Assert.That(box, Is.Not.Null);
            Assert.That(door.IsLocked);
            box.Interact();
            Assert.That(box.TargetRevealed, Is.False, "教堂盒的目标轮廓只存在于日记，不再自动显示");
            AlphaContentTests.SolveProjection(box);
            box.Close();
            Assert.That(Keyring.Find().Has(door.KeyId), Is.True, "正式盒子的完成事件应发放门锁要求的钥匙");
            Assert.IsTrue(door.SetOpen(true));
            yield return new WaitForSecondsRealtime(.9f);

            game.Player.Place(new Vector3(0f, .27f, 22.1f), 0f);
            yield return null;
            // 触发器在门内（z 24.53 起），从 z 22.1 要真正走进房间；旧用例只走 1.44m 从未进入合法区域。
            for (int i = 0; i < 40 && !tableau.Playing; i++)
            {
                game.Player.Body.Move(new Vector3(0f, -.02f, .12f));
                Physics.SyncTransforms();
                yield return null;
            }

            Assert.IsTrue(tableau.Playing, "走进内室应触发演出");
        }

        [UnityTest]
        public IEnumerator Church_RiddlePlaqueOpensInReader()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);
            var room = UnityEngine.Object.FindAnyObjectByType<AlphaContentRoom>();
            Assert.IsNotNull(room);
            Assert.IsNotNull(room.Note, "刻字没接到阅读面板");
            Assert.IsTrue(room.Note.Open(game.Player.View));
            yield return null;
            room.Note.Close();
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Church_OuroborosBurnPlaysOnDoorOpenAndCools()
        {
            yield return Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            game.SetMode(GameplayMode.Explore);
            var burn = UnityEngine.Object.FindAnyObjectByType<Group9.MVD.ProceduralFire.SurfaceBurnController>();
            Assert.IsNotNull(burn, "门楣应接上表面燃烧");
            Assert.That(burn.Targets.Length, Is.GreaterThan(0));
            Assert.AreEqual("MVD/Procedural Fire/Ouroboros Surface Burn", burn.Targets[0].sharedMaterial.shader.name,
                "门楣材质必须是表面燃烧 Shader，不能是粉色或旧材质");
            Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Dormant, burn.State);
            Assert.AreEqual(0f, burn.Heat);
            Assert.IsFalse(burn.Glow.enabled, "休眠时不应有燃烧光");
            var view = game.Player.View;
            // 站在内室门前抬头看门楣；玩家的控制器每帧重写相机，所以要用 Place/RestoreLook。
            var target = burn.transform.position;
            game.Player.Place(new Vector3(0f, .27f, 19.12f), 0f);
            Vector3 eye = game.Player.transform.position + Vector3.up * game.Player.EyeHeight;
            Vector3 sight = target - eye;
            game.Player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
            yield return null;
            Capture(view, "06-ouroboros-dormant.png");

            var door = LockedDoor();
            Assert.IsNotNull(door);
            Keyring.Find().Add(door.KeyId);
            Assert.IsTrue(door.SetOpen(true), "有钥匙后门应能打开");
            yield return new WaitForSecondsRealtime(.9f);
            Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Igniting, burn.State,
                "门打开后门楣应开始点燃");
            Assert.Greater(burn.Progress, .05f);
            Assert.Greater(burn.Heat, .5f);
            Assert.IsTrue(burn.Glow.enabled);
            Capture(view, "07-ouroboros-burning.png");

            float deadline = Time.realtimeSinceStartup + 8f;
            while (burn.State == Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Igniting &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            Assert.GreaterOrEqual(burn.Progress, .99f, "火焰应沿蛇身传完");
            Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Holding, burn.State);
            Capture(view, "08-ouroboros-holding.png");

            deadline = Time.realtimeSinceStartup + 10f;
            while (burn.State != Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Dormant &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Dormant, burn.State, "应冷却回休眠");
            Assert.AreEqual(0f, burn.Heat);
            Assert.AreEqual(0f, burn.Progress, "冷却完传播进度应归零，能重新点燃");
            Assert.IsFalse(burn.Glow.enabled);
            Capture(view, "09-ouroboros-cooled.png");

            for (int i = 0; i < 3; i++)
            {
                burn.Play();
                yield return null;
                Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Igniting, burn.State);
                burn.ResetEffect();
                yield return null;
                Assert.AreEqual(Group9.MVD.ProceduralFire.SurfaceBurnController.Stage.Dormant, burn.State);
            }
        }

        static void Capture(Camera view, string file)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/FourFlames"));
            Directory.CreateDirectory(folder);
            const int width = 1920, height = 1080;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previous = view.targetTexture;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                view.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }

        static HouseDoor LockedDoor()
        {
            foreach (var door in UnityEngine.Object.FindObjectsByType<HouseDoor>(FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(door.KeyId)) return door;
            return null;
        }

        static ChurchColumn Column(ColumnOrderPuzzle puzzle, string id)
        {
            foreach (var column in puzzle.Columns)
                if (column != null && column.ColumnId == id) return column;
            Assert.Fail("找不到柱子 " + id);
            return null;
        }

        /// <summary>开口处放一个玩家大小的盒子，返回被挡的碰撞体数。</summary>
        static int Blocked(float x, float z)
        {
            var hits = Physics.OverlapBox(new Vector3(x, 1.23f, z), new Vector3(.28f, .85f, .20f),
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            return hits.Length;
        }

        internal static IEnumerator Load()
        {
#if UNITY_EDITOR
            const string samplePath = "Assets/MVD/Scenes/ChurchNave.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(samplePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Scene), "构建列表缺 " + Scene);
            yield return SceneManager.LoadSceneAsync(Scene);
#endif
            yield return null;
            yield return null;
        }
    }

    /// <summary>教堂的玩家视角取证。只有带 -alphaShots 才跑。</summary>
    public sealed class ChurchNaveShotTests
    {
        const string Scene = "ChurchNave";

        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-alphaShots") >= 0;
        static string Round
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-alphaShotsRound");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : "ChurchNave_Dev";
            }
        }
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/ChurchNave", Round));

        [UnityTest, Timeout(400000)]
        public IEnumerator Z_ChurchNave_Shots()
        {
            if (!Requested) { Assert.Ignore("未带 -alphaShots，跳过取证。"); yield break; }
            yield return ChurchNaveTests.Load();
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 8; i++) yield return null;
            var camera = game.Player.View;
            var tableau = UnityEngine.Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau);
            tableau.TriggerOnEnter = false; // 取证要按顺序摆位，别让传送把演出提前触发
            game.SetMode(GameplayMode.Explore);
            yield return new WaitForSecondsRealtime(.4f);

            // 01 进门：中殿、石板路、圣坛屏
            Pose(game, new Vector3(0f, .06f, -11.6f), new Vector3(0f, 2.2f, 5f));
            yield return null;
            Snap(camera, "01_nave_entry");

            // 02 圣坛屏前：五根机关柱与铭文
            Pose(game, new Vector3(0f, .06f, 1.5f), new Vector3(0f, 2.0f, 5f));
            yield return null;
            Snap(camera, "02_columns_locked");

            // 03 刻字面板
            var room = UnityEngine.Object.FindAnyObjectByType<AlphaContentRoom>();
            Assert.IsNotNull(room);
            room.OpenNote();
            yield return new WaitForSecondsRealtime(.35f);
            Assert.IsTrue(room.Note.IsOpen);
            Snap(camera, "03_riddle_plaque");
            room.Note.Close();
            yield return new WaitForSecondsRealtime(.2f);

            // 04 机关解开：柱子沉下去，通道打开
            var puzzle = UnityEngine.Object.FindAnyObjectByType<ColumnOrderPuzzle>();
            Assert.IsNotNull(puzzle);
            foreach (var id in new[] { "col-3", "col-1", "col-4", "col-2" }) puzzle.Press(id);
            Assert.IsTrue(puzzle.Solved);
            yield return new WaitForSecondsRealtime(3.0f);
            Pose(game, new Vector3(0f, .06f, 1.8f), new Vector3(0f, 1.6f, 6.4f));
            yield return null;
            Snap(camera, "04_columns_open");

            // 05 圣坛与上锁的内室木门
            Pose(game, new Vector3(0f, .06f, 6.0f), new Vector3(0f, 1.7f, 9.5f));
            yield return null;
            Snap(camera, "05_altar_and_locked_door");

            // 06 内室：主教祷告、摆渡人未现身
            Pose(game, new Vector3(.35f, .06f, 10.2f), new Vector3(-.15f, 1.7f, 14.3f));
            yield return null;
            Snap(camera, "06_inner_room_before");

            // 07 演出结束：主教离场，摆渡人站位
            tableau.Begin();
            yield return new WaitForSecondsRealtime(7.2f);
            Assert.IsTrue(tableau.Finished);
            Pose(game, new Vector3(-.8f, .06f, 10.15f), new Vector3(.8f, 1.5f, 12.4f));
            yield return null;
            Snap(camera, "07_inner_room_after");

            Debug.Log("[ChurchNave] shots -> " + Folder);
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
                "ChurchNave shot " + id + "\nScene " + Scene + "\nUnity " + Application.unityVersion +
                "\n" + width + "x" + height + ", FOV " + camera.fieldOfView.ToString("F0") +
                ", eye height 1.5m, 窗光 3 盏 + 祭坛/内室暖烛, 无后期");
            Debug.Log("[ChurchNave] CAPTURED " + id);
        }
    }
}
