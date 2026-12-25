using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>2026-12-17 对话系统专项：稳定选项 ID、跨对话共享、选择/完成状态与图校验。</summary>
    public sealed class DialogueRepairTests
    {
        static AlphaDialogueScript Load(string id) => Resources.Load<AlphaDialogueScript>("AlphaStory/D_" + id);

        static AlphaDialogueScript Make(params AlphaDialogueLine[] lines)
        {
            var s = ScriptableObject.CreateInstance<AlphaDialogueScript>();
            s.Id = "test.dialogue"; s.CompletionId = s.Id; s.Lines = lines; return s;
        }

        static AlphaDialogueLine Single(string label = "", string go = "", AlphaDialogueChoice[] choices = null, bool end = false,
            string continueGoto = "", string continueChoiceId = "") =>
            new AlphaDialogueLine { Text = "测试行", Label = label, Goto = go, Choices = choices, EndAfterLine = end,
                ContinueGoto = continueGoto, ContinueChoiceId = continueChoiceId };

        [Test]
        public void FormalDialogueAssets_AllHaveStableChoiceIds_AndValidate()
        {
            var all = Resources.LoadAll<AlphaDialogueScript>("AlphaStory");
            Assert.That(all.Length, Is.GreaterThanOrEqualTo(20));
            int choices = 0, continues = 0;
            foreach (var script in all)
            {
                if (script.Id == "day3.outro" || script.Id == "day4.outro") continue; // 五幕旧版遗留资产，非现役正式对话
                Assert.IsTrue(script.Validate(out var error), script.Id + "：" + error);
                Assert.AreEqual(script.Id, script.CompletionId, "生成时明确写 CompletionId");
                var ids = new HashSet<string>();
                if (script.Lines == null) continue;
                foreach (var line in script.Lines)
                {
                    if (line?.Choices != null)
                        foreach (var c in line.Choices)
                        {
                            Assert.IsFalse(string.IsNullOrWhiteSpace(c.ChoiceId), script.Id + " 有选项缺 ChoiceId");
                            Assert.IsTrue(ids.Add(c.ChoiceId), script.Id + " 选项 ID 重复：" + c.ChoiceId);
                            choices++;
                        }
                    if (!string.IsNullOrEmpty(line?.ContinueGoto))
                    {
                        Assert.IsFalse(string.IsNullOrWhiteSpace(line.ContinueChoiceId), script.Id + " 的继续控件缺稳定 ID");
                        Assert.IsTrue(ids.Add(line.ContinueChoiceId), script.Id + " 继续控件 ID 重复：" + line.ContinueChoiceId);
                        continues++;
                    }
                }
            }
            Assert.AreEqual(35, choices, "独立继续控件不应再占正式剧情选项");
            Assert.AreEqual(5, continues, "只有明确允许退出的 5 个循环节点有独立继续控件");
            Assert.AreEqual(40, choices + continues, "正式剧情选项 + 独立继续控件 = 原有 40 个稳定 ID，无遗漏");
            Assert.IsNull(Resources.Load<AlphaDialogueScript>("AlphaStory/D_final.intro"), "未经原稿授权的 final.intro 应已删除");
            var finalStage = Resources.Load<AlphaStoryData>("AlphaStory/AlphaStory").Stages.Single(stage => stage.Id == "final");
            Assert.IsNull(finalStage.Intro, "final 阶段仍保留，但不能再播自拟旁白");
        }

        [Test]
        public void BishopAnswerChoices_ShareIdsAcrossFirstAndReturningMenus()
        {
            var first = Load("bishop.1");
            var again = Load("bishop.1b");
            var shared = new Dictionary<string, string>
            {
                { "bishop.job.moses", "bishop.ask.moses" },
                { "bishop.job.job", "bishop.ask.job" },
                { "bishop.job.abraham", "bishop.ask.abraham" },
                { "bishop.job.defer", "bishop.ask.think" },
            };
            foreach (var pair in shared)
            {
                var a = Choice(first, pair.Value);
                Assert.IsNotNull(a, "bishop.1 缺 " + pair.Value);
                Assert.AreEqual(pair.Key, a.ChoiceId, "首次菜单共享 ID");
                var label2 = pair.Value.Replace("bishop.ask", "bishop.ask2");
                var b = Choice(again, label2);
                Assert.IsNotNull(b, "bishop.1b 缺 " + label2);
                Assert.AreEqual(pair.Key, b.ChoiceId, "再次菜单共享同一 ChoiceId");
            }
            Assert.AreEqual(AlphaDialogueChoiceKind.AnswerAttempt, Choice(first, "bishop.ask.job").Kind);
            Assert.AreEqual(AlphaDialogueChoiceKind.Continue, Choice(first, "bishop.ask.think").Kind);
            var past = first.Lines.Single(line => line.Label == "bishop.past");
            Assert.IsNull(Choice(first, "bishop.past.join"), "「继续」不再是剧情选项");
            Assert.AreEqual("bishop.past.join", past.ContinueGoto);
            Assert.AreEqual("bishop.past.continue", past.ContinueChoiceId);
        }

        static AlphaDialogueChoice Choice(AlphaDialogueScript script, string gotoLabel)
        {
            if (script?.Lines == null) return null;
            foreach (var line in script.Lines)
                if (line?.Choices != null)
                    foreach (var c in line.Choices)
                        if (c != null && c.Goto == gotoLabel) return c;
            return null;
        }

        [Test]
        public void SelfWrittenChoicePrompts_AreRemoved_AndContinueIsIndependent()
        {
            var all = Resources.LoadAll<AlphaDialogueScript>("AlphaStory");
            foreach (var script in all)
            foreach (var line in script.Lines)
            {
                if (line == null) continue;
                foreach (var banned in new[] { "你还有什么想问的？", "你还想说什么？", "你在想什么？", "你打算怎么做？", "先这样吧。", "先不问了。", "我没有别的问题了。", "那你做了什么？" })
                    StringAssert.DoesNotContain(banned, line.Text ?? "", script.Id + " 仍残留自拟台词：" + banned);
            }

            var call = Load("call.outro");
            var callAsk = call.Lines.Single(line => line.Label == "ask");
            Assert.IsTrue(call.IsChoicesOnly(callAsk), "电话的选项节点不该再生成引导台词");
            Assert.AreEqual(3, callAsk.Choices.Length);
            Assert.AreEqual("ask.join", callAsk.ContinueGoto);
            Assert.AreEqual("call.ask.leave", callAsk.ContinueChoiceId);

            var ivan = Load("ivan.1");
            var ivanAsk = ivan.Lines.Single(line => line.Label == "ivan.ask");
            Assert.IsTrue(ivan.IsChoicesOnly(ivanAsk));
            Assert.AreEqual(2, ivanAsk.Choices.Length);
            Assert.AreEqual("ivan.join", ivanAsk.ContinueGoto);
            Assert.AreEqual("ivan.ask.leave", ivanAsk.ContinueChoiceId);

            var key = Load("church.key.outro");
            var keyAsk = key.Lines.Single(line => line.Label == "key.ask");
            Assert.IsTrue(key.IsChoicesOnly(keyAsk));
            Assert.AreEqual(2, keyAsk.Choices.Length);
            Assert.AreEqual("key.join", keyAsk.ContinueGoto);
            Assert.AreEqual("key.ask.leave", keyAsk.ContinueChoiceId);

            var god = Load("god");
            var industry = god.Lines.Single(line => line.Label == "god.industry");
            var why = god.Lines.Single(line => line.Label == "god.why");
            var choose = god.Lines.Single(line => line.Label == "god.choose");
            foreach (var q in new[] { industry, why, choose })
            {
                Assert.IsTrue(god.IsChoicesOnly(q));
                Assert.AreEqual(3, q.Choices.Length);
            }
            Assert.AreEqual("god.join2", industry.ContinueGoto, "工业话题允许随时退出");
            Assert.IsTrue(string.IsNullOrEmpty(why.ContinueGoto), "「你在想什么」是必答题，不能显示继续");
            Assert.IsTrue(string.IsNullOrEmpty(choose.ContinueGoto), "最后选择不能跳过");
        }

        [Test]
        public void DialogueHistory_IsIndependent_DeepCloned_AndRoundTrips()
        {
            var state = new AlphaPuzzleState();
            Assert.IsTrue(state.SelectDialogueChoice("ivan.ask.clock"));
            Assert.IsTrue(state.SelectDialogueChoice("ivan.ask.clock") == false, "重复确认只有一份");
            Assert.IsFalse(state.SelectDialogueChoice(""));
            Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.clock"));
            Assert.IsFalse(state.HasCompletedDialogueChoice("ivan.ask.clock"), "选过还不代表回答读完");
            Assert.IsFalse(state.IsSolved("ivan.ask.clock"));
            Assert.IsFalse(state.HasEvent("ivan.ask.clock"));
            state.CompleteDialogueChoice("ivan.ask.clock");
            state.CompleteDialogue("ivan.1");
            Assert.IsTrue(state.HasCompletedDialogue("ivan.1"));

            var copy = state.Clone();
            copy.SelectDialogueChoice("ivan.ask.person");
            copy.CompleteDialogue("ivan.2");
            Assert.IsFalse(state.HasSelectedDialogueChoice("ivan.ask.person"), "Clone 不得共享选项历史列表");
            Assert.IsFalse(state.HasCompletedDialogue("ivan.2"));
            var json = JsonUtility.ToJson(state);
            var loaded = JsonUtility.FromJson<AlphaPuzzleState>(json);
            Assert.IsTrue(loaded.Validate(), "带对话记忆的存档必须通过校验");
            Assert.IsTrue(loaded.HasSelectedDialogueChoice("ivan.ask.clock"));
            Assert.IsTrue(loaded.HasCompletedDialogueChoice("ivan.ask.clock"));
            Assert.IsTrue(loaded.HasCompletedDialogue("ivan.1"));
        }

        [Test]
        public void OldSaveWithoutDialogueFields_GetsEmptyListsNotGuessedHistory()
        {
            var old = JsonUtility.FromJson<AlphaPuzzleState>("{\"Day\":1,\"Chapter\":\"\",\"Events\":[\"talk.ivan.1\"]}");
            Assert.IsTrue(old.Validate());
            Assert.IsNotNull(old.SelectedDialogueChoices);
            Assert.IsNotNull(old.CompletedDialogueChoices);
            Assert.IsNotNull(old.CompletedDialogues);
            Assert.IsNotNull(old.DialogueEffects);
            Assert.AreEqual(0, old.SelectedDialogueChoices.Count, "不得凭旧事件猜具体选项");
            Assert.AreEqual(0, old.CompletedDialogues.Count);
            Assert.IsTrue(old.HasEvent("talk.ivan.1"), "旧事件仍保留兼容");
        }

        [Test]
        public void StateValidate_RejectsCompletedWithoutSelected_AndDuplicateChoices()
        {
            var a = new AlphaPuzzleState(); a.CompletedDialogueChoices.Add("ivan.ask.clock");
            Assert.IsFalse(a.Validate(), "完成过回答必须先有已选记录");
            var b = new AlphaPuzzleState(); b.SelectedDialogueChoices.Add("ivan.ask.clock"); b.SelectedDialogueChoices.Add("ivan.ask.clock");
            Assert.IsFalse(b.Validate(), "选项历史重复属于坏档");
            var c = new AlphaPuzzleState(); c.SelectedDialogueChoices.Add("");
            Assert.IsFalse(c.Validate());
        }

        [Test]
        public void Validation_RejectsBadGotosMissingIdsConflictsAndDeadLoops()
        {
            var badGoto = Make(Single("q", "nowhere"));
            Assert.IsFalse(badGoto.Validate(out var e1)); StringAssert.Contains("Goto", e1);
            var missingId = Make(Single("q", choices: new[] { new AlphaDialogueChoice { Text = "A", Goto = "end" } }), Single("end", end: true));
            Assert.IsFalse(missingId.Validate(out var e2)); StringAssert.Contains("ChoiceId", e2);
            var duplicateId = Make(Single("q", choices: new[] {
                new AlphaDialogueChoice { Text = "A", Goto = "end", ChoiceId = "x" },
                new AlphaDialogueChoice { Text = "B", Goto = "end", ChoiceId = "x" } }), Single("end", end: true));
            Assert.IsFalse(duplicateId.Validate(out var e3)); StringAssert.Contains("重复", e3);
            var conflict = Make(Single("q", choices: new[] { new AlphaDialogueChoice { Text = "A", Goto = "end", ChoiceId = "x" } }, end: true),
                Single("end", end: true));
            Assert.IsFalse(conflict.Validate(out var e4)); StringAssert.Contains("EndAfterLine", e4);
            var dead = Make(
                Single("q", choices: new[] { new AlphaDialogueChoice { Text = "A", Goto = "a", ChoiceId = "x" } }),
                Single("a", "q"));
            Assert.IsFalse(dead.Validate(out var e5)); StringAssert.Contains("出口", e5);
            Object.DestroyImmediate(badGoto); Object.DestroyImmediate(missingId); Object.DestroyImmediate(duplicateId);
            Object.DestroyImmediate(conflict); Object.DestroyImmediate(dead);
        }

        [Test]
        public void Validation_AllowsLoopWithSeparateContinueExit()
        {
            var loop = Make(
                Single("q", choices: new[] {
                    new AlphaDialogueChoice { Text = "问", Goto = "a", ChoiceId = "repeat", Kind = AlphaDialogueChoiceKind.RepeatableQuestion } },
                    continueGoto: "end", continueChoiceId: "continue"),
                Single("a", "q"),
                Single("end", end: true));
            Assert.IsTrue(loop.Validate(out var e), e);
            Assert.AreEqual(loop.IndexOfLabel("end"), loop.ResolveContinue(0), "Continue 走独立出口");
            Assert.AreEqual(-2, loop.ResolveNext(0), "独立 Continue 不占选项下标");
            var bad = Make(
                Single("q", choices: new[] { new AlphaDialogueChoice { Text = "问", Goto = "a", ChoiceId = "repeat" } }, continueGoto: "nowhere"),
                Single("a", "q"));
            Assert.IsFalse(bad.Validate(out var be)); StringAssert.Contains("ContinueGoto", be);
            Object.DestroyImmediate(loop); Object.DestroyImmediate(bad);
        }

        [Test]
        public void DialogueMemory_RoundTripsThroughAutoSaveAndTwoIndependentSlots()
        {
            string oldPath = AlphaProgressFile.Path;
            string dir = Path.Combine(Application.dataPath, "../Logs/DialogueRepair/Slots");
            Directory.CreateDirectory(dir);
            string stem = "dialogue_memory_" + Guid.NewGuid().ToString("N");
            string path = Path.Combine(dir, stem + ".json");
            try
            {
                AlphaProgressFile.Path = path;
                var auto = new AlphaPuzzleState();
                auto.SelectDialogueChoice("ivan.ask.clock");
                auto.CompleteDialogueChoice("ivan.ask.clock");
                auto.CompleteDialogue("ivan.1");
                Assert.IsTrue(AlphaProgressFile.Save(auto));

                var slot1 = new AlphaPuzzleState();
                slot1.SelectDialogueChoice("bishop.job.moses");
                Assert.IsTrue(AlphaProgressFile.SaveSlot(1, slot1));
                var slot2 = new AlphaPuzzleState();
                slot2.SelectDialogueChoice("bishop.job.abraham");
                Assert.IsTrue(AlphaProgressFile.SaveSlot(2, slot2));

                var loadedAuto = AlphaProgressFile.Load();
                Assert.IsNotNull(loadedAuto);
                Assert.IsTrue(loadedAuto.HasSelectedDialogueChoice("ivan.ask.clock"));
                Assert.IsTrue(loadedAuto.HasCompletedDialogue("ivan.1"));
                var loaded1 = AlphaProgressFile.LoadSlot(1);
                var loaded2 = AlphaProgressFile.LoadSlot(2);
                Assert.IsTrue(loaded1.HasSelectedDialogueChoice("bishop.job.moses"));
                Assert.IsFalse(loaded1.HasSelectedDialogueChoice("bishop.job.abraham"), "槽位1不能被槽位2污染");
                Assert.IsTrue(loaded2.HasSelectedDialogueChoice("bishop.job.abraham"));
                Assert.IsFalse(loaded2.HasSelectedDialogueChoice("bishop.job.moses"), "槽位2不能被槽位1污染");
                Assert.IsFalse(loadedAuto.HasSelectedDialogueChoice("bishop.job.moses"), "自动档独立");
            }
            finally
            {
                AlphaProgressFile.Path = oldPath;
                File.Delete(path);
                File.Delete(AlphaProgressFile.BackupOf(path));
                File.Delete(Path.Combine(dir, stem + ".slot-1.json"));
                File.Delete(Path.Combine(dir, stem + ".slot-2.json"));
            }
        }

    }
}