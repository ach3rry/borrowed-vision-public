using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Group9.MVD
{
    /// <summary>
    /// α0.1 主线在正式图上的运行时接线（#64/#71），由 P1AlphaMainline 生成器放进 LayoutB。承担四件事：
    /// 1) 会话所有者：冷启动一定有会话，有存档就续上；完成即保存；提供新游戏与返回标题。
    /// 2) 真实交互链：PlayerInteractor 按 E → 模块 OnUse → 这里先压入叠层、再打开近景并把相机移到取景锚点；
    ///    退出只经 AlphaInputCoordinator 调用关闭回调，相机、光标与模式原样恢复。
    /// 3) 完成记账：模块完成事件 → 桥接 → AlphaPuzzleState（与 ImmersiveSave.Alpha 同一结构）。
    /// 4) 阶段规则：谜题完成对门的影响全部来自序列化的 StageRules，不写死在代码里。
    /// 当前是「可移动壳体 + 锚点」的装配样板，正式三日顺序待策划确认（#18）。
    /// </summary>
    public sealed class AlphaMainlineFlow : MonoBehaviour
    {
        [Serializable]
        public sealed class StageRule
        {
            public string OnSolved;    // 触发的谜题稳定 ID
            public string DoorId;      // 目标门的稳定 ID
            public bool Unlock;
            public bool Open;
        }

        /// <summary>
        /// 内容站（#73/#78）：一个能按 E 打开的模块 + 取景锚点 + 完成后的奖励/门/揭示规则。
        /// 只引用模块本身，不关心它是积木盒、报纸数独还是读物——统一走 FocusPanel 生命周期。
        /// </summary>
        [Serializable]
        public sealed class ContentStation
        {
            [Tooltip("稳定存档 ID：box.anthony / sudoku.tavern / lock.job / pillar.church …")]
            public string Id;
            public FocusPanel Panel;
            public GridLinePanel Grid;
            public bool HideGridOnSolved;
            [Tooltip("结局漫画（#78）不是 FocusPanel，单独一个槽；与 Panel 二选一")]
            public EndingComic Comic;
            [Tooltip("世界里的机关（如教堂石柱）：按 E 直接作用在物件上，不是 FocusPanel")]
            public ColumnOrderPuzzle Columns;
            [Tooltip("近景取景锚点；留空则只开面板不移动相机（阅读页、HUD 类）")]
            public Transform ViewAnchor;
            public float Fov = 46f;
            [Tooltip("完成后发放到背包的物品 ID；留空不发放")]
            public string RewardId;
            [Tooltip("首次读到时记下的线索 ID（读物用）")]
            public string ClueId;
            [Tooltip("读到这条线索后，恢复时要揭示目标的另一个谜题（教堂钥匙盒用）")]
            public string RevealIfClue;
            [Tooltip("完成后才出现的物件（例如盒子解开后才有日记）")]
            public GameObject EnableOnSolved;
            [Tooltip("完成后作用的房门：清掉 KeyId，即不再需要钥匙")]
            public HouseDoor DoorToUnlock;
        }

        public PrototypeGameManager Game;
        public FirstPersonController Player;
        public AlphaInputCoordinator Input;

        public RotaryPhone Phone;
        public RotaryPhoneClue[] PhoneClues = Array.Empty<RotaryPhoneClue>();
        public TownClockLandmark Landmark;
        public GridLinePanel ClockPanel;
        [Tooltip("酒馆现成琴体上的演奏输入驱动（#85），不另放琴体")]
        public UprightPianoPractice PianoPractice;
        [Tooltip("琴体上的 E 入口中继")]
        public InteractRelay PianoUse;
        public TavernDoor TavernDoor;
        public Transform TavernApproach;

        public AlphaPuzzleBridge PhoneBridge;
        public AlphaPuzzleBridge ClockBridge;
        public AlphaPuzzleBridge PianoBridge;
        public AlphaPuzzleBridge DoorBridge;

        [Tooltip("公共背包（#8/#78）：物品、线索、已读资料都进同一份存档")]
        public PuzzleInventory Inventory;
        public PuzzleInventoryPanel Bag;
        public Keyring Keys;

        [Tooltip("内容站：积木盒、报纸数独、知识锁、石柱、读物、结局漫画")]
        public List<ContentStation> Content = new List<ContentStation>();

        public string PhoneId = AlphaPuzzleState.PhonePuzzleId;
        public string ClockId = "grid.clock";
        public string PianoId = "piano.bass";
        public string DoorId = "door.tavern";

        [Tooltip("谜题完成 → 酒馆门状态")]
        public List<StageRule> StageRules = new List<StageRule>();
        [Tooltip("返回标题用的场景路径")]
        public string TitleScene = "Assets/MVD/Scenes/Title.unity";

        [Tooltip("α0.1 分区跌落恢复；运行时自动挂到本对象下，为空时用 game.FallSafePoint 兜底")]
        public AlphaRespawnNetwork Respawn;

        [Tooltip("α0.2 三日主线（#71）：日程、对话、机关开放与小镇时期都归它。留空 = 原来的自由探索。")]
        public AlphaStoryDirector Story;

        // ── 两级帮助（遗留项）：H 看方向性提示，再按一次进入「跳过这一步」确认 ──
        [Tooltip("帮助当前层级：0 关闭 / 1 方向性提示 / 2 跳过确认")]
        public int HelpLevel { get; private set; }
        readonly List<AlphaStep> steps = new List<AlphaStep>();
        struct SavedAudio { public AudioSource Source; public bool Muted; }
        readonly List<SavedAudio> pianoSilenced = new List<SavedAudio>();
        bool pianoAudioIsolated;
        float nextPianoAudioSweep;

        public AlphaStep CurrentStep => AlphaHelpSteps.Current(steps);
        public string CurrentStepTitle => CurrentStep != null ? CurrentStep.Title : "无";
        public string CurrentStepHint => CurrentStep?.Hint != null ? CurrentStep.Hint() : "";
        public bool CanSkipCurrentStep => CurrentStep != null && CurrentStep.Skip != null && !AlphaObserverMode.BlocksSave;

        /// <summary>第一级帮助的方向与距离：只在探索态、有目标时给。</summary>
        public string CurrentStepBearing
        {
            get
            {
                var target = CurrentStep?.Target?.Invoke();
                if (!target.HasValue || Player == null) return "";
                return AlphaHelpSteps.Bearing(Player.transform.position, target.Value);
            }
        }

        // 取景 FOV 沿用各模块工坊相机的设定（电话示例进入近景用 42，面板 40，钢琴 41）。
        const float ClockFov = 40f, PianoFov = 41f;

        void Awake()
        {
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Player == null && Game != null) Player = Game.Player;
            if (Input == null && Game != null) Input = Game.GetComponentInChildren<AlphaInputCoordinator>(true);
        }

        void Start()
        {
            if (Game == null || Player == null) { Debug.LogError("AlphaMainlineFlow 缺少 Game/Player。"); return; }

            if (!OpenSession(out bool commitOnStart)) return;

            // 稳定 ID 以本组件为准，避免场景里手工填错。
            PhoneId = AlphaPuzzleState.CanonicalPuzzleId(PhoneId);
            Configure(PhoneBridge, PhoneId, false);
            Configure(ClockBridge, ClockId, false);
            Configure(PianoBridge, PianoId, false);
            Configure(DoorBridge, DoorId, true);
            HookBagReading();

            // E 入口：PlayerInteractor.TryInteract → 模块 Interact → OnUse → 下面的 Use*。
            if (Phone != null)
            {
                Phone.CanConnect = () => AlphaPuzzleRuntime.Current != null && !AlphaObserverMode.Active
                    && Landmark != null && !Landmark.Running
                    && (Story == null || AlphaStoryRules.StationOpen(Story.Story, Story.Index, PhoneId));
                Phone.OnUse.AddListener(UsePhone);
                Phone.OnExited.AddListener(OnPhoneExited);
                Phone.OnConnected.AddListener(OnPhoneConnected);
            }
            if (ClockPanel != null)
            {
                ClockPanel.OnUse.AddListener(UseClock);
                ClockPanel.OnClosed.AddListener(OnClockClosed);
                ClockPanel.OnSolved.AddListener(OnClockSolved);
            }
            if (PianoUse != null) PianoUse.OnUse.AddListener(UsePiano);
            if (PianoPractice != null && PianoPractice.BassChallenge != null)
            {
                PianoPractice.BassChallenge.UseTavernScore();
                PianoPractice.BassChallenge.OnCompleted.AddListener(OnPianoCompleted);
            }

            if (TavernDoor != null)
            {
                if (TavernDoor.Game == null) TavernDoor.Game = Game;   // 门的提示与「门口有人不关门」依赖它
                TavernDoor.OnLockedChanged.AddListener(OnDoorChanged);
                TavernDoor.OnOpenChanged.AddListener(OnDoorChanged);
                if (DoorBridge != null && AlphaPuzzleRuntime.Current.GetDoor(DoorId) == null)
                    DoorBridge.RecordDoor(TavernDoor.Locked, TavernDoor.IsOpen);
            }
            else Debug.LogError("[AlphaMainline] 正式图缺少酒馆门 TavernDoor：门状态不会进入存档。");

            // 恢复放在会话建立之后：桥接的 OnEnable 早于本组件的 Start，冷启动那一刻可能还没有会话。
            if (AlphaPuzzleBridge.RestoreAll().Length > 0)
            {
                AbortLoad("部分机关恢复失败。已保留原存档，请重新读取。");
                return;
            }

            WireContent();
            var residence = Phone ? Phone.GetComponentInParent<RepairmanResidence>() : null;
            if (residence)
            {
                RepairmanPhoneClues.Attach(residence, Phone, PhoneClues);
                ResidenceToolbox.Attach(residence, this);
                residence.ConnectFixtures(this);
            }
            foreach (var clue in PhoneClues)
            {
                if (!clue) continue;
                clue.OnRead.AddListener(() => ReadPhoneClue(clue));
                var extra = clue.ExtraClue;
                if (extra) extra.OnRead.AddListener(() => ReadPhoneClue(extra));
            }
            // 维修手稿不在四份电话线索里，正式图原先没人接它的 OnRead，按 E 没反应。
            if (residence && residence.RepairDrawing)
            {
                var drawing = residence.RepairDrawing;
                drawing.OnRead.AddListener(() => ReadPhoneClue(drawing));
            }
            ApplyContentState();
            if (commitOnStart && !Save())
            {
                AbortLoad("无法写入自动存档。请检查文件权限和可用空间。");
                return;
            }
            if (Story != null) Story.Initialize(this);
            BuildSteps();
            // 分区跌落恢复：挂在本根节点下，场景不用改；生成的建筑名对不上时退化为「街面」。
            Respawn = AlphaRespawnNetwork.Attach(Game, Player, transform, Landmark, TavernDoor);

            // 观察者（自由漫游）：标题入口带着请求进来，或刚从观察者退出、需要回到原位置。
            if (AlphaObserverMode.RequestedFromTitle)
            {
                AlphaObserverMode.RequestedFromTitle = false;
                AlphaObserverMode.Enter(this, true);
                StartCoroutine(ResumeExploreNextFrame());
            }
            else if (AlphaObserverMode.TryConsumeReturn(out var position, out var yaw))
            {
                StartCoroutine(ReturnToStory(position, yaw));
            }
        }

        System.Collections.IEnumerator ResumeExploreNextFrame()
        {
            yield return null;   // 等 PrototypeGameManager.Start 把它自己的暂停态设完
            if (AlphaObserverMode.Active) Game.SetMode(GameplayMode.Explore);
        }

        System.Collections.IEnumerator ReturnToStory(Vector3 position, float yaw)
        {
            yield return null;
            Player.Place(position, yaw);
            Game.SetMode(GameplayMode.Explore);
            Game.Notify("已返回剧情模式");
        }

        /// <summary>暂停页「自由漫游」只保留正式会话的内存快照。</summary>
        public void EnterObserver() => AlphaObserverMode.Enter(this, false);

        void ReadPhoneClue(RotaryPhoneClue clue)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return;
            if (!EnterLayer(clue.Id, clue, clue.Close, () =>
            {
                clue.Open(Player.View, Input.Pop);
                return true;
            }, null, 0)) return;
            RememberClue(state, clue.Id);
            if (clue.ResidenceDirectory)
            {
                var document = Resources.Load<ItemDocumentData>("Puzzles/Doc_PhoneBook");
                if (!document) throw new InvalidOperationException("维修师住所缺少电话簿资料。");
                Inventory?.Record(document);
                state.AddRead(document.Id);
                state.AddOwnedDocument(document.Id);
            }
            Save();
        }

        // ── 内容站（#73/#78）：E → 近景 → 完成记账 → 背包/门/揭示 ──────────────

        void WireContent()
        {
            if (Inventory == null) Inventory = FindAnyObjectByType<PuzzleInventory>();
            if (Keys == null) Keys = FindAnyObjectByType<Keyring>();
            if (Keys != null) Keys.Inventory = Inventory;

            foreach (var station in Content)
            {
                if (station == null) continue;
                var captured = station;   // 闭包按站点捕获，不能直接用循环变量
                if (captured.Grid != null)
                {
                    captured.Grid.OnUse.AddListener(() => UseContent(captured));
                    captured.Grid.OnClosed.AddListener(() => OnContentClosed(captured));
                    captured.Grid.OnSolved.AddListener(() => OnContentSolved(captured));
                    continue;
                }
                if (captured.Comic != null)
                {
                    captured.Comic.View = Player.View;
                    captured.Comic.OnUse.AddListener(() => UseContent(captured));
                    captured.Comic.OnClosed.AddListener(() => OnContentClosed(captured));
                    captured.Comic.OnFinished.AddListener(() => OnContentSolved(captured));
                    continue;
                }
                if (captured.Columns != null)
                {
                    captured.Columns.PuzzleId = captured.Id;
                    captured.Columns.OnSolved.AddListener(() => OnContentSolved(captured));
                    continue;
                }
                if (captured.Panel == null) continue;
                if (!string.IsNullOrEmpty(captured.Id) && captured.Panel is PuzzleModule module)
                {
                    module.PuzzleId = captured.Id;   // 稳定 ID 以装配表为准，避免 Prefab 里手填不一致
                    module.OnSolved.AddListener(() => OnContentSolved(captured));
                }
                if (captured.Panel is ItemExamine examine)
                {
                    examine.OnFirstRead.AddListener(() => OnContentRead(captured));
                    examine.PageFirstShown += pageIndex => OnPageShown(captured, pageIndex);
                    examine.ReadToLastPage += () => OnReadComplete(captured);
                }
                captured.Panel.OnUse.AddListener(() => UseContent(captured));
                captured.Panel.OnClosed.AddListener(() => OnContentClosed(captured));
            }
        }

        /// <summary>把会话状态推回内容站：完成态、已完成才出现的物件、读到线索后才揭示的目标。</summary>
        void ApplyContentState()
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return;
            if (Inventory != null)
            {
                foreach (var station in Content)
                    if (station != null && state.IsSolved(station.Id) && !string.IsNullOrEmpty(station.RewardId))
                        state.AddItem(station.RewardId);
                var documents = Catalog();
                foreach (var document in documents)
                    if (state.Read.Contains(document.Id))
                    {
                        // 旧档迁移（BV-M03）：登记过已读就视为读完，不强制回退重读。
                        state.AddEvent("read.done." + document.Id);
                        foreach (var clue in document.RevealClueIds) state.AddClue(clue);
                    }
                foreach (var station in Content)
                    if (station?.Panel is ItemExamine examine && examine.Data != null && state.Read.Contains(examine.Data.Id))
                        state.AddClue(station.ClueId);
                var owned = new List<string>(state.OwnedDocuments);
                foreach (var id in state.Read) if (!owned.Contains(id)) owned.Add(id);
                Inventory.Import(ToArray(state.Items), ToArray(state.Clues));
                Inventory.ImportDocuments(owned.ToArray(), documents);
            }
            foreach (var station in Content)
            {
                if (station == null) continue;
                bool solved = !string.IsNullOrEmpty(station.Id) && state.IsSolved(station.Id);
                if (station.Grid != null)
                {
                    station.Grid.RestoreSolved(solved);
                    if (station.HideGridOnSolved) station.Grid.gameObject.SetActive(!solved);
                }
                if (station.Comic != null)
                {
                    station.Comic.View = Player.View;
                    station.Comic.RestoreFinished(solved);
                    continue;
                }
                if (station.Columns != null)
                {
                    station.Columns.RestoreSolved(solved);
                    continue;
                }
                if (station.Panel == null) continue;
                if (station.Panel is PuzzleModule module) module.RestoreSolved(solved);
                if (station.Panel is ItemExamine examine && examine.Data != null)
                    examine.RestoreRead(state.Read.Contains(examine.Data.Id));
                if (station.EnableOnSolved != null) station.EnableOnSolved.SetActive(solved);
                // 教堂钥匙盒的目标只在日记里。旧场景序列化遗留的 RevealIfClue 也不得把轮廓显示到盒子上。
                if (station.Panel is BoxProjectionPuzzle revealedBox)
                {
                    if (station.Id == "box.church_key") revealedBox.RevealTarget(false);
                    else if (!string.IsNullOrEmpty(station.RevealIfClue) && state.HasClue(station.RevealIfClue))
                        revealedBox.RevealTarget(true);
                }
            }
            if (Landmark != null)
            {
                bool restored = state.IsSolved("comic.ending") && state.IsSolved(ClockId);
                Landmark.SetDialTime(restored ? 8 : 3, 0);
                Landmark.SetRunning(restored);
            }
        }

        static string[] ToArray(List<string> list) => list == null ? Array.Empty<string>() : list.ToArray();

        /// <summary>已读资料按 ID 恢复时用的目录：内容数据都在 Resources/Puzzles 下。</summary>
        static ItemDocumentData[] Catalog() => Resources.LoadAll<ItemDocumentData>("Puzzles");

        public void UseContent(ContentStation station) => UseContent(station, true);

        void UseContent(ContentStation station, bool allowIntro)
        {
            if (station == null) return;
            var owner = string.IsNullOrEmpty(station.Id) ? "content" : station.Id;
            if (station.Grid != null)
            {
                var grid = station.Grid;
                if (!grid.IsOpen)
                {
                    // 面板缩放差别大（门锁 0.46、墙上大板 1.0）：按实际尺寸取景，别让玩家在屏幕上找 3cm 的节点。
                    if (grid.FramePose(ClockFov, .58f, out var position, out var rotation))
                        EnterLayer(owner, grid, grid.Close, () => grid.Open(Player.View), null, ClockFov, position, rotation);
                    else
                        EnterLayer(owner, grid, grid.Close, () => grid.Open(Player.View), grid.ViewAnchor, ClockFov);
                }
                return;
            }
            if (station.Comic != null)
            {
                if (!station.Comic.IsOpen)
                    EnterLayer(owner, station.Comic, () => station.Comic.Close(),
                        () => station.Comic.Open(Player.View), station.ViewAnchor, station.Fov);
                return;
            }
            if (station.Panel == null || station.Panel.IsOpen) return;
            if (allowIntro && NeedsChurchKeyIntro(station))
            {
                if (Story != null && !Story.Allow(station.Id)) { Game?.Notify(Story.LockedMessage(station.Id)); return; }
                if (churchKeyIntro == null) churchKeyIntro = StartCoroutine(ChurchKeyIntroThenOpen(station));
                return;
            }
            if (owner == "doc.diary" && station.Panel is ItemExamine diary)
            {
                var book = diary.transform;
                var target = book.TransformPoint(0f, .029f, 0f);
                var eye = target + book.up * .39f - book.forward * .055f;
                EnterLayer(owner, diary, diary.Close, () => diary.OpenCover(Player.View), null,
                    40f, eye, Quaternion.LookRotation(target - eye, book.forward));
                return;
            }
            EnterLayer(owner, station.Panel, () => station.Panel.Close(),
                () => station.Panel.Open(Player.View), station.ViewAnchor, station.Fov);
        }

        // 教堂钥匙盒的首次独白由实际按 E 使用盒子触发；阶段开场不再自动播放。
        Coroutine churchKeyIntro;

        bool NeedsChurchKeyIntro(ContentStation station)
        {
            if (Story == null || AlphaObserverMode.Active || station == null || station.Id != "box.church_key") return false;
            var state = AlphaPuzzleRuntime.Current;
            return state != null && !state.IsSolved(station.Id) && !state.HasEvent(AlphaStoryDirector.IntroKey(station.Id));
        }

        System.Collections.IEnumerator ChurchKeyIntroThenOpen(ContentStation station)
        {
            string key = AlphaStoryDirector.IntroKey(station.Id);
            var state = AlphaPuzzleRuntime.Current;
            var script = Resources.Load<AlphaDialogueScript>("AlphaStory/D_church.key.intro");
            if (state == null || Story == null || script == null)
            {
                if (script == null) Debug.LogError("[AlphaMainline] 缺少教堂钥匙盒首次独白 AlphaStory/D_church.key.intro");
                churchKeyIntro = null;
                UseContent(station, false);
                yield break;
            }
            state.BeginCheckpoint(key);
            Save();
            Story.Dialogue.Hud.SetCardTitle(Story.Stage != null ? Story.Stage.Title : "教堂钥匙盒");
            bool[] played = { false };
            yield return Story.Play(script, played);
            // 自然读完才继续打开盒子；Esc 只退出独白，保留 Pending，重试可再播。
            bool natural = played[0] && Story.Dialogue.LastCloseWasNatural;
            churchKeyIntro = null;
            if (!natural || state != AlphaPuzzleRuntime.Current || !isActiveAndEnabled) yield break;
            state.CompleteCheckpoint(key);
            Save();
            UseContent(station, false);
        }

        void RecordNewspaperCopy(AlphaPuzzleState state)
        {
            var document = Resources.Load<ItemDocumentData>("Puzzles/Doc_Newspaper");
            if (document == null)
            {
                Debug.LogError("[AlphaMainline] 缺少报纸副本资料 Puzzles/Doc_Newspaper。");
                return;
            }
            // 数独完成拿到的是「副本」，还没翻开；先记拥有，不记已读。
            state.AddOwnedDocument(document.Id);
            Inventory?.Record(document);
        }

        void OnContentClosed(ContentStation station)
        {
            if (Input == null || station == null) return;
            var owner = string.IsNullOrEmpty(station.Id) ? "content" : station.Id;
            if (Input.TopOwner == owner) Input.Pop();
            if (station.HideGridOnSolved && station.Grid != null && station.Grid.Solved)
                station.Grid.gameObject.SetActive(false);
            if (Story != null && !Input.InOverlay && !Input.Popping) Story.RequestImmediateAdvance();
        }

        /// <summary>谜题首次完成：记账、发奖励、清门、显示后续物件，然后一次落盘。</summary>
        void OnContentSolved(ContentStation station)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null || station == null) return;
            bool first = !string.IsNullOrEmpty(station.Id) && state.MarkSolved(station.Id);
            // 报纸原本在伊万对话里赠送，但桌上的实体还在，看起来像把同一张纸收走了。
            // 改成数独完成时收进一份「报纸副本」：只记一次，旧档里已有的 doc.newspaper 不重发。
            if (first && station.Id == "sudoku.tavern") RecordNewspaperCopy(state);
            if (!string.IsNullOrEmpty(station.RewardId))
            {
                state.AddItem(station.RewardId);
                Inventory?.Grant(station.RewardId);
            }
            if (station.EnableOnSolved != null) station.EnableOnSolved.SetActive(true);
            if (station.DoorToUnlock != null)
            {
                Game?.Notify("门锁开了。");
            }
            if (first && station.Id == "comic.ending") RestoreClockAfterEnding(state);
            if (first) ApplyStage(station.Id);
            if (first) Save();
        }

        /// <summary>读物首次翻开：记线索（背包 + 会话），并按线索揭示关联谜题。按页登记的线索不在这里发，等那一页展示。</summary>
        void OnContentRead(ContentStation station)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null || station == null) return;
            if (station.Panel is ItemExamine examine && examine.Data != null)
            {
                Inventory?.Record(examine.Data);
                state.AddRead(examine.Data.Id);
                state.AddOwnedDocument(examine.Data.Id);
                foreach (var clue in examine.Data.RevealClueIds)
                    if (!examine.Data.ClaimsPageClue(clue)) RememberClue(state, clue);
            }
            RememberClue(state, station.ClueId);
            foreach (var other in Content)
            {
                if (other == null || other.Id == "box.church_key" || string.IsNullOrEmpty(other.RevealIfClue) || !state.HasClue(other.RevealIfClue)) continue;
                if (other.Panel is BoxProjectionPuzzle box) box.RevealTarget(true);
            }
            Save();
        }

        /// <summary>某页首次有效展示：记这一页的线索并刷新关联揭示（BV-M03 知识随页揭示）。</summary>
        void OnPageShown(ContentStation station, int pageIndex)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null || !(station?.Panel is ItemExamine examine) || examine.Data == null) return;
            RevealPageClues(state, examine.Data, pageIndex);
        }

        /// <summary>读到最后一页：登记正式阅读完成（anthony.diary 阶段的完成依据，BV-M03）。</summary>
        void OnReadComplete(ContentStation station)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null || !(station?.Panel is ItemExamine examine) || examine.Data == null) return;
            MarkReadComplete(state, examine.Data);
        }

        void RevealPageClues(AlphaPuzzleState state, ItemDocumentData data, int pageIndex)
        {
            foreach (var clue in data.CluesAt(pageIndex)) RememberClue(state, clue.Trim());
            foreach (var other in Content)
            {
                if (other == null || other.Id == "box.church_key" || string.IsNullOrEmpty(other.RevealIfClue) || !state.HasClue(other.RevealIfClue)) continue;
                if (other.Panel is BoxProjectionPuzzle box) box.RevealTarget(true);
            }
            Save();
        }

        void MarkReadComplete(AlphaPuzzleState state, ItemDocumentData data)
        {
            if (state.AddEvent("read.done." + data.Id)) Save();
        }

        /// <summary>背包里读到指定页/读完最后一页，与现场阅读推进同一进度（BV-M03）。</summary>
        void HookBagReading()
        {
            if (Bag == null) return;
            Bag.BagPageFirstShown += (data, pageIndex) =>
            {
                var state = AlphaPuzzleRuntime.Current;
                if (state != null && data != null)
                {
                    // 背包里翻开第一页也算「翻开过」，与现场 ItemExamine 的 OnFirstRead 对齐。
                    state.AddRead(data.Id);
                    state.AddOwnedDocument(data.Id);
                    RevealPageClues(state, data, pageIndex);
                }
            };
            Bag.BagReadToLastPage += data =>
            {
                var state = AlphaPuzzleRuntime.Current;
                if (state != null && data != null)
                {
                    state.AddRead(data.Id);
                    state.AddOwnedDocument(data.Id);
                    MarkReadComplete(state, data);
                }
            };
        }

        void RememberClue(AlphaPuzzleState state, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            state.AddClue(id);
            Inventory?.RememberClue(id);
        }

        // ── 背包（B）：唯一输入所有者决定开合，下层面板暂停读键 ────────────────

        FocusPanel bagBelow;

        void Update()
        {
            if (pianoAudioIsolated && Time.unscaledTime >= nextPianoAudioSweep)
            {
                nextPianoAudioSweep = Time.unscaledTime + .5f;
                SuppressOtherAudioForPiano();
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!AlphaInputCoordinator.InputConsumedThisFrame)
            {
                // 两级帮助：H 开提示 → 再按 H 进跳过确认 → Y 确认。Esc 由输入协调器关掉这一层。
                if (keyboard.hKey.wasPressedThisFrame) OnHelpKey();
                else if (HelpLevel >= 2 && keyboard.yKey.wasPressedThisFrame) SkipCurrentStep();
            }
            if (Bag == null) return;
            if (AlphaInputCoordinator.InputConsumedThisFrame || !keyboard.bKey.wasPressedThisFrame) return;
            ToggleBag();
        }

        void OnHelpKey()
        {
            if (HelpLevel == 0)
            {
                if (Game.Mode != GameplayMode.Explore) return;
                OpenHelp();
            }
            else if (HelpLevel == 1) EscalateHelp();
            else SkipCurrentStep();
        }

        /// <summary>第一级帮助：压一层只读提示，Esc 或 H 收起；不暂停、不改存档。</summary>
        public void OpenHelp()
        {
            if (HelpLevel != 0 || Input == null || Game.Mode != GameplayMode.Explore) return;
            if (!Input.Push("help", GameplayMode.Inspect, CloseHelp, this)) return;
            HelpLevel = 1;
        }

        /// <summary>第二级帮助：把提示升级成「跳过这一步」的确认。</summary>
        public void EscalateHelp()
        {
            if (HelpLevel != 1) return;
            if (!CanSkipCurrentStep) return;
            HelpLevel = 2;
        }

        public void CloseHelp()
        {
            HelpLevel = 0;
            if (Input != null && Input.TopOwner == "help") Input.Pop();
        }

        public void ToggleBag()
        {
            if (Bag == null || Player == null) return;
            if (Bag.IsOpen)
            {
                if (Input != null && Input.TopOwner == "bag") Input.Pop();
                else CloseBag();
                return;
            }
            // 已经叠在别的全屏界面（对话等）上时不抢 B。
            if (Game.Mode != GameplayMode.Explore && !Input.InOverlay) return;
            if (PianoRoundActive) return;
            Bag.CloseRequested = ToggleBag;
            if (!Bag.Open(Player.View)) return;
            bagBelow = TopContentPanel();
            if (bagBelow != null) bagBelow.InputSuspended = true;
            Input?.Push("bag", GameplayMode.Inspect, CloseBag, Bag);
        }

        public bool PianoRoundActive => Input && Input.TopOwner == "piano" &&
            PianoPractice && PianoPractice.BassChallenge && PianoPractice.BassChallenge.IsRunning;

        void CloseBag()
        {
            if (Bag != null && Bag.IsOpen) Bag.Close();
            if (bagBelow != null) { bagBelow.InputSuspended = false; bagBelow = null; }
        }

        FocusPanel TopContentPanel()
        {
            if (Input == null) return null;
            foreach (var station in Content)
                if (station != null && !string.IsNullOrEmpty(station.Id) && station.Id == Input.TopOwner) return station.Panel;
            return null;
        }

        void OnDestroy()
        {
            RestorePianoAudio();
            // 场景卸载不结束会话：会话只在显式 ReturnToTitle 时结束。
            if (Phone != null)
            {
                Phone.OnUse.RemoveListener(UsePhone);
                Phone.OnExited.RemoveListener(OnPhoneExited);
                Phone.OnConnected.RemoveListener(OnPhoneConnected);
                Phone.CanConnect = null;
            }
            if (ClockPanel != null)
            {
                ClockPanel.OnUse.RemoveListener(UseClock);
                ClockPanel.OnClosed.RemoveListener(OnClockClosed);
                ClockPanel.OnSolved.RemoveListener(OnClockSolved);
            }
            if (PianoUse != null) PianoUse.OnUse.RemoveListener(UsePiano);
            if (PianoPractice != null && PianoPractice.BassChallenge != null)
                PianoPractice.BassChallenge.OnCompleted.RemoveListener(OnPianoCompleted);
            if (TavernDoor != null)
            {
                TavernDoor.OnLockedChanged.RemoveListener(OnDoorChanged);
                TavernDoor.OnOpenChanged.RemoveListener(OnDoorChanged);
            }
        }

        /// <summary>标题「开始」置位：下一次进图不读旧进度，直接开新局。「继续」不置位。</summary>
        public static bool StartNewGameRequested;

        static AlphaPuzzleState requestedLoad;

        // 手动读档和备份恢复在目标场景完成还原后才提交到自动档。
        internal static void RequestLoad(AlphaPuzzleState state)
        {
            if (state == null || !state.Validate()) throw new ArgumentException("无法读取无效进度", nameof(state));
            requestedLoad = state;
            StartNewGameRequested = false;
            AlphaObserverMode.RequestedFromTitle = false;
            ImmersiveExperience.PendingTitleLoad = false;
        }

        bool OpenSession(out bool commitOnStart)
        {
            commitOnStart = StartNewGameRequested || requestedLoad != null;
            if (commitOnStart)
            {
                AlphaPuzzleRuntime.ReplaceState(StartNewGameRequested ? new AlphaPuzzleState() : requestedLoad);
                StartNewGameRequested = false;
                requestedLoad = null;
            }
            else if (AlphaPuzzleRuntime.Current == null)
            {
                var loaded = AlphaProgressFile.Load(out var status);
                if (loaded != null) AlphaPuzzleRuntime.ReplaceState(loaded);
                else if (status != AlphaProgressStatus.Missing)
                {
                    AbortLoad("自动存档无法读取，原文件已保留。");
                    return false;
                }
            }
            AlphaPuzzleRuntime.BeginSession(this);
            return true;
        }

        void AbortLoad(string reason)
        {
            Debug.LogError("[AlphaMainline] " + reason);
            AlphaObserverMode.RequestedFromTitle = false;
            AlphaObserverMode.TryConsumeReturn(out _, out _);
            AlphaPuzzleRuntime.EndSession(this);
            SimpleTitleUI.LoadError = reason;
            Game.SetMode(GameplayMode.Pause);
            enabled = false;
            TryLoadScene(TitleScene);
        }

        void Configure(AlphaPuzzleBridge bridge, string id, bool door)
        {
            if (bridge == null) return;
            bridge.PuzzleId = id;
            bridge.IsDoor = door;
        }

        // ── 近景进入/退出 ─────────────────────────────────────────────

        public void UsePhone()
        {
            if (Phone == null) return;
            Phone.ReducedMotion = AlphaPlayerSettings.HeadBob <= 0;
            EnterLayer("phone", Phone, ClosePhone, () => Phone.Enter(Player.View), null, 0);
        }

        public void UseClock()
        {
            if (ClockPanel == null) return;
            if (EnterLayer("clock", ClockPanel, CloseClock, () => ClockPanel.Open(Player.View), ClockPanel.ViewAnchor, ClockFov))
                Landmark?.SetHatchOpen(true);
        }

        public void UsePiano()
        {
            if (PianoPractice == null || PianoPractice.BassChallenge == null) return;
            if (!TryPianoView(out var position, out var rotation)) return;
            if (EnterLayer("piano", PianoPractice, ClosePiano, () =>
                {
                    PianoPractice.StoryPracticeOnly = !CanRecordPiano();
                    return PianoPractice.StartBass();
                }, null, PianoFov, position, rotation))
                SuppressOtherAudioForPiano();
        }

        /// <summary>
        /// 进入一层近景：先占住叠层（保存相机/模式/光标），再打开模块；打开失败就把这一层退掉，
        /// 不留下「相机已移动、输入未接管」的半开状态。
        /// </summary>
        bool EnterLayer(string owner, object ownerObject, Action close, Func<bool> open, Transform anchor, float fov,
            Vector3? position = null, Quaternion? rotation = null)
        {
            if (Input == null) return false;
            // 三日主线：谜题轮到它所在的阶段才开放；还没轮到就说一句为什么，不进近景。
            if (Story != null && !Story.Allow(owner)) { Game?.Notify(Story.LockedMessage(owner)); return false; }
            if (!Input.Push(owner, GameplayMode.Inspect, close, ownerObject)) return false;
            try
            {
                if (!open()) { Input.Pop(); return false; }
                // 阅读页、HUD 类面板只借用输入所有权，不挪相机（没有取景锚点）。
                if (anchor == null && position == null) return true;
                Input.GlideViewTo(position ?? anchor.position, rotation ?? anchor.rotation, fov);
                return true;
            }
            catch (Exception error)
            {
                // 打开或摆机位失败时只回收这一层，并把错误留在日志里；不启动一个半开的近景。
                Debug.LogError("[AlphaMainline] 进入 " + owner + " 近景失败：" + error);
                if (Input.TopOwner == owner) Input.Pop();
                return false;
            }
        }

        /// <summary>
        /// 钢琴 Prefab 没有取景锚点：用琴键相对琴身中心的方向判断演奏者站的一侧，
        /// 相机放在键面前上方并看向键面，不依赖 Prefab 的朝向。
        /// </summary>
        bool TryPianoView(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            var piano = PianoPractice != null ? PianoPractice.Piano : null;
            if (piano == null) return false;
            // 用真实 88 键的两端求键盘中心与宽度，不再以 MIDI 48 和琴身原点猜方向。
            Vector3 low = piano.Key(UprightPiano.FirstNote).position;
            Vector3 high = piano.Key(UprightPiano.FirstNote + UprightPiano.KeyCount - 1).position;
            Vector3 center = (low + high) * .5f;
            // 琴凳永远在演奏者一侧；比“琴心→键盘中心”的几厘米偏移可靠。D 布局里琴贴北墙，
            // 若沿用偏移会把相机放到墙外，画面全黑（实测）。
            var bench = piano.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == "Bench");
            Vector3 front = bench != null
                ? Vector3.ProjectOnPlane(bench.position - piano.transform.position, Vector3.up)
                : Vector3.ProjectOnPlane(center - piano.transform.position, Vector3.up);
            if (front.sqrMagnitude < .0001f) front = Vector3.ProjectOnPlane(piano.transform.forward, Vector3.up);
            front.Normalize();
            var open = front;
            if (Physics.Raycast(center, front, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                open = -front;

            var view = Player.View;
            float tanV = Mathf.Tan(PianoFov * Mathf.Deg2Rad * .5f);
            float tanH = tanV * Mathf.Max(.2f, view.aspect);
            foreach (float distance in new[] { 1.7f, 1.5f, 1.9f, 1.35f })
                foreach (float height in new[] { 1.15f, 1.0f, 1.3f })
                {
                    Vector3 candidate = center + open * distance + Vector3.up * height;
                    if (Physics.CheckSphere(candidate, .075f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;
                    Quaternion look = Quaternion.LookRotation(center + Vector3.up * .04f - candidate, Vector3.up);
                    if (!KeysFit(piano, candidate, look, tanH, tanV, view.nearClipPlane)) continue;
                    if (Blocked(piano, candidate)) continue;
                    position = candidate;
                    rotation = look;
                    return true;
                }
            return false;
        }

        /// <summary>从候选机位到低/中/高三只键的视线不能被墙或琴体挡住；键代理自身不算。</summary>
        static bool Blocked(UprightPiano piano, Vector3 position)
        {
            foreach (int midi in new[] { UprightPiano.FirstNote, 48, UprightPiano.FirstNote + UprightPiano.KeyCount - 1 })
            {
                var key = piano.Key(midi);
                var delta = key.position - position;
                if (!Physics.Raycast(position, delta.normalized, out var hit, delta.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                // 琴体/琴键自己的碰撞体不算遮挡；墙、椅子、吧台等才算。
                if (hit.collider.transform.IsChildOf(piano.transform)) continue;
                if (!piano.IsKeyCollider(hit.collider)) return true;
            }
            return false;
        }

        /// <summary>88 个键（含两端）是否都落在安全取景内；用于候选机位，不需要真的移动相机。</summary>
        static bool KeysFit(UprightPiano piano, Vector3 position, Quaternion rotation, float tanH, float tanV, float near)
        {
            var inverse = Quaternion.Inverse(rotation);
            for (int midi = UprightPiano.FirstNote; midi < UprightPiano.FirstNote + UprightPiano.KeyCount; midi++)
            {
                Vector3 local = inverse * (piano.Key(midi).position - position);
                if (local.z < near + .08f) return false;
                if (Mathf.Abs(local.x) > local.z * tanH * .90f) return false;
                if (Mathf.Abs(local.y) > local.z * tanV * .88f) return false;
            }
            return true;
        }

        void ClosePhone() { if (Phone != null && Phone.Active) Phone.Leave(); }
        void CloseClock()
        {
            if (ClockPanel != null && ClockPanel.IsOpen) ClockPanel.Close();
            Landmark?.SetHatchOpen(false);
        }
        void ClosePiano()
        {
            if (PianoPractice != null) PianoPractice.EndBass();
            RestorePianoAudio();
        }

        // 正式主线走 UsePiano→EnterLayer，不是旧样板 TavernPianoStation：静音必须接在这里才真正生效。
        void SuppressOtherAudioForPiano()
        {
            var piano = PianoPractice != null ? PianoPractice.Piano : null;
            if (piano == null) return;
            pianoAudioIsolated = true;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source == null || source.mute || source.transform.IsChildOf(piano.transform)) continue;
                if (PianoPractice.BassChallenge != null && PianoPractice.BassChallenge.OwnsAudio(source)) continue;
                pianoSilenced.Add(new SavedAudio { Source = source, Muted = source.mute });
                source.mute = true;
            }
        }

        void RestorePianoAudio()
        {
            foreach (var saved in pianoSilenced)
                if (saved.Source != null) saved.Source.mute = saved.Muted;
            pianoSilenced.Clear();
            pianoAudioIsolated = false;
            nextPianoAudioSweep = 0f;
        }

        /// <summary>模块自己关掉近景（如对象被禁用）时把对应的一层退掉，让相机和模式恢复。</summary>
        void OnPhoneExited() { if (Input != null && Input.TopOwner == "phone") Input.Pop(); }
        void OnClockClosed()
        {
            if (Input != null && Input.TopOwner == "clock") Input.Pop();
            // 修好钟的面板自动合上后就接片尾，不再闪回一帧街景。
            if (Story != null && Input != null && !Input.InOverlay && !Input.Popping) Story.RequestImmediateAdvance();
        }

        // ── 完成、阶段与保存 ───────────────────────────────────────────

        void OnPhoneConnected()
        {
            Complete(PhoneBridge);
            Phone.RequestExit();
        }
        void OnClockSolved()
        {
            if (ClockBridge == null || !ClockBridge.TryMarkCompleted()) return;
            // 完成、开门、恢复钟面属于同一笔进度：中途的门事件不单独落盘，最后统一提交一次（Q04）。
            ApplyStage(ClockId);
            RestoreClockAfterEnding(AlphaPuzzleRuntime.Current);
            Save();
        }
        bool CanRecordPiano() => Story == null || !Story.Running ||
            AlphaStoryRules.StationOpen(Story.Story, Story.Index, PianoId);

        void OnPianoCompleted()
        {
            var round = PianoPractice.BassChallenge;
            if (!CanRecordPiano() || PianoPractice.StoryPracticeOnly ||
                round.State != PianoBassChallenge.Attempt.Complete || round.Bass.Length != 5 || round.Matched != 5) return;
            for (int i = 0; i < 5; i++)
                if (!round.HitAt(i)) return;
            Complete(PianoBridge);
            if (Input && Input.TopOwner == "piano") Input.Pop();
        }

        void RestoreClockAfterEnding(AlphaPuzzleState state)
        {
            if (Landmark == null || !state.IsSolved(ClockId) || !state.IsSolved("comic.ending")) return;
            Landmark.SetDialTime(8, 0);
            Landmark.SetRunning(true);
            // 12-19 用户：最后修好钟到结尾动画之间那个突然的「闪现」钟声仍在。恢复钟运行但不在这时自动敲三响；
            // 读档/回标题时也不再补一次自动报时，玩家若要报时可以看钟楼（StrikeThree 仍可显式调用）。
        }

        /// <summary>
        /// 第一级帮助的正文：按当前位置给上下文（站在酒馆门口说酒馆，否则说当前这一步）。
        /// 步骤表由 <see cref="BuildSteps"/> 建，HUD 底部一行和帮助面板读的是同一份。
        /// </summary>
        public string ExplorationHint()
        {
            if (AlphaObserverMode.Active)
            {
                // 自由漫游跟主线同一套流程，只是不写档：目标行也跟随当前主线步骤，别让玩家瞎逛。
                var guide = CurrentStep?.Hint?.Invoke();
                return string.IsNullOrEmpty(guide) ? "Esc 地点菜单" : guide + "　Esc 地点菜单";
            }
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return "";
            // 三日主线有自己的目标行；酒馆门口那句上下文提示只在自由探索里用。
            var tavern = Story != null && Story.Running ? null : TavernContextHint(state);
            if (!string.IsNullOrEmpty(tavern)) return tavern;
            var step = CurrentStep;
            return step?.Hint != null ? step.Hint() : "巨钟恢复了运转。";
        }

        /// <summary>站在酒馆门口时优先说这扇门（原来写在 ExplorationHint 里的上下文分支，原样保留）。</summary>
        string TavernContextHint(AlphaPuzzleState state)
        {
            if (TavernDoor == null || Player == null || !TavernDoor.Locked) return null;
            if (state.IsSolved("grid.tavern")) return null;
            var position = Player.transform.position;
            // 只按到实际门的平面距离判断，不再拿世界 -Z 和固定 4.6 m 偏移硬套；
            // 酒馆入口重排后方向变了，提示仍要能出现（Q07）。
            var door = TavernDoor.transform.position;
            float distance = new Vector2(position.x - door.x, position.z - door.z).magnitude;
            if (position.y > -1f && distance < 8f)
                return "金匙酒馆 · 绕到雨棚背向主街的一侧，下石阶。对着楼梯尽头的门按 E 查看铜板锁。";
            if (position.y <= -1f && distance < 7f)
                return "金匙酒馆 · 瞄准双扇门按 E 检查铜板锁，任选一个起点，用一条线分开黑白格。";
            return null;
        }

        // ── 主线步骤表（两级帮助共用） ────────────────────────────────

        static bool Solved(string id) =>
            AlphaPuzzleRuntime.Current != null && AlphaPuzzleRuntime.Current.IsSolved(id);

        static bool HasRead(string id) =>
            AlphaPuzzleRuntime.Current != null && AlphaPuzzleRuntime.Current.HasRead(id);

        static Transform TransformOf(ContentStation station)
        {
            if (station == null) return null;
            if (station.Grid != null) return station.Grid.transform;
            if (station.Comic != null) return station.Comic.transform;
            if (station.Columns != null) return station.Columns.transform;
            if (station.Panel != null) return station.Panel.transform;
            return station.ViewAnchor;
        }

        /// <summary>
        /// 按策划顺序列出还没做完的事。每一步都带三样东西：正文提示、世界目标（算方位距离）、跳过动作。
        /// 顺序变了就改这里——HUD 的目标行、帮助面板、跳过都跟着走，不再各写一套。
        /// </summary>
        void BuildSteps()
        {
            steps.Clear();

            AlphaStep Station(string id, string title, string hint) => new AlphaStep
            {
                Id = id,
                Title = title,
                Hint = () => hint,
                Target = () => StationTarget(id),
                Done = () => Solved(id),
                Skip = () => SkipStation(id),
            };

            steps.Add(new AlphaStep
            {
                Id = PhoneId,
                Title = "巨钟停摆",
                Hint = () => "给镇中心打电话，报告巨钟停摆。",
                Target = () => Phone != null ? Phone.transform.position : (Vector3?)null,
                Done = () => Solved(PhoneId),
                Skip = () => SkipBridge(PhoneId),
            });
            steps.Add(Station("grid.anthony", "安东尼家的连线门锁",
                "出门右转沿主街走。经过酒馆雨棚后，街道同一侧的亮灯住宅是安东尼家。"));
            steps.Add(Station("box.anthony", "书桌上的积木盒",
                "安东尼家 · 检查卧室书桌上的积木盒。"));
            steps.Add(new AlphaStep
            {
                Id = "doc.diary",
                Title = "盒里的日记",
                Hint = () => "安东尼家 · 翻开盒子里那本日记，读到最后一页。",
                Target = () => StationTarget("doc.diary"),
                Done = () => HasRead("doc.diary") && AlphaPuzzleRuntime.Current.HasEvent("read.done.doc.diary"),
                Skip = () => SkipStation("doc.diary"),
            });
            steps.Add(Station("grid.tavern", "金匙酒馆的门",
                "沿主街往回走，从金匙酒馆雨棚下的楼梯进门。"));
            steps.Add(Station("sudoku.tavern", "报纸上的数独",
                "酒馆 · 查看吧台转角的报纸，试着把数独填完。"));
            steps.Add(new AlphaStep
            {
                Id = PianoId,
                Title = "钢琴缺的低音",
                Hint = () => "酒馆 · 走到吧台旁的钢琴前，为它补上缺的那几个低音。",
                Target = () => PianoPractice != null ? PianoPractice.transform.position : (Vector3?)null,
                Done = () => Solved(PianoId),
                Skip = null,
            });
            steps.Add(Station("lock.job", "教堂",
                "去教堂找主教。"));
            steps.Add(Station("pillar.church", "中殿的石柱",
                "教堂 · 查看中殿的石柱与铭文，按铭文给的次序调整。"));
            steps.Add(Station("box.church_key", "圣坛后的木盒",
                "教堂 · 过圣坛屏以后，用日记里的线索解开木盒。"));
            steps.Add(Station("comic.ending", "圣坛后的内室",
                "教堂 · 用木盒里的黄铜钥匙打开圣坛后方的门，查看内室。"));
            steps.Add(new AlphaStep
            {
                Id = ClockId,
                Title = "巨钟检修面板",
                Hint = () => "回到钟表广场，操作巨钟钟面右下方的检修面板。",
                Target = () => ClockPanel != null ? ClockPanel.transform.position : (Vector3?)null,
                Done = () => Solved(ClockId),
                Skip = () => SkipBridge(ClockId),
            });
            if (Story != null) Story.BuildSteps(steps);
        }

        Vector3? StationTarget(string id)
        {
            if (id == "grid.tavern" && TavernApproach)
                return TavernApproach.TransformPoint(Vector3.up * .5f);
            var station = Content.Find(s => s != null && s.Id == id);
            var transform = TransformOf(station);
            return transform != null ? transform.position : (Vector3?)null;
        }

        // ── 第二级帮助：主动跳过 ──────────────────────────────────────

        /// <summary>
        /// 跳过当前这一步：记成已完成（奖励、门、揭示与正常完成一致），同时在存档里额外标一条「跳过」。
        /// 只改状态，不替玩家播近景；调用方负责关掉帮助层。
        /// </summary>
        public bool SkipCurrentStep()
        {
            if (AlphaObserverMode.BlocksSave) return false;   // 观察者里不改剧情档
            var step = CurrentStep;
            if (step?.Skip == null) return false;
            string title = step.Title;
            if (!TryApplyProgress(false, step.Skip)) return false;
            // 跳过必须真的把这一步推到位：完成条件没满足就不报成功（BV-M06，防虚假跳过）。
            if (!step.Done())
            {
                Game?.Notify("暂时无法跳过");
                return false;
            }
            CloseHelp();
            Game?.Notify("已跳过「" + title + "」");
            return true;
        }

        void SkipBridge(string id)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null) return;
            state.MarkSolved(id);
            state.AddSkipped(id);
            if (id == ClockId)
            {
                ApplyStage(ClockId);
                RestoreClockAfterEnding(state);
            }
        }

        void SkipStation(string id)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (state == null || string.IsNullOrEmpty(id)) return;
            var station = Content.Find(s => s != null && s.Id == id);
            if (station == null) return;

            state.MarkSolved(id);
            state.AddSkipped(id);
            if (!string.IsNullOrEmpty(station.RewardId)) state.AddItem(station.RewardId);
            // 读物类（日记、圣经）跳过时也要算「读到过、读完成」，否则线索与揭示不会补上。
            if (station.Panel is ItemExamine examine && examine.Data != null)
            {
                state.AddRead(examine.Data.Id);
                state.AddOwnedDocument(examine.Data.Id);
                state.AddEvent("read.done." + examine.Data.Id);
                foreach (var clue in examine.Data.RevealClueIds) state.AddClue(clue);
            }
            if (!string.IsNullOrEmpty(station.ClueId)) state.AddClue(station.ClueId);
            ApplyStage(id);
            if (id == "comic.ending") RestoreClockAfterEnding(state);
        }

        bool Complete(AlphaPuzzleBridge bridge)
        {
            bool first = bridge != null && bridge.TryMarkCompleted();
            if (first) Save();
            return first;
        }

        /// <summary>谜题完成对门的影响只来自 StageRules；规则为空时不改任何门。
        /// 期间压住门事件的即时保存，由调用方在所有状态改完后提交一次。</summary>
        void ApplyStage(string solvedId)
        {
            applyingStage = true;
            try
            {
                foreach (var rule in StageRules)
                {
                    if (rule == null || rule.OnSolved != solvedId || rule.DoorId != DoorId || TavernDoor == null) continue;
                    if (rule.Unlock) TavernDoor.Unlock();
                    if (rule.Open && !TavernDoor.IsOpen) TavernDoor.Interact();
                }
            }
            finally { applyingStage = false; }
        }

        bool applyingStage;
        bool restoring;
        void OnDoorChanged(bool value) { if (!applyingStage && !restoring) Save(); }

        /// <summary>保存当前会话状态。存档失败只记日志，不打断游玩。
        /// 观察者（自由漫游）会话一律不写档：这一段进度是临时副本，退出即丢弃。</summary>
        public bool Save() => Save(out _);

        /// <summary>带结构化结果保存；返回标题要据此决定是否留在原会话。</summary>
        public bool Save(out AlphaProgressStatus status)
        {
            if (AlphaObserverMode.BlocksSave || loadingScene || AlphaPuzzleRuntime.Owner != this)
            {
                status = AlphaProgressStatus.IOError;
                return false;
            }
            var state = AlphaPuzzleRuntime.Current;
            if (state == null)
            {
                status = AlphaProgressStatus.ValidationError;
                return false;
            }
            SyncInventory(state);
            return AlphaProgressFile.Save(state, out status);
        }

        public bool SaveToSlot(int slot)
        {
            var state = AlphaPuzzleRuntime.Current;
            if (AlphaObserverMode.BlocksSave || loadingScene || AlphaPuzzleRuntime.Owner != this || state == null) return false;
            SyncInventory(state);
            return AlphaProgressFile.SaveSlot(slot, state);
        }

        /// <summary>背包是运行时集合，落盘前同步进会话状态：物品、线索、已读资料同一笔事务。</summary>
        internal void SyncInventory(AlphaPuzzleState state)
        {
            Story?.QueueStageExit(state);
            if (Inventory == null) return;
            state.Normalize();
            state.Items.Clear();
            state.Items.AddRange(Inventory.Export());
            state.Clues.Clear();
            state.Clues.AddRange(Inventory.ExportClues());
            state.OwnedDocuments.Clear();
            state.OwnedDocuments.AddRange(Inventory.ExportDocuments());
        }

        /// <summary>新游戏：退出所有近景、清空 α 进度并推回模块，然后保存。观察者会话里不执行。</summary>
        public void NewGame()
        {
            if (!TryApplyProgress(true, null)) return;
            if (Input) Input.Clear();
            Story?.RestartProgress();
        }

        bool TryApplyProgress(bool restart, Action change)
        {
            var previous = AlphaPuzzleRuntime.Current;
            if (restoring || loadingScene || AlphaObserverMode.BlocksSave ||
                AlphaPuzzleRuntime.Owner != this || previous == null) return false;
            SyncInventory(previous);
            var candidate = restart ? new AlphaPuzzleState() : previous.Clone();
            restoring = true;
            bool committed = false;
            try
            {
                AlphaPuzzleRuntime.ReplaceState(candidate);
                change?.Invoke();
                if (AlphaPuzzleBridge.RestoreAll().Length != 0) return false;
                if (restart)
                    foreach (var station in Content)
                        if (station?.Panel is PuzzleModule module) module.ResetPuzzle();
                ApplyContentState();
                committed = Save();
                return committed;
            }
            finally
            {
                try
                {
                    if (!committed)
                    {
                        AlphaPuzzleRuntime.ReplaceState(previous);
                        if (AlphaPuzzleBridge.RestoreAll().Length != 0)
                            AbortLoad("机关复位失败，已保留原存档。");
                        else
                        {
                            ApplyContentState();
                            Story?.RestoreWorld();
                            Game?.Notify("进度更新失败，已恢复原进度。");
                        }
                    }
                }
                finally { restoring = false; }
            }
        }

        bool loadingScene;
        internal bool LoadingScene => loadingScene;

        internal bool TryLoadScene(string scene)
        {
            if (loadingScene || !Application.CanStreamedLevelBeLoaded(scene)) return false;
            loadingScene = true;
            try
            {
                SceneManager.LoadScene(scene);
                return true;
            }
            catch (Exception error) when (error is UnityException or ArgumentException or InvalidOperationException)
            {
                loadingScene = false;
                Debug.LogException(error);
                Game?.Notify("切换场景失败，请重试。");
                return false;
            }
        }

        /// <summary>返回标题：保存、显式结束会话，再加载标题场景。这是唯一结束会话的入口。</summary>
        public void ReturnToTitle() => TryReturnToTitle();

        /// <summary>
        /// 可失败的返回标题（Q01/Q02）：
        /// - 先确认标题场景确实能加载，失败时原会话、菜单和输入都保留；
        /// - 观察者会话先丢弃临时副本、绝不调用普通 Save（否则会把临时背包同步进正式档）；
        /// - 正常会话保存失败时留在原处并提示重试，不清会话、不切场景。
        /// </summary>
        public bool TryReturnToTitle() => TryReturnToTitle(false);

        internal bool TryReturnToTitle(bool discard)
        {
            if (loadingScene) return false;
            if (!Application.CanStreamedLevelBeLoaded(TitleScene))
            {
                Debug.LogError("[AlphaMainline] 标题场景不在构建列表，无法返回：" + TitleScene);
                Game?.Notify("无法返回标题：标题场景不在构建列表。");
                return false;
            }

            if (!discard && !AlphaObserverMode.Active && !Save(out var status))
            {
                Debug.LogError("[AlphaMainline] 返回标题前保存失败：" + status);
                Game?.Notify(status == AlphaProgressStatus.ValidationError
                    ? "进度暂时无法保存，先留在游戏里；请稍后再试。"
                    : "存档写入失败（" + status + "），进度仍在当前会话中，请重试。");
                return false;
            }

            if (!TryLoadScene(TitleScene)) return false;
            AlphaObserverMode.LeaveToTitle();
            AlphaPuzzleRuntime.EndSession(this);
            return true;
        }
    }
}
