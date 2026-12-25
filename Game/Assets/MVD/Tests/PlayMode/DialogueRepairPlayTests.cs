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
using UnityEngine.UI;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>2026-12-17 对话系统专项：真实 Runner/HUD 的选项记忆、输入、叠层暂停、取消和存档恢复。</summary>
    public sealed class DialogueRepairPlayTests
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
            var directory = Path.Combine(Application.dataPath, "../Logs/DialogueRepair");
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "dialogue_repair_" + System.Guid.NewGuid().ToString("N") + ".json");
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
        static AlphaDialogueScript Story(string id) => Resources.Load<AlphaDialogueScript>("AlphaStory/D_" + id);

        static IEnumerator FinishNarrative(AlphaMainlineFlow flow)
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (flow.Story != null && flow.Story.Busy && Time.realtimeSinceStartup < deadline)
            {
                var d = flow.Story.Dialogue;
                if (flow.Input.TopOwner == "dialogue") d.Advance();
                if (flow.Input.TopOwner == "dialogue" && d.WaitingChoice)
                {
                    if (d.CanContinue) d.ChooseContinue();
                    else d.Choose(d.Current.Choices.Length - 1);
                }
                if (d.Hud.PageShown) d.Hud.RequestPageTurn();
                yield return null;
            }
            Assert.That(flow.Story == null || !flow.Story.Busy, Is.True,
                $"开场叙事应能走完：busy={flow.Story?.Busy} stage={flow.Story?.StageId} top={flow.Input?.TopOwner} depth={flow.Input?.Depth} playing={flow.Story?.Dialogue?.IsPlaying} wait={flow.Story?.Dialogue?.WaitingChoice} page={flow.Story?.Dialogue?.Hud?.PageShown} text={flow.Story?.Dialogue?.CurrentText}");
        }

        static IEnumerator ReachChoice(AlphaDialogueRunner d)
        {
            for (int frame = 0; frame < 120 && d.IsPlaying && !d.WaitingChoice; frame++)
            {
                if (d.LineComplete) d.Advance();
                else d.Advance();
                yield return null;
            }
            Assert.IsTrue(d.WaitingChoice, "应到达选项菜单");
            yield return null;
            // 选项出现后要过 StartGrace，真实按键才会被接受；逐字已被程序化补全，测试仍需等真实时间。
            yield return new WaitForSecondsRealtime(.22f);
        }

        static IEnumerator RunToEnd(AlphaDialogueRunner d)
        {
            for (int frame = 0; frame < 240 && d.IsPlaying; frame++)
            {
                if (d.WaitingChoice) Assert.Fail("这段路上不该还有未回答的菜单：" + d.CurrentText);
                d.Advance();
                yield return null;
            }
            Assert.IsFalse(d.IsPlaying, "自然收尾后对话应已退出");
            yield return null;
        }

        static IEnumerator PressKey(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator IvanLoop_ChoiceHistory_StaysVisible_Repeats_AndCompletes()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            var script = Story("ivan.1");
            Assert.IsTrue(d.Play(script));
            yield return null;
            yield return ReachChoice(d);

            Assert.AreEqual(2, d.Current.Choices.Length, "两个原稿问题；「继续」已从剧情选项里独立出去");
            Assert.AreEqual("ivan.ask", d.Current.Label);
            Assert.IsTrue(d.CanContinue, "伊万问卷允许随时离开");
            Assert.IsTrue(d.Hud.ContinueVisible, "离开/继续应为独立界面控件");
            Assert.Less(d.Hud.ContinueTextColor.a, d.Hud.ChoiceTextColorAt(0).a, "继续控件的字重应低于正式剧情选项");
            Assert.AreEqual("伊万", d.Hud.SpeakerText, "选项出现时保留上一句原稿对白的人物名");
            Assert.AreEqual("欢迎光临！虽然今天好像也没什么生意。", d.Hud.BodyText, "选项出现时保留上一句原稿对白正文");
            Assert.AreEqual(0, d.FocusedChoice, "默认焦点稳定落在第一项（不是答案提示；主教第一项是错答）");
            Assert.AreEqual("◇", d.Hud.ChoiceMarkerAt(0));
            Assert.IsFalse(state.HasSelectedDialogueChoice("ivan.ask.clock"));

            d.Choose(0);
            yield return null;
            yield return ReachChoice(d);
            Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.clock"), "实际确认后立即记入会话");
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(0), "已选用原稿实心菱形区分，无新增文字");
            Assert.IsTrue(d.Hud.ChoiceFocusAt(0), "重新进入菜单的稳定焦点默认落在第一项（焦点色覆盖静态明度）");
            Assert.AreEqual("◇", d.Hud.ChoiceMarkerAt(1));

            d.Choose(1);
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(1));
            Assert.Less(d.Hud.ChoiceTextColorAt(1).a, .95f, "已选且未获得焦点的选项应略降明度");
            d.Choose(0);
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(0), "重问第一项历史仍在，仍可读取原回答");
            Assert.AreEqual(2, state.SelectedDialogueChoices.Count, "两次不同问题各一条，不重复增加");
            Assert.IsFalse(state.HasCompletedDialogueChoice("ivan.ask.clock"), "还没走到继续前不算读完回答");

            Assert.IsTrue(d.ChooseContinue(), "继续是独立操作，不是第三个剧情选项");
            yield return null;
            yield return RunToEnd(d);
            Assert.IsTrue(state.HasCompletedDialogue("ivan.1"));
            Assert.IsTrue(state.HasCompletedDialogueChoice("ivan.ask.clock"));
            Assert.IsTrue(state.HasCompletedDialogueChoice("ivan.ask.person"));
            Assert.IsTrue(state.HasCompletedDialogueChoice("ivan.ask.leave"), "继续也记入选择历史（兼容旧 ChoiceId）");
            Assert.IsTrue(state.HasEvent("talk.ivan.1"), "原事件也只在自然完成时提交");

            // 已完成后再直接重开：历史仍随存档状态显示；独立 Continue 仍是那个控件、不再算第三项。
            Assert.IsTrue(d.Play(script));
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual(2, d.Hud.ChoiceCount);
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(0));
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(1));
            Assert.IsTrue(d.CanContinue && d.Hud.ContinueVisible, "重开后继续仍可见");
            d.Close();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind);
            Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.clock"), "取消不抹掉已确认记录");
            Assert.IsTrue(state.HasCompletedDialogue("ivan.1"), "已自然完成过的完成状态不受后续取消影响");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator OriginalLine_CompletesIntoChoices_WithoutPromptOrExtraAdvance()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var oldCps = d.CharactersPerSecond;
            d.CharactersPerSecond = 100000f;
            try
            {
                Assert.IsTrue(d.Play(Story("ivan.1")));
                float deadline = Time.realtimeSinceStartup + 3f;
                while (!d.WaitingChoice && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(d.WaitingChoice, "上一句原稿对白显示完就应直接出现选项，不需要再按一次 E");
                Assert.AreEqual("ivan.ask", d.Current.Label);
                Assert.AreEqual("", d.Current.Text, "选项节点没有新台词");
                Assert.AreEqual("伊万", d.Hud.SpeakerText, "上一句人物名保留");
                Assert.AreEqual("欢迎光临！虽然今天好像也没什么生意。", d.Hud.BodyText, "上一句原稿正文保留");
                Assert.IsFalse(Story("ivan.1").Lines.Any(line => (line.Text ?? "").Contains("你还有什么想问")), "不得再生成引导句");
                Assert.IsTrue(d.CanContinue);
            }
            finally
            {
                d.Close();
                d.CharactersPerSecond = oldCps;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ContinueControl_UsesButtonOrEsc_OnlyWhereExitAllowed()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return null;
            yield return ReachChoice(d);
            Assert.IsTrue(d.CanContinue, "伊万问卷允许离开");
            Assert.IsTrue(d.Hud.ContinueVisible, "允许离开的节点应有独立继续控件");
            Assert.AreEqual(2, d.Hud.ChoiceCount, "继续不占剧情选项的行数");
            var continueButton = GameObject.Find("Continue");
            Assert.IsNotNull(continueButton, "独立 Continue 控件应存在并可点");
            continueButton.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(d.WaitingChoice, "点击继续后应离开选项");
            Assert.AreEqual("ivan.join", d.Current.Label, "继续必须走到原稿汇合句，而不是跳过");
            yield return RunToEnd(d);
            Assert.AreEqual(AlphaDialogueCloseKind.NaturalCompleted, d.LastCloseKind);

            // Esc 在允许退出节点等价于「继续」。
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return null;
            yield return ReachChoice(d);
            var kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return PressKey(kb, Key.Escape);
                Assert.IsFalse(d.WaitingChoice, "Esc 在允许节点应触发继续");
                Assert.AreEqual("ivan.join", d.Current.Label);
            }
            finally { InputSystem.RemoveDevice(kb); }
            yield return RunToEnd(d);

            // 主教必答题没有 ContinueGoto：不显示继续，Esc 仍是取消整段，不会跳过问答。
            Assert.IsTrue(d.Play(Story("bishop.1b")));
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.ask2", d.Current.Label);
            Assert.IsFalse(d.CanContinue, "必答题不能走独立继续");
            Assert.IsFalse(d.Hud.ContinueVisible, "不允许退出的节点不得显示继续");
            Assert.IsNull(GameObject.Find("Continue"), "不允许退出的节点不能留下可点控件");
            var kb2 = InputSystem.AddDevice<Keyboard>();
            try { yield return PressKey(kb2, Key.Escape); }
            finally { InputSystem.RemoveDevice(kb2); }
            Assert.IsFalse(d.IsPlaying, "无 ContinueGoto 的必答题 Esc 仍按原逻辑退出");
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator IvanBookGrant_IsOwnedButNotReadUntilOpened()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsFalse(state.HasOwnedDocument("doc.bible"), "测试前不应已经拥有圣经");
            Assert.IsTrue(d.Play(Story("ivan.3")), "应能直接播放伊万赠书这一段");
            yield return null;
            yield return RunToEnd(d);
            Assert.IsTrue(state.HasOwnedDocument("doc.bible"), "伊万说完“这本书你带上”后，圣经应已拥有");
            Assert.IsTrue(flow.Inventory.Documents.Any(doc => doc != null && doc.Id == "doc.bible"), "圣经应进背包");
            Assert.IsFalse(state.HasRead("doc.bible"), "拿到圣经不等于读过，不能提前写已读");
            Assert.IsFalse(state.HasEvent("read.done.doc.bible"), "拿到圣经不等于读完");
            Assert.IsTrue(flow.Save(), "赠书后存档应成功");
            var saved = AlphaProgressFile.Load();
            Assert.IsNotNull(saved);
            Assert.IsTrue(saved.HasOwnedDocument("doc.bible"), "存档要保留已拥有的圣经");
            Assert.IsFalse(saved.HasRead("doc.bible"), "存档不能把赠予的圣经写成已读");

            // 真的从背包翻开一页后，才应记为已读。
            var bible = flow.Inventory.Documents.First(doc => doc != null && doc.Id == "doc.bible");
            Assert.IsTrue(flow.Bag.Open(flow.Player.View), "应能从探索态打开背包");
            yield return null;
            flow.Bag.Select(bible);
            yield return null;
            var readButton = GameObject.Find("Read");
            Assert.IsNotNull(readButton, "背包里应有「阅读」按钮");
            readButton.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(state.HasRead("doc.bible"), "背包翻开第一页后应记已读");
            flow.Bag.Close();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator KeyboardFocus_ArrowAndEnter_Choose()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return null;
            yield return ReachChoice(d);
            var kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return PressKey(kb, Key.DownArrow);
                Assert.AreEqual(1, d.FocusedChoice, "↓ 应把焦点移到第二项");
                Assert.IsTrue(d.Hud.ChoiceFocusAt(1), "焦点视觉应落在同一项");
                yield return PressKey(kb, Key.Enter);
                Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.person"), "Enter 确认焦点项");
                yield return ReachChoice(d);
                yield return PressKey(kb, Key.Digit1);
                Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.clock"), "数字键仍可选择");
                yield return ReachChoice(d);
            }
            finally { InputSystem.RemoveDevice(kb); }
            d.Close();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind, "分支问答 Esc/关闭判为主动取消");
            Assert.IsFalse(state.HasCompletedDialogue("ivan.1"), "取消不伪造整段完成");
            Assert.IsFalse(state.HasCompletedDialogueChoice("ivan.ask.clock"), "取消不伪造读完回答");
            Assert.IsFalse(state.HasEvent("talk.ivan.1"), "取消不提交终局事件");
            Assert.AreEqual(2, state.SelectedDialogueChoices.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TypingInputCompletion_DoesNotAutoConfirmNewChoices()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            var s = ScriptableObject.CreateInstance<AlphaDialogueScript>();
            s.Id = "test.dialogue.input"; s.CompletionId = s.Id;
            s.Lines = new[]
            {
                new AlphaDialogueLine { Text = "这一行故意很长很长很长很长很长很长很长很长很长很长很长很长很长很长很长很长很长很长，用来验证逐字补齐不会顺手确认选项。", Choices = new[]
                {
                    new AlphaDialogueChoice { Text = "第一项", ChoiceId = "test.one" },
                    new AlphaDialogueChoice { Text = "第二项", ChoiceId = "test.two" },
                } },
            };
            float oldCps = d.CharactersPerSecond;
            d.CharactersPerSecond = 1f;
            try
            {
                Assert.IsTrue(d.Play(s));
                yield return new WaitForSecondsRealtime(.25f);
                var kb = InputSystem.AddDevice<Keyboard>();
                try
                {
                    InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                    yield return null;
                    Assert.IsTrue(d.LineComplete, "E 先补全本句");
                    Assert.IsFalse(d.WaitingChoice, "补全这一下不能被当成确认");
                    InputSystem.QueueStateEvent(kb, new KeyboardState());
                    yield return null;
                    Assert.IsTrue(d.WaitingChoice, "下一帧进入等待选择");
                    Assert.IsFalse(state.HasSelectedDialogueChoice("test.one"));
                    yield return PressKey(kb, Key.Space);
                    Assert.IsTrue(d.WaitingChoice, "等待选择时空格不能代选");
                    Assert.AreEqual(0, state.SelectedDialogueChoices.Count);
                }
                finally { InputSystem.RemoveDevice(kb); }
            }
            finally { d.CharactersPerSecond = oldCps; }
            d.Close();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind);
            Object.DestroyImmediate(s);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BagOverlay_PausesTypingAndChoiceInput_ThenResumesSameFocus()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return new WaitForSecondsRealtime(.2f);
            int before = d.RevealedCharacters;
            Assert.Less(before, d.Current.Text.Length, "应先处于逐字显示中");
            var kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return PressKey(kb, Key.B);
                Assert.AreEqual("bag", flow.Input.TopOwner, "B 把背包压到对话之上");
                Assert.IsTrue(flow.Bag.IsOpen);
                int paused = d.RevealedCharacters;
                yield return new WaitForSecondsRealtime(.45f);
                Assert.AreEqual(paused, d.RevealedCharacters, "背包叠层期间逐字计时必须暂停");
                yield return PressKey(kb, Key.Escape);
                Assert.AreEqual("dialogue", flow.Input.TopOwner, "Esc 只退背包，不关掉底层对话");
                Assert.IsFalse(flow.Bag.IsOpen);
                yield return new WaitForSecondsRealtime(.35f);
                Assert.Greater(d.RevealedCharacters, paused, "退还输入后从原字数继续");
            }
            finally { InputSystem.RemoveDevice(kb); }

            yield return ReachChoice(d);
            var kb2 = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return PressKey(kb2, Key.DownArrow);
                Assert.AreEqual(1, d.FocusedChoice);
                yield return PressKey(kb2, Key.B);
                Assert.AreEqual("bag", flow.Input.TopOwner);
                int focusBefore = d.FocusedChoice;
                bool selectedBefore = state.HasSelectedDialogueChoice("ivan.ask.person");
                d.Choose(1);
                Assert.IsTrue(d.WaitingChoice, "叠层在顶时，程序化 Choose 也不能穿层选择");
                Assert.AreEqual(focusBefore, d.FocusedChoice);
                Assert.AreEqual(selectedBefore, state.HasSelectedDialogueChoice("ivan.ask.person"));
                yield return new WaitForSecondsRealtime(.15f);
                yield return PressKey(kb2, Key.Escape);
                Assert.AreEqual("dialogue", flow.Input.TopOwner);
                Assert.AreEqual(1, d.FocusedChoice, "背包关闭后焦点保持");
                yield return PressKey(kb2, Key.Enter);
                Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.person"), "恢复后 Enter 正常确认");
            }
            finally { InputSystem.RemoveDevice(kb2); }
            d.Close();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator BishopCorrectAnswer_CommitsSolveOnlyAtNaturalEnd_AndCanRecover()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsTrue(d.Play(Story("bishop.1")));
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.why", d.Current.Label);
            Assert.IsTrue(d.ChooseById("bishop.why.hood"));
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.past", d.Current.Label);
            Assert.IsTrue(d.ChooseById("bishop.past.continue"));
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.ask", d.Current.Label);

            Assert.IsTrue(d.ChooseById("bishop.job.moses"), "答错也可选");
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.ask", d.Current.Label, "错答应回到同一问题");
            Assert.IsTrue(state.HasSelectedDialogueChoice("bishop.job.moses"));
            Assert.IsFalse(state.IsSolved("lock.job"), "错答不能解谜");

            Assert.IsTrue(d.ChooseById("bishop.job.job"));
            yield return null;
            Assert.IsTrue(state.HasSelectedDialogueChoice("bishop.job.job"), "答对选项立即入历史");
            Assert.IsFalse(state.IsSolved("lock.job"), "答对后仍有三句收尾，不能中途就标解谜完成");
            Assert.IsFalse(state.HasCompletedDialogue("bishop.1"));
            d.Close();
            Assert.AreEqual(AlphaDialogueCloseKind.UserCancel, d.LastCloseKind);
            Assert.IsFalse(state.IsSolved("lock.job"), "收尾中断不提交解谜");
            Assert.IsFalse(state.HasCompletedDialogueChoice("bishop.job.job"), "收尾中断不算读完回答");
            Assert.IsTrue(state.HasEvent("talk.bishop.1"), "主教首见事件保留，重谈不再重听开场");

            Assert.IsTrue(d.Play(Story("bishop.1b")), "再谈使用短版问题");
            yield return null;
            yield return ReachChoice(d);
            Assert.AreEqual("bishop.ask2", d.Current.Label);
            Assert.IsTrue(d.ChooseById("bishop.job.job"));
            yield return null;
            yield return RunToEnd(d);
            Assert.IsTrue(state.IsSolved("lock.job"), "自然走完正确收尾后解谜才提交");
            Assert.IsTrue(state.HasCompletedDialogue("bishop.1b"));
            Assert.IsTrue(state.HasCompletedDialogueChoice("bishop.job.job"));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ChoiceMemory_SurvivesSaveAndColdReload_AndNewGameClears()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            var state = AlphaPuzzleRuntime.Current;
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return null;
            yield return ReachChoice(d);
            d.Choose(1);
            yield return null;
            yield return ReachChoice(d);
            Assert.IsTrue(state.HasSelectedDialogueChoice("ivan.ask.person"));
            d.Close();
            yield return null;
            Assert.IsTrue(flow.Save(), "安全退出时由既有 Save 事务提交");

            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return FinishNarrative(Flow);
            Assert.IsTrue(AlphaPuzzleRuntime.Current.HasSelectedDialogueChoice("ivan.ask.person"), "冷启动读档恢复选项历史");
            Assert.IsFalse(AlphaPuzzleRuntime.Current.HasCompletedDialogue("ivan.1"));

            Flow.NewGame();
            yield return null;
            Assert.AreEqual(0, AlphaPuzzleRuntime.Current.SelectedDialogueChoices.Count, "新游戏清空旧记忆");
            Assert.AreEqual(0, AlphaPuzzleRuntime.Current.CompletedDialogues.Count);
        }
        static readonly int[][] ShotSizes = { new[] { 1920, 1080 }, new[] { 1280, 720 }, new[] { 1920, 1200 } };

        [UnityTest, Timeout(120000)]
        public IEnumerator DialogueChoice_RealRender_AtThreeResolutions()
        {
            var flow = Flow;
            var d = flow.Story.Dialogue;
            Assert.IsTrue(d.Play(Story("ivan.1")));
            yield return null;
            yield return ReachChoice(d);
            d.Choose(0);
            yield return null;
            yield return ReachChoice(d); // 已选第一项的历史状态 + 默认焦点
            Assert.AreEqual("◆", d.Hud.ChoiceMarkerAt(0));

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/DialogueRepair/Shots"));
            Directory.CreateDirectory(folder);
            var camera = flow.Player.View;
            var previousTarget = camera.targetTexture;
            foreach (var size in ShotSizes)
            {
                int w = size[0], h = size[1];
                var target = RenderTexture.GetTemporary(w, h, 24);
                var image = new Texture2D(w, h, TextureFormat.RGB24, false);
                var active = RenderTexture.active;
                try
                {
                    camera.targetTexture = target;
                    yield return null;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    image.Apply();
                    string path = Path.Combine(folder, "dialogue_choice_" + w + "x" + h + ".png");
                    File.WriteAllBytes(path, image.EncodeToPNG());
                    Assert.That(new FileInfo(path).Length, Is.GreaterThan(5000), "截图应包含画面：" + path);
                    Debug.Log("[DialogueShots] " + path + " | Screen=" + Screen.width + "x" + Screen.height);
                }
                finally
                {
                    RenderTexture.active = active;
                    camera.targetTexture = previousTarget;
                    Object.DestroyImmediate(image);
                    RenderTexture.ReleaseTemporary(target);
                }
                yield return null;
            }
            d.Close();
        }


        [UnityTest, Timeout(120000)]
        public IEnumerator Observer_ChoiceHistory_IsIsolatedFromFormalState()
        {
            var flow = Flow;
            var formal = AlphaPuzzleRuntime.Current;
            formal.SelectDialogueChoice("formal.before");
            flow.EnterObserver();
            yield return null;
            Assert.IsTrue(AlphaObserverMode.Active, "应进入观察者");
            var temp = AlphaPuzzleRuntime.Current;
            Assert.AreNotSame(formal, temp, "观察者必须是 Clone 副本");
            Assert.IsTrue(temp.HasSelectedDialogueChoice("formal.before"), "进入时继承当前历史");
            temp.SelectDialogueChoice("observer.only");
            Assert.IsFalse(formal.HasSelectedDialogueChoice("observer.only"), "观察者的选择不能写入正式内存态");
            Assert.IsFalse(flow.Save(), "观察者会话禁止写档");
            AlphaObserverMode.LeaveToTitle();
            Assert.IsFalse(AlphaObserverMode.Active);
            Assert.AreSame(formal, AlphaPuzzleRuntime.Current, "退出观察者恢复原正式对象");
            Assert.IsFalse(formal.HasSelectedDialogueChoice("observer.only"));
            Assert.IsFalse(AlphaPuzzleRuntime.Current.HasSelectedDialogueChoice("observer.only"));
        }

    }
}