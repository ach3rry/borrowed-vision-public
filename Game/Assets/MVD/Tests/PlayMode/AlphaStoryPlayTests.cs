using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// #71 三日主线在正式图上的接线。A 走真实路径：E 的等价入口、机关完成事件、换段落盘、冷启动读档；
    /// B 观察者模式退回自由探索且不碰剧情档；C 只有带 -alpha02Shots 才跑，逐段对话与三个时期的实拍。
    /// 物理按键在批处理里注不进去：按 E 等价于 PlayerInteractor.TryInteract（E 在 Update 里调的正是它）。
    /// 存档路径先指到临时目录，测试不读写玩家真实存档。
    /// </summary>
    public sealed class AlphaStoryPlayTests
    {
        const string SceneName = "Town";
        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInputRoute;

        static bool ShotsRequested => Array.IndexOf(Environment.GetCommandLineArgs(), "-alpha02Shots") >= 0;
        static string ShotFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/Alpha02"));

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
            AlphaProgressFile.Path = Path.Combine(directory, "alpha_story_" + Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
            AlphaObserverMode.RequestedFromTitle = false;
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInputRoute;
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator A_StoryRuns_GatesLaterStations_AndSavesAtTheChapterBreak()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.IsNotNull(director, "正式图应由 P1AlphaStory 装配剧情导演");
            Assert.AreSame(flow, AlphaPuzzleRuntime.Owner, "会话由地图上的流程组件持有");
            for (int i = 0; i < 5; i++) yield return null;

            Assert.IsTrue(director.Running, "非观察者模式下主线应运行");
            Assert.AreEqual("day1", director.StageId, "新局从第一天开始");
            Assert.IsNotNull(flow.CurrentStep, "HUD 目标行应有当前一步");
            Assert.AreEqual("day1", flow.CurrentStep.Id);
            Assert.IsTrue(director.Allow("grid.day1"), "第一天开放第一块检修面板");
            Assert.IsFalse(director.Allow("grid.day2"), "后面几天的面板还没轮到");
            // 家里的电话和酒馆的琴一直能看能用；接不接得通、记不记得谱由剧情和线路自己管。
            Assert.IsTrue(director.Allow("phone"), "电话随时可以查看");
            Assert.IsTrue(director.Allow(flow.PianoId), "琴随时可以弹");
            Assert.IsFalse(director.Allow("box.church_key"), "教堂钥匙盒要到中殿之后");
            Assert.IsTrue(PanelActive(flow, "grid.day1") && !PanelActive(flow, "grid.day2") && !PanelActive(flow, "grid.stall") &&
                          !PanelActive(flow, flow.ClockId), "钟上只亮当天那一块面板");
            AssertClockPanel(flow, "grid.day1", 2);
            var stallStation = flow.Content.FirstOrDefault(item => item != null && item.Id == "grid.stall");
            Assert.IsNotNull(stallStation?.Grid, "停摆日应有旧的检修面板");
            AssertClockPanel(flow, "grid.stall", 1);
            AssertClockPanel(flow, flow.ClockId, 5);
            Assert.IsFalse(Npc(director, "anthony").gameObject.activeInHierarchy, "安东尼在门锁接通前不在家");
            Assert.IsTrue(Npc(director, "ivan").gameObject.activeInHierarchy, "伊万一直在酒馆");
            Assert.IsTrue(Npc(director, "bishop").gameObject.activeInHierarchy, "主教在中殿");

            // 真实输入路径：站到电话前按 E——近景能打开，但第一天线路上报不了。
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            Assert.IsTrue(AimAt(flow, interactor, flow.Phone.transform.position + Vector3.up * .10f, 1.1f), "玩家应能隔 1.1 米用视线对准电话");
            Assert.AreSame(flow.Phone, interactor.Target);
            interactor.TryInteract();
            yield return null;
            Assert.IsTrue(flow.Phone.Active, "家里的电话随时可以查看");
            Assert.IsFalse(flow.Phone.CanConnect(), "巨钟还在走，线路不接上报");
            flow.Input.Pop();
            yield return Settle(director);
            Assert.IsFalse(flow.Phone.Active);
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);

            // 机关自己报完成（面板连线成功时发的正是这个事件）：换到第二天、钟响、回住所、落盘。
            flow.Content.First(station => station != null && station.Id == "grid.day1").Grid.OnSolved.Invoke();
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("grid.day1"));
            yield return Settle(director);
            Assert.AreEqual("day2", director.StageId, "修好第一块面板应进入第二天");
            Assert.IsTrue(PanelActive(flow, "grid.day2") && !PanelActive(flow, "grid.day1"), "钟上换成第二天的面板");
            AssertClockPanel(flow, "grid.day2", 3);
            Assert.Less(Vector3.Distance(flow.Player.transform.position, flow.Game.RespawnPoint), 3f, "新的一天应回到住所");
            Assert.IsTrue(AlphaProgressFile.Exists, "换段后应落盘");
            var saved = File.ReadAllText(AlphaProgressFile.Path);
            // 全量套件下转场收尾的写盘可能比 Settle 多几帧；以磁盘上出现 outro.day1 为准，最多等 3 秒。
            float saveDeadline = Time.realtimeSinceStartup + 3f;
            while (!saved.Contains("outro.day1") && Time.realtimeSinceStartup < saveDeadline)
            {
                yield return null;
                saved = File.ReadAllText(AlphaProgressFile.Path);
            }
            StringAssert.Contains("grid.day1", saved);
            StringAssert.Contains("\"outro.day1\"", saved, "看过的第一天收尾要记下来，读档时不重播");

            // 冷启动：只能靠读档恢复，应直接回到第二天，不再播第一天的旁白。
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var reloaded = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var again = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.AreEqual("day2", again.StageId, "冷启动读档应回到第二天");
            Assert.IsTrue(PanelActive(reloaded, "grid.day2") && !PanelActive(reloaded, "grid.day1"));
            Assert.IsFalse(again.Dialogue.IsPlaying, "已看过的开场旁白不重播");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator B_DoubleReload_IsIdempotent_AtDay2()
        {
            // 与 A 同一条链：解 day1 → 进 day2 → 落盘；然后连续两次读档，两次结果必须一致。
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int i = 0; i < 5; i++) yield return null;
            flow.Content.First(station => station != null && station.Id == "grid.day1").Grid.OnSolved.Invoke();
            yield return Settle(director);
            Assert.AreEqual("day2", director.StageId);
            yield return Settle(director);

            var stateBefore = AlphaPuzzleRuntime.Current;
            int solvedBefore = stateBefore.Solved.Count, eventsBefore = stateBefore.Events.Count;

            for (int round = 1; round <= 2; round++)
            {
                AlphaPuzzleRuntime.ResetSession();
                yield return SceneManager.LoadSceneAsync(SceneName);
                for (int i = 0; i < 5; i++) yield return null;
                var reloaded = Object.FindAnyObjectByType<AlphaMainlineFlow>();
                var again = Object.FindAnyObjectByType<AlphaStoryDirector>();
                Assert.AreEqual("day2", again.StageId, $"第 {round} 次读档都应回到第二天");
                Assert.IsTrue(PanelActive(reloaded, "grid.day2") && !PanelActive(reloaded, "grid.day1"),
                    $"第 {round} 次读档钟面都应切到第二天");
                Assert.IsFalse(again.Dialogue.IsPlaying, $"第 {round} 次读档不应重播旁白");
                var state = AlphaPuzzleRuntime.Current;
                Assert.AreEqual(solvedBefore, state.Solved.Count, $"第 {round} 次读档不应增删已解谜题");
                Assert.AreEqual(eventsBefore, state.Events.Count, $"第 {round} 次读档不应增删事件");
            }
        }

        /// <summary>推进到目标章：谜题站走真实 OnSolved；其余按阶段类型直接满足状态（事件/读物/谜题解），
        /// 章节推进交给导演的逐帧轮询（Update: target != Index → Run）。过场章（如 stall 的开场白）由 Settle 顺过。</summary>
        static IEnumerator AdvanceTo(AlphaMainlineFlow flow, AlphaStoryDirector director, string stageId, string what)
        {
            int guard = 0;
            while (director.StageId != stageId && guard++ < 30)
            {
                string atStage = director.StageId;
                var stage = director.Story.Stages.FirstOrDefault(s => s.Id == atStage);
                string req = stage != null ? stage.Require.Id : "";
                var station = flow.Content.FirstOrDefault(s => s != null && s.Id == req);
                var state = AlphaPuzzleRuntime.Current;
                if (station?.Grid != null) station.Grid.OnSolved.Invoke();   // 真实解题事件路径
                else if (req == "box.anthony")
                {
                    var box = (BoxProjectionPuzzle)station.Panel;
                    box.Interact();
                    AlphaContentTests.SolveProjection(box);
                    flow.Input.Pop();
                }
                else if (stage != null && stage.Require.Kind == AlphaStoryKind.Event) state.AddEvent(stage.Require.Id);
                else if (stage != null && stage.Require.Kind == AlphaStoryKind.Read)
                    yield return AlphaContentTests.ReadDiary(flow);
                else state.MarkSolved(req);
                yield return Settle(director);
            }
            Assert.AreEqual(stageId, director.StageId, $"应推进到 {stageId}：{what}");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator HangUpAfterConnection_AnthonyStaysVisibleThroughDoor()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = flow.Story;
            yield return Settle(director);
            Jump(director, "call");
            yield return Settle(director);
            Assert.AreEqual("call", director.StageId);
            flow.UsePhone();
            yield return null;
            Assert.IsTrue(flow.Phone.Active);
            flow.Phone.OnConnected.Invoke();
            float until = Time.realtimeSinceStartup + 8f;
            while (!director.Dialogue.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual("dialogue", flow.Input.TopOwner);
            flow.Input.Pop();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, director.Dialogue.LastCloseKind);
            for (int i = 0; i < 12; i++) yield return null;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsFalse(state.IsPending(AlphaStoryDirector.OutroKey("call")));
            Assert.AreEqual("anthony.door", director.StageId);
            var boy = director.Npcs.Single(n => n.PersonId == "anthony");
            Assert.IsTrue(boy.gameObject.activeInHierarchy);
            flow.Content.Single(s => s.Id == "grid.anthony").Grid.OnSolved.Invoke();
            for (int i = 0; i < 12; i++) yield return null;
            Assert.AreEqual("anthony.talk", director.StageId);
            Assert.IsFalse(director.Dialogue.IsPlaying);
            Assert.IsTrue(boy.gameObject.activeInHierarchy);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator MultiStage_StallAct_RestoresSecondActOnReload()
        {
            // 推进到第二幕（停摆），读档必须回到同一章：钟面、世界时期、进度数一致，开场不重播。
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            yield return Settle(director);
            yield return AdvanceTo(flow, director, "call", "停摆章");
            Assert.AreEqual(AlphaWorldPeriod.Stalled, director.Mood.Period, "停摆章世界应切换到停摆时期");
            yield return Settle(director);
            int solvedBefore = AlphaPuzzleRuntime.Current.Solved.Count;
            int eventsBefore = AlphaPuzzleRuntime.Current.Events.Count;

            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var reloaded = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var again = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.AreEqual("call", again.StageId, "读档应回到停摆后的第二幕");
            Assert.AreEqual(AlphaWorldPeriod.Stalled, again.Mood.Period, "读档后世界时期应恢复停摆");
            Assert.IsFalse(PanelActive(reloaded, "grid.stall"), "过场章已过，第三天的旧面板应收起");
            Assert.IsFalse(again.Dialogue.IsPlaying, "看过的章节开场不重播");
            Assert.AreEqual(solvedBefore, AlphaPuzzleRuntime.Current.Solved.Count, "读档不应增删已解谜题");
            Assert.AreEqual(eventsBefore, AlphaPuzzleRuntime.Current.Events.Count, "读档不应增删事件");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator MultiStage_ChurchInner_RestoresFourthActOnReload()
        {
            // 推进到第四幕（教堂内室）：此时钥匙已解、演出未播——读档后主教应在场祷告待演，不重播开场。
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            yield return Settle(director);
            yield return AdvanceTo(flow, director, "church.inner", "内室章");
            yield return Settle(director);
            Assert.IsNotNull(director.Tableau, "内室演出应已接线");
            Assert.IsFalse(director.Tableau.Finished, "还没进内室，演出不应已完成");
            Assert.IsTrue(director.Tableau.Bishop.gameObject.activeSelf, "读档前中殿主教应在场");
            int solvedBefore = AlphaPuzzleRuntime.Current.Solved.Count;
            int eventsBefore = AlphaPuzzleRuntime.Current.Events.Count;

            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var again = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.AreEqual("church.inner", again.StageId, "读档应回到第四幕（教堂内室）");
            Assert.IsFalse(again.Dialogue.IsPlaying, "看过的章节开场不重播");
            Assert.IsFalse(again.Tableau.Finished, "读档不应把没播过的演出标成已播");
            Assert.IsTrue(again.Tableau.Bishop.gameObject.activeSelf, "读档后中殿主教仍应在场");
            Assert.AreEqual(solvedBefore, AlphaPuzzleRuntime.Current.Solved.Count, "读档不应增删已解谜题");
            Assert.AreEqual(eventsBefore, AlphaPuzzleRuntime.Current.Events.Count, "读档不应增删事件");

            // 再读一次：结果必须一致（重复读档幂等）。
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var third = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.AreEqual("church.inner", third.StageId, "第二次读档仍应停在第四幕");
            Assert.IsTrue(third.Tableau.Bishop.gameObject.activeSelf, "第二次读档主教仍应在场");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator SolvedBeforeClosingPanel_RestartsWithOutro_AndKeepsItOnFocusLoss()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return Settle(flow.Story);
            var grid = flow.Content.First(s => s != null && s.Id == "grid.day1").Grid;
            grid.OnSolved.Invoke();
            const string key = "outro.day1";
            var disk = AlphaProgressFile.Load();
            Assert.IsTrue(disk.IsSolved("grid.day1"));
            Assert.IsTrue(disk.IsPending(key), "解题当帧就要能从存档恢复收尾");
            Assert.IsFalse(disk.HasEvent(key));
            flow.Story.enabled = false;
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = flow.Story;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!director.Dialogue.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreSame(director.Story.Stages[0].Outro.Lines[0], director.Dialogue.Current);
            Assert.AreEqual(0, director.Dialogue.Hud.Fade);
            flow.Input.SendMessage("OnApplicationFocus", false);
            yield return null;
            Assert.IsTrue(director.Dialogue.IsPlaying);
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsPending(key));
            flow.Input.SendMessage("OnApplicationFocus", true);
            yield return Settle(director);
            Assert.AreEqual("day2", director.StageId);
            Assert.IsTrue(AlphaProgressFile.Load().HasEvent(key));
            Assert.IsFalse(AlphaProgressFile.Load().IsPending(key));
            Assert.AreEqual(0, flow.Input.Depth);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator B_ObserverMode_RestoresFreeRoam_AndLeavesTheStoryUntouched()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(director.Running);
            var story = AlphaPuzzleRuntime.Current;

            AlphaObserverMode.Enter(flow, false);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(director.Running, "观察者里不跑主线");
            Assert.IsFalse(director.Dialogue.IsPlaying, "进观察者时应收起正在播的旁白");
            Assert.IsTrue(director.Allow("phone") && director.Allow("grid.day2") && director.Allow(flow.PianoId),
                "自由漫游里全部地点开放");
            Assert.IsTrue(PanelActive(flow, flow.ClockId) && !PanelActive(flow, "grid.day1") && !PanelActive(flow, "grid.stall"),
                "观察者里钟上只留最后的检修面板");
            Assert.IsTrue(director.Npcs.All(npc => npc != null));
            Assert.IsTrue(director.Npcs.All(npc => npc.gameObject.activeInHierarchy), "漫游时所有角色都可见");
            var bishop = director.Npcs.Single(npc => npc.PersonId == "bishop");
            Assert.AreSame(bishop.transform, director.Tableau.Bishop);
            Assert.AreEqual("Alpha_Bishop", bishop.name);
            Assert.IsTrue(director.Tableau.Ferryman.gameObject.activeInHierarchy);
            Assert.IsFalse(director.Tableau.Playing);

            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            Assert.IsTrue(AimAt(flow, interactor, flow.Phone.transform.position + Vector3.up * .10f, 1.1f));
            Assert.IsTrue(interactor.TryInteract(), "自由漫游里按 E 应打开电话");
            Assert.IsTrue(flow.Phone.Active);
            flow.Input.Pop();
            Assert.AreEqual(GameplayMode.Explore, flow.Game.Mode);

            Assert.AreNotSame(story, AlphaPuzzleRuntime.Current, "观察者用的是副本");
            Assert.IsFalse(story.IsSolved("phone.19810"), "正式进度不因自由漫游而改变");
            Assert.AreEqual(0, AlphaStoryRules.Current(director.Story, story), "正式进度仍停在第一天");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TownPeriods_KeepFacadeGlassAndChangeFactorySmoke()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return Settle(flow.Story);
            var mood = flow.Story.Mood;
            yield return new WaitForSecondsRealtime(flow.Story.FadeInSeconds * 1.3f + .2f);
            Assert.LessOrEqual(flow.Story.Dialogue.Hud.Fade, .001f);
            var panes = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(r => r.name == "WarmWindow").ToArray();
            var smoke = Object.FindObjectsByType<TownChimneySmoke>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(panes);
            Assert.AreEqual(2, smoke.Length);
            var original = panes.Select(r => r.sharedMaterial).ToArray();
            var factory = smoke.Aggregate(Vector3.zero, (p, stack) => p + stack.transform.position) / smoke.Length;
            var window = flow.Phone.GetComponentInParent<RepairmanResidence>().transform.Find("Building/WS1/Blocker");
            var camera = flow.Player.View;
            var block = new MaterialPropertyBlock();
            float normalRate = 0;
            foreach (var stageId in new[] { "day1", "stall", "done" })
            {
                var stage = flow.Story.Story.Stages.Single(s => s.Id == stageId);
                bool stalled = stage.Period == AlphaWorldPeriod.Stalled;
                mood.Apply(stage.Period);
                mood.SetClock(stage.ClockHour, stage.ClockMinute);
                mood.SetClockRunning(!stalled);
                yield return null;
                yield return null;
                Assert.AreEqual(stage.Period, mood.Period);
                foreach (var stack in smoke)
                {
                    Assert.AreSame(flow.Landmark, stack.Clock);
                    var particles = stack.GetComponent<ParticleSystem>();
                    float rate = particles.emission.rateOverTime.constant;
                    if (stageId == "day1") normalRate = rate;
                    if (stalled) Assert.That(rate, Is.InRange(0f, normalRate * .25f));
                    else Assert.AreEqual(normalRate, rate, .01f);
                }
                var clock = flow.Landmark.transform.position;
                var views = new[]
                {
                    ("plaza", clock + new Vector3(-6, 1.62f, -11), clock + Vector3.up * 5f),
                    ("window", window.position + new Vector3(0, -.23f, -1.08f), window.position),
                    ("street", clock + new Vector3(9, 1.62f, 18), factory + Vector3.up * 2f),
                    ("facade", new Vector3(-5, 1.62f, -5), new Vector3(-5.896f, 2, -9.678f))
                };
                foreach (var (id, eye, target) in views)
                {
                    camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                    Snap(camera, "period-" + stageId + "-" + id);
                }
                for (int i = 0; i < panes.Length; i++)
                {
                    Assert.IsTrue(panes[i].enabled && panes[i].gameObject.activeInHierarchy, "停摆不能挖空窗洞");
                    Assert.AreSame(original[i], panes[i].sharedMaterial);
                    panes[i].GetPropertyBlock(block);
                    if (stalled)
                    {
                        Assert.AreEqual(Color.black, block.GetColor("_EmissionColor"));
                        Assert.AreEqual(1, block.GetColor("_BaseColor").a);
                    }
                    else Assert.IsTrue(block.isEmpty);
                }
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Z_Alpha02_Shots()
        {
            if (!ShotsRequested) { Assert.Ignore("未带 -alpha02Shots，跳过实拍。"); yield break; }
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            var camera = flow.Player.View;
            for (int i = 0; i < 6; i++) yield return null;

            // 01 第一天开场旁白
            Assert.IsTrue(director.Dialogue.IsPlaying, "冷启动应播第一天的开场旁白");
            director.Dialogue.Advance();
            yield return null;
            Snap(camera, "01_day1_narration");

            // 02 巨钟广场（第一天，七点四十）
            yield return Settle(director);
            Place(flow, SquareSpot(flow, 15f), flow.Landmark.transform.position + Vector3.up * 6f);
            yield return null;
            Snap(camera, "02_day1_clock_square");

            // 03 当天的检修面板打开
            var panel = flow.Content.First(station => station != null && station.Id == "grid.day1").Grid;
            director.OpenStation("grid.day1");
            for (int i = 0; i < 4; i++) yield return null;
            Snap(camera, "03_day1_clock_panel");
            flow.Input.Pop();
            for (int i = 0; i < 3; i++) yield return null;

            // 04 停摆的清晨：钟停在三点
            Jump(director, "stall");
            yield return Settle(director);
            Assert.AreEqual(AlphaWorldPeriod.Stalled, director.Stage.Period);
            Place(flow, SquareSpot(flow, 15f), flow.Landmark.transform.position + Vector3.up * 6f);
            yield return null;
            Snap(camera, "04_stalled_clock_square");

            // 05 镇中心的电话
            Jump(director, "call");
            yield return Settle(director);
            Assert.IsTrue(director.Allow("phone"), "停摆之后电话开放");
            flow.UsePhone();
            for (int i = 0; i < 4; i++) yield return null;
            Assert.IsTrue(flow.Phone.Active);
            Snap(camera, "05_phone_call");
            flow.Input.Pop();

            // 06 安东尼
            Jump(director, "anthony.talk");
            yield return Settle(director);
            var anthony = Npc(director, "anthony");
            Assert.IsTrue(anthony.gameObject.activeInHierarchy);
            Assert.IsTrue(TalkTo(flow, anthony, "anthony.talk"), "按 E 应与安东尼说话");
            director.Dialogue.Advance();
            yield return null;
            Snap(camera, "06_anthony_talk");
            director.Dialogue.Close();

            // 07 伊万
            Jump(director, "tavern.talk1");
            yield return Settle(director);
            var ivan = Npc(director, "ivan");
            Assert.IsTrue(TalkTo(flow, ivan, "tavern.talk1"), "按 E 应与伊万说话");
            director.Dialogue.Advance();
            yield return null;
            Snap(camera, "07_ivan_talk");
            director.Dialogue.Close();

            // 08 主教
            Jump(director, "church.talk");
            yield return Settle(director);
            var bishop = director.Npcs.First(npc => npc != null && npc.PersonId == "bishop" && !npc.Silent);
            Assert.IsTrue(TalkTo(flow, bishop, "church.talk"), "按 E 应与主教说话");
            director.Dialogue.Advance();
            yield return null;
            Snap(camera, "08_bishop_talk");
            director.Dialogue.Close();

            // 09 内室：祷告离场后，摆渡人在跟前自己开口
            Jump(director, "church.inner");
            yield return Settle(director);
            Assert.IsNotNull(director.Tableau, "教堂应有内室演出");
            director.Tableau.RestoreFinished(true);
            var ferryman = Npc(director, "ferryman");
            Assert.IsTrue(ferryman.gameObject.activeInHierarchy, "演出结束后摆渡人应在场");
            Place(flow, Before(ferryman.transform, 2.4f), ferryman.transform.position + Vector3.up * 1.6f);
            float until = Time.realtimeSinceStartup + 5f;
            while (!director.Dialogue.IsPlaying && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(director.Dialogue.IsPlaying, "走近摆渡人应自动开口");
            director.Dialogue.Advance();
            yield return null;
            Snap(camera, "09_ferryman_revelation");
            director.Dialogue.Close();

            // 10 结局分镜
            Jump(director, "ending");
            yield return Settle(director);
            yield return new WaitForSecondsRealtime(1f);
            Snap(camera, "10_ending_comic");

            // 11 修好之后：八点，钟在走
            // done 段的收尾与片尾现在会自动回主菜单；这一镜只取「恢复后的钟楼」，所以先记作已看完，
            // 让 Settle 只进入 done 段而不触发自动返回（自动返回由 AlphaContentTests.FinalRepair... 验）。
            var doneState = AlphaPuzzleRuntime.Current;
            doneState.AddEvent(AlphaStoryDirector.OutroKey("done"));
            doneState.AddEvent(AlphaStoryDirector.PagesKey("done"));
            Jump(director, "done");
            yield return Settle(director);
            Assert.AreEqual(AlphaWorldPeriod.Restored, director.Stage.Period);
            Place(flow, SquareSpot(flow, 15f), flow.Landmark.transform.position + Vector3.up * 6f);
            yield return null;
            Snap(camera, "11_restored_clock_square");
            Debug.Log("[AlphaStory] shots -> " + ShotFolder);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator C_StalledThirdDay_ShowsBothStoryPages_ThenHandsOverToTheCall()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            Assert.IsNotNull(director);
            var state = AlphaPuzzleRuntime.Current;
            // 前两天各一块检修面板都由真实关卡承担；这里把前两天补成已完成，从第三天清晨开始看。
            state.MarkSolved("grid.day1");
            state.MarkSolved("grid.day2");
            foreach (string day in new[] { "day1", "day2" })
            {
                state.AddEvent(AlphaStoryDirector.IntroKey(day));
                state.AddEvent(AlphaStoryDirector.OutroKey(day));
            }
            var hud = director.Dialogue.Hud;
            float deadline = Time.realtimeSinceStartup + 40f;
            while (!hud.PageShown && Time.realtimeSinceStartup < deadline)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                if (director.Dialogue.WaitingChoice) director.Dialogue.Choose(0);
                yield return null;
            }
            Assert.IsTrue(hud.PageShown, "停摆的过场后面应接上黑屏故事页");
            Assert.AreEqual("stall", director.StageId, "故事页在停摆这一段里");
            Assert.IsFalse(flow.Landmark.Running, "第三天巨钟真的停住");
            flow.Input.SendMessage("OnApplicationFocus", false);
            yield return null;
            Assert.IsTrue(hud.PageShown);
            Assert.IsTrue(AlphaProgressFile.Load().IsPending("pages.stall"));
            Assert.IsFalse(state.HasEvent("pages.stall"));
            flow.Input.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSecondsRealtime(.7f);
            Snap(flow.Player.View, "30_story_page_wake");
            StringAssert.Contains("没有回应", PageText(director), "第一页是「喂，醒醒」");
            hud.RequestPageTurn();
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && PageText(director).Contains("没有回应")) yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            Snap(flow.Player.View, "31_story_page_faded");
            StringAssert.Contains("但维修师什么都还记得", PageText(director), "第二页讲一天之后小镇醒来");
            hud.RequestPageTurn();
            deadline = Time.realtimeSinceStartup + 20f;
            while (director.Busy && Time.realtimeSinceStartup < deadline)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                if (director.Dialogue.WaitingChoice) director.Dialogue.Choose(0);
                yield return null;
            }
            Assert.IsFalse(hud.PageShown, "翻完最后一页应收起故事页");
            Assert.That(state.HasEvent(AlphaStoryDirector.PagesKey("stall")), Is.True, "故事页只播一次，由存档记住");
            Assert.AreEqual("call", director.StageId, "故事页之后是回住所打电话");
            Assert.AreEqual(0f, hud.Fade, "接上下一段时应已经亮起来");
        }

        // ── helpers ──────────────────────────────────────────────

        static AlphaStoryNpc Npc(AlphaStoryDirector director, string personId) =>
            director.Npcs.First(npc => npc != null && npc.PersonId == personId && !npc.Silent || npc != null && personId == "ferryman");

        static string PageText(AlphaStoryDirector director) =>
            director.Dialogue.Hud.PageShown ? director.Dialogue.Hud.PageText : "";

        static bool PanelActive(AlphaMainlineFlow flow, string id)
        {
            var station = flow.Content.Find(item => item != null && item.Id == id);
            var panel = station != null ? station.Grid : null;
            if (panel == null && id == flow.ClockId) panel = flow.ClockPanel;
            return panel != null && panel.gameObject.activeInHierarchy;
        }

        /// <summary>正式场景里每一块巨钟面板都必须是过点规则、金色标记齐全、Mesh 引用有效。</summary>
        static void AssertClockPanel(AlphaMainlineFlow flow, string id, int required)
        {
            var station = flow.Content.Find(item => item != null && item.Id == id);
            var panel = station != null ? station.Grid : null;
            if (panel == null && id == flow.ClockId) panel = flow.ClockPanel;
            Assert.IsNotNull(panel, id + " 面板不存在");
            Assert.AreEqual(GridLineRule.RequiredPath, panel.Layout.Rule, id + " 应使用必经点规则");
            StringAssert.Contains("金色标记", panel.Instruction, id + " 的提示文案不对");
            Assert.AreEqual(required, panel.RequiredMarkers?.Length ?? 0, id + " 的必经标记数量不对");
            Assert.IsTrue(panel.RequiredMarkers.All(marker => marker != null &&
                marker.GetComponent<MeshFilter>().sharedMesh != null), id + " 的必经点缺 Mesh");
        }

        /// <summary>换段有黑场和旁白，按真实时间等；旁白一路推进，直到导演空闲、阶段对上。</summary>
        static IEnumerator Settle(AlphaStoryDirector director, float seconds = 20f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                if (director.Dialogue.WaitingChoice)
                {
                    if (director.Dialogue.CanContinue) director.Dialogue.ChooseContinue();
                    else director.Dialogue.Choose(director.Dialogue.Current.Choices.Length - 1);
                }
                if (director.Dialogue.Hud.PageShown) director.Dialogue.Hud.RequestPageTurn();
                yield return null;
                if (!director.Busy && !director.Dialogue.IsPlaying &&
                    director.StageId == director.Story.Stages[Mathf.Max(0, AlphaStoryRules.Current(director.Story, AlphaPuzzleRuntime.Current))].Id)
                    break;
            }
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>把此前的阶段都补成已完成（谜题、事件、已读各按各的方式），让导演走到指定阶段。</summary>
        static void Jump(AlphaStoryDirector director, string stageId)
        {
            var state = AlphaPuzzleRuntime.Current;
            int target = director.Story.IndexOf(stageId);
            Assert.GreaterOrEqual(target, 0, "日程表里没有阶段 " + stageId);
            for (int i = 0; i < target; i++)
            {
                var stage = director.Story.Stages[i];
                var require = stage.Require;
                if (require.Kind == AlphaStoryKind.Puzzle) state.MarkSolved(require.Id);
                else if (require.Kind == AlphaStoryKind.Event) state.AddEvent(require.Id);
                else state.AddRead(require.Id);
                state.AddEvent(AlphaStoryDirector.IntroKey(stage.Id));
                state.AddEvent(AlphaStoryDirector.OutroKey(stage.Id));
                state.AddEvent(AlphaStoryDirector.PagesKey(stage.Id));
            }
        }

        /// <summary>站到目标跟前，视线对准它。目标朝向未知时绕一圈试，直到交互器的射线真的命中。</summary>
        static bool AimAt(AlphaMainlineFlow flow, PlayerInteractor interactor, Vector3 target, float distance)
        {
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f, 45f, 135f, 225f, 315f })
            {
                var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var feet = target - direction * distance;
                feet.y = flow.Game.RespawnPoint.y - .13f;
                Place(flow, feet, target);
                if (interactor.Scan() && interactor.Target != null) return true;
            }
            return false;
        }

        /// <summary>按 E 的等价：站到人物面前，射线命中他，再走交互器。</summary>
        static bool TalkTo(AlphaMainlineFlow flow, AlphaStoryNpc npc, string stageId)
        {
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            foreach (float distance in new[] { 2.0f, 1.6f, 2.6f })
            {
                Place(flow, Before(npc.transform, distance), npc.transform.position + Vector3.up * 1.3f);
                if (interactor.Scan() && ReferenceEquals(interactor.Target, npc)) return interactor.TryInteract();
            }
            return false;
        }

        static Vector3 Before(Transform target, float distance)
        {
            Vector3 forward = target.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            return target.position + forward.normalized * distance;
        }

        /// <summary>广场上退开一段距离、正对巨钟的立足点；地面高度用射线问场景。</summary>
        static Vector3 SquareSpot(AlphaMainlineFlow flow, float distance)
        {
            var clock = flow.Landmark.transform.position;
            Vector3 spot = clock + new Vector3(0f, 0f, -distance);
            if (Physics.Raycast(spot + Vector3.up * 40f, Vector3.down, out var hit, 80f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                spot.y = hit.point.y + .05f;
            else
                spot.y = flow.Game.RespawnPoint.y;
            return spot;
        }

        static void Place(AlphaMainlineFlow flow, Vector3 feet, Vector3 lookAt)
        {
            flow.Game.SetMode(GameplayMode.Explore);
            Vector3 delta = lookAt - feet;
            flow.Player.Place(feet, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            Vector3 sight = lookAt - flow.Player.View.transform.position;
            flow.Player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
        }

        /// <summary>玩家相机 → RenderTexture → ReadPixels：批处理下不依赖 ScreenCapture，含 ScreenSpace-Camera 的界面。</summary>
        static void Snap(Camera camera, string id)
        {
            Directory.CreateDirectory(ShotFolder);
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
                File.WriteAllBytes(Path.Combine(ShotFolder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                camera.targetTexture = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
            Debug.Log("[AlphaStory] CAPTURED " + id);
        }
    }
}
