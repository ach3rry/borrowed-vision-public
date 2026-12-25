using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>补充的开放点：某个东西（资料、机关）从哪个阶段起可以用。</summary>
    [Serializable]
    public sealed class AlphaStoryGate
    {
        public string Id = "";
        public string Stage = "";
    }

    /// <summary>
    /// 《目之所及》主线的剧情导演（#71）。按存档状态推演现在走到哪一段，把对白、机关开放、
    /// 巨钟与小镇的时期、人物在场串起来。它不另存一份进度：读的是 <see cref="AlphaPuzzleRuntime.Current"/>，
    /// 写的也只是往里加事件旗标，落盘仍由 <see cref="AlphaMainlineFlow.Save"/> 统一做。
    ///
    /// 每帧看一眼「第一个要求还没达成的阶段」。阶段变了就播上一段的收尾，再进新的一段；
    /// 玩家提前解开后面的谜题、用帮助跳过、中途读档，都靠这一条规则自己归位，不会软锁。
    /// 观察者（自由漫游）里不跑：那边保留原来的自由探索。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class AlphaStoryDirector : MonoBehaviour
    {
        public AlphaStoryData Story;
        public AlphaDialogueRunner Dialogue;
        public AlphaWorldMood Mood;
        public List<AlphaStoryNpc> Npcs = new List<AlphaStoryNpc>();
        [Tooltip("内室的祷告与升起；没有它时神明的话直接按距离自动开口。")]
        public InnerRoomTableau Tableau;
        [Tooltip("新的一天醒来的位置；留空用游戏管理器里的出生点。")]
        public Transform SpawnPoint;
        public float SpawnYaw;
        [Tooltip("巨钟上那几块面板的先后。每块只在轮到它的阶段亮着，换天时替换。")]
        public string[] ClockPanels = { "grid.clock" };
        [Tooltip("不靠谜题阶段卡、但要到某个阶段才开放的东西（比如伊万赠予之后才读得到的那本册子）。")]
        public List<AlphaStoryGate> ExtraGates = new List<AlphaStoryGate>();
        public float FadeOutSeconds = .55f;
        public float FadeInSeconds = 1.1f;

        const string StoryLayer = "story";

        public bool Running { get; private set; }
        /// <summary>当前阶段的下标；还没进入任何阶段时是 -1。</summary>
        public int Index { get; private set; } = -1;
        /// <summary>正在换阶段（黑场、旁白、收尾）；这时不响应新的进度变化。</summary>
        public bool Busy => busy;
        public AlphaStoryStage Stage => Story != null && Index >= 0 && Index < Story.Stages.Length ? Story.Stages[Index] : null;
        public string StageId => Stage != null ? Stage.Id : "";

        AlphaMainlineFlow flow;
        PrototypeGameManager game;
        FirstPersonController player;
        AlphaInputCoordinator input;
        List<AlphaStep> steps, free;
        bool busy, initialized, tableauHooked, dialogueCancelled, startupWaited;
        // 本次 Run 里是否真的播完了最后一段的收尾 / 片尾页（含中断后补播）：只有这时才在片尾后自动回标题。
        bool endingPlayed;
        // 片尾翻完后的黑场停留，用不受 timeScale 影响的真实时间。
        const float EndingReturnPause = 1.2f;

        public static string IntroKey(string stageId) => "intro." + stageId;
        public static string OutroKey(string stageId) => "outro." + stageId;
        public static string PagesKey(string stageId) => "pages." + stageId;

        // 谜题完成时近景可能还开着。解题和之后必播的内容必须进同一次存档。
        internal void QueueStageExit(AlphaPuzzleState state)
        {
            var stage = Stage;
            if (!Running || stage?.Require == null || !stage.Require.Satisfied(state)) return;
            QueueExit(stage, state);
        }

        static void QueueExit(AlphaStoryStage stage, AlphaPuzzleState state)
        {
            if (stage.Outro && !state.HasEvent(OutroKey(stage.Id)))
                state.BeginCheckpoint(OutroKey(stage.Id));
            if (stage.Pages is { Length: > 0 } && !state.HasEvent(PagesKey(stage.Id)))
                state.BeginCheckpoint(PagesKey(stage.Id));
        }

        /// <summary>由 AlphaMainlineFlow.Start 在内容站、步骤表都建好之后调用。</summary>
        public void Initialize(AlphaMainlineFlow owner)
        {
            if (initialized || Story == null || !Story.Validate(out _)) return;
            initialized = true;
            flow = owner;
            game = owner.Game;
            player = owner.Player;
            input = owner.Input;
            if (Dialogue == null) Dialogue = GetComponentInChildren<AlphaDialogueRunner>();
            if (Mood == null) Mood = GetComponentInChildren<AlphaWorldMood>();
            if (Dialogue == null) { Debug.LogError("[AlphaStory] 缺少对话执行器，主线不运行。"); return; }
            if (SpawnPoint == null && game != null)
            {
                SpawnPoint = new GameObject("Alpha story spawn").transform;
                SpawnPoint.transform.SetParent(transform, false);
                SpawnPoint.position = game.RespawnPoint;
                SpawnYaw = game.RespawnYaw;
            }
            // 新局从黑场里亮出来，第一帧不闪一下白天的街景。
            if (!AlphaObserverMode.Active) Dialogue.Hud.SetFade(1f);
            Running = !AlphaObserverMode.Active;
            if (!Running) { RestoreFreeRoam(); if (Mood != null) Mood.FreeRoam(); return; }
            if (Mood != null) Mood.Capture();
            StartCoroutine(Run());
        }

        void Update()
        {
            if (!initialized || Story == null || Dialogue == null) return;
            // 从标题进观察者时，本组件 Start 跑在观察者接管之前：等它接管了再退回自由探索。
            bool running = !AlphaObserverMode.Active;
            if (running != Running) Switch(running);
            // 分支对话被玩家取消后，不自动在同一帧/下一帧重开；等玩家明确再次开口或系统切换。
            if (dialogueCancelled)
            {
                if (Dialogue.IsPlaying) dialogueCancelled = false;
                else return;
            }
            if (!Dialogue.IsPlaying) Dialogue.Hud.Tick(Time.unscaledDeltaTime);
            if (!Running || busy) return;
            int target = AlphaStoryRules.Current(Story, AlphaPuzzleRuntime.Current);
            if (target != Index)
            {
                // 面板/对话还压在输入栈上时不要先启动 Run 空等一帧；等退层回调立即接上。
                if (input != null && input.InOverlay) return;
                StartCoroutine(Run());
                return;
            }
            TryAutoStart();
        }

        /// <summary>
        /// 对话或面板刚在同一帧退完时立即推进。否则 Update 已跑过，下一帧 Render 前会闪一帧
        /// 没有对白、也没有分镜的外景（12-20 用户明确不要）。
        /// </summary>
        internal void RequestImmediateAdvance()
        {
            if (!initialized || !Running || busy || Story == null || Dialogue == null || Dialogue.IsPlaying) return;
            if (input != null && (input.InOverlay || input.Popping)) return;
            var state = AlphaPuzzleRuntime.Current;
            if (state != null && AlphaStoryRules.Current(Story, state) != Index)
                StartCoroutine(Run());
        }

        void Switch(bool running)
        {
            Running = running;
            dialogueCancelled = false;
            if (running) { if (Mood != null) Mood.Capture(); Index = -1; StartCoroutine(Run()); return; }
            StopAllCoroutines();
            busy = false;
            // 旁白或对话可能正开着：先从输入栈退掉，别把残层留在自由漫游的栈上。
            if (input != null && input.TopOwner == "dialogue") input.Pop();
            else if (Dialogue.IsPlaying) Dialogue.Close();
            if (input != null && input.TopOwner == StoryLayer) input.Pop();
            if (Mood != null) Mood.FreeRoam();
            Dialogue.Hud.SetFade(0f);
            Dialogue.Hud.HidePage();
            RestoreFreeRoam();
        }

        IEnumerator Run()
        {
            busy = true;
            endingPlayed = false;
            // 只等首轮同一个 Start 里的其余组件各就各位；后续由退层回调立即推进，不能再多等一帧。
            if (!startupWaited) { startupWaited = true; yield return null; }
            while (Running && Story != null)
            {
                // 谜题成功时面板还可能开着。等玩家退出当前界面，再接管镜头和输入。
                while (Running && input != null && input.InOverlay) yield return null;
                if (!Running) break;
                var state = AlphaPuzzleRuntime.Current;
                if (state == null) break;
                // 上次退出时已经开始、但没播完的演出先补播；Pending 是落盘过的检查点（Q05）。
                if (Index < 0 && state.Pending.Count > 0) yield return ResumePending(state);
                if (!Running) break;
                state = AlphaPuzzleRuntime.Current;
                if (state == null) break;
                int target = AlphaStoryRules.Current(Story, state);
                if (target == Index)
                {
                    // 读档直接落在本段：Run 不会再走 EnterStage，世界状态（钟面面板、人物在场）必须在这里摆好。
                    ApplyWorld();
                    break;
                }
                if (Index >= 0 && Index < target && Index < Story.Stages.Length)
                {
                    var leaving = Story.Stages[Index];
                    bool hasExitWork = leaving.ChimeOnComplete ||
                        (leaving.Outro != null && !state.HasEvent(OutroKey(leaving.Id))) ||
                        (leaving.Pages != null && leaving.Pages.Length > 0 && !state.HasEvent(PagesKey(leaving.Id)));
                    if (hasExitWork)
                    {
                        var stageDone = new bool[1];
                        yield return CompleteStage(leaving, state, stageDone);
                        // 收尾没播完（被中断）：留在本段，Pending 已落盘，下次触发先补播，不硬进下一段。
                        if (!stageDone[0] || !Running) break;
                        state = AlphaPuzzleRuntime.Current;
                        if (state == null) break;
                        target = Mathf.Min(target, AlphaStoryRules.Current(Story, state));
                    }
                }
                // 一次只进一段：中间阶段若条件也已满足，循环会逐段补播收尾与开场，不跳戏。
                // 该限制只约束「正常推进」（Index>=0）；读档恢复首轮（Index=-1，RestartProgress/冷启动）
                // 必须直接落到目标段——目标即首个未完成阶段，已完成的演出靠检查点不重播（BV-M05/存档 P0）。
                if (Index >= 0 && !AlphaObserverMode.Active && target > Index + 1) target = Index + 1;
                if (target < 0 || target >= Story.Stages.Length) break;
                yield return EnterStage(target, state);
            }
            busy = false;
        }

        /// <summary>一段的要求达成：该响的钟先响，再播收尾，收尾后面还有全屏故事页就接着翻。done[0] 报告是否完整播完。</summary>
        IEnumerator CompleteStage(AlphaStoryStage stage, AlphaPuzzleState state, bool[] done)
        {
            done[0] = true;
            QueueExit(stage, state);
            if (stage.ChimeOnComplete && Mood != null) Mood.StrikeEight();
            if (stage.Outro != null && !state.HasEvent(OutroKey(stage.Id)))
            {
                string key = OutroKey(stage.Id);
                // 先落盘「待播」，播完再提交。中途退出/崩溃后 Pending 还在，重启会补播。
                state.BeginCheckpoint(key);
                flow.Save();
                Dialogue.Hud.SetCardTitle(stage.Title);
                bool[] played = { false };
                yield return Play(stage.Outro, played);
                if (!played[0]) { done[0] = false; yield break; }
                state.CompleteCheckpoint(key);
                flow.Save();
                endingPlayed |= IsFinalStage(stage);
            }
            if (stage.Pages == null || stage.Pages.Length == 0 || state.HasEvent(PagesKey(stage.Id))) yield break;
            string pagesKey = PagesKey(stage.Id);
            state.BeginCheckpoint(pagesKey);
            flow.Save();
            yield return Fade(1f, FadeOutSeconds);
            bool[] shown = { false };
            yield return ShowPages(stage.Pages, shown);
            if (!shown[0]) { done[0] = false; yield break; }
            state.CompleteCheckpoint(pagesKey);
            flow.Save();
            endingPlayed |= IsFinalStage(stage);
        }

        /// <summary>
        /// 补播上次未完成的演出。逐条处理 Pending：
        /// - 普通开场/收尾从头播；全屏故事页从第一页重播（已读页数不落盘，按策略保守重播）；
        /// - 内室开场等真实演出开始时再由 EnterTableau 接手，不提前播；
        /// - 协程被观察者切换等外部原因停掉时直接结束，Pending 保留给下一次。
        /// </summary>
        IEnumerator ResumePending(AlphaPuzzleState state)
        {
            if (state?.Pending == null || state.Pending.Count == 0) yield break;
            // 兼容只登记了收尾、尚未来得及登记后续故事页的存档。
            foreach (var stage in Story.Stages)
                if (state.IsPending(OutroKey(stage.Id))) QueueExit(stage, state);
            foreach (var key in new List<string>(state.Pending))
            {
                if (!Running || state != AlphaPuzzleRuntime.Current) yield break;
                var stage = StageForCheckpoint(key, out string kind);
                if (stage == null)
                {
                    Debug.LogWarning("[AlphaStory] 保留无法识别的演出检查点：" + key);
                    continue;
                }
                // 教堂钥匙盒的首次独白由玩家实际使用盒子时触发，不由阶段开场自动补播。
                if (kind == "intro" && stage.Id == "church.key") continue;
                if (kind == "intro" && (stage.IntroAtTableau || Story.IndexOf(stage.Id) == AlphaStoryRules.Current(Story, state)))
                    continue;
                Dialogue.Hud.SetCardTitle(stage.Title);
                if (kind == "pages")
                {
                    yield return Fade(1f, FadeOutSeconds);
                    bool[] shown = { false };
                    yield return ShowPages(stage.Pages, shown);
                    if (!shown[0]) continue;
                }
                else
                {
                    Dialogue.Hud.SetFade(0f);
                    var script = kind == "intro" ? stage.Intro : stage.Outro;
                    bool[] played = { false };
                    yield return Play(script, played);
                    if (!played[0]) continue;
                }
                state.CompleteCheckpoint(key);
                flow.Save();
                endingPlayed |= IsFinalStage(stage);
            }
        }

        AlphaStoryStage StageForCheckpoint(string key, out string kind)
        {
            kind = "";
            if (Story == null || string.IsNullOrEmpty(key)) return null;
            int dot = key.IndexOf('.');
            if (dot <= 0) return null;
            kind = key.Substring(0, dot);
            if (kind != "intro" && kind != "outro" && kind != "pages") return null;
            int index = Story.IndexOf(key.Substring(dot + 1));
            return index >= 0 && index < Story.Stages.Length ? Story.Stages[index] : null;
        }

        /// <summary>
        /// 全屏故事页：一页一页翻。E、空格、回车、左键或右下角的箭头翻下一页，Esc 跳过余下的。
        /// 期间占着剧情层，玩家不走动；翻完屏幕还黑着，由下一段进来时亮起来。
        /// </summary>
        IEnumerator ShowPages(AlphaStoryPage[] pages, bool[] shown)
        {
            var hud = Dialogue.Hud;
            bool interrupted = false;
            void ClosePages()
            {
                interrupted = input.Clearing;
                hud.HidePage();
            }
            while (Running && !AlphaObserverMode.Active && (input == null || !input.isActiveAndEnabled ||
                   input.InOverlay || !input.Push(StoryLayer, GameplayMode.Inspect, ClosePages, this)))
                yield return null;
            if (!Running || AlphaObserverMode.Active) yield break;
            hud.ShowPage(pages[0]);
            float shownAt = Time.unscaledTime;
            int index = 0, seenTurns = hud.PageTurns;
            while (Running && hud.PageShown)
            {
                yield return null;
                // 刚换页、溶接还没走完时的点击不算翻页。
                if (!hud.PageShown || Time.unscaledTime - shownAt < .45f) continue;
                if (!AlphaInputCoordinator.InputAllowed(this) || AlphaInputCoordinator.InputConsumedThisFrame) continue;
                var keyboard = Keyboard.current;
                bool turn = hud.PageTurns > seenTurns;
                if (turn) seenTurns = hud.PageTurns;
                if (!turn && keyboard != null)
                    turn = keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
                           keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
                if (!turn) continue;
                if (++index >= pages.Length) break;
                hud.TurnPage(pages[index]);
                shownAt = Time.unscaledTime;
            }
            hud.HidePage();
            if (input != null && input.TopOwner == StoryLayer) input.Pop();
            // 只有真正拿到输入层并走完翻页（含玩家按 Esc 明确跳过）才算播完。
            if (shown != null) shown[0] = !interrupted && Running && !AlphaObserverMode.Active;
        }

        /// <summary>新一天的 StartAtHome 黑场里把前一天打开的 HouseDoor/TavernDoor 合上；保留锁定、事件和已解锁状态。</summary>
        void CloseDoorsForNewDay(AlphaPuzzleState state)
        {
            foreach (var door in FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (door != null && door.IsOpen) door.RestoreOpen(false);
            if (flow != null && flow.TavernDoor != null && flow.TavernDoor.IsOpen)
            {
                bool locked = flow.TavernDoor.Locked;
                flow.TavernDoor.Restore(locked, false);
                state?.RecordDoor(flow.DoorId, locked, false);
            }
        }

        IEnumerator EnterStage(int index, AlphaPuzzleState state)
        {
            var stage = Story.Stages[index];
            bool first = Index < 0;
            bool terminal = index == Story.Stages.Length - 1;
            Index = index;

            // 新的一天：黑场，回住所，换时期，再亮起来。读档落在这一天的开始时不折腾。
            bool relocate = stage.StartAtHome && SpawnPoint != null &&
                            (!first || (player.transform.position - SpawnPoint.position).sqrMagnitude > 6.25f);
            if (relocate)
            {
                if (input != null) input.Push(StoryLayer, GameplayMode.Inspect, null, this);
                yield return Fade(1f, FadeOutSeconds);
                // 新的一天回到住所：前一天开着的门合上（锁/解谜进度不变），避免一夜之后门扇还敞着。
                CloseDoorsForNewDay(state);
                ApplyWorld();
                player.Place(SpawnPoint.position, SpawnYaw);
                yield return new WaitForSecondsRealtime(.25f);
                yield return Fade(0f, FadeInSeconds);
                if (input != null && input.TopOwner == StoryLayer) input.Pop();
            }
            else
            {
                ApplyWorld();
                // 最后一段在首帧进场（读档补播片尾）时不先亮场景：片尾大概率马上要自动回主菜单，
                // 这里如果同时起淡入，会和 ReturnToTitleAfterEnding 的淡出抢同一个 Fade。
                if (first) { if (!terminal) StartCoroutine(Fade(0f, FadeInSeconds * 1.3f)); }
                else if (Dialogue.Hud.Fade > 0f) yield return Fade(0f, FadeInSeconds);
            }

            bool shown = state.HasEvent(IntroKey(stage.Id));
            if (stage.IntroAtTableau) HookTableauIntro();
            else if (!shown && stage.Intro != null)
            {
                string key = IntroKey(stage.Id);
                state.BeginCheckpoint(key);
                flow.Save();
                // 进图时游戏管理器会先摆出「继续探索」的暂停页；有开场旁白就由旁白当这个入口。
                if (game != null && game.Mode == GameplayMode.Pause) game.SetMode(GameplayMode.Explore);
                Dialogue.Hud.SetCardTitle(stage.Title);
                bool[] played = { false };
                yield return Play(stage.Intro, played);
                if (played[0])
                {
                    state.CompleteCheckpoint(key);
                    flow.Save();
                }
            }
            if (terminal)
            {
                bool[] finished = { false };
                yield return CompleteStage(stage, state, finished);
                if (!Running || state != AlphaPuzzleRuntime.Current) yield break;
                // 真正通关（最后一段的收尾与片尾页都在这次 Run 里播完）：黑场后自动回主菜单。
                // 只是读取已完成存档时 CompleteStage 不会再播任何东西，endingPlayed 为 false，留在原地。
                if (finished[0] && endingPlayed && !AlphaObserverMode.Active)
                {
                    endingPlayed = false;
                    yield return ReturnToTitleAfterEnding();
                    yield break;
                }
                if (Dialogue.Hud.Fade > 0f) yield return Fade(0f, FadeInSeconds);
            }
            if (!string.IsNullOrEmpty(stage.OpenOnEnter)) OpenStation(stage.OpenOnEnter);
            if (stage.Require.Kind == AlphaStoryKind.Narrative) state.AddEvent(stage.Require.Id);
            flow.Save();
        }

        /// <summary>
        /// 开场旁白等内室演出一开始才播（玩家真正踏进内室、主教还跪着的时候）。
        /// 播的时候演出停住不走，等话说完主教再起身离场。
        /// </summary>
        void HookTableauIntro()
        {
            if (Tableau == null || tableauHooked || Tableau.Finished) return;
            tableauHooked = true;
            Tableau.OnBegan.AddListener(PlayTableauIntro);
        }

        void PlayTableauIntro()
        {
            var stage = Stage;
            var state = AlphaPuzzleRuntime.Current;
            if (stage == null || state == null || !stage.IntroAtTableau || !Running) return;
            if (!state.HasEvent(IntroKey(stage.Id)))
            {
                Tableau.SetHold("tableau-intro", true);
                StartCoroutine(EnterTableau(stage, state));
            }
        }

        IEnumerator EnterTableau(AlphaStoryStage stage, AlphaPuzzleState state)
        {
            string key = IntroKey(stage.Id);
            state.BeginCheckpoint(key);
            flow.Save();
            Dialogue.Hud.SetCardTitle(stage.Title);
            bool[] played = { false };
            yield return Play(stage.Intro, played);
            Tableau.SetHold("tableau-intro", false);
            if (!played[0]) yield break;
            state.CompleteCheckpoint(key);
            flow.Save();
        }

        internal IEnumerator Play(AlphaDialogueScript script, bool[] played = null)
        {
            bool done = false;
            if (script == null || script.Lines == null || script.Lines.Length == 0) yield break;
            while (Running && !AlphaObserverMode.Active && !done)
            {
                if (input == null || !input.isActiveAndEnabled || input.InOverlay ||
                    !Dialogue.Play(script, () => done = true))
                {
                    yield return null;
                    continue;
                }
                while (!done && Dialogue.IsPlaying) yield return null;
                // 接通已完成报修。挂断只结束可选追问，不能让人物显隐停在电话阶段。
                // 不提交未选择的答案，系统清层仍保留待播检查点。
                if (!done && Dialogue.LastCloseKind == AlphaDialogueCloseKind.UserCancel &&
                    script.Id == "call.outro" && AlphaPuzzleRuntime.Current != null &&
                    AlphaPuzzleRuntime.Current.IsSolved(flow.PhoneId))
                {
                    done = true;
                    break;
                }
                // 玩家退出分支问答/系统清层不算完成；不立刻重开同一段造成死循环。
                if (!done && (Dialogue.LastCloseKind == AlphaDialogueCloseKind.UserCancel ||
                              Dialogue.LastCloseKind == AlphaDialogueCloseKind.SystemInterrupted))
                {
                    dialogueCancelled = true;
                    break;
                }
            }
            if (played != null) played[0] = done && Running && !AlphaObserverMode.Active;
        }
        IEnumerator Fade(float target, float seconds)
        {
            float start = Dialogue.Hud.Fade;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(.05f, seconds))
            {
                Dialogue.Hud.SetFade(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            Dialogue.Hud.SetFade(target);
        }

        bool IsFinalStage(AlphaStoryStage stage) =>
            Story != null && Story.Stages.Length > 0 && ReferenceEquals(stage, Story.Stages[Story.Stages.Length - 1]);

        /// <summary>
        /// 通关收束：片尾页翻完后画面仍在黑场里，停一拍（unscaled），再走正式的唯一会话退出入口
        /// <see cref="AlphaMainlineFlow.TryReturnToTitle"/>。成功即保存并切到标题场景；失败就淡回场景，
        /// 不把玩家留在黑屏里（失败原因由 TryReturnToTitle 提示，进度已保存在盘上）。
        /// </summary>
        IEnumerator ReturnToTitleAfterEnding()
        {
            yield return Fade(1f, FadeOutSeconds);
            float until = Time.unscaledTime + EndingReturnPause;
            while (Time.unscaledTime < until) yield return null;
            if (!Running || AlphaObserverMode.Active || flow == null) yield break;
            if (flow.TryReturnToTitle())
            {
                // 场景马上换掉：停掉 Update，避免它在标题场景激活前又按空会话重开 Run。
                Running = false;
                enabled = false;
                yield break;
            }
            Debug.LogWarning("[AlphaStory] 通关后自动返回主菜单失败，留在当前场景。");
            yield return Fade(0f, FadeInSeconds);
        }

        /// <summary>把这一段该有的样子推给世界：哪块钟面面板亮着、谁在场、钟几点、什么时期。</summary>
        internal void RestartProgress()
        {
            if (!initialized || !Running) return;
            StopAllCoroutines();
            dialogueCancelled = false;
            Index = -1;
            if (Tableau) Tableau.RestoreFinished(false);
            StartCoroutine(Run());
        }

        internal void RestoreWorld() => ApplyWorld();

        void ApplyWorld()
        {
            var stage = Stage;
            if (stage == null) return;
            int index = Index;
            ApplyClockPanels(index);
            if (Tableau && !AlphaObserverMode.Active)
            {
                var state = AlphaPuzzleRuntime.Current;
                bool seen = state != null && state.HasEvent("seen.god");
                int inner = Story.IndexOf("church.inner");
                bool arrived = (inner >= 0 && Index >= inner) ||
                               (state != null && state.HasEvent(InnerRoomTableau.FinishedEventId));
                if (seen)
                {
                    if (!Tableau.Finished) Tableau.RestoreFinished(true);
                    // 对话结束到分镜看完前仍按旧流程收幕；看完分镜后摆渡人留在内室。
                    bool comicFinished = state != null && state.IsSolved("comic.ending");
                    if (Tableau.Ferryman) Tableau.Ferryman.gameObject.SetActive(comicFinished);
                }
                else if (arrived)
                {
                    // 12-20 用户：拿到钥匙进内室时摆渡人已经站在那里，玩家主动与他交谈；
                    // 不再播主教祷告/黑场显现，也不进入固定机位。Finished 只表示“已显现，可交谈”。
                    Tableau.RestoreFinished(true);
                }
                else if (Tableau.Finished || Tableau.Playing) Tableau.RestoreFinished(false);
            }
            foreach (var npc in Npcs)
            {
                if (npc == null || IsTableauActor(npc)) continue;
                bool visible;
                if (AlphaObserverMode.Active)
                {
                    // 自由漫游：人物全部在场，瞬移到哪都能对话。
                    visible = true;
                }
                else
                {
                    int appear = Story.IndexOf(npc.AppearsFromStage);
                    int disappear = Story.IndexOf(npc.DisappearsFromStage);
                    visible = (appear < 0 || index >= appear) && (disappear < 0 || index < disappear);
                }
                if (npc.gameObject.activeSelf != visible) npc.gameObject.SetActive(visible);
            }
            if (Mood != null)
            {
                Mood.Apply(stage.Period);
                if (stage.ClockHour >= 0)
                {
                    Mood.SetClock(stage.ClockHour, stage.ClockMinute);
                    Mood.SetClockRunning(stage.Period != AlphaWorldPeriod.Stalled);
                }
            }
        }

        bool IsTableauActor(AlphaStoryNpc npc) =>
            Tableau != null && (Tableau.Bishop == npc.transform || Tableau.Ferryman == npc.transform);

        /// <summary>
        /// 巨钟上的面板按先后轮换：轮到它的阶段亮着，换到下一块时收起。
        /// 观察者里只留最后那块检修面板，想体验哪天的话去谜题合集样板。
        /// </summary>
        void ApplyClockPanels(int index)
        {
            if (flow == null || ClockPanels == null) return;
            foreach (string id in ClockPanels)
            {
                var panel = PanelOf(id);
                if (panel == null) continue;
                int gate = AlphaStoryRules.GateOf(Story, id);
                bool active = Running && gate >= 0 && index == gate;
                if (panel.gameObject.activeSelf != active) panel.gameObject.SetActive(active);
            }
        }

        /// <summary>一个内容站上能开合的近景面板：连线面板或普通面板。</summary>
        Component PanelOf(string id)
        {
            if (flow != null && id == flow.ClockId) return flow.ClockPanel;
            var station = Station(id);
            if (station == null) return null;
            if (station.Grid != null) return station.Grid;
            return station.Panel;
        }

        void RestoreFreeRoam()
        {
            if (flow == null) return;
            if (steps != null && free != null)
            {
                steps.Clear();
                steps.AddRange(free);
            }
            foreach (var id in ClockPanels)
            {
                var panel = PanelOf(id);
                if (panel != null) panel.gameObject.SetActive(id == flow.ClockId);
            }
            foreach (var npc in Npcs)
                if (npc != null && !IsTableauActor(npc)) npc.gameObject.SetActive(true);
            // 漫游时主教留在中殿，内室直接展示摆渡人，不触发剧情。
            if (Tableau) Tableau.RestoreFinished(true);
        }

        AlphaMainlineFlow.ContentStation Station(string id) =>
            flow != null && flow.Content != null ? flow.Content.Find(station => station != null && station.Id == id) : null;

        public void OpenStation(string id)
        {
            var station = Station(id);
            if (station == null) return;
            if (id == flow.ClockId) flow.UseClock();
            else flow.UseContent(station);
        }

        // ── 机关开放 ───────────────────────────────────────────────────

        /// <summary>输入层的名字换回稳定 ID：电话、巨钟、钢琴这三层在流程里用的是层名。</summary>
        string StationId(string owner)
        {
            if (flow == null) return owner;
            if (owner == "phone") return flow.PhoneId;
            if (owner == "clock") return flow.ClockId;
            if (owner == "piano") return flow.PianoId;
            return owner;
        }

        /// <summary>一个东西从哪个阶段起开放：先是日程表里它当要求的那一段，再看补充的开放点；都不在就返回 -1。</summary>
        int GateOf(string id)
        {
            int gate = AlphaStoryRules.GateOf(Story, id);
            if (gate >= 0 || Story == null) return gate;
            foreach (var extra in ExtraGates)
                if (extra != null && extra.Id == id) return Story.IndexOf(extra.Stage);
            return -1;
        }

        /// <summary>
        /// 谜题轮到它所在的阶段才开放；不在主线里的东西（阅读、坐下、家里的电话和酒馆的琴）一直能用，
        /// 电话接不接得通由线路状态管（CanConnect），琴能不能记谱由剧情管。钟面面板另由日程决定亮哪一块。
        /// </summary>
        public bool Allow(string owner)
        {
            // 自由漫游：站点全部自愿开放。GrantAccess 只解了门的物理锁，谜题门禁若不放行，
            // 盒子/石柱这些排在后面的站点会以「还没轮到」拒绝进入，近景流程整个断掉。
            if (AlphaObserverMode.Active) return true;
            if (!Running || Story == null || flow == null) return true;
            string id = StationId(owner);
            if (id == flow.PhoneId || id == flow.PianoId) return true;
            int current = AlphaStoryRules.Current(Story, AlphaPuzzleRuntime.Current);
            // 排程与 ExtraGates 统一判断（BV-M02）：之前只查排程，补充开放点（如圣经）不生效；
            // 两处都查不到的（阅读、坐下等）保持一直可用。
            int gate = GateOf(id);
            return gate < 0 || current >= gate;
        }

        /// <summary>优先显示当前机关的剧情提示。</summary>
        public string LockedMessage(string owner)
        {
            var current = Stage;
            int gate = GateOf(StationId(owner));
            var gateStage = Story != null && gate >= 0 && gate < Story.Stages.Length ? Story.Stages[gate] : null;
            if (gateStage != null && !string.IsNullOrEmpty(gateStage.LockedLine)) return gateStage.LockedLine;
            if (current != null && current.Period == AlphaWorldPeriod.Normal) return "八点前得修好巨钟。";
            return "暂时用不上。";
        }

        // ── 帮助步骤：HUD 目标行、H 提示、跳过读的都是这张表 ───────────

        /// <summary>AlphaMainlineFlow.BuildSteps 建完自由探索那张表之后调用：换成主线的顺序。</summary>
        public void BuildSteps(List<AlphaStep> live)
        {
            steps = live;
            if (free == null || free.Count == 0) free = new List<AlphaStep>(live);
            if (!Running) return;
            ComposeSteps();
        }

        void ComposeSteps()
        {
            if (steps == null || Story == null) return;
            steps.Clear();
            // 最后一段不设要求，不进表：通关后 CurrentStep 为空，HUD 说「可以继续探索」。
            for (int i = 0; i < Story.Stages.Length - 1; i++)
            {
                var stage = Story.Stages[i];
                var existing = stage.Require.Kind is AlphaStoryKind.Event or AlphaStoryKind.Narrative
                    ? null : free.Find(step => step.Id == stage.Require.Id);
                string title = !string.IsNullOrEmpty(stage.StepTitle) ? stage.StepTitle : existing != null ? existing.Title : stage.Title;
                steps.Add(new AlphaStep
                {
                    Id = stage.Id,
                    Title = title,
                    Hint = () => stage.Hint,
                    Target = () => stage.Require.Kind == AlphaStoryKind.Puzzle &&
                        ClockPanels != null && Array.IndexOf(ClockPanels, stage.Require.Id) >= 0 &&
                        flow && flow.Landmark && flow.Landmark.PlayerStand
                        ? flow.Landmark.PlayerStand.position : existing?.Target != null ? existing.Target() : SpeakerPosition(stage),
                    Done = () => stage.Require.Satisfied(AlphaPuzzleRuntime.Current),
                    Skip = stage.Require.Kind == AlphaStoryKind.Narrative || stage.Require.Id == flow.PianoId ? null
                        : (System.Action)(() => SkipStage(stage, existing)),
                });
            }
        }

        Vector3? SpeakerPosition(AlphaStoryStage stage)
        {
            foreach (var npc in Npcs)
                if (npc != null && npc.TalkFor(stage.Id, null) != null) return npc.transform.position;
            return null;
        }

        /// <summary>用帮助跳过这一段：谜题照原来的跳过走，对话段不播但赠予与事件照给。返回是否真的跳过了。</summary>
        bool SkipStage(AlphaStoryStage stage, AlphaStep existing)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return false;
            if (existing != null && existing.Skip != null)
            {
                existing.Skip();
                if (stage.Require.Satisfied(state)) return true;
                // 站点跳过没推到位（如 lock.job 是主教对话解的，不在内容站里，SkipStation 无效）：
                // 落到 NPC 对话效果，把 solve/赠予照补上，不虚报成功。
            }
            foreach (var npc in Npcs)
            {
                var talk = npc != null ? npc.TalkFor(stage.Id, state) : null;
                if (talk == null) continue;
                if (Dialogue != null) Dialogue.ApplyEffects(talk.Script);
                // 不虚报成功：必须由状态条件本身确认，且不写假的选项历史（ApplyEffects 只给授权效果）。
                if (stage.Require.Satisfied(state))
                {
                    state.AddSkipped(stage.Require.Id);
                    return true;
                }
                return false;
            }
            // 没有对应站点也没有对应 NPC（如前两日在旧步骤表里无 ID）：这一段声明不可跳过（BV-M06）。
            return false;
        }

        // ── 不用按 E 的对话 ─────────────────────────────────────────────

        /// <summary>当前阶段里标了自动开口的话：前提满足、人走近了，就自己开始。</summary>
        void TryAutoStart()
        {
            var state = AlphaPuzzleRuntime.Current;
            var stage = Stage;
            if (state == null || stage == null || player == null || Dialogue.IsPlaying ||
                (input != null && input.InOverlay) || (game != null && game.Mode != GameplayMode.Explore)) return;
            foreach (var npc in Npcs)
            {
                if (npc == null || !npc.gameObject.activeInHierarchy || npc.Talking) continue;
                var talk = npc.TalkFor(stage.Id, state);
                // 自由漫游里人人走近即开口（主线仍只挑标了 AutoStart 的）；
                // 内室演出的前提在漫游里也放行，不然摆渡人永远等不到开场。
                bool freeRoam = AlphaObserverMode.Active;
                if (talk == null || (!talk.AutoStart && !freeRoam)) continue;
                // 内室摆渡人现在入室即在，交谈由玩家按 E 主动发起，不再走近自动开口。
                if (!freeRoam && talk.AfterTableau) continue;
                float range = talk.AutoStartRange * talk.AutoStartRange;
                if ((player.transform.position - npc.transform.position).sqrMagnitude > range) continue;
                npc.AutoSpeak(talk);
                return;
            }
        }
    }
}
