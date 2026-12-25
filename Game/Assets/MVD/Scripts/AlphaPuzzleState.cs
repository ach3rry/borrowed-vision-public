using System;
using System.Collections.Generic;

namespace Group9.MVD
{
    /// <summary>一扇可闩门的两个独立状态。锁定与开合分开保存，避免「已解锁但关门」被当成仍锁着。</summary>
    [Serializable]
    public sealed class AlphaDoorState
    {
        public string Id;
        public bool Locked = true;
        public bool Open;

        public AlphaDoorState() { }
        public AlphaDoorState(string id, bool locked, bool open) { Id = id; Locked = locked; Open = open; }
    }

    /// <summary>
    /// α0.1 新版谜题与门状态（#71/#90 复审）。只保存稳定 ID 和原始值，不引用任何具体谜题组件，
    /// 使独立模块（#85 电话/网格/钢琴、#87 酒馆门）可以各自接入而不产生编译依赖。
    /// 用 List 而非 Dictionary：Unity JsonUtility 不序列化字典。
    /// </summary>
    [Serializable]
    public sealed class AlphaPuzzleState
    {
        public List<string> Solved = new List<string>();
        public List<AlphaDoorState> Doors = new List<AlphaDoorState>();
        /// <summary>背包里的奖励物品 ID（item.church_key 等）。与 Solved 分开：谜题完成和拿到东西不是一回事。</summary>
        public List<string> Items = new List<string>();
        /// <summary>读到过的线索 ID（clue.box_projection 等）。</summary>
        public List<string> Clues = new List<string>();
        /// <summary>真正翻开过的资料 ID（doc.diary 等）；「已读」只认它，不认赠予/拾取。</summary>
        public List<string> Read = new List<string>();
        /// <summary>已经拿到、在背包里的资料 ID。对话赠予、拾取、数独奖励先写这里；翻开后才另写 Read。</summary>
        public List<string> OwnedDocuments = new List<string>();
        /// <summary>
        /// 被玩家用第二级帮助主动跳过的步骤。这些 ID 同时也在 Solved 里（主线照常推进、奖励照发），
        /// 这里只额外留痕：以后做结算或统计时能分清「解开的」和「跳过的」。
        /// </summary>
        public List<string> Skipped = new List<string>();
        /// <summary>剧情事件旗标（talk.ivan.1、seen.day1.outro 等）：对话与旁白播过、奖励发过都记在这里，只增不减。</summary>
        public List<string> Events = new List<string>();
        /// <summary>
        /// 已开始但尚未播完的持久化演出检查点（Q05）。写入时机是「演出开始前」，播完才移进 Events；
        /// 中途退出/崩溃后重启能据此补播，避免「标记已完成但演出没看」。
        /// </summary>
        public List<string> Pending = new List<string>();
        /// <summary>对话中明确确认过的选项 ID（稳定 ChoiceId）；跨对话、存读档都保留。不用于解谜判定或答案提示。</summary>
        public List<string> SelectedDialogueChoices = new List<string>();
        /// <summary>已真正读完对应回答/分支的选项 ID；取消后不写。与 Selected 分开，不能凭选择推断整段完成。</summary>
        public List<string> CompletedDialogueChoices = new List<string>();
        /// <summary>自然播完（或明确推进到完成出口）的对话完成 ID；用于人物重谈分流，不再靠最后事件推测。</summary>
        public List<string> CompletedDialogues = new List<string>();
        /// <summary>已提交的对话效果键（script/line/effect），防止重复进入节点重复发奖励或通知。</summary>
        public List<string> DialogueEffects = new List<string>();
        public TavernServiceState TavernService;
        public int Day = 1;
        public string Chapter = "";

        // 旧版 ID 仅用于读取兼容；新会话与落盘统一使用正式密码标识。
        public const string PhonePuzzleId = "phone.19810";
        const string LegacyPhonePuzzleId = "phone.1980";
        public static string CanonicalPuzzleId(string id) => id == LegacyPhonePuzzleId ? PhonePuzzleId : id;

