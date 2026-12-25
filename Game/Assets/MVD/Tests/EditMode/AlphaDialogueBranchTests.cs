// BV-M01 / REV-01：主教问答分支语义。遍历一律走 AlphaDialogueScript.ResolveNext 共享核心，不另写解析。
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Tests
{
    public sealed class AlphaDialogueBranchTests
    {
        AlphaDialogueScript one, reask;

        [SetUp]
        public void Load()
        {
            one = Resources.Load<AlphaDialogueScript>("AlphaStory/D_bishop.1");
            reask = Resources.Load<AlphaDialogueScript>("AlphaStory/D_bishop.1b");
            Assert.That(one, Is.Not.Null, "D_bishop.1 丢了");
            Assert.That(reask, Is.Not.Null, "D_bishop.1b 丢了");
            Assert.That(one.Validate(out var e1), Is.True, "D_bishop.1 校验失败：" + e1);
            Assert.That(reask.Validate(out var e2), Is.True, "D_bishop.1b 校验失败：" + e2);
        }

        [TestCase("bishop.ask.job", "bishop.ask.abraham")]
        [TestCase("bishop.ask2.job", "bishop.ask2.abraham")]
        public void CorrectAnswerTerminatesBeforeRejectedBranch(string jobLabel, string abrahamLabel)
        {
            var script = jobLabel.StartsWith("bishop.ask2") ? reask : one;
            var visited = Walk(script, script.IndexOfLabel(jobLabel), null);
            Assert.That(visited[visited.Count - 1].EndAfterLine, Is.True, "正确分支收尾句要标 EndAfterLine");
            Assert.That(visited[visited.Count - 1].SolvePuzzle, Is.EqualTo("lock.job").Or.EqualTo(""),
                visited[visited.Count - 1].SolvePuzzle == "lock.job" ? "解谜行在答话行" : "");
            foreach (var line in visited)
                Assert.That(line.Label, Is.Not.EqualTo(abrahamLabel), "答对约伯后不该听到亚伯拉罕的否定词");
        }

        [TestCase("bishop.ask.moses", "bishop.ask")]
        [TestCase("bishop.ask.abraham", "bishop.ask")]
        [TestCase("bishop.ask2.moses", "bishop.ask2")]
        [TestCase("bishop.ask2.abraham", "bishop.ask2")]
        public void WrongAnswerLoopsBackToQuestion(string wrongLabel, string askLabel)
        {
            var script = wrongLabel.StartsWith("bishop.ask2") ? reask : one;
            int ask = script.IndexOfLabel(askLabel);
            // 选项行本身必须等待玩家选择，不得隐式顺延进下一个分支（REV-01）。
            Assert.That(script.ResolveNext(ask), Is.EqualTo(-2), "提问行没有选择时必须等待");
            var visited = Walk(script, script.IndexOfLabel(wrongLabel), null);
            Assert.That(visited[visited.Count - 1].EndAfterLine, Is.False, "答错不该终止对话");
            Assert.That(visited[visited.Count - 1].Label, Does.StartWith(askLabel), "答错要回到提问处重问");
        }

        [TestCase("bishop.ask.think", "bishop.leave")]
        [TestCase("bishop.ask2.think", "bishop.leave2")]
        public void ThinkChoiceLeavesAndCanReturn(string thinkLabel, string leaveLabel)
        {
            var script = thinkLabel.StartsWith("bishop.ask2") ? reask : one;
            var visited = Walk(script, script.IndexOfLabel(thinkLabel), null);
            Assert.That(visited[visited.Count - 1].Label, Is.EqualTo(leaveLabel), "再想想走到离开行收尾");
            Assert.That(visited[visited.Count - 1].EndAfterLine, Is.False, "离开行靠后续数据回归，不在行内终止");
        }

        [TestCase("bishop.1", "bishop.past", "bishop.past.join")]
        [TestCase("god", "god.industry", "god.join2")]
        public void FollowupsReturnUntilPlayerContinues(string id, string menu, string exit)
        {
            var script = Resources.Load<AlphaDialogueScript>("AlphaStory/D_" + id);
            int question = script.IndexOfLabel(menu);
            Assert.AreEqual(3, script.Lines[question].Choices.Length, "三个原稿问题选项；继续不再混在剧情选项里");
            for (int i = 0; i < 3; ++i)
                Assert.AreEqual(question, script.ResolveNext(script.ResolveNext(question,i)));
            Assert.AreEqual(script.IndexOfLabel(exit), script.ResolveContinue(question), "独立 ContinueGoto 才通往汇合");
            Assert.AreEqual(-2, script.ResolveNext(question), "未选剧情选项必须等待，不能顺延");
        }

        [Test]
        public void LockJobGrantedExactlyOnceOnCorrectPath()
        {
            int solveLines = 0;
            foreach (var line in Walk(one, one.IndexOfLabel("bishop.ask.job"), null))
                if (line.SolvePuzzle == "lock.job") solveLines++;
            Assert.That(solveLines, Is.EqualTo(1), "正确路径上 lock.job 只登记一次");
        }

        [Test]
        public void RepeatedLabelsAreRejected()
        {
            var dup = ScriptableObject.CreateInstance<AlphaDialogueScript>();
            dup.Id = "test.dup";
            dup.Lines = new[]
            {
                new AlphaDialogueLine { Label = "a", Text = "一" },
                new AlphaDialogueLine { Label = "a", Text = "二" },
            };
            Assert.That(dup.Validate(out var err), Is.False, "重复 Label 要校验失败");
            Assert.That(err, Does.Contain("重复"));
            UnityEngine.Object.DestroyImmediate(dup);
        }

        [Test]
        public void GotoAndEndAfterLineSemantics()
        {
            var s = ScriptableObject.CreateInstance<AlphaDialogueScript>();
            s.Id = "test.resolve";
            s.Lines = new[]
            {
                new AlphaDialogueLine { Label = "a", Text = "一", Goto = "c" },
                new AlphaDialogueLine { Label = "b", Text = "二" },
                new AlphaDialogueLine { Label = "c", Text = "三", EndAfterLine = true },
                new AlphaDialogueLine { Label = "d", Text = "四" },
            };
            Assert.That(s.ResolveNext(0), Is.EqualTo(2), "Goto 优先跳转");
            Assert.That(s.ResolveNext(2), Is.EqualTo(-1), "EndAfterLine 优先于顺延，即使后面还有行");
            Assert.That(s.ResolveNext(1), Is.EqualTo(2), "空 Goto 顺延");
            Assert.That(s.ResolveNext(3), Is.EqualTo(-1), "末尾顺延出界即结束");
            Assert.That(s.ResolveNext(99), Is.EqualTo(-1), "越界即结束");
            UnityEngine.Object.DestroyImmediate(s);
        }

        // 与运行器同源的遍历：只调 ResolveNext，推进规则与 AlphaDialogueRunner 完全一致。
        static List<AlphaDialogueLine> Walk(AlphaDialogueScript script, int start, Dictionary<int, int> choicePlan)
        {
            var seen = new List<AlphaDialogueLine>();
            int i = start, guard = script.Lines.Length * 9 + 8;
            var followed = choicePlan ?? new Dictionary<int, int>();
            while (i >= 0 && i < script.Lines.Length && guard-- > 0)
            {
                var line = script.Lines[i];
                seen.Add(line);
                int taken = -1;
                if (line.Choices != null && line.Choices.Length > 0)
                {
                    if (!followed.TryGetValue(i, out int previous)) return seen;   // 没有选择计划：到此等待
                    taken = Mathf.Min(previous + 1, line.Choices.Length - 1);
                    followed[i] = taken;
                }
                int next = script.ResolveNext(i, taken);
                if (next < 0) break;
                i = next;
            }
            return seen;
        }
    }
}
