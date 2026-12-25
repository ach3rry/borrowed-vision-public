using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// #92 统一试玩版的验收：内容站是否接到正确的正式实现、E 入口是否真的打开近景、
    /// 相机与输入是否原样恢复、B 是否叠在谜题上并冻结下层、内室门是否只认公共背包里的钥匙、
    /// 物品/线索/已读是否进同一份存档并在下次冷启动恢复。
    ///
    /// 说明：物理按键无法注入批处理。E 的完整射线链已在 AlphaMainlineTests.B 用真实
    /// PlayerInteractor.TryInteract 覆盖；这里对每个站做「碰撞体可被射线命中」+「Interact 打开」两段检查。
    /// 存档路径指到临时目录，不读写玩家真实存档。
    /// </summary>
    public sealed class AlphaContentTests
    {
        const string SceneName = "Town";
        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInputRoute;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInputRoute = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var directory = Path.Combine(Application.dataPath, "../Logs/AlphaTour");
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "alpha_content_" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return FinishNarrative(Flow);
        }

        [TearDown]
        public void Cleanup()
        {
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInputRoute;
            AlphaPuzzleRuntime.ResetSession();
        }

        static AlphaMainlineFlow Flow => Object.FindAnyObjectByType<AlphaMainlineFlow>();

        [UnityTest]
        public IEnumerator FerrymanRobeDuringIdle()
        {
            yield return AdvanceTo(Flow, "church.inner");
            yield return new WaitForSecondsRealtime(2f);
            var actor = Flow.Story.Tableau.Ferryman;
            Assert.IsTrue(actor.gameObject.activeInHierarchy);
            var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "Ferryman_Body_Game");
            Assert.AreEqual("FerrymanClothed", body.sharedMesh.name);
            var camera = Flow.Player.View;
            for (int i = 0; i < 5; i++)
            {
                var center = actor.position + Vector3.up * .87f;
                Place(Flow.Player, actor.position + actor.forward * 1.4f + actor.right * ((i-2)*.32f), center);
                yield return new WaitForSecondsRealtime(.35f);
                Capture(camera, Path.Combine(Folder(), $"robe-{i}.jpg"));
                yield return new WaitForSecondsRealtime(1.4f);
            }
        }

        [UnityTest]
        public IEnumerator TownAltarAndExplorationMusic()
        {
            yield return AdvanceTo(Flow, "church.columns");
            yield return new WaitForSecondsRealtime(2f);
            var church = GameObject.Find("Alpha_ChurchNave").transform;
            var cross = church.Find("GeneratedArtifacts/Cross_Liudolf");
            var rightCross = church.Find("GeneratedArtifacts/Cross_Gertrude");
            Assert.Greater(Vector3.Dot(rightCross.right, church.forward), .95f, "十字架纹饰应朝向中殿");
            var bounds = cross.GetComponentsInChildren<Renderer>().Select(r => r.bounds)
                .Aggregate((a,b) => { a.Encapsulate(b); return a; });
            Assert.Greater(bounds.size.y, bounds.size.x);
            Assert.AreEqual(church.TransformPoint(new Vector3(-.54f,1.217f,18.74f)).y, bounds.min.y, .001f);
            var camera = Flow.Player.View;
            camera.transform.position = church.TransformPoint(new Vector3(0,1.59f,17.48f));
            camera.transform.LookAt(church.TransformPoint(new Vector3(0,1.34f,18.74f)));
            Capture(camera, Path.Combine(Folder(), "altar-play.jpg"));
            var track = Resources.Load<AudioClip>("Audio/ExplorationNocturne");
            Assert.IsNotNull(track);
            var music = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Single(s => s.clip == track);
            Debug.Log($"[TownMix] playing={music.isPlaying} volume={music.volume} listener={AudioListener.volume} time={music.time} mixer={music.outputAudioMixerGroup}");
            Assert.IsTrue(music.isPlaying);
            Assert.AreEqual(.81f * AlphaPlayerSettings.Music, music.volume, .001f);
            var data = new float[2048];
            float peak = 0;
            double energy = 0;
            int count = 0;
            AudioRenderer.Start();
            try
            {
                float until = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < until)
                {
                    int samples = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
                    using (var buffer = new Unity.Collections.NativeArray<float>(samples, Unity.Collections.Allocator.Temp))
                        Assert.IsTrue(AudioRenderer.Render(buffer));
                    music.GetOutputData(data, 0);
                    foreach (float v in data) { peak = Mathf.Max(peak, Mathf.Abs(v)); energy += v*v; count++; }
                    yield return null;
                }
            }
            finally { AudioRenderer.Stop(); }
            Debug.Log($"[TownMix] peak={peak} rms={System.Math.Sqrt(energy/count)} time={music.time}");
            Assert.That(peak, Is.InRange(.001f, .999f));
        }

        [UnityTest]
        public IEnumerator A_Stations_UseTheSingleAgreedImplementation()
        {
            var flow = Flow;
            Assert.IsNotNull(flow);
            // 住宅 3（grid.anthony、box.anthony、doc.diary）、教堂 3（pillar.church、box.church_key、comic.ending）、
            // 酒馆 2（sudoku.tavern、grid.tavern），外加主线的 3 块检修面板（grid.day1、grid.day2、grid.stall）。
            // 圣经由伊万赠送、只在背包里读；约伯的问题在主教的对话里，教堂里没有知识锁站点。
            Assert.AreEqual(11, flow.Content.Count, "住宅 3、教堂 3、酒馆 2、主线检修面板 3");

            var ids = new HashSet<string>();
            foreach (var station in flow.Content)
            {
                Assert.IsNotNull(station, "内容站不能为空");
                Assert.IsTrue(ids.Add(station.Id), "内容站 ID 重复：" + station.Id);
            }

            var box = Find<BoxProjectionPuzzle>(flow, "box.anthony");
            Assert.AreEqual("BoxProjectionPuzzle", box.GetType().Name, "安东尼盒必须是 #73 的积木投影，不是数独");
            Assert.AreEqual("box.anthony", box.PuzzleId);
            Assert.IsEmpty(box.RewardId, "策划没有 item.anthony_key：盒子不得发钥匙");

            var churchBox = Find<BoxProjectionPuzzle>(flow, "box.church_key");
            Assert.AreEqual("item.church_key", churchBox.RewardId, "教堂钥匙盒发放公共背包里的同一件钥匙");

            Assert.AreEqual(1, Object.FindObjectsByType<Sudoku4x4Puzzle>(FindObjectsSortMode.None).Length, "报纸数独只允许一套");
            Assert.AreEqual(0, Object.FindObjectsByType<SudokuPuzzle>(FindObjectsSortMode.None).Length, "旧的木盒数独不得再出现在正式图");
            Assert.AreEqual(0, Object.FindObjectsByType<KnowledgeLockPuzzle>(FindObjectsSortMode.None).Length, "正式图不该再有知识锁石座");
            Assert.AreEqual(0, Object.FindObjectsByType<KnowledgeLock>(FindObjectsSortMode.None).Length, "旧知识锁不得再出现在正式图");
            Assert.AreEqual(1, Object.FindObjectsByType<ColumnOrderPuzzle>(FindObjectsSortMode.None).Length, "石柱机关只允许一套");
            Assert.AreEqual(0, Object.FindObjectsByType<PillarSequencePuzzle>(FindObjectsSortMode.None).Length, "石柱不得同时挂两套实现");
            Assert.AreEqual(4, flow.PhoneClues.Length, "工位应保留四条可交互星图");
            Assert.AreEqual(1, Object.FindObjectsByType<FirstPersonController>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<Camera>().Length);
            Assert.AreEqual(1, Object.FindObjectsByType<UprightPianoPractice>().Length);
            Assert.AreEqual(1, flow.TavernDoor.OnOpenChanged.GetPersistentEventCount());
            Assert.AreEqual(1, flow.TavernDoor.OnLockedChanged.GetPersistentEventCount());
            var home = GameObject.Find("Alpha_RepairmanHouse");
            Assert.IsNotNull(home, "维修师住所应在正式图里");
            Assert.IsTrue(flow.Phone.transform.IsChildOf(home.transform));
            foreach (var renderer in home.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.TryGetComponent<MeshFilter>(out _)) continue;
                foreach (var material in renderer.sharedMaterials)
                    Assert.IsTrue(material && material.shader != null && material.shader.isSupported &&
                        (material.shader.name.StartsWith("Universal Render Pipeline/") ||
                         material.GetTag("RenderPipeline", false) == "UniversalPipeline"),
                        $"{renderer.name} 缺少可运行的 URP 材质：{(material ? material.shader.name : "空材质")}");
            }
            var interior = home.transform.Find("Building/Interior");
            Assert.That(interior, Is.Not.Null, "住所木地板与墙面绑定在同一 Interior 网格");
            Assert.That(System.Array.Exists(interior.GetComponent<MeshRenderer>().sharedMaterials,
                material => material && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap")), Is.True);
            foreach (var name in new[] { "P1 LayoutB street paving", "Clock square paving" })
            {
                var renderer = GameObject.Find(name).GetComponent<MeshRenderer>();
                foreach (var material in renderer.sharedMaterials)
                    Assert.IsNotNull(material.GetTexture("_BaseMap"), name + " 应绑定原有铺面纹理");
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator B_EveryStation_IsReachableAndOpensWithRestore()
        {
            var flow = Flow;
            var view = flow.Player.View;
            flow.Game.SetMode(GameplayMode.Explore);
            yield return AdvanceTo(flow, "box.anthony");
            var firstBox = Find<BoxProjectionPuzzle>(flow, "box.anthony");
            firstBox.Interact();
            SolveProjection(firstBox);
            yield return null;
            Assert.That(flow.Input.TopOwner, Is.EqualTo("box.anthony"), "解开盒子后剧情不能抢走还开着的面板");
            flow.Input.Pop();
            yield return FinishNarrative(flow);
            int opened = 0;

            foreach (var station in flow.Content)
            {
                var interactable = (MonoBehaviour)station.Panel ?? (MonoBehaviour)station.Comic ?? station.Grid;
                if (interactable == null) continue;   // 石柱是世界机关，按 E 直接作用在柱子上
                if (System.Array.IndexOf(flow.Story.ClockPanels, station.Id) >= 0 && !interactable.gameObject.activeInHierarchy)
                    continue; // 主线换日时才亮起，单独由 AlphaStoryPlayTests 核对。
                if (System.Array.IndexOf(flow.Story.ClockPanels, station.Id) >= 0)
                {
                    Assert.IsTrue(station.Grid.gameObject.activeInHierarchy);
                    Assert.IsTrue(station.Grid.enabled);
                    continue; // 钟面位置与视角在主线测试走实际玩家入口。
                }

                if (HasStoryGate(flow, station.Id))
                {
                    if (station.Comic != null)
                    {
                        // 结局分镜一进这一段就自己打开，主线要等它关上才继续：这里不等待，等循环里关掉它。
                        AdvanceStory(flow, station.Id);
                        float opening = Time.realtimeSinceStartup + 5f;
                        while (flow.Input.TopOwner != station.Id && Time.realtimeSinceStartup < opening) yield return null;
                    }
                    else yield return AdvanceTo(flow, station.Id);
                }
                if (station.Comic != null)
                {
                    Assert.AreEqual(station.Id, flow.Input.TopOwner, "剧情进入结局时应自动取得输入权");
                    Assert.IsTrue(station.Comic.IsOpen, "结局分镜应由剧情自动打开");
                }
                else if (station.Panel is Sudoku4x4Puzzle newspaper)
                {
                    var counterGuestSide = newspaper.transform.TransformPoint(0f, 0f, -.88f);
                    counterGuestSide.y = flow.TavernDoor.transform.position.y + .02f;
                    Place(flow.Player, counterGuestSide, newspaper.GetComponent<Collider>().bounds.center);
                    var interactor = flow.Player.GetComponent<PlayerInteractor>();
                    Assert.IsTrue(interactor.Scan(), Sightline(flow.Player));
                    Assert.AreSame(newspaper, interactor.Target);
                }
                else Assert.IsTrue(Reachable(interactable), station.Id + " 的碰撞体应能被玩家射线命中（3m 内且不在墙里）");

                yield return SettleView(flow);   // 上一个近景退出时的滑行走完，再量相机位置
                var beforeLocal = view.transform.localPosition;
                var beforeFov = view.fieldOfView;
                var beforeOrtho = view.orthographic;

                // 结局分镜在进到那一段时会自动打开——不要重复按 E。
                if (station.Id == "box.church_key")
                {
                    Assert.IsFalse(flow.Story.Dialogue.IsPlaying, "进入阶段不应自动播放钥匙盒独白");
                    Assert.IsFalse(station.Panel.IsOpen);
                }
                if (flow.Input.TopOwner != station.Id)
                {
                    if (station.Panel is Sudoku4x4Puzzle)
                        Assert.IsTrue(flow.Player.GetComponent<PlayerInteractor>().TryInteract(), "应通过报纸的实际视线交互打开");
                    else if (station.Grid != null) station.Grid.Interact();
                    else station.Panel.Interact();
                }
                yield return null;
                if (station.Id == "box.church_key" && !IsOpen(station))
                    yield return FinishChurchKeyIntro(flow, (BoxProjectionPuzzle)station.Panel);

                Assert.IsTrue(IsOpen(station), station.Id + " 按 E 后应打开");
                Assert.AreEqual(station.Id, flow.Input.TopOwner, station.Id + " 打开后应成为输入栈顶");
                if (station.Panel is Sudoku4x4Puzzle sudoku)
                {
                    for (int i = 0; i < sudoku.Data.Given.Length; i++)
                    {
                        if (sudoku.Data.Given[i] != 0) continue;
                        sudoku.Select(i);
                        sudoku.Enter(sudoku.Data.Solution[i]);
                    }
                    Assert.IsTrue(sudoku.Solved && AlphaPuzzleRuntime.Current.IsSolved("sudoku.tavern"));
                }

                flow.Input.Pop();   // ESC 等价于协调器 Pop
                yield return null;
                Assert.IsFalse(IsOpen(station), station.Id + " 退出后应关闭");
                yield return SettleView(flow);   // 退出时镜头从近景滑回头部
                Assert.AreEqual(beforeFov, view.fieldOfView, .01f, station.Id + " 退出后 FOV 应恢复");
                Assert.AreEqual(beforeOrtho, view.orthographic, station.Id + " 退出后投影模式应恢复");
                Assert.Less(Vector3.Distance(beforeLocal, view.transform.localPosition), .001f,
                    station.Id + " 退出后相机应回到玩家头部");
                opened++;
            }

            Assert.AreEqual(flow.Content.FindAll(station => System.Array.IndexOf(flow.Story.ClockPanels, station.Id) < 0 &&
                (station.Panel != null || station.Grid != null || station.Comic != null)).Count, opened);
            yield break;
        }

        [UnityTest]
        public IEnumerator C_Bag_OpensOverPuzzle_AndFreezesLowerPanel()
        {
            var flow = Flow;
            flow.Game.SetMode(GameplayMode.Explore);
            yield return AdvanceTo(flow, "box.anthony");
            var box = Find<BoxProjectionPuzzle>(flow, "box.anthony");

            box.Interact();
            yield return null;
            Assert.IsTrue(box.IsOpen);

            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Press(keyboard, Key.B);
                Assert.IsTrue(flow.Bag.IsOpen, "谜题里按 B 应打开随身资料");
                Assert.AreEqual("bag", flow.Input.TopOwner);
                Assert.AreEqual(2, flow.Input.Depth, "B 只压入一层");
                Assert.IsTrue(box.InputSuspended);

                yield return Press(keyboard, Key.Escape);
                Assert.IsFalse(flow.Bag.IsOpen);
                Assert.IsFalse(box.InputSuspended);
                Assert.IsTrue(box.IsOpen);

                yield return Press(keyboard, Key.Escape);
                Assert.IsFalse(box.IsOpen);
                Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            yield break;
        }

        [UnityTest]
        public IEnumerator D_InnerDoor_OnlyReadsChurchKeyFromPublicInventory()
        {
            var flow = Flow;
            var church = GameObject.Find("Alpha_ChurchNave");
            Assert.IsNotNull(church);
            var door = church.GetComponentInChildren<HouseDoor>(true);
            Assert.IsNotNull(door);
            Assert.AreEqual("item.church_key", door.KeyId, "内室门查的必须是公共背包里的那把钥匙");

            Assert.IsFalse(door.SetOpen(true), "没有钥匙时门应保持锁着");
            Assert.IsFalse(door.IsOpen);

            flow.Game.SetMode(GameplayMode.Explore);
            yield return AdvanceTo(flow, "box.anthony");
            var anthony = Find<BoxProjectionPuzzle>(flow, "box.anthony");
            anthony.Interact();
            SolveProjection(anthony);
            flow.Input.Pop();
            var diary = FindDocument(flow, "doc.diary");
            Assert.IsTrue(diary.gameObject.activeInHierarchy);
            yield return SettleView(flow);
            float exploreFov = flow.Player.View.fieldOfView;
            diary.Interact();
            while (flow.Input.ViewGliding) yield return null;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Press(keyboard, Key.Escape);
                Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
                diary.Interact();
                Assert.IsTrue(diary.IsOpen);
                yield return Press(keyboard, Key.Escape);
                yield return SettleView(flow);
                Assert.IsFalse(diary.IsOpen);
                Assert.IsFalse(flow.Input.ViewGliding);
                Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
                Assert.AreEqual(exploreFov, flow.Player.View.fieldOfView, .05f);
            }
            finally { InputSystem.RemoveDevice(keyboard); }

            diary.Interact();
            yield return ReadCover(flow);
            yield return TurnDiaryPages(flow, diary);
            Assert.IsTrue(flow.Inventory.HasClue("clue.box_projection"));
            flow.Input.Pop();
            yield return AdvanceTo(flow, "box.church_key");
            var keyBox = Find<BoxProjectionPuzzle>(flow, "box.church_key");
            Assert.IsFalse(keyBox.TargetRevealed, "读到日记只记线索，教堂盒不得自动显示目标轮廓");
            Assert.IsFalse(flow.Story.Dialogue.IsPlaying, "进入 church.key 阶段不得自动播放钥匙盒独白");
            Assert.IsFalse(keyBox.IsOpen);
            keyBox.Interact();
            yield return FinishChurchKeyIntro(flow, keyBox);
            SolveProjection(keyBox);
            flow.Input.Pop();
            Assert.IsTrue(flow.Inventory.HasReward("item.church_key"), "正常完成盒子投影必须发钥匙");
            // bf1bce13 起内室门还要等主教收尾对话（outro.church.key）；把这段真实演出走完。
            yield return FinishNarrative(flow);
            // 到 church.return 后还要与主教完成收尾对话才会发 outro.church.key（完整走法见 ChurchChain）。
            // 本用例只验 door 的钥匙来源，故直接记上已由那段对话确认的收尾事件并落盘。
            Assert.AreEqual("church.return", flow.Story.StageId);
            AlphaPuzzleRuntime.Current.AddEvent(AlphaStoryDirector.OutroKey("church.key"));
            Assert.IsTrue(flow.Save());
            Assert.IsTrue(door.SetOpen(true), "拿到公共背包里的钥匙并听完主教收尾后门应能打开");
            Assert.IsTrue(door.IsOpen);
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            Assert.IsTrue(Flow.Inventory.HasReward("item.church_key"));
            Assert.IsTrue(Flow.Inventory.HasClue("clue.box_projection"));
            Assert.IsFalse(Find<BoxProjectionPuzzle>(Flow, "box.church_key").TargetRevealed, "恢复后线索也不得把教堂盒目标显示出来");
            Assert.IsTrue(GameObject.Find("Alpha_ChurchNave").GetComponentInChildren<HouseDoor>().SetOpen(true));
        }

        [UnityTest]
        public IEnumerator E_ItemsCluesReads_AreSavedAndRestoredOnColdStart()
        {
            var flow = Flow;
            flow.Inventory.Grant("item.church_key");
            flow.Inventory.RememberClue("clue.box_projection");
            var diary = FindDocument(flow, "doc.diary");
            flow.Inventory.Record(diary.Data);
            AlphaPuzzleRuntime.Current.MarkSolved("box.anthony");
            // 内室门的 RequiredEvent 已在 bf1bce13 成为第二道门禁；这份存档代表已听完主教收尾。
            AlphaPuzzleRuntime.Current.AddEvent(AlphaStoryDirector.OutroKey("church.key"));
            Assert.IsTrue(flow.Save(), "保存应成功");
            Assert.IsTrue(AlphaProgressFile.Exists);

            var json = File.ReadAllText(AlphaProgressFile.Path);
            StringAssert.Contains("item.church_key", json);
            StringAssert.Contains("clue.box_projection", json);
            StringAssert.Contains("doc.diary", json);

            AlphaPuzzleRuntime.ResetSession();      // 模拟进程重启
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;

            var inventory = Object.FindAnyObjectByType<PuzzleInventory>();
            Assert.IsNotNull(inventory);
            Assert.IsTrue(inventory.HasReward("item.church_key"), "冷启动后物品应从存档恢复");
            Assert.IsTrue(inventory.HasClue("clue.box_projection"), "线索应恢复");
            Assert.AreEqual(1, inventory.Documents.Count, "已读资料应恢复一份");

            var door = GameObject.Find("Alpha_ChurchNave").GetComponentInChildren<HouseDoor>(true);
            Assert.IsTrue(door.SetOpen(true), "恢复后的钥匙应立即能开内室门");
            door.SetOpen(false);

            var restoredDiary = FindDocument(Flow, "doc.diary");
            Assert.IsTrue(restoredDiary.gameObject.activeInHierarchy, "盒已解开时日记应已出现");
        }

        [UnityTest]
        public IEnumerator F_CaptureTourShots()
        {
            var flow = Flow;
            var player = flow.Player;
            var cam = player.View;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "AlphaTour"));
            Directory.CreateDirectory(dir);

            yield return null;
            Capture(cam, Path.Combine(dir, "t01-spawn.jpg"));

            Place(player, new Vector3(29f, 4.27f, 16.5f), new Vector3(34f, 7.3f, 24f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t02-clock-square.jpg"));

            Place(player, new Vector3(34f, 4.27f, 31f), new Vector3(34f, 6f, 44f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t03-church-nave.jpg"));

            Place(player, new Vector3(22.8f, .06f, -5.0f), new Vector3(22.8f, 1.3f, -9.8f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t04-house-front.jpg"));

            Place(player, new Vector3(23.0f, .06f, -10.6f), new Vector3(23f, .9f, -12.6f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t05-house-box.jpg"));

            // 积木盒近景：镜头留在场景里推到桌前压平，连房间一起拍下来。先拍合着的盒子，再拍升起的托盘。
            yield return AdvanceTo(flow, "box.anthony");
            var box = Find<BoxProjectionPuzzle>(flow, "box.anthony");
            // 桌面全景：日记在盒左、书排在盒右，都坐在桌面上。
            Transform house = box.transform;
            while (house != null && house.name != "Alpha_AnthonyHouse") house = house.parent;
            var desk = house.Find("Furniture").GetComponentsInChildren<Transform>().Single(t => t.name.StartsWith("desk "));
            Vector3 facing = Vector3.ProjectOnPlane(desk.forward, Vector3.up).normalized;
            Place(player, house.Find("Anchor_Desk").position + facing * .35f, box.transform.position + Vector3.up * .02f);
            yield return null;
            Capture(cam, Path.Combine(dir, "t05a-house-desk.jpg"));

            box.Interact();
            yield return new WaitForSecondsRealtime(1.2f);
            Capture(cam, Path.Combine(dir, "t05b-house-box-closed.jpg"));
            box.OpenTray();
            yield return new WaitForSecondsRealtime(1.6f);
            Capture(cam, Path.Combine(dir, "t05c-house-box-open.jpg"));
            flow.Input.Pop();

            // 日记阅读页：两张纸页按原比例铺满，正文落在纸内。
            var diary = FindDocument(flow, "doc.diary");
            diary.gameObject.SetActive(true);
            diary.Interact();
            while (flow.Input.ViewGliding) yield return null;
            Capture(cam, Path.Combine(dir, "t05-cover.jpg"));
            yield return ReadCover(flow);
            yield return new WaitForSecondsRealtime(.4f);
            Capture(cam, Path.Combine(dir, "t05d-house-diary.jpg"));
            diary.ShowPage(1);
            yield return null;
            Capture(cam, Path.Combine(dir, "t05e-house-diary-clue.jpg"));
            flow.Input.Pop();

            Place(player, new Vector3(10f, .06f, -8.6f), new Vector3(10f, .4f, -3f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t06-tavern-entry.jpg"));

            Place(player, new Vector3(5.7f, -2.7f, -2.4f), new Vector3(5.7f, -2.1f, -1.6f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t07-tavern-newspaper.jpg"));

            Place(player, new Vector3(34f, 4.27f, 40.2f), new Vector3(36.3f, 5.3f, 42.2f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t08-job-lectern.jpg"));

            Place(player, new Vector3(35.7f, 4.27f, 19f), new Vector3(34.6f, 7.4f, 22f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t09-clock.jpg"));

            Place(player, new Vector3(42f, 4.27f, 35f), new Vector3(54f, 9f, 48f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t10-industry.jpg"));

            Place(player, new Vector3(-14f, .09f, -5.05f), new Vector3(8f, .27f, -5.1f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t11-lower-street.jpg"));
            Place(player, new Vector3(19.4f, .09f, -1.9f), new Vector3(24f, 3.2f, 10f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t12-town-stairs.jpg"));
            Place(player, new Vector3(-12.5f, .09f, -4.77f), new Vector3(-12.87f, 1.63f, -7.5f));
            yield return null;
            Capture(cam, Path.Combine(dir, "t13-repairman-house.jpg"));

            Debug.Log("[AlphaContent] 巡检截图写入 " + dir);
        }

        [UnityTest]
        public IEnumerator G_WalkFromBedroomThroughTavernToChurch()
        {
            var flow = Flow;
            yield return AdvanceTo(flow, "tavern.door");
            var player = flow.Player;
            var interactor = player.GetComponent<PlayerInteractor>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var footsteps = player.GetComponent<SurfaceFootsteps>();
            var home = GameObject.Find("Alpha_RepairmanHouse").GetComponent<RepairmanResidence>();
            var surfaces = new HashSet<string>();
            var heardTavernWood = false;
            var tavernHall = GameObject.Find("P0_BasementBar").transform;
            var heardHomeWood = false;
            footsteps.StepPlayed += (floor, clip) =>
            {
                surfaces.Add(floor.name);
                heardTavernWood |= floor.transform.IsChildOf(tavernHall) && clip.name.StartsWith("WoodStep");
                heardHomeWood |= floor.transform.IsChildOf(home.transform) && clip.name.StartsWith("WoodStep");
            };
            try
            {
                Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Explore));
                var before = player.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                float deadline = Time.realtimeSinceStartup + .6f;
                while (Vector3.Distance(before, player.transform.position) <= .12f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(Vector3.Distance(before, player.transform.position), Is.GreaterThan(.1f));
                player.enabled = false; // 路线由正常 MoveInput 和 CharacterController 行走，保持键盘 E/B/Esc 更新。
                yield return LayoutBLoopTests.LeaveBedroom(player, home);
                // 航点写 -3.80 是站在关着的门里：角色半径 0.3 m、门在 -3.6 一线，最多只能贴到 -3.91。
                // 门要在这里之后才按 E 打开，所以停在门前一拍就行。
                yield return LayoutBLoopTests.WalkToTavern(flow, home);
                Assert.That(player.transform.position.y, Is.LessThan(-1.9f), "应下到酒馆门前平台");

                string routeEvidence = Path.Combine(Application.dataPath, "../Logs/AlphaTour");
                var gate = flow.Content.Find(station => station.Id == "grid.tavern").Grid;
                var leaf = flow.TavernDoor.Hinges[0].Find("Leaf").GetComponent<BoxCollider>();
                Aim(player, leaf.bounds.center + Vector3.up * .24f);
                Assert.IsTrue(interactor.Scan());
                Assert.AreSame(flow.TavernDoor, interactor.Target);
                yield return Press(keyboard, Key.E);
                Assert.That(gate.IsOpen);
                Capture(player.View, Path.Combine(routeEvidence, "route-00-tavern-lock.jpg"));
                yield return Drag(mouse, player.View, gate, 0, 0, 0, 1, 1, 1, 1, 2, 1, 3, 2, 3, 2, 4, 3, 4, 3, 3, 3, 2, 2, 2, 2, 1, 3, 1, 3, 0);
                Assert.That(gate.Solved);
                Assert.That(flow.TavernDoor.Locked, Is.False);
                Capture(player.View, Path.Combine(routeEvidence, "route-00-tavern-lock-connected.jpg"));
                yield return Press(keyboard, Key.Escape);
                Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Explore));
                Assert.That(gate.gameObject.activeSelf, Is.False);
                Aim(player, leaf.bounds.center + Vector3.up * .16f);
                Assert.IsTrue(interactor.Scan(), "退出锁面后应能瞄准实体门扇");
                Assert.AreSame(flow.TavernDoor, interactor.Target);
                yield return Press(keyboard, Key.E);
                yield return new WaitForSeconds(1f);
                Assert.That(flow.TavernDoor.IsOpen);
                yield return Walk(player, (10, -3.0f), (10, -1.3f));
                Assert.That(player.transform.position.y, Is.EqualTo(-2.7f).Within(.12f));
                Aim(player, new Vector3(5.7f, -1.88f, -1.7f));
                Capture(player.View, Path.Combine(routeEvidence, "route-01-tavern.jpg"));

                yield return Walk(player, (10, -3.0f), (10, -8.1f), (10, -8.7f), (12f, -8.7f),
                    (13f, -3f), (18.5f, -3f), (22.35f, -7.3f));
                var houseGrid = flow.Content.Find(station => station.Id == "grid.anthony");
                Aim(player, houseGrid.Grid.Face.position);
                Assert.IsTrue(interactor.Scan(), "住宅连线锁应能从门廊外瞄准");
                Assert.AreSame(houseGrid.Grid, interactor.Target);
                yield return Press(keyboard, Key.E);
                Assert.That(houseGrid.Grid.IsOpen);
                yield return Drag(mouse, player.View, houseGrid.Grid, 0, 0, 1, 0, 1, 1, 1, 2, 0, 2, 0, 3, 1, 3, 2, 3, 2, 2, 3, 2, 3, 3);
                Assert.That(houseGrid.Grid.Solved && !houseGrid.DoorToUnlock.IsLocked);
                yield return Press(keyboard, Key.Escape);
                // 门这时还关着：先走到门前平台上瞄准，开锁后按 E，再穿门进屋。
                // 原先两个航点直接穿过门洞，物理上走不过去（角色会停在门扇外 0.3 m）。
                yield return Walk(player, (23.4f, -7.35f));
                var houseDoor = houseGrid.DoorToUnlock;
                Aim(player, houseDoor.Leaf.GetComponentInChildren<BoxCollider>().bounds.center);
                Assert.IsTrue(interactor.Scan(), $"住宅门扇应能从门廊内瞄准。{Sightline(player)}");
                Assert.AreSame(houseDoor, interactor.Target);
                yield return Press(keyboard, Key.E);
                yield return new WaitForSeconds(.65f);
                Assert.That(houseDoor.IsOpen);
                yield return Walk(player, (23.4f, -10.6f), (23.4f, -8.0f), (23.4f, -6.4f),
                    (20f, 1f), (20f, 12f), (23f, 14.6f), (26f, 14.6f), (29f, 16.5f), (35f, 19.4f));
                // 钟上的检修面板只在轮到的那一天亮着；这条路线是走路，广场拍钟楼。
                Capture(player.View, Path.Combine(routeEvidence, "route-02-clock-square.jpg"));
                yield return Walk(player, (29f, 19.4f), (29f, 25.4f), (34f, 26.6f), (34f, 33.2f));
                Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.22f), "应从平面广场走到教堂外。");
                Aim(player, new Vector3(34f, 6.0f, 46.5f));
                Capture(player.View, Path.Combine(routeEvidence, "route-03-church.jpg"));
                Assert.IsTrue(heardHomeWood, "住所木地板应播放对应的木板脚步。");
                Assert.IsTrue(heardTavernWood, "酒馆木地板应播放对应的木板脚步。");
                Assert.That(surfaces, Does.Contain("Clock square paving"));
                yield return Walk(player, (34f, 26.4f), (29f, 25.2f), (29f, 17.0f),
                    (26.2f, 13.7f), (16.3f, 13.7f), (16.3f, -1.1f));
                Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.16f), "西侧道路应接回主街。");
            }
            finally
            {
                player.enabled = true;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        static IEnumerator Walk(FirstPersonController player, params (float X, float Z)[] path)
        {
            foreach (var (x, z) in path)
            {
                var goal = new Vector2(x, z);
                for (int step = 0; step < 1000; step++)
                {
                    var at = player.transform.position;
                    var delta = goal - new Vector2(at.x, at.z);
                    if (delta.magnitude <= .095f) break;
                    var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                    player.MoveInput(new Vector2(local.x, local.z), 1f / 60f);
                    if (step == 999)
                    {
                        var center = player.Body.bounds.center;
                        var direction = new Vector3(delta.x, 0f, delta.y).normalized;
                        var capsuleInset = Vector3.up * (player.Body.height * .5f - player.Body.radius);
                        var hit = Physics.CapsuleCastAll(center - capsuleInset, center + capsuleInset, player.Body.radius - .025f,
                            direction, .8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        var touching = Physics.OverlapCapsule(center - capsuleInset, center + capsuleInset,
                            player.Body.radius + .05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        Assert.Fail($"无法从 {at:F2} 走到 {goal:F2}。前方 {string.Join(", ", System.Array.ConvertAll(hit, h => h.collider.name + "@" + h.collider.bounds.center.ToString("F1") + "x" + h.collider.bounds.size.ToString("F1")))}。" +
                            $"接触 {string.Join(", ", System.Array.ConvertAll(touching, c => c.name + "@" + c.bounds.center.ToString("F1")))}。");
                    }
                    yield return null;
                }
            }
        }

        static void Aim(FirstPersonController player, Vector3 target)
        {
            var eye = player.View.transform.position;
            var direction = target - eye;
            player.transform.rotation = Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z));
            player.RestoreLook(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
        }

        static string Sightline(FirstPersonController player)
        {
            var eye = player.View.transform;
            bool hit = Physics.Raycast(eye.position, eye.forward, out var result, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return $"脚点 {player.transform.position:F2}，相机 {eye.position:F2}，方向 {eye.forward:F2}，命中 {(hit ? result.collider.name : "无")}。";
        }

        /// <summary>近景进出各有一段镜头滑行；量相机位置前先等它停稳。</summary>
        static IEnumerator SettleView(AlphaMainlineFlow flow)
        {
            // ViewBlending 结束后还有步态产生的毫米级镜头 bob（GaitPhase 渐归零）。
            // 等它一起停稳，否则测“相机回位”时会被残留 bob 误判。
            for (int frame = 0; frame < 180 && (flow.Player.ViewBlending || Mathf.Abs(flow.Player.GaitPhase) > .01f); frame++)
                yield return null;
        }

        internal static IEnumerator Drag(Mouse mouse, Camera view, GridLinePanel grid, params int[] xy)
        {
            // 按 E 后镜头要先推到面板前；推的过程中屏幕坐标每帧都在变，等它停稳再取点。
            var input = Object.FindAnyObjectByType<AlphaInputCoordinator>();
            while (input != null && input.ViewGliding) yield return null;
            Vector2 position = default;
            for (int i = 0; i < xy.Length; i += 2)
            {
                position = view.WorldToScreenPoint(grid.WorldNode(new Vector2Int(xy[i], xy[i + 1])));
                if (i == 0)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                    yield return null;
                }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
        }

        // ————————————————————————————— 工具 —————————————————————————————

        static T Find<T>(AlphaMainlineFlow flow, string id) where T : class
        {
            foreach (var station in flow.Content)
            {
                if (station.Id != id) continue;
                if (station.Panel is T panel) return panel;
                if (station.Columns is T columns) return columns;
            }
            Assert.Fail("找不到内容站 " + id);
            return null;
        }

        static ItemExamine FindDocument(AlphaMainlineFlow flow, string id)
        {
            foreach (var station in flow.Content)
                if (station.Id == id && station.Panel is ItemExamine examine) return examine;
            Assert.Fail("找不到读物站 " + id);
            return null;
        }

        static bool IsOpen(AlphaMainlineFlow.ContentStation station) =>
            station.Comic != null ? station.Comic.IsOpen : station.Grid != null ? station.Grid.IsOpen : station.Panel.IsOpen;

        static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>
        /// 按玩家实际能做的搬法（整摞贴着托盘，沿排或列一格一格滑进空格）搜一条解法并逐格提交：
        /// 剧情测试里解开的盒子，玩家在近景里自己也能解开。
        /// </summary>
        internal static void SolveProjection(BoxProjectionPuzzle box)
        {
            Assert.That(box.IsOpen);
            if (!box.TrayOpened) box.OpenTray();
            var size = box.Data.Size;
            int columns = size.x * size.z;
            var start = new int[columns];
            foreach (var cell in box.Rules.Snapshot()) start[cell.x + size.x * cell.z]++;
            var goalFront = new int[size.x];
            var goalSide = new int[size.z];
            foreach (var cell in box.Data.Target)
            {
                goalFront[cell.x] = Mathf.Max(goalFront[cell.x], cell.y + 1);
                goalSide[cell.z] = Mathf.Max(goalSide[cell.z], cell.y + 1);
            }

            // 积木都是实心的一摞，正面 / 侧面轮廓就是每列的高度：数一数对不上的列。
            int Score(int[] heights)
            {
                int mismatch = 0;
                for (int a = 0; a < size.x; a++)
                {
                    int front = 0;
                    for (int b = 0; b < size.z; b++) front = Mathf.Max(front, heights[a + size.x * b]);
                    if (front != goalFront[a]) mismatch++;
                }
                for (int a = 0; a < size.z; a++)
                {
                    int side = 0;
                    for (int x = 0; x < size.x; x++) side = Mathf.Max(side, heights[x + size.x * a]);
                    if (side != goalSide[a]) mismatch++;
                }
                return mismatch;
            }

            string Key(int[] heights)
            {
                var text = new char[columns];
                for (int i = 0; i < columns; i++) text[i] = (char)('0' + heights[i]);
                return new string(text);
            }

            string first = Key(start);
            var best = new Dictionary<string, int> { [first] = 0 };
            var parent = new Dictionary<string, (string previous, int from, int to)>();
            var frontier = new List<(int rank, int cost, int[] heights)> { (Score(start), 0, start) };
            string goal = null;
            while (goal == null)
            {
                Assert.That(frontier.Count, Is.GreaterThan(0), "按整摞滑动的规则解不开：题面无解。");
                int pick = 0;
                for (int i = 1; i < frontier.Count; i++)
                    if (frontier[i].rank < frontier[pick].rank) pick = i;
                var current = frontier[pick];
                frontier.RemoveAt(pick);
                int cost = current.cost + 1;
                string previous = Key(current.heights);
                foreach (int step in new[] { 1, -1, size.x, -size.x })
                for (int from = 0; from < columns && goal == null; from++)
                {
                    int to = from + step;
                    if (current.heights[from] == 0 || to < 0 || to >= columns || current.heights[to] != 0) continue;
                    if ((step == 1 || step == -1) && from / size.x != to / size.x) continue;   // 不跨排
                    var next = (int[])current.heights.Clone();
                    next[to] = next[from];
                    next[from] = 0;
                    string key = Key(next);
                    if (best.TryGetValue(key, out int known) && known <= cost) continue;
                    best[key] = cost;
                    parent[key] = (previous, from, to);
                    int rank = Score(next);
                    if (rank == 0) goal = key;
                    else frontier.Add((cost + rank, cost, next));
                }
            }

            var moves = new List<(int from, int to)>();
            for (string key = goal; key != first; key = parent[key].previous) moves.Add((parent[key].from, parent[key].to));
            moves.Reverse();
            foreach (var (from, to) in moves)
                Assert.That(box.Move(new Vector3Int(from % size.x, 0, from / size.x), new Vector3Int(to % size.x, 0, to / size.x),
                    out var reason), Is.True, reason);
            Assert.That(box.Solved);
        }

        internal static IEnumerator ReadDiary(AlphaMainlineFlow flow)
        {
            var diary = FindDocument(flow, "doc.diary");
            Assert.IsTrue(diary.gameObject.activeInHierarchy);
            diary.Interact();
            yield return ReadCover(flow);
            yield return null;
            yield return TurnDiaryPages(flow, diary);
            flow.Input.Pop();
            yield return FinishNarrative(flow);
        }

        static IEnumerator TurnDiaryPages(AlphaMainlineFlow flow, ItemExamine diary)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                for (int page = 1; page < diary.Data.Pages.Length; page++)
                    yield return Press(keyboard, Key.RightArrow);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            Assert.IsTrue(AlphaPuzzleRuntime.Current.HasEvent("read.done." + diary.Data.Id));
            Assert.IsTrue(AlphaPuzzleRuntime.Current.HasRead(diary.Data.Id));
            Assert.IsTrue(flow.Inventory.HasClue("clue.box_projection"));
        }

        /// <summary>首次用教堂钥匙盒时会先播一段独白；驱动到独白自然结束并等盒子打开。</summary>
        internal static IEnumerator FinishChurchKeyIntro(AlphaMainlineFlow flow, BoxProjectionPuzzle box)
        {
            var dialogue = flow.Story.Dialogue;
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!box.IsOpen && Time.realtimeSinceStartup < deadline)
            {
                if (dialogue.IsPlaying) dialogue.Advance();
                yield return null;
            }
            Assert.IsTrue(box.IsOpen, "教堂钥匙盒独白结束后应打开盒子");
        }

        static IEnumerator ReadCover(AlphaMainlineFlow flow)
        {
            while (flow.Input.ViewGliding) yield return null;
            Assert.IsNotNull(GameObject.Find("Diary cover"));
            Assert.AreEqual(40f, flow.Player.View.fieldOfView, .05f);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try { yield return Press(keyboard, Key.E); }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        /// <summary>这个站是不是某个阶段的完成条件（阶段 Id 或要求 Id 都算）。</summary>
        static bool HasStoryGate(AlphaMainlineFlow flow, string id)
        {
            var story = flow.Story.Story;
            if (story.IndexOf(id) >= 0) return true;
            foreach (var stage in story.Stages)
                if (stage.Require.Id == id) return true;
            return false;
        }

        /// <summary>把剧情补到某一段：此前每段的完成条件都记上，旁白与收尾当作已经播过。</summary>
        internal static void AdvanceStory(AlphaMainlineFlow flow, string stageId)
        {
            var story = flow.Story.Story;
            var state = AlphaPuzzleRuntime.Current;
            int target = story.IndexOf(stageId);
            if (target < 0)
                for (int i = 0; i < story.Stages.Length; i++)
                    if (story.Stages[i].Require.Id == stageId) { target = i; break; }
            Assert.GreaterOrEqual(target, 0, "日程表里没有阶段 " + stageId);
            for (int i = 0; i < target; i++)
            {
                var stage = story.Stages[i];
                var require = stage.Require;
                if (require.Kind == AlphaStoryKind.Event) state.AddEvent(require.Id);
                else if (require.Kind == AlphaStoryKind.Read)
                {
                    // 已读资料在落盘时以背包为准：只写会话会被下一次自动存档抹掉。
                    state.AddRead(require.Id);
                    var document = FindDocument(flow, require.Id);
                    if (document != null) flow.Inventory.Record(document.Data);
                    var read = flow.Content.Find(item => item.Id == require.Id);
                    if (read != null && !string.IsNullOrEmpty(read.ClueId))
                    {
                        flow.Inventory.RememberClue(read.ClueId);
                        foreach (var hidden in flow.Content)
                            if (hidden.Id != "box.church_key" && hidden.RevealIfClue == read.ClueId && hidden.Panel is BoxProjectionPuzzle box) box.RevealTarget(true);
                    }
                }
                else state.MarkSolved(require.Id);
                state.AddEvent(AlphaStoryDirector.IntroKey(stage.Id));
                state.AddEvent(AlphaStoryDirector.OutroKey(stage.Id));
                state.AddEvent(AlphaStoryDirector.PagesKey(stage.Id));
            }
        }

        /// <summary>补到某一段并等主线把这一段的开场走完。</summary>
        internal static IEnumerator AdvanceTo(AlphaMainlineFlow flow, string stageId)
        {
            var story = flow.Story.Story;
            int target = System.Array.FindIndex(story.Stages, s=>s.Id==stageId || s.Require.Id==stageId);
            if (target > story.IndexOf("anthony.diary") && !AlphaPuzzleRuntime.Current.HasEvent("read.done.doc.diary"))
            {
                yield return SolveBoxAndReadDiary(flow);
            }
            AdvanceStory(flow, stageId);
            yield return FinishNarrative(flow);
        }

        static IEnumerator SolveBoxAndReadDiary(AlphaMainlineFlow flow)
        {
            if (!AlphaPuzzleRuntime.Current.IsSolved("box.anthony"))
            {
                AdvanceStory(flow, "box.anthony");
                yield return FinishNarrative(flow);
                var box = Find<BoxProjectionPuzzle>(flow, "box.anthony");
                box.Interact();
                SolveProjection(box);
                flow.Input.Pop();
            }
            yield return FinishNarrative(flow);
            yield return ReadDiary(flow);
        }

        internal static IEnumerator FinishNarrative(AlphaMainlineFlow flow)
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (flow.Story != null && flow.Story.Busy && Time.realtimeSinceStartup < deadline)
            {
                if (flow.Input.TopOwner == "dialogue") flow.Story.Dialogue.Advance();
                if (flow.Story.Dialogue.WaitingChoice)
                {
                    if (flow.Story.Dialogue.CanContinue) flow.Story.Dialogue.ChooseContinue();
                    else flow.Story.Dialogue.Choose(flow.Story.Dialogue.Current.Choices.Length - 1);
                }
                if (flow.Story.Dialogue.Hud.PageShown) flow.Story.Dialogue.Hud.RequestPageTurn();
                yield return null;
            }
            Assert.That(flow.Story == null || !flow.Story.Busy, Is.True,
                $"主线进场后应归还控制权（阶段 {flow.Story?.StageId}，层 {flow.Input?.TopOwner}，对话 {flow.Story?.Dialogue?.IsPlaying}，页 {flow.Story?.Dialogue?.Hud?.PageShown}，选择 {flow.Story?.Dialogue?.WaitingChoice}）");
            // 旁白层退出可能比 Busy 落回晚一帧；等输入栈真正清空再断言，避免全量套件帧率变化造成的假失败。
            for (int guard = 0; guard < 120 && flow.Input.Depth > 0; guard++) yield return null;
            Assert.That(flow.Input.Depth, Is.Zero, $"输入栈应清空（阶段 {flow.Story?.StageId}，层 {flow.Input?.TopOwner}）");
        }

        [UnityTest]
        public IEnumerator MainlineAdvancesOnlyAfterTheSolvedPanelCloses()
        {
            var flow = Flow;
            Assert.That(flow.Story.StageId, Is.EqualTo("day1"));
            var panel = flow.Content.Find(station => station.Id == "grid.day1").Grid;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                panel.Interact();
                Assert.That(panel.IsOpen);
                yield return Drag(mouse, flow.Player.View, panel, 0, 0, 1, 0, 1, 1, 2, 1, 3, 1, 3, 2, 3, 3);
                Assert.That(panel.Solved);
                for (int frame = 0; frame < 4; frame++) yield return null;
                Assert.That(flow.Input.TopOwner, Is.EqualTo("grid.day1"));
                Assert.That(flow.Story.StageId, Is.EqualTo("day1"));

                flow.Input.Pop();
                yield return FinishNarrative(flow);
                Assert.That(panel.IsOpen, Is.False);
                Assert.That(flow.Story.StageId, Is.EqualTo("day2"));
                Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Explore));

                var second = flow.Content.Find(station => station.Id == "grid.day2").Grid;
                second.Interact();
                yield return Drag(mouse, flow.Player.View, second, 0, 3, 1, 3, 2, 3, 2, 2, 2, 1, 1, 1, 1, 0, 2, 0, 3, 0, 3, 1);
                Assert.That(second.Solved);
                flow.Input.Pop();
                // 第三天停摆是过场：旁白、故事页、电话阶段接在一起，中间不要求玩家再解面板。
                yield return FinishNarrative(flow);
                Assert.That(flow.Story.StageId, Is.EqualTo("call"));
                Assert.That(AlphaPuzzleRuntime.Current.HasEvent("grid.stall"), Is.True);
                Assert.That(flow.Content.Find(station => station.Id == "grid.stall").Grid.gameObject.activeSelf, Is.False);
                Assert.That(AlphaPuzzleRuntime.Current.HasEvent(AlphaStoryDirector.PagesKey("stall")), Is.True, "停摆后应播完两页故事");
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Day1Outro_ShowsWholeOriginalParagraph_ThenDay2StartsWithPendingCommitted()
        {
            var flow = Flow;
            var state = AlphaPuzzleRuntime.Current;
            var outro = Resources.Load<AlphaDialogueScript>("AlphaStory/D_day1.outro");
            Assert.IsNotNull(outro);
            Assert.AreEqual(1, outro.Lines.Length, "第一天收尾原稿本来就只有这一段" );
            StringAssert.Contains("大家都说这是好事。", outro.Lines[0].Text, "整段三句要在同一条里，不能只显示第一句");
            Assert.AreEqual("day1", flow.Story.StageId);
            state.MarkSolved("grid.day1");
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!flow.Story.Dialogue.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(flow.Story.Dialogue.IsPlaying, "修完第一天巨钟后应进入当天收尾对话");
            Assert.AreEqual(outro.Lines[0].Text, flow.Story.Dialogue.Current.Text, "收尾要播完整原稿段落（含最后一句）");
            yield return FinishNarrative(flow);
            Assert.AreEqual("day2", flow.Story.StageId);
            Assert.IsTrue(state.HasEvent(AlphaStoryDirector.OutroKey("day1")), "day1 收尾完成已提交");
            Assert.IsTrue(state.HasEvent(AlphaStoryDirector.IntroKey("day2")), "day2 开场已播完，没有掉开场");
            Assert.IsFalse(state.IsPending(AlphaStoryDirector.OutroKey("day1")), "day1 待播检查点应已提交");
            Assert.IsFalse(state.IsPending(AlphaStoryDirector.IntroKey("day2")), "day2 待播检查点应已提交");
            Assert.IsFalse(flow.Story.Dialogue.IsPlaying);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);
            Assert.AreEqual(AlphaWorldPeriod.Normal, flow.Story.Mood != null ? flow.Story.Mood.Period : AlphaWorldPeriod.Normal);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnthonyTakesTurnsWithPlayer() => CheckConversation("anthony.talk", "anthony");

        [UnityTest, Timeout(120000)]
        public IEnumerator IvanTakesTurnsWithPlayer() => CheckConversation("tavern.talk2", "ivan");

        static IEnumerator AdvanceToSpeaker(AlphaDialogueRunner dialogue, string speaker)
        {
            for (int guard = 0; guard < 30 && dialogue.IsPlaying; guard++)
            {
                if (dialogue.Current != null && dialogue.Current.Speaker == speaker) yield break;
                if (!dialogue.LineComplete) dialogue.Advance();
                dialogue.Advance();
                yield return null;
            }
            Assert.IsTrue(dialogue.IsPlaying, "对话应仍在进行");
            Assert.AreEqual(speaker, dialogue.Current.Speaker, "应轮到指定说话人");
        }

        static IEnumerator CheckConversation(string stage, string person)
        {
            var flow = Flow;
            yield return AdvanceTo(flow, stage);
            var npc = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Single(actor => actor.PersonId == person);
            var acting = npc.GetComponent<CharacterActing>();
            var dialogue = flow.Story.Dialogue;
            var face = npc.GetComponentsInChildren<SkinnedMeshRenderer>()
                .First(r => r.sharedMesh.GetBlendShapeIndex("jawOpen") >= 0 && r.name.Contains("Body"));
            int jaw = face.sharedMesh.GetBlendShapeIndex("jawOpen");
            bool shots = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-characterHqShots") >= 0;
            npc.Interact();
            // 原稿校正后 ivan.2 以维修师的两句问话开场；先走到该人物第一次说话的那一行。
            yield return AdvanceToSpeaker(dialogue, npc.DisplayName);
            Assert.IsTrue(dialogue.IsPlaying);
            Assert.IsTrue(npc.VoicingLine);
            Assert.AreEqual(npc.DisplayName, dialogue.Current.Speaker);
            float deadline = Time.realtimeSinceStartup + 4f;
            while (face.GetBlendShapeWeight(jaw) <= .1f && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.Greater(face.GetBlendShapeWeight(jaw), .1f, "说话时身体网格没有下颌形变");
            if (shots) CharacterActingTests.CapturePortrait(npc, "_speaking");
            if (!dialogue.LineComplete) dialogue.Advance();
            Assert.IsFalse(acting.Speaking, "等玩家翻页时仍在开口");
            dialogue.Advance();
            yield return AdvanceToSpeaker(dialogue, "维修师");
            Assert.AreEqual("维修师", dialogue.Current.Speaker);
            yield return new WaitForSecondsRealtime(.32f);
            Assert.IsTrue(npc.Talking);
            Assert.AreEqual(PerformanceState.Listen, acting.State);
            Assert.Less(face.GetBlendShapeWeight(jaw), .1f, "维修师说话时对方仍在动嘴");
            if (shots) CharacterActingTests.CapturePortrait(npc, "_listening");
            if (!dialogue.LineComplete) dialogue.Advance();
            dialogue.Advance();
            Assert.IsTrue(npc.VoicingLine, "没有接上下一句");
            flow.Input.Pop();
            Assert.IsFalse(npc.Talking);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ChurchChain_IsPlayableInTheFormalTown() => PlayChurchThroughComic(Key.Space);

        [UnityTest, Timeout(240000)]
        public IEnumerator ChurchChain_MouseTurnsAndSkipsComic() => PlayChurchThroughComic(Key.None);

        static IEnumerator PlayChurchThroughComic(Key? shortcut = null)
        {
            var flow = Flow;
            var player = flow.Player;
            var interactor = player.GetComponent<PlayerInteractor>();
            yield return AdvanceTo(flow, "church.columns");
            var station = flow.Content.Find(item => item != null && item.Id == "pillar.church");
            Assert.That(station, Is.Not.Null);
            var puzzle = station.Columns;
            Assert.That(puzzle.Barrier, Is.Not.Null);
            var church = GameObject.Find("Alpha_ChurchNave");
            Assert.IsNotNull(church, "正式图应有教堂");
            var root = church.transform;
            Assert.That(Vector3.Distance(root.position, new Vector3(34f, .51f, 36f)), Is.LessThan(.001f));
            var furnishings = root.Find("Step12 furnishings");
            Assert.That(furnishings, Is.Not.Null);
            Assert.That(furnishings.Cast<Transform>().Count(part => part.name.StartsWith("Pew_")), Is.EqualTo(18));
            Assert.NotNull(furnishings.Find("Prayer bench/NaveBench"));
            Assert.IsFalse(furnishings.Cast<Transform>().Any(t => t.name.Contains("kneeler")));
            var sanctuary = furnishings.Find("Chancel ensemble");
            Assert.NotNull(sanctuary.Find("Carved altar/ChancelTable"));
            var tapers = sanctuary.Cast<Transform>().Where(t => t.name == "Beeswax").ToArray();
            Assert.AreEqual(20, tapers.Length);
            var tips = root.GetComponentsInChildren<ProceduralFire.ProceduralFireController>(true);
            foreach (var taper in tapers)
            {
                var renderer = taper.GetComponentInChildren<MeshRenderer>();
                var top = renderer.bounds.center;
                top.y = renderer.bounds.max.y;
                Assert.IsTrue(tips.Any(fire => Vector3.Distance(fire.transform.position,top)<.005f), $"烛芯没有对齐火焰 {top}");
            }

            var start = root.TransformPoint(new Vector3(0f, -.44f, -3.2f));
            Place(player, new Vector3(34f, .12f, 25.6f), root.TransformPoint(new Vector3(0f, 7.7f, 1f)));
            float fov = player.View.fieldOfView;
            player.View.fieldOfView = 84f;
            Capture(player.View, Path.Combine(Folder(), "step12-00-towers.jpg"));
            player.View.fieldOfView = fov;
            Place(player, start, root.TransformPoint(new Vector3(0f, 6.8f, 0f)));
            Capture(player.View, Path.Combine(Folder(), "step12-01-facade.jpg"));
            yield return Walk(player, (34f, 37.25f), (34f, 46f));
            Assert.That(player.transform.position.y, Is.EqualTo(.51f).Within(.10f), "应沿前庭台阶走进教堂");
            Aim(player, root.TransformPoint(new Vector3(0f, 2.7f, 20.25f)));
            Capture(player.View, Path.Combine(Folder(), "step12-02-nave.jpg"));
            var camera = new GameObject("Church interiors").AddComponent<Camera>();
            camera.CopyFrom(player.View);
            camera.enabled = false;
            camera.fieldOfView = 55;
            foreach (var (view, eye, focus) in new[] {
                ("nave",new Vector3(0,1.61f,7.6f),new Vector3(0,3.43f,19.8f)),
                ("bench",new Vector3(.04f,1.45f,8.72f),new Vector3(-1.6f,.65f,9.7f)),
                ("altar",new Vector3(.54f,1.66f,16.6f),new Vector3(0,1.15f,18.55f)),
                ("plaque",new Vector3(-3.55f,1.72f,18.15f),new Vector3(-3.55f,1.72f,20f)),
                ("lectern",new Vector3(-1.45f,1.58f,15.46f),new Vector3(-2.35f,.88f,17.1f)),
                ("key-table",new Vector3(2.05f,1.76f,20.85f),new Vector3(2.65f,.86f,22.225f)),
                ("wax",new Vector3(.77f,1.84f,17.92f),new Vector3(1.02f,1.68f,18.55f)),
                ("statue",new Vector3(.16f,1.9f,26.45f),new Vector3(0,2.24f,28.8f)),
                ("prayer",new Vector3(-.04f,1.83f,25.93f),new Vector3(-1.6f,.86f,27.25f)) })
            {
                camera.transform.position = root.TransformPoint(eye);
                camera.transform.LookAt(root.TransformPoint(focus));
                Capture(camera, Path.Combine(Folder(), "interior-" + view + ".jpg"));
            }
            Object.Destroy(camera.gameObject);

            // 用真实视线和 E 点亮四根机关柱：左到右 1..4，顺序 2-4-3-1。
            foreach (int index in new[] { 1, 3, 2, 0 })
            {
                var column = puzzle.Columns[index];
                var collider = column.GetComponentInChildren<Collider>();
                Assert.IsNotNull(collider, column.ColumnId);
                var target = collider.bounds.center;
                var approach = root.TransformPoint(new Vector3(index < 2 ? -1.75f : 1.75f, .24f, 18.85f));
                Place(player, approach, target);
                Assert.IsTrue(interactor.Scan(), column.ColumnId + " 应能被视线选中。" + Sightline(player));
                Assert.AreSame(column, interactor.Target as ChurchColumn, column.ColumnId + " 命中的应是机关柱");
                Assert.IsTrue(interactor.TryInteract(), column.ColumnId + " 按 E 应点燃");
                yield return null;
            }
            Assert.IsTrue(puzzle.Solved, "按 2-4-3-1 应解开四焰");
            var through = Physics.OverlapBox(root.TransformPoint(new Vector3(0f, 1.23f, 20.25f)),
                new Vector3(.28f, .90f, .20f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            Assert.AreEqual(0, through.Length, "铁栅应升起，开口能过人");
            yield return new WaitForSecondsRealtime(.6f);
            Place(player, root.TransformPoint(new Vector3(0f, .24f, 19.02f)),
                root.TransformPoint(new Vector3(0f, .90f, 20.25f)));
            yield return null;
            Capture(player.View, Path.Combine(Folder(), "church-01-four-flames.png"));
            yield return FinishNarrative(flow);
            Place(player, root.TransformPoint(new Vector3(1.48f, .24f, 18.75f)), root.TransformPoint(new Vector3(1.48f, 1.30f, 20.2f)));
            var altarBack = sanctuary.Find("Carved altar").GetComponent<Collider>().bounds.max.z;
            var pillarFront = puzzle.Columns[2].GetComponentInChildren<Collider>().bounds.min.z;
            var passage = (altarBack + pillarFront) * .5f;
            Assert.Greater(pillarFront - altarBack, player.Body.radius * 2f);
            yield return Walk(player, (35.48f, passage), (34f, passage), (34f, 56.9f));

            // 钥匙盒：真实的近景谜题，解开拿到公共背包里的钥匙。
            Assert.That(flow.Story.StageId, Is.EqualTo("church.key"));
            var boxStation = flow.Content.Find(item => item.Id == "box.church_key");
            var box = boxStation.Panel as BoxProjectionPuzzle;
            var boxHit = box.GetComponentInChildren<Collider>();
            Assert.IsEmpty(box.Data.HiddenHint);
            Assert.IsEmpty(flow.Story.Story.Stages.Single(stage => stage.Id == "church.key").LockedLine);
            var walls = root.Find("Step12 architecture").Cast<Transform>();
            var screen = walls.First(t => t.name == "Chancel screen side").GetComponent<Collider>().bounds;
            var inner = walls.First(t => t.name == "Inner front wall side").GetComponent<Collider>().bounds;
            Assert.AreEqual(3.5f,inner.min.z-screen.max.z,.01f);
            var rear = walls.Single(t => t.name == "Rear stone wall").GetComponent<Collider>().bounds;
            foreach (var name in new[] { "Skyline_N_3", "Skyline_N_3_Roof" })
                Assert.Greater(GameObject.Find(name).GetComponent<Renderer>().bounds.min.z - rear.max.z, 1.9f, name);
            Assert.AreEqual((screen.max.z+inner.min.z)*.5f,boxHit.bounds.center.z,.01f);
            Assert.Greater(root.GetComponentInChildren<InnerRoomTableau>().GetComponent<BoxCollider>().bounds.min.z,inner.max.z-.01f);
            Assert.IsFalse(flow.Story.Dialogue.IsPlaying, "进入教堂钥匙盒阶段不得自动播放独白");
            Assert.IsFalse(box.TargetRevealed, "到达盒子前不得显示目标轮廓");
            Place(player, root.Find("Anchor_KeyBoxInteract").position, boxHit.bounds.center);
            Assert.That(interactor.TryInteract(), Is.True, "圣坛后的钥匙盒应可从侧面交互。");
            yield return null;
            Assert.IsFalse(box.IsOpen, "第一次按 E 先播独白，不应直接打开盒子");
            yield return FinishChurchKeyIntro(flow, box);
            Assert.IsTrue(box.IsOpen);
            SolveProjection(box);
            yield return null;
            flow.Input.Pop();
            Assert.IsTrue(flow.Inventory.HasReward("item.church_key"), "钥匙盒应发钥匙");

            var door = church.GetComponentInChildren<HouseDoor>(true);
            yield return FinishNarrative(flow);
            Assert.AreEqual("church.return",flow.Story.StageId);
            Assert.IsTrue(door.IsLocked);
            var guide = flow.Story.Npcs.Single(n => n && n.name == "Alpha_Bishop");
            Place(player, guide.transform.position + guide.transform.forward * 1.2f, guide.transform.position + Vector3.up * 1.45f);
            guide.Interact();
            Assert.IsTrue(flow.Story.Dialogue.IsPlaying);
            float conversationLimit = Time.realtimeSinceStartup + 12f;
            while (flow.Story.Dialogue.IsPlaying && Time.realtimeSinceStartup < conversationLimit)
            {
                var dialogue = flow.Story.Dialogue;
                if (dialogue.WaitingChoice)
                {
                    if (dialogue.CanContinue) dialogue.ChooseContinue();
                    else dialogue.Choose(dialogue.Current.Choices.Length - 1);
                }
                else dialogue.Advance();
                yield return null;
            }
            Assert.IsTrue(AlphaPuzzleRuntime.Current.HasEvent(AlphaStoryDirector.OutroKey("church.key")));
            yield return FinishNarrative(flow);
            Assert.IsTrue(door.SetOpen(true), "与主教交谈后可打开内室门");
            yield return new WaitForSecondsRealtime(.9f);
            Assert.IsTrue(door.IsOpen);
            yield return FinishNarrative(flow);

            // 12-20 用户：进入 church.inner 时摆渡人已在，不播祷告/黑场显现，也不切固定机位。
            // 靠近不自动开口，玩家自己按 E 交谈；说完的同一帧直接打开结局分镜。
            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau);
            AlphaStoryNpc ferryman = null;
            foreach (var npc in flow.Story.Npcs)
                if (npc != null && npc.PersonId == "ferryman") { ferryman = npc; break; }
            Assert.IsNotNull(ferryman, "正式图应有摆渡人");
            Assert.IsTrue(tableau.Finished, "进入内室阶段时应已是可直接交谈的显现状态");
            Assert.IsTrue(ferryman.gameObject.activeInHierarchy, "拿到钥匙进内室时摆渡人应已经在场");
            var comicFrame = root.Find("EndingComicFrame");
            Assert.IsNotNull(comicFrame);
            Assert.AreEqual(0, comicFrame.childCount, "内室墙上不应再留空的木/铜板");
            float normalFov = player.View.fieldOfView;
            Place(player, root.Find("Anchor_InnerDoor").position, root.Find("Anchor_InnerRoom").position + Vector3.up * 1.5f);
            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsFalse(tableau.Playing, "进入内室不应再播旧的显现演出");
            Assert.IsTrue(player.enabled && !flow.Input.InOverlay, "内室对话前不应锁玩家控制或切换固定机位");
            Assert.AreEqual(normalFov, player.View.fieldOfView, .01f, "进入内室不应改镜头 FOV");
            Capture(player.View, Path.Combine(Folder(), "step12-03-inner-room.jpg"));
            Place(player, root.Find("Anchor_InnerRoom").position + root.forward * .4f,
                ferryman.transform.position + Vector3.up * 1.5f);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsFalse(flow.Story.Dialogue.IsPlaying, "靠近摆渡人不应自动开口");
            Assert.IsFalse(flow.Input.InOverlay, "走到摆渡人面前应仍是探索态，等待玩家按 E");
            ferryman.Interact();
            Assert.IsTrue(flow.Story.Dialogue.IsPlaying, "按 E 与摆渡人交谈后才开始对白");
            Capture(player.View, Path.Combine(Folder(), "church-02-ferryman.png"));
            float deadline = Time.realtimeSinceStartup + 30f;
            while (flow.Story.Dialogue.IsPlaying && Time.realtimeSinceStartup < deadline)
            {
                if (flow.Story.Dialogue.WaitingChoice)
                {
                    if (flow.Story.Dialogue.CanContinue) flow.Story.Dialogue.ChooseContinue();
                    else flow.Story.Dialogue.Choose(flow.Story.Dialogue.Current.Choices.Length - 1);
                }
                else flow.Story.Dialogue.Advance();
                if (!flow.Story.Dialogue.IsPlaying) break;
                yield return null;
            }
            if (!AlphaPuzzleRuntime.Current.HasEvent("seen.god"))
                Debug.Log($"[ChurchChain] stage={flow.Story.StageId} playing={flow.Story.Dialogue.IsPlaying} " +
                          $"waiting={flow.Story.Dialogue.WaitingChoice} text='{(flow.Story.Dialogue.Current != null ? flow.Story.Dialogue.Current.Text : "")}'");
            Assert.That(AlphaPuzzleRuntime.Current.HasEvent("seen.god"), Is.True, "走完对话应记下神明揭示");
            Assert.AreEqual("ending", flow.Story.StageId, "对白自然结束后应立即进入结局阶段");
            var comic = Object.FindAnyObjectByType<EndingComic>();
            Assert.IsNotNull(comic);
            Assert.IsTrue(comic.IsOpen, "对白结束后应同一帧自动打开分镜，不能先闪回一帧内室外景");
            Assert.AreEqual(normalFov, player.View.fieldOfView, .01f, "打开分镜时镜头应仍是玩家原 FOV");
            Assert.IsFalse(ferryman.gameObject.activeInHierarchy, "分镜播放时隐藏摆渡人");
            Assert.AreEqual(5, comic.Pages.Length);
            Assert.IsTrue(comic.UsesLayeredVision, "正式五镜应加载新的三层分层素材并播放视差动效");
            flow.Input.SendMessage("OnApplicationFocus", false);
            Assert.IsTrue(comic.IsOpen);
            Assert.AreSame(comic, flow.Input.TopOwnerObject);
            if (shortcut == Key.None)
            {
                yield return new WaitForSecondsRealtime(1f);
                yield return ClickComicButton("Advance");
                Assert.AreEqual(1, comic.Sequence.Page);
                yield return ClickComicButton("Skip");
            }
            else if (shortcut == Key.Space)
            {
                var comicKeyboard = InputSystem.AddDevice<Keyboard>();
                try
                {
                    yield return Press(comicKeyboard, Key.Space);
                    Assert.AreEqual(1, comic.Sequence.Page);
                    InputSystem.QueueStateEvent(comicKeyboard, new KeyboardState(Key.Space));
                    yield return null;
                    Assert.AreEqual(2, comic.Sequence.Page);
                    yield return new WaitForSecondsRealtime(1.4f);
                    Assert.AreEqual(3, comic.Sequence.Page);
                    InputSystem.QueueStateEvent(comicKeyboard, new KeyboardState());
                    yield return new WaitForSecondsRealtime(1f);
                    Capture(flow.Player.View, Path.Combine(Folder(), "vision-controls.jpg"));
                    yield return ClickComicButton("Next");
                    Assert.AreEqual(4, comic.Sequence.Page);
                    yield return Press(comicKeyboard, Key.Escape);
                }
                finally { InputSystem.RemoveDevice(comicKeyboard); }
            }
            for (int page = 0; shortcut == null && page < comic.Pages.Length; page++)
            {
                Assert.AreEqual(page, comic.Sequence.Page);
                Assert.IsNotNull(comic.Pages[page]);
                // 视差镜间叠化为 0.86s，等叠化结束再取证干净的该镜成图。
                yield return new WaitForSecondsRealtime(Mathf.Max(comic.FadeSeconds + .1f, .95f));
                Capture(flow.Player.View, Path.Combine(Folder(), $"vision-{page}.jpg"));
                float pageDeadline = Time.realtimeSinceStartup + 15f;
                while (comic.IsOpen && comic.Sequence.Page == page && Time.realtimeSinceStartup < pageDeadline)
                    yield return null;
            }
            Assert.IsTrue(comic.Finished);
            Assert.IsFalse(comic.IsOpen);
            yield return null;
            yield return FinishNarrative(flow);
            Assert.That(AlphaPuzzleRuntime.Current.IsSolved("comic.ending"), Is.True);
            Assert.That(flow.Story.StageId, Is.EqualTo("final"), "看完分镜应进入最后的巨钟维修");
            Assert.IsTrue(ferryman.gameObject.activeInHierarchy, "分镜结束后摆渡人留在内室");
            Assert.IsFalse(comic.Open(player.View));
            Assert.AreEqual(normalFov, player.View.fieldOfView, .01f, "看完分镜后镜头 FOV 不应漂移");
        }

        static IEnumerator ClickComicButton(string name)
        {
            var target = GameObject.Find("EndingComicUI/" + name).GetComponent<RectTransform>();
            var canvas = target.GetComponentInParent<Canvas>();
            Canvas.ForceUpdateCanvases();
            var point = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, target.position);
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var state = new MouseState { position = point };
                InputSystem.QueueStateEvent(mouse, state);
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
                yield return null;
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Pillar_SolvedFlamesAndBarrierSurviveColdStart_WithoutReplay()
        {
            var flow = Flow;
            yield return AdvanceTo(flow, "church.columns");
            var station = flow.Content.Find(item => item != null && item.Id == "pillar.church");
            Assert.That(station, Is.Not.Null);
            var puzzle = station.Columns;
            Assert.That(puzzle, Is.Not.Null, "教堂应有四焰机关");
            Assert.That(puzzle.Barrier, Is.Not.Null, "铁栅应接到机关上");
            foreach (var column in puzzle.Columns)
            {
                Assert.That(column.Controller, Is.Not.Null);
                Assert.IsFalse(column.Controller.Burning, "读档前冷态不应自燃");
                Assert.IsFalse(column.Controller.Volume.enabled);
            }
            int solved = 0;
            puzzle.OnSolved.AddListener(() => solved++);
            foreach (var id in new[] { "col-2", "col-4", "col-3", "col-1" }) puzzle.Press(id);
            Assert.IsTrue(puzzle.Solved);
            Assert.IsTrue(puzzle.Barrier.Opened);
            yield return new WaitForSecondsRealtime(.4f);
            foreach (var column in puzzle.Columns)
            {
                Assert.That(column.Controller.Burning, Is.True);
                Assert.Greater(column.Controller.FlameHeat, .4f, column.ColumnId + " 应点着");
            }
            var door = GameObject.Find("Alpha_ChurchNave").GetComponentInChildren<HouseDoor>(true);
            Assert.IsTrue(door.IsLocked, "四焰解开不等于内室门开锁");
            Assert.IsTrue(flow.Save());
            StringAssert.Contains("pillar.church", File.ReadAllText(AlphaProgressFile.Path));

            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return null;
            var restored = Flow.Content.Find(item => item != null && item.Id == "pillar.church");
            var restoredPuzzle = restored.Columns;
            int replays = 0;
            restoredPuzzle.OnSolved.AddListener(() => replays++);
            yield return null;
            Assert.IsTrue(restoredPuzzle.Solved, "读档应恢复已解开");
            Assert.IsTrue(restoredPuzzle.Barrier.Opened, "铁栅应保持升起");
            foreach (var column in restoredPuzzle.Columns)
            {
                Assert.That(column.Controller.Burning, Is.True, column.ColumnId + " 读档后应保持点燃");
                Assert.IsTrue(column.Controller.Volume.enabled, column.ColumnId + " 读档后火焰体积应可见");
                Assert.Greater(column.Controller.FlameHeat, .4f);
            }
            Assert.AreEqual(0, replays, "读档恢复不得重复发完成事件");
        }

        [UnityTest]
        public IEnumerator FinalRepairRequiresTheHardCheckpointPuzzle()
        {
            var flow = Flow;
            yield return PlayChurchThroughComic();
            var state = AlphaPuzzleRuntime.Current;
            Assert.That(flow.Story.StageId, Is.EqualTo("final"));
            Assert.That(state.IsSolved(flow.ClockId), Is.False);
            var panel = flow.ClockPanel;
            Assert.That(panel.gameObject.activeSelf, Is.True);
            Assert.That(panel.Layout.Routes[0].Required, Has.Length.EqualTo(5));
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                panel.Interact();
                Assert.That(panel.IsOpen);
                yield return Drag(mouse, flow.Player.View, panel, 0, 2, 0, 1, 1, 1, 1, 0, 2, 0, 3, 0, 3, 1,
                    2, 1, 2, 2, 2, 3, 2, 4, 3, 4, 3, 3, 4, 3, 4, 4);
                Assert.That(panel.Solved && state.IsSolved(flow.ClockId));
                if (panel.IsOpen) flow.Input.Pop();
                var hud = flow.Story.Dialogue.Hud;
                float deadline = Time.realtimeSinceStartup + 65f;
                var shots = new HashSet<Texture>();
                while (!hud.PageShown && Time.realtimeSinceStartup < deadline)
                {
                    var illustration = GameObject.Find("EndingNarrative");
                    if (illustration && flow.Story.Dialogue.LineComplete)
                    {
                        var ink = illustration.GetComponentsInChildren<UnityEngine.UI.RawImage>()
                            .Single(layer => layer.name == "Illustration").material;
                        for(int i=0;i<3;i++) Assert.NotNull(ink.GetTexture("_Plate"+i));
                        shots.Add(ink.GetTexture("_Plate0"));
                    }
                    else if (!illustration && flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                    yield return null;
                }
                Assert.AreEqual(3, shots.Count);
                Assert.IsTrue(hud.PageShown);
                var pending = AlphaProgressFile.Load();
                Assert.IsTrue(pending.HasEvent(AlphaStoryDirector.OutroKey("done")));
                Assert.IsTrue(pending.IsPending(AlphaStoryDirector.PagesKey("done")));
                var credits = flow.Story.Stage.Pages;
                Assert.That(credits.Length, Is.GreaterThan(0));
                // 在片尾仍占用输入时重载正式场景，验证从持久化检查点补播。
                AlphaPuzzleRuntime.ResetSession();
                yield return SceneManager.LoadSceneAsync(SceneName);
                yield return null;
                flow = Flow;
                hud = flow.Story.Dialogue.Hud;
                deadline = Time.realtimeSinceStartup + 8f;
                while (!hud.PageShown && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(hud.PageShown, "片尾中断后应从第一页恢复");
                for (int i = 0; i < credits.Length; i++)
                {
                    yield return new WaitForSecondsRealtime(.8f);
                    Assert.That(hud.PageText, Is.EqualTo(credits[i].Text));
                    Canvas.ForceUpdateCanvases();
                    Capture(flow.Player.View, Path.Combine(Folder(), $"credits-{i}.jpg"));
                    hud.RequestPageTurn();
                    yield return null;
                }
                // 片尾最后一页翻完：用户 2026-12-19 第 10 条——不再回到探索，淡出后自动回主菜单。
                string clockId = flow.ClockId;
                float titleDeadline = Time.realtimeSinceStartup + 25f;
                while (SceneManager.GetActiveScene().name != "Title" && Time.realtimeSinceStartup < titleDeadline)
                    yield return null;
                Assert.AreEqual("Title", SceneManager.GetActiveScene().name, "看完片尾应自动返回主菜单");
                yield return null;
                Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
                Assert.IsTrue(Cursor.visible);
                Assert.IsNull(AlphaPuzzleRuntime.Current, "自动回标题后应结束正式会话");
                Assert.IsTrue(AlphaProgressFile.Load().HasEvent(AlphaStoryDirector.PagesKey("done")), "片尾读完应已落盘");
                Assert.That(AlphaProgressFile.Load().IsSolved(clockId), Is.True, "通关进度应已落盘");

                // 从标题重新进入已完成的主线：不得再次自动回标题，也不得重播片尾页。
                AlphaPuzzleRuntime.ResetSession();
                yield return SceneManager.LoadSceneAsync(SceneName);
                yield return null;
                flow = Flow;
                hud = flow.Story.Dialogue.Hud;
                deadline = Time.realtimeSinceStartup + 8f;
                while (flow.Story.Busy && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSecondsRealtime(2f);
                Assert.AreEqual("Town", SceneManager.GetActiveScene().name, "读取已完成存档不应再次自动回标题");
                Assert.AreEqual("done", flow.Story.StageId);
                Assert.IsFalse(hud.PageShown, "已完成存档不应重播片尾页");
                Assert.IsFalse(flow.Story.Busy);
                Assert.AreEqual(0, flow.Input.Depth);
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        /// <summary>从物件上方 1.4m 竖直向下打一条 3m 射线，命中它的碰撞体即认为玩家能看见并交互。</summary>
        static bool Reachable(MonoBehaviour target)
        {
            if (target is GridLinePanel grid)
            {
                var origin = grid.Face.position - grid.Face.forward + Vector3.up * .17f;
                return Physics.Raycast(origin, grid.Face.position - origin, out var ray, 3f, ~0, QueryTriggerInteraction.Ignore) &&
                    ray.collider.GetComponentInParent<GridLinePanel>() == grid;
            }
            var colliders = target.GetComponentsInChildren<Collider>(true);
            if (colliders.Length == 0) return false;
            foreach (var collider in colliders)
            {
                if (!collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                foreach (var direction in new[] { Vector3.up, -target.transform.forward, target.transform.right })
                {
                    var origin = collider.bounds.center + direction * .9f;
                    if (Physics.Raycast(origin, -direction, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) &&
                        (hit.collider == collider || hit.collider.transform.IsChildOf(target.transform)))
                        return true;
                }
            }
            return false;
        }

        static void Place(FirstPersonController player, Vector3 position, Vector3 lookAt)
        {
            var eye = position + Vector3.up * 1.65f;     // 控制器把视点放在脚上 1.65m
            var dir = lookAt - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Place(position, yaw);
            player.RestoreLook(pitch);
            Physics.SyncTransforms();
        }

        static string Folder()
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/FourFlames"));
            Directory.CreateDirectory(folder);
            return folder;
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
            File.WriteAllBytes(path, image.EncodeToJPG(84));
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
    }
}