        static void MigratePhoneId(List<string> ids)
        {
            if (ids == null || !ids.Contains(LegacyPhonePuzzleId)) return;
            if (!ids.Contains(PhonePuzzleId)) ids[ids.IndexOf(LegacyPhonePuzzleId)] = PhonePuzzleId;
            ids.RemoveAll(id => id == LegacyPhonePuzzleId);
        }

        public bool IsSolved(string id)
        {
            MigratePhoneId(Solved);
            return !string.IsNullOrEmpty(id) && Solved != null && Solved.Contains(CanonicalPuzzleId(id));
        }

        /// <summary>记录完成态；返回 true 表示首次完成，供调用方决定是否发放一次性奖励。</summary>
        public bool MarkSolved(string id)
        {
            MigratePhoneId(Solved);
            id = CanonicalPuzzleId(id);
            if (string.IsNullOrEmpty(id) || Solved.Contains(id)) return false;
            Solved.Add(id);
            return true;
        }

        public bool RevertSolved(string id)
        {
            MigratePhoneId(Solved);
            return !string.IsNullOrEmpty(id) && Solved.Remove(CanonicalPuzzleId(id));
        }

        // ── 物品／线索／已读：都是稳定 ID 列表，去重后写入 ──

        public bool HasItem(string id) => !string.IsNullOrEmpty(id) && Items != null && Items.Contains(id);
        public bool AddItem(string id) => AddUnique(Items, id);

        public bool HasClue(string id) => !string.IsNullOrEmpty(id) && Clues != null && Clues.Contains(id);
        public bool AddClue(string id) => AddUnique(Clues, id);

        public bool HasRead(string id) => !string.IsNullOrEmpty(id) && Read != null && Read.Contains(id);
        public bool AddRead(string id) => AddUnique(Read, id);
        public bool HasOwnedDocument(string id) => !string.IsNullOrEmpty(id) && OwnedDocuments != null && OwnedDocuments.Contains(id);
        public bool AddOwnedDocument(string id) => AddUnique(OwnedDocuments, id);

        /// <summary>记下「这一步是跳过的」。跳过同时要 MarkSolved，两处一起写，不要只写这里。</summary>
        public bool AddSkipped(string id)
        {
            MigratePhoneId(Skipped);
            return AddUnique(Skipped, CanonicalPuzzleId(id));
        }
        public bool WasSkipped(string id)
        {
            MigratePhoneId(Skipped);
            return !string.IsNullOrEmpty(id) && Skipped != null && Skipped.Contains(CanonicalPuzzleId(id));
        }

        // ── 对话选择记忆与完成状态：独立于 Solved/Read/Clues，不用来解谜或提示正误 ──
        public bool HasSelectedDialogueChoice(string id) => !string.IsNullOrEmpty(id) && SelectedDialogueChoices != null && SelectedDialogueChoices.Contains(id);
        public bool SelectDialogueChoice(string id) => AddUnique(SelectedDialogueChoices, id);
        public bool HasCompletedDialogueChoice(string id) => !string.IsNullOrEmpty(id) && CompletedDialogueChoices != null && CompletedDialogueChoices.Contains(id);
        public bool CompleteDialogueChoice(string id) => AddUnique(CompletedDialogueChoices, id);
        public bool HasCompletedDialogue(string id) => !string.IsNullOrEmpty(id) && CompletedDialogues != null && CompletedDialogues.Contains(id);
        public bool CompleteDialogue(string id) => AddUnique(CompletedDialogues, id);
        public bool HasDialogueEffect(string id) => !string.IsNullOrEmpty(id) && DialogueEffects != null && DialogueEffects.Contains(id);
        public bool AddDialogueEffect(string id) => AddUnique(DialogueEffects, id);

        /// <summary>记下一个剧情事件；返回 true 表示首次记录。对话赠予、旁白播过都靠它判「只发生一次」。</summary>
        public bool AddEvent(string id) => AddUnique(Events, id);

        public bool HasEvent(string id) => !string.IsNullOrEmpty(id) && Events != null && Events.Contains(id);

        /// <summary>演出开始前登记待完成检查点；重复登记无副作用。</summary>
        public bool BeginCheckpoint(string id) => AddUnique(Pending, id);

