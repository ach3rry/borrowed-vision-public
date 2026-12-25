using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>一次对话退出的合法原因；导演、NPC 和存档边界只看它，不再轮流扫描脚本内容来猜。</summary>
    public enum AlphaDialogueCloseKind { None, NaturalCompleted, UserSkipLinear, UserCancel, SystemInterrupted }

    /// <summary>
    /// 对话的执行与输入：占住一层输入（模式 Dialogue），逐行显示，E / 空格 / 回车 / 左键推进，Esc 整段收起。
    /// 每一行的赠予与事件在显示那一刻生效；被跳过的行沿默认路径补发，不会因为跳过对话而少拿东西。
    /// 不读写存档文件：状态只进会话，落盘由调用方（剧情导演）在对话结束后一次完成。
    /// </summary>
    public sealed class AlphaDialogueRunner : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public FirstPersonController Player;
        public AlphaInputCoordinator Input;
        [Tooltip("公共背包：对话里赠予的资料直接放进去。留空则只记事件。")]
        public PuzzleInventory Inventory;
        public float CharactersPerSecond = 34f;
        public float PunctuationPause = .16f;

        public bool IsPlaying => script != null;
        public bool WaitingChoice { get; private set; }
        /// <summary>当前等待选择时，本节点是否明确允许使用独立「继续」控件离开（缺省不允许）。</summary>
        public bool CanContinue => WaitingChoice && Current != null && !string.IsNullOrEmpty(Current.ContinueGoto);
        /// <summary>当前行的正文已经全部显示出来。选项要等它为真才出现。</summary>
        public bool LineComplete => !IsPlaying || revealed >= Current.Text.Length;
        public bool ReadingAloud => IsPlaying && !WaitingChoice && !LineComplete &&
            Time.unscaledTime >= holdUntil && Current.Style is AlphaLineStyle.Speech or AlphaLineStyle.Revelation;
        public AlphaDialogueLine Current => IsPlaying ? script.Lines[index] : null;
        public string CurrentText => Current != null ? Current.Text : "";
        public int RevealedCharacters => IsPlaying ? Mathf.Min(revealed, Current.Text.Length) : 0;

        const string Owner = "dialogue";
        const float StartGrace = .18f;   // 开启对话的那一下 E 不能顺手推进第一行
        const string Punctuation = "，。！？；：、…—」』";

        AlphaDialogueScript script;
        int index, revealed;
        float openedAt, typewriter, holdUntil;
        bool completedNatural;
        AlphaPuzzleState sessionState;
        readonly List<string> sessionChoiceIds = new List<string>();
        readonly List<string> sessionSolvedPuzzleIds = new List<string>();
        int choiceEpoch, focusedChoice = -1, choiceOpenedFrame = -1;
        bool deferredClose;
        /// <summary>最近一次 Close 是否由正常走到结尾（而不是被 Esc / 系统清层打断）。</summary>
        public bool LastCloseWasNatural { get; private set; }
        /// <summary>最近一次 Close 的显式分类。None 表示还没退过层。</summary>
        public AlphaDialogueCloseKind LastCloseKind { get; private set; }
        /// <summary>当前焦点选项下标；-1 表示没有焦点。只在等待选择时有效。</summary>
        public int FocusedChoice => focusedChoice;
        Action finished;
        AlphaDialogueHud hud;

        public static event Action<AlphaDialogueScript> Started;
        public static event Action<AlphaDialogueScript> Ended;

        void Awake()
        {
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Player == null && Game != null) Player = Game.Player;
            if (Input == null && Game != null) Input = Game.GetComponentInChildren<AlphaInputCoordinator>(true);
            hud = new AlphaDialogueHud(Player != null ? Player.View : null, transform);
        }

        /// <summary>播一段对话。正在播、脚本为空或输入层压不进去时返回 false，不留半开状态。</summary>
        public bool Play(AlphaDialogueScript next, Action onFinished = null)
        {
            if (next == null || next.Lines == null || next.Lines.Length == 0) return false;
            if (IsPlaying || Input == null) return false;
            if (!Input.Push(Owner, GameplayMode.Dialogue, Close, this, HandleEscape)) return false;
            script = next;
            finished = onFinished;
            completedNatural = false;
            LastCloseWasNatural = false;
            LastCloseKind = AlphaDialogueCloseKind.None;
            deferredClose = false;
            sessionState = AlphaPuzzleRuntime.Current;
            sessionChoiceIds.Clear();
            sessionSolvedPuzzleIds.Clear();
            choiceEpoch++;
            focusedChoice = -1;
            index = 0;
            openedAt = Time.unscaledTime;
            Present();
            Started?.Invoke(next);
            return true;
        }

        /// <summary>Esc：在允许退出的选择节点等价于「继续」；其它情况仍按原逻辑退出对话。</summary>
        void HandleEscape()
        {
            if (WaitingChoice && CanContinue) { ChooseContinue(); return; }
            if (Input != null) Input.Pop();
            else Close();
        }

        /// <summary>
        /// 结束语义分三类：自然播完（走 Finish 置位 completedNatural）、提前退层、系统清层。
        /// 提前退层时，分支问答视为中断——不补发未听分支的事件/赠予、不触发完成回调（NPC 由 Ended 复位，可再谈）；
        /// 线性段视为明确跳过——一次性补发既有结果。系统清层只收起界面。
        /// </summary>
        public void Close()
        {
            if (!IsPlaying) return;
            // 叠层（例如背包）还在上面：不能直接清掉底层留下幽灵层；等协调器按顺序退完再由 Update 收尾。
            if (Input != null && !Input.Clearing && !Input.Popping && Input.TopOwner != Owner)
            {
                deferredClose = true;
                return;
            }
            deferredClose = false;
            bool clearing = Input != null && Input.Clearing;
            bool branching = !completedNatural && HasChoices(script);
            LastCloseKind = completedNatural ? AlphaDialogueCloseKind.NaturalCompleted :
                clearing ? AlphaDialogueCloseKind.SystemInterrupted :
                branching ? AlphaDialogueCloseKind.UserCancel : AlphaDialogueCloseKind.UserSkipLinear;
            var kind = LastCloseKind;
            bool deliver = kind == AlphaDialogueCloseKind.NaturalCompleted || kind == AlphaDialogueCloseKind.UserSkipLinear;
            var callback = deliver ? finished : null;
            var played = script;
            LastCloseWasNatural = completedNatural;
            if (kind == AlphaDialogueCloseKind.NaturalCompleted) CommitCompletion();
            else if (kind == AlphaDialogueCloseKind.UserSkipLinear)
            {
                if (sessionState != null && ReferenceEquals(sessionState, AlphaPuzzleRuntime.Current))
                    sessionState.CompleteDialogue(script.EffectiveCompletionId);
                ApplyRemaining();
            }
            script = null;
            finished = null;
            WaitingChoice = false;
            focusedChoice = -1;
            choiceEpoch++;
            sessionState = null;
            sessionChoiceIds.Clear();
            sessionSolvedPuzzleIds.Clear();
            hud.SetChoices(null, null);
            hud.Hide();
            Ended?.Invoke(played);
            // 完成回调延到退层完全恢复后再发：回调常会开下一个近景/演出，不能在旧层还原前抢跑。
            if (callback != null)
            {
                if (Input != null) Input.DeferCompletion(callback);
                else callback();
            }
        }

        void CommitCompletion()
        {
            var state = sessionState;
            if (state == null || !ReferenceEquals(state, AlphaPuzzleRuntime.Current)) return;
            foreach (var id in sessionChoiceIds) state.CompleteDialogueChoice(id);
            foreach (var id in sessionSolvedPuzzleIds) state.MarkSolved(id);
            state.CompleteDialogue(script.EffectiveCompletionId);
            // 最后一条 SetEvent 旧时曾被当作“整段已读”的完成信号；改到自然完成时提交，避免中途取消也冒充读完整段。
            if (!string.IsNullOrEmpty(script.LegacyCompletionEvent)) state.AddEvent(script.LegacyCompletionEvent);
        }
        static bool HasChoices(AlphaDialogueScript s)
        {
            if (s == null || s.Lines == null) return false;
            foreach (var line in s.Lines)
                if (line != null && line.Choices != null && line.Choices.Length > 0) return true;
            return false;
        }

        /// <summary>推进：正文没显示完先补全；已显示完后按共享解析走到下一行。</summary>
        public void Advance()
        {
            if (!IsPlaying || WaitingChoice) return;
            if (Input != null && !AlphaInputCoordinator.InputAllowed(this)) return;
            if (revealed < Current.Text.Length)
            {
                revealed = Current.Text.Length;
                hud.SetRevealed(revealed);
                if (Current.Choices != null && Current.Choices.Length > 0) EnterChoices();
                return;
            }
            int next = script.ResolveNext(index);
            if (next == AlphaDialogueScript.AwaitingChoice) { EnterChoices(); return; }
            if (next == AlphaDialogueScript.Finished) { Finish(); return; }
            index = next;
            Present();
        }

        /// <summary>选择指定下标；只接受当前等待状态、当前选项版本与合法所有权。</summary>
        public void Choose(int choice) => ChooseFor(choice, choiceEpoch);

        /// <summary>按稳定 ChoiceId 选择，也接受本节点的 ContinueChoiceId（测试/无障碍输入可用）；参数错误不会伪造选择。</summary>
        public bool ChooseById(string choiceId)
        {
            var line = Current;
            if (!WaitingChoice || line == null || string.IsNullOrEmpty(choiceId)) return false;
            if (line.Choices != null)
                for (int i = 0; i < line.Choices.Length; i++)
                    if (line.Choices[i] != null && line.Choices[i].ChoiceId == choiceId)
                    { ChooseFor(i, choiceEpoch); return true; }
            if (!string.IsNullOrEmpty(line.ContinueChoiceId) && line.ContinueChoiceId == choiceId)
                return ChooseContinue();
            return false;
        }

        /// <summary>走独立的「继续」控件：不占剧情选项下标；只在本节点明写了 ContinueGoto 时成功。</summary>
        public bool ChooseContinue()
        {
            if (!WaitingChoice || Current == null || string.IsNullOrEmpty(Current.ContinueGoto)) return false;
            if (Input != null && !AlphaInputCoordinator.InputAllowed(this)) return false;
            var line = Current;
            if (sessionState != null && ReferenceEquals(sessionState, AlphaPuzzleRuntime.Current) &&
                !string.IsNullOrEmpty(line.ContinueChoiceId))
            {
                sessionState.SelectDialogueChoice(line.ContinueChoiceId);
                if (!sessionChoiceIds.Contains(line.ContinueChoiceId)) sessionChoiceIds.Add(line.ContinueChoiceId);
            }
            WaitingChoice = false;
            focusedChoice = -1;
            choiceEpoch++;
            hud.SetChoices(null, null);
            AlphaInputCoordinator.ConsumeInput();
            int next = script.ResolveContinue(index);
            if (next < 0) { Finish(); return true; }
            index = next;
            Present();
            return true;
        }

        internal void ChooseFor(int choice, int epoch)
        {
            if (!IsPlaying || !WaitingChoice || Current == null || Current.Choices == null || epoch != choiceEpoch) return;
            if (Input != null && !AlphaInputCoordinator.InputAllowed(this)) return;
            if (choice < 0 || choice >= Current.Choices.Length) return;
            var picked = Current.Choices[choice];
            if (picked == null || string.IsNullOrWhiteSpace(picked.Text)) return;
            if (sessionState != null && ReferenceEquals(sessionState, AlphaPuzzleRuntime.Current))
            {
                sessionState.SelectDialogueChoice(picked.ChoiceId);
                if (!string.IsNullOrEmpty(picked.ChoiceId) && !sessionChoiceIds.Contains(picked.ChoiceId))
                    sessionChoiceIds.Add(picked.ChoiceId);
            }
            WaitingChoice = false;
            focusedChoice = -1;
            choiceEpoch++;
            hud.SetChoices(null, null);
            AlphaInputCoordinator.ConsumeInput();
            int next = script.ResolveNext(index, choice);
            if (next == AlphaDialogueScript.AwaitingChoice) { EnterChoices(); return; }
            if (next == AlphaDialogueScript.Finished) { Finish(); return; }
            index = next;
            Present();
        }

        void FocusChoice(int index)
        {
            var line = Current;
            if (!WaitingChoice || line?.Choices == null) return;
            focusedChoice = index >= 0 && index < line.Choices.Length ? index : -1;
            hud.SetChoiceFocus(focusedChoice);
        }

        /// <summary>正文逐字结束或确定等待选择时只做一次：建立选项版本令牌并把历史/焦点交给纯显示层。</summary>
        void EnterChoices()
        {
            var line = Current;
            if (WaitingChoice || line?.Choices == null || line.Choices.Length == 0) return;
            WaitingChoice = true;
            if (sessionState == null) sessionState = AlphaPuzzleRuntime.Current;
            choiceEpoch++;
            focusedChoice = 0;
            choiceOpenedFrame = Time.frameCount;
            int epoch = choiceEpoch;
            hud.SetChoices(line.Choices, i => ChooseFor(i, epoch),
                sessionState?.SelectedDialogueChoices, focusedChoice, FocusChoice);
            hud.SetContinue(!string.IsNullOrEmpty(line.ContinueGoto), () => ChooseContinueFor(epoch));
        }
        void ChooseContinueFor(int epoch)
        {
            if (epoch != choiceEpoch) return;
            ChooseContinue();
        }
        void Finish()
        {
            completedNatural = true;
            // 结束回调由输入层在退层时经 Close 发出，这里只负责退层；上面叠着背包时等它先退。
            if (Input != null && Input.TopOwner == Owner) Input.Pop();
            else Close();
        }

        void Present()
        {
            var line = Current;
            if (line == null) { Finish(); return; }
            if (script.IsChoicesOnly(line))
            {
                // 不重新 Present HUD：上一句原稿对白、人物名、语气（旁白/神谕/电话）原样保留，只列出新选项。
                revealed = 0; typewriter = 0f; holdUntil = 0f; WaitingChoice = false; focusedChoice = -1; choiceEpoch++;
                Apply(line, true);
                EnterChoices();
                return;
            }
            revealed = 0;
            typewriter = 0f;
            holdUntil = 0f;
            WaitingChoice = false;
            focusedChoice = -1;
            choiceEpoch++;
            Apply(line, true);
            if (script.Id == "ending.outro")
            {
                revealed = line.Text.Length;
                hud.ShowEnding(line, index, () => { if (CanClickEnding()) Advance(); },
                    () => { if (CanClickEnding()) Finish(); });
            }
            else hud.Present(line, index + 1, script.Lines.Length);
            hud.SetRevealed(revealed);
            hud.SetChoices(null, null);
        }

        /// <summary>
        /// 一行的赠予与事件在显示那一刻生效，且只生效一次。
        /// <paramref name="displayed"/> 为 false 表示这段话被整段跳过、这一行只是路经：赠予与事件照给，谜题不算解开。
        /// </summary>
        void Apply(AlphaDialogueLine line, bool displayed)
        {
            if (line == null) return;
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return;
            if (sessionState != null && !ReferenceEquals(state, sessionState)) return;
            bool deferLegacyCompletion = displayed && IsPlaying && !completedNatural && script != null &&
                !script.LegacyEventIsOpeningGate && !string.IsNullOrEmpty(line.SetEvent) && line.SetEvent == script.LegacyCompletionEvent;
            if (!string.IsNullOrEmpty(line.SetEvent) && !deferLegacyCompletion) state.AddEvent(line.SetEvent);
            // 正确回答后的解谜效果等整段自然收尾（三句收束）才提交；取消不冒充答完整段。
            if (displayed && !string.IsNullOrEmpty(line.SolvePuzzle) && !sessionSolvedPuzzleIds.Contains(line.SolvePuzzle))
                sessionSolvedPuzzleIds.Add(line.SolvePuzzle);
            if (!string.IsNullOrEmpty(line.GrantDocument)) Grant(state, line.GrantDocument);
        }

        void Grant(AlphaPuzzleState state, string documentId)
        {
            state.AddOwnedDocument(documentId);
            if (Inventory == null) return;
            foreach (var document in Resources.LoadAll<ItemDocumentData>("Puzzles"))
                if (document != null && document.Id == documentId) Inventory.Record(document);
        }

        /// <summary>跳过对话时把没显示的行沿默认路径补一遍：选项行按第一个选项走。</summary>
        void ApplyRemaining()
        {
            if (script != null) ApplyFrom(script, index);
        }

        /// <summary>
        /// 不播、只把一段对话的赠予与事件沿默认路径记一遍。跳过某一步、或某段话不该再播但东西得给时用，
        /// 保证不会因为没听对话而少拿东西、卡住主线。
        /// </summary>
        public void ApplyEffects(AlphaDialogueScript target)
        {
            if (target != null) ApplyFrom(target, 0);
        }

        void ApplyFrom(AlphaDialogueScript target, int from)
        {
            int i = from;
            int guard = target.Lines.Length * 9 + 8;
            var followed = new Dictionary<int, int>();
            while (i >= 0 && i < target.Lines.Length && guard-- > 0)
            {
                var line = target.Lines[i];
                if (line == null) { i++; continue; }
                Apply(line, false);
                if (line.Choices != null && line.Choices.Length > 0)
                {
                    // 先逐个走完剧情选项（反复问的会绕回本行），最后走独立的 ContinueGoto；
                    // 没有 ContinueGoto 的题（如主教的「这个人是谁」）保持原样走完最后一项。
                    int previous = followed.TryGetValue(i, out int seen) ? seen : -1;
                    if (!string.IsNullOrEmpty(line.ContinueGoto) && previous >= line.Choices.Length - 1)
                    {
                        int leave = target.ResolveContinue(i);
                        if (leave < 0) break;
                        i = leave;
                        continue;
                    }
                    int taken = Mathf.Min(previous + 1, line.Choices.Length - 1);
                    followed[i] = taken;
                    int chosen = target.ResolveNext(i, taken);
                    if (chosen < 0) break;
                    i = chosen;
                    continue;
                }
                int next = target.ResolveNext(i, -1);
                if (next < 0) break;   // EndAfterLine 或顺延出末尾：补发到此为止（REV-01）。
                i = next;
            }
        }

        bool CanClickEnding() => IsPlaying && hud.Ending != null && AlphaInputCoordinator.InputAllowed(this)
            && !AlphaInputCoordinator.InputConsumedThisFrame && Time.unscaledTime - openedAt >= StartGrace;

        void Update()
        {
            if (!IsPlaying) return;
            if (deferredClose)
            {
                if (Input == null || !Input.InOverlay || Input.TopOwner == Owner) Close();
                return;
            }
            bool allowed = AlphaInputCoordinator.InputAllowed(this);
            // 背包等叠层在顶层时：用 CanvasGroup 同时断 raycast/navigation，并暂停逐字、停顿与演出计时。
            hud.SetChoiceInput(allowed);
            if (hud.Ending != null) hud.Ending.Suspend(!allowed);
            if (!allowed) return;
            hud.Tick(Time.unscaledDeltaTime);
            if (hud.Ending != null)
            {
                hud.Ending.Tick(CanClickEnding());
                return;
            }
            var line = Current;
            if (line != null && revealed < line.Text.Length)
            {
                if (Time.unscaledTime >= holdUntil)
                {
                    typewriter += Time.unscaledDeltaTime * CharactersPerSecond;
                    while (revealed < line.Text.Length && typewriter >= 1f)
                    {
                        typewriter -= 1f;
                        revealed++;
                        if (Punctuation.IndexOf(line.Text[revealed - 1]) >= 0) { holdUntil = Time.unscaledTime + PunctuationPause; break; }
                    }
                    hud.SetRevealed(revealed);
                }
                if (revealed < line.Text.Length)
                {
                    // 逐字期间一次合法输入只补全本句，不跳下一句、不同帧顺手确认选项（BV-M07）。
                    if (!AlphaInputCoordinator.InputConsumedThisFrame && Time.unscaledTime - openedAt >= StartGrace)
                    {
                        bool complete = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
                        var kb = Keyboard.current;
                        if (!complete && kb != null)
                            complete = kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ||
                                       kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                        if (complete)
                        {
                            revealed = line.Text.Length;
                            hud.SetRevealed(revealed);
                            AlphaInputCoordinator.ConsumeInput();
                            return;
                        }
                    }
                    return;
                }
            }
            if (line != null && !WaitingChoice && line.Choices != null && line.Choices.Length > 0)
            {
                EnterChoices();
                return;
            }
            // 原稿对白读完后若下一节点是「只列选项」的接口节点，直接接上，不用再按一次 E。
            if (line != null && !WaitingChoice && NextIsChoicesOnly())
            {
                Advance();
                return;
            }
            if (!AlphaInputCoordinator.InputAllowed(this) || AlphaInputCoordinator.InputConsumedThisFrame) return;
            if (Time.unscaledTime - openedAt < StartGrace) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (WaitingChoice)
            {
                if (keyboard == null || line == null || line.Choices == null) return;
                if (Time.frameCount <= choiceOpenedFrame) return;
                if (keyboard.upArrowKey.wasPressedThisFrame)
                {
                    FocusChoice(focusedChoice <= 0 ? line.Choices.Length - 1 : focusedChoice - 1);
                    AlphaInputCoordinator.ConsumeInput();
                    return;
                }
                if (keyboard.downArrowKey.wasPressedThisFrame)
                {
                    FocusChoice(focusedChoice < 0 || focusedChoice >= line.Choices.Length - 1 ? 0 : focusedChoice + 1);
                    AlphaInputCoordinator.ConsumeInput();
                    return;
                }
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    AlphaInputCoordinator.ConsumeInput();
                    Choose(focusedChoice >= 0 ? focusedChoice : 0);
                    return;
                }
                for (int i = 0; i < line.Choices.Length && i < 9; i++)
                    if (DigitPressed(keyboard, i + 1))
                    {
                        AlphaInputCoordinator.ConsumeInput();
                        Choose(i);
                        return;
                    }
                return;
            }
            bool advance = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (!advance && keyboard != null)
                advance = keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
                         keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (advance)
            {
                AlphaInputCoordinator.ConsumeInput();
                Advance();
            }
        }
        bool NextIsChoicesOnly()
        {
            if (script == null) return false;
            int next = script.ResolveNext(index);
            return next >= 0 && next < script.Lines.Length && script.IsChoicesOnly(script.Lines[next]);
        }

        static bool DigitPressed(Keyboard keyboard, int digit)
        {
            switch (digit)
            {
                case 1: return keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame;
                case 2: return keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame;
                case 3: return keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame;
                case 4: return keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame;
                case 5: return keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame;
                case 6: return keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame;
                case 7: return keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame;
                case 8: return keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame;
                default: return keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame;
            }
        }

        /// <summary>剧情过场用的同一个界面层：章节卡、黑场、章节标签。没有对话在播时也可以用。</summary>
        public AlphaDialogueHud Hud => hud;

        void OnDestroy() => hud?.Dispose();
    }

    /// <summary>悬停时改一个 Graphic 的颜色。对话选项用它提示焦点，不引入整套皮肤。</summary>
    public sealed class AlphaUiHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler,
        UnityEngine.EventSystems.IPointerExitHandler
    {
        public UnityEngine.UI.Graphic Target;
        public Color Normal = Color.white;
        public Color Hover = Color.white;

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData data)
        {
            if (Target != null) Target.color = Hover;
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData data)
        {
            if (Target != null) Target.color = Normal;
        }
    }
}
