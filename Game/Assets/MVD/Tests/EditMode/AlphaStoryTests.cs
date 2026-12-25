using System;
using System.Collections.Generic;
using System.Linq;
using Group9.MVD.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests.EditMode
{
    public sealed class AlphaStoryTests
    {
        const string StoryPath = "Assets/MVD/Resources/AlphaStory/AlphaStory.asset";

        [Test]
        public void StoryAsset_IsValidAndHasAllStages()
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryPath);
            Assert.IsNotNull(story, "缺少剧情日程表：" + StoryPath);
            Assert.IsTrue(story.Validate(out string error), error);
            Assert.GreaterOrEqual(story.Stages.Length, 20);
            Assert.AreEqual("day1", story.Stages[0].Id);
            Assert.AreEqual("done", story.Stages[story.Stages.Length - 1].Id);
        }

        [Test]
        public void TownBindings_ResolveRequirementsRewardsAndViewAnchors()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath);
            var flows = Object.FindObjectsByType<AlphaMainlineFlow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, flows.Length);
            var flow = flows.Single();
            var director = flow.Story;
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryPath), director.Story);
            Assert.IsTrue(director.Story.Validate(out string error), error);
            foreach (var anchor in new[] { director.SpawnPoint, flow.Landmark.PlayerStand, flow.Landmark.PanelAnchor,
                         flow.Landmark.PanelView, director.Tableau.BishopExit })
                Assert.IsTrue(anchor && anchor.gameObject.scene == flow.gameObject.scene, "主线取景或站位缺失");
            Assert.AreEqual(AlphaPuzzleState.PhonePuzzleId, flow.PhoneId);
            Assert.AreEqual(flow.PhoneId, flow.Phone.Data.PuzzleId);
            Assert.AreEqual(flow.PhoneId, "phone." + flow.Phone.Data.DialNumber());
            var ids = new HashSet<string>();
            foreach (var (id, bridge) in new[] { (flow.PhoneId, flow.PhoneBridge), (flow.PianoId, flow.PianoBridge),
                         (flow.ClockId, flow.ClockBridge), (flow.DoorId, flow.DoorBridge) })
            {
                Assert.IsTrue(!string.IsNullOrWhiteSpace(id) && ids.Add(id), id);
                Assert.AreEqual(id, bridge.PuzzleId);
            }
            var keys = Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(door => door.KeyId).ToHashSet();
            var docs = new HashSet<string>();
            foreach (var doc in Resources.LoadAll<ItemDocumentData>("Puzzles"))
                Assert.IsTrue(!string.IsNullOrWhiteSpace(doc.Id) && docs.Add(doc.Id), doc.name);
            foreach (var station in flow.Content)
            {
                Assert.IsTrue(!string.IsNullOrWhiteSpace(station.Id) && ids.Add(station.Id), station.Id);
                Assert.AreEqual(1, new Object[] { station.Panel, station.Grid, station.Comic, station.Columns }
                    .Count(component => component != null), station.Id);
                if (!string.IsNullOrEmpty(station.RewardId))
                    Assert.IsTrue(keys.Contains(station.RewardId) || docs.Contains(station.RewardId), station.RewardId);
                if (station.Panel is ItemExamine examine)
                    Assert.AreEqual(station.Id, examine.Data.Id);
            }
            var stages = director.Story.Stages;
            foreach (var npc in director.Npcs)
            foreach (var talk in npc.Talks)
            {
                Assert.GreaterOrEqual(director.Story.IndexOf(talk.Stage), 0, npc.name);
                Assert.IsTrue(talk.Script.Validate(out string reason), reason);
                foreach (var line in talk.Script.Lines)
                    if (!string.IsNullOrEmpty(line.GrantDocument))
                        Assert.IsTrue(docs.Contains(line.GrantDocument), line.GrantDocument);
            }
            foreach (var stage in stages.Take(stages.Length - 1))
            {
                var id = stage.Require.Id;
                var lines = director.Npcs.SelectMany(npc => npc.Talks).Where(talk => talk.Stage == stage.Id)
                    .SelectMany(talk => talk.Script.Lines);
                if (stage.Require.Kind == AlphaStoryKind.Event)
                    Assert.IsTrue(lines.Any(line => line.SetEvent == id), id);
                if (stage.Require.Kind == AlphaStoryKind.Puzzle)
                    Assert.IsTrue(ids.Contains(id) || lines.Any(line => line.SolvePuzzle == id), id);
                if (stage.Require.Kind == AlphaStoryKind.Read)
                    Assert.IsTrue(docs.Contains(id) && ids.Contains(id), id);
                if (!string.IsNullOrEmpty(stage.OpenOnEnter))
                    Assert.IsTrue(ids.Contains(stage.OpenOnEnter), stage.OpenOnEnter);
            }
        }

        [Test]
        public void StoryRules_ProgressesThroughEventsAndPuzzles()
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryPath);
            Assert.IsNotNull(story);
            var state = new AlphaPuzzleState();
            Assert.AreEqual(0, AlphaStoryRules.Current(story, state));

            state.MarkSolved("grid.day1");
            Assert.AreEqual(1, AlphaStoryRules.Current(story, state));

            state.MarkSolved("grid.day2");
            // 第三天是停摆过场（完成条件是事件 grid.stall）。
            Assert.AreEqual(story.IndexOf("stall"), AlphaStoryRules.Current(story, state));
            state.AddEvent("grid.stall");
            Assert.AreEqual(story.IndexOf("call"), AlphaStoryRules.Current(story, state));

            int callGate = AlphaStoryRules.GateOf(story, "phone.19810");
            Assert.Greater(callGate, 0);
            Assert.IsFalse(AlphaStoryRules.StationOpen(story, 0, "phone.19810"));
            Assert.IsTrue(AlphaStoryRules.StationOpen(story, callGate, "phone.19810"));
        }

        [Test]
        public void PuzzleState_EventsCloneAndValidate()
        {
            var state = new AlphaPuzzleState();
            Assert.IsTrue(state.AddEvent("talk.anthony.1"));
            Assert.IsFalse(state.AddEvent("talk.anthony.1"));
            Assert.IsTrue(state.HasEvent("talk.anthony.1"));
            Assert.IsTrue(state.Validate());

            var copy = state.Clone();
            Assert.IsTrue(copy.HasEvent("talk.anthony.1"));
            copy.AddEvent("seen.god");
            Assert.IsFalse(state.HasEvent("seen.god"));

            // Q05：演出检查点先 Pending，播完才进 Events；副本必须带着待播状态。
            Assert.IsTrue(state.BeginCheckpoint("pages.stall"));
            Assert.IsTrue(state.IsPending("pages.stall"));
            Assert.IsTrue(state.Validate(), "Pending 不应破坏存档校验");
            var pendingCopy = state.Clone();
            Assert.IsTrue(pendingCopy.IsPending("pages.stall"));
            Assert.IsTrue(state.CompleteCheckpoint("pages.stall"));
            Assert.IsFalse(state.IsPending("pages.stall"));
            Assert.IsTrue(state.HasEvent("pages.stall"));
            Assert.IsFalse(state.CompleteCheckpoint("pages.stall"), "重复提交不应再改状态");
        }

        [Test]
        public void PendingCheckpointAlreadyCompleted_IsNormalizedAway()
        {
            var state = new AlphaPuzzleState();
            Assert.IsTrue(state.AddEvent("outro.day1"));
            state.Pending.Add("outro.day1");
            Assert.IsTrue(state.Validate());
            Assert.IsFalse(state.IsPending("outro.day1"), "已完成的演出不能留在待播列表里");
        }

        [Test]
        public void Storyline_FollowsTheConfirmedScriptAndPages()
        {
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(StoryPath);
            Assert.IsNotNull(story);
            // 第三天就是停摆那天：前两天各一块检修面板，第三天的过场后面接镇中心。
            Assert.AreEqual(-1, story.IndexOf("day3"));
            Assert.AreEqual(-1, story.IndexOf("day4"));
            Assert.Less(story.IndexOf("day2"), story.IndexOf("stall"));
            Assert.Less(story.IndexOf("stall"), story.IndexOf("call"));
            var stall = story.Stages[story.IndexOf("stall")];
            Assert.AreEqual(AlphaStoryKind.Narrative, stall.Require.Kind);
            Assert.AreEqual(2, stall.Pages.Length, "停摆后是两页故事");
            StringAssert.Contains("喂，醒醒", stall.Pages[0].Text);
            StringAssert.Contains("但维修师什么都还记得", stall.Pages[1].Text);
            // 约伯的问题在主教的对话里，答对才把 lock.job 记成完成；教堂里没有独立的知识锁阶段。
            Assert.AreEqual(-1, story.IndexOf("church.job"));
            Assert.AreEqual("lock.job", story.Stages[story.IndexOf("church.talk")].Require.Id);
            var bishop = AssetDatabase.LoadAssetAtPath<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/D_bishop.1.asset");
            Assert.IsNotNull(bishop);
            int question = Array.FindIndex(bishop.Lines, line => line.Label == "bishop.ask");
            Assert.GreaterOrEqual(question, 0, "主教的话里应有约伯那个问题");
            Assert.AreEqual(4, bishop.Lines[question].Choices.Length);
            var job = bishop.Lines[Array.FindIndex(bishop.Lines, line => line.Label == "bishop.ask.job")];
            Assert.AreEqual("lock.job", job.SolvePuzzle, "只有选对约伯才登记 lock.job");
            var wrong = bishop.Lines[Array.FindIndex(bishop.Lines, line => line.Label == "bishop.ask.moses")];
            Assert.AreEqual("bishop.ask", wrong.Goto, "答错回到问题本身，可以再选");
            Assert.IsTrue(string.IsNullOrEmpty(wrong.SolvePuzzle), "答错不算解开");
            // 电话与摆渡人的几组反复提问都以「汇合」收尾，选项跳转全部落在存在的行上。
            foreach (var id in new[] { "call.outro", "ivan.1", "god" })
            {
                var script = AssetDatabase.LoadAssetAtPath<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/D_" + id + ".asset");
                Assert.IsNotNull(script, id);
                Assert.IsTrue(script.Validate(out string error), error);
                int groups = Array.FindAll(script.Lines, line => line.Choices != null && line.Choices.Length > 0).Length;
                Assert.Greater(groups, 0, id + " 应有可选的问话");
            }
        }

        [Test]
        public void StoryCast_AllFivePrefabsHaveValidHumanoidAnimator()
        {
            foreach (string name in new[] { "Repairwoman", "Anthony", "Ivan", "Bishop", "Ferryman" })
            {
                string path = "Assets/MVD/Characters/" + name + "/" + name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, "缺少人物 Prefab：" + path);
                var animator = prefab.GetComponent<Animator>();
                Assert.IsNotNull(animator, name + " 缺少 Animator");
                Assert.IsNotNull(animator.avatar, name + " 缺少 Avatar");
                Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, name + " Avatar 不是有效 Humanoid");
                Assert.IsNotNull(animator.runtimeAnimatorController, name + " 缺少 AnimatorController");
            }
        }
    }
}