        public bool IsPending(string id) => !string.IsNullOrEmpty(id) && Pending != null && Pending.Contains(id);

        /// <summary>演出自然播完或玩家明确跳过后提交：先移出 Pending，再记 Events。重复提交无副作用。</summary>
        public bool CompleteCheckpoint(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            bool removed = Pending != null && Pending.Remove(id);
            bool added = AddEvent(id);
            return removed || added;
        }

        static bool AddUnique(List<string> list, string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (list == null) throw new InvalidOperationException("状态列表未初始化。");
            if (list.Contains(id)) return false;
            list.Add(id);
            return true;
        }

        AlphaDoorState FindDoor(string id)
        {
            if (string.IsNullOrEmpty(id) || Doors == null) return null;
            for (int i = 0; i < Doors.Count; i++)
                if (Doors[i] != null && Doors[i].Id == id) return Doors[i];
            return null;
        }

        public AlphaDoorState GetDoor(string id) => FindDoor(id);

        /// <summary>
        /// 记录门锁/开合的当前值；未登记的门按传入值创建。
        /// 「既锁着又开着」是非法状态：拒绝写入，保持原记录不变。
        /// </summary>
        public AlphaDoorState RecordDoor(string id, bool locked, bool open)
        {
            if (string.IsNullOrEmpty(id) || (locked && open)) return null;
            var door = FindDoor(id);
            if (door == null)
            {
                if (Doors == null) Doors = new List<AlphaDoorState>();
                door = new AlphaDoorState(id, locked, open);
                Doors.Add(door);
            }
            else { door.Locked = locked; door.Open = open; }
            return door;
        }

        /// <summary>读档回滚用的独立副本；只复制值，不共享列表或门对象。</summary>
        public AlphaPuzzleState Clone()
        {
            var copy = new AlphaPuzzleState { Day = Day, Chapter = Chapter, TavernService = TavernService?.Clone() };
            if (Solved != null) copy.Solved.AddRange(Solved);
            if (Items != null) copy.Items.AddRange(Items);
            if (Clues != null) copy.Clues.AddRange(Clues);
            if (Read != null) copy.Read.AddRange(Read);
            if (OwnedDocuments != null) copy.OwnedDocuments.AddRange(OwnedDocuments);
            if (Skipped != null) copy.Skipped.AddRange(Skipped);
            if (Events != null) copy.Events.AddRange(Events);
            if (Pending != null) copy.Pending.AddRange(Pending);
            if (SelectedDialogueChoices != null) copy.SelectedDialogueChoices.AddRange(SelectedDialogueChoices);
            if (CompletedDialogueChoices != null) copy.CompletedDialogueChoices.AddRange(CompletedDialogueChoices);
            if (CompletedDialogues != null) copy.CompletedDialogues.AddRange(CompletedDialogues);
            if (DialogueEffects != null) copy.DialogueEffects.AddRange(DialogueEffects);
            if (Doors != null)
                foreach (var door in Doors)
                    if (door != null) copy.Doors.Add(new AlphaDoorState(door.Id, door.Locked, door.Open));
            return copy;
        }

        /// <summary>旧档补字段：旧存档没有 Items/Clues/Read，JsonUtility 会留空引用。</summary>
        public void Normalize()
        {
            if (Solved == null) Solved = new List<string>();
            if (Doors == null) Doors = new List<AlphaDoorState>();
            if (Items == null) Items = new List<string>();
            if (Clues == null) Clues = new List<string>();
            if (Read == null) Read = new List<string>();
            if (OwnedDocuments == null) OwnedDocuments = new List<string>();
            if (Skipped == null) Skipped = new List<string>();
            if (Events == null) Events = new List<string>();
            if (Pending == null) Pending = new List<string>();
            if (SelectedDialogueChoices == null) SelectedDialogueChoices = new List<string>();
            if (CompletedDialogueChoices == null) CompletedDialogueChoices = new List<string>();
            if (CompletedDialogues == null) CompletedDialogues = new List<string>();
            if (DialogueEffects == null) DialogueEffects = new List<string>();
            // 旧档只有 Read（当年把它当“已读/拥有”一起记），读档时视作已拥有，避免丢圣经/报纸。
            if (OwnedDocuments.Count == 0 && Read.Count > 0) OwnedDocuments.AddRange(Read);
            // 已完成的演出不再待处理；兼容旧档或异常中断留下的重复键。
            if (Events != null && Pending.Count > 0) Pending.RemoveAll(Events.Contains);
            MigratePhoneId(Solved);
            MigratePhoneId(Skipped);
        }

        /// <summary>存档一致性校验：ID 非空且不重复，Day/Chapter 合法，门不得既锁着又开着。坏数据不进入运行时。</summary>
        public bool Validate()
        {
            Normalize();
            if (Day < 1 || Day > 4 || Chapter == null) return false;
            if (TavernService != null && !TavernService.Validate()) return false;
            if (Solved == null || Doors == null) return false;
            var ids = new HashSet<string>();
            foreach (var id in Solved)
            {
                if (string.IsNullOrEmpty(id) || !ids.Add(id)) return false;
            }
            if (!Unique(Items) || !Unique(Clues) || !Unique(Read) || !Unique(OwnedDocuments) || !Unique(Skipped) || !Unique(Events) ||
                !Unique(Pending) || !Unique(SelectedDialogueChoices) || !Unique(CompletedDialogueChoices) ||
                !Unique(CompletedDialogues) || !Unique(DialogueEffects)) return false;
            // 完成过的选择必须确实选中过；完成过的对话同理不能凭空出现。
            foreach (var id in CompletedDialogueChoices)
                if (!SelectedDialogueChoices.Contains(id)) return false;
            foreach (var door in Doors)
            {
                if (door == null || string.IsNullOrEmpty(door.Id) || !ids.Add(door.Id)) return false;
                if (door.Locked && door.Open) return false;
            }
            return true;
        }

        static bool Unique(List<string> list)
        {
            var seen = new HashSet<string>();
            foreach (var id in list)
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) return false;
            return true;
        }
    }

    /// <summary>
    /// 跨场景会话状态（#90 复审第 2 条）。会话所有者由 BeginSession 显式登记，
    /// 场景卸载不自动清空，避免切场景销毁原所有者后丢状态；只有显式返回标题才结束会话。
    /// 这不是第二份存档：持久化仍由存档文件负责。
    /// </summary>
    public static class AlphaPuzzleRuntime
    {
        public static AlphaPuzzleState Current { get; private set; }
        public static UnityEngine.Object Owner { get; private set; }

        /// <summary>
        /// 新游戏或接管所有权：只有当前没有会话时才创建新状态；已有会话时复用并只登记所有者。
        /// 读档走 ReplaceState，不在这里静默覆盖。
        /// </summary>
        public static AlphaPuzzleState BeginSession(UnityEngine.Object owner)
        {
            if (owner == null) return Current;
            if (Current == null) Current = new AlphaPuzzleState();
            Owner = owner;
            return Current;
        }

        /// <summary>
        /// 场景接管：复用已有状态，绝不因为新场景的 Start 传入新对象而覆盖。
        /// 没有会话时，只接纳通过校验的传入状态；坏数据或 null 都退回全新默认状态，不直接成为会话。
        /// </summary>
        public static AlphaPuzzleState AdoptSession(UnityEngine.Object owner, AlphaPuzzleState proposed)
        {
            if (owner == null) return Current;
            if (Current == null)
                Current = proposed != null && proposed.Validate() ? proposed : new AlphaPuzzleState();
            Owner = owner;
            return Current;
        }

        /// <summary>返回标题/退出游戏：显式结束会话并清空状态，避免下一局读到上一局。</summary>
        public static void EndSession(UnityEngine.Object owner)
        {
            if (owner == null || Owner != owner) return;
            Owner = null;
            Current = null;
        }

        /// <summary>读档/重开：整体替换当前会话状态。</summary>
        public static void ReplaceState(AlphaPuzzleState state)
        {
            Current = state ?? new AlphaPuzzleState();
        }

        /// <summary>测试/场景切换用的完整复位：同时清所有者与状态。</summary>
        public static void ResetSession()
        {
            Owner = null;
            Current = null;
        }
    }
}
