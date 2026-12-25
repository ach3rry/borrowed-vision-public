using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 把具体谜题模块与公共状态解耦（#71/#90 09:42 复审）。模块的 UnityEvent 可直接拖到
    /// 公开的 MarkCompleted()/RecordDoor()/RecordDoorState()；恢复走 ApplyRestored*，
    /// 门用 Atom 事件一次性恢复 locked/open，不触发完成事件，因此恢复不重发奖励。
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class AlphaPuzzleBridge : MonoBehaviour
    {
        [Header("稳定 ID（空/重复会被 Validate 拒绝）")]
        public string PuzzleId;
        [Tooltip("门用：与 PuzzleId 相同，走 locked/open 原子双状态")]
        public bool IsDoor;

        [Header("模块 → 桥接：Inspector 可直接把模块事件拖到这些公开方法")]
        public UnityEvent OnCompleted = new UnityEvent();
        public UnityEvent<bool> OnDoorLockedChanged = new UnityEvent<bool>();
        public UnityEvent<bool> OnDoorOpenChanged = new UnityEvent<bool>();

        [Header("桥接 → 模块：RestoreSolved(bool) / Restore(locked,open) 接这里")]
        public UnityEvent<bool> ApplyRestoredSolved = new UnityEvent<bool>();
        public UnityEvent<bool, bool> ApplyRestoredDoorAtomic = new UnityEvent<bool, bool>();

        [Tooltip("启用时从当前会话恢复；覆盖 inactive→active 的桥接")]
        public bool ApplyRestoreOnEnable = true;

        AlphaPuzzleState State => AlphaPuzzleRuntime.Current;

        void Awake()
        {
            if (OnCompleted != null) OnCompleted.AddListener(MarkCompleted);
            if (OnDoorLockedChanged != null) OnDoorLockedChanged.AddListener(OnLockedChanged);
            if (OnDoorOpenChanged != null) OnDoorOpenChanged.AddListener(OnOpenChanged);
        }

        void OnDestroy()
        {
            if (OnCompleted != null) OnCompleted.RemoveListener(MarkCompleted);
            if (OnDoorLockedChanged != null) OnDoorLockedChanged.RemoveListener(OnLockedChanged);
            if (OnDoorOpenChanged != null) OnDoorOpenChanged.RemoveListener(OnOpenChanged);
        }

        void OnEnable()
        {
            // 每次启用都从当前会话重取：inactive→active 的桥接不能被旧 restored 标志跳过。
            if (ApplyRestoreOnEnable && State != null) Restore();
        }

        /// <summary>UnityEvent 可直接接线的公开 void 完成入口。</summary>
        public void MarkCompleted()
        {
            TryMarkCompleted();
        }

        /// <summary>需要判定是否首次完成（一次性奖励）时调用。</summary>
        public bool TryMarkCompleted()
        {
            var state = State;
            if (state == null || string.IsNullOrEmpty(PuzzleId) || IsDoor) return false;
            return state.MarkSolved(PuzzleId);
        }

        void OnLockedChanged(bool locked)
        {
            var state = State;
            if (state == null || !IsDoor || string.IsNullOrEmpty(PuzzleId)) return;
            var door = state.GetDoor(PuzzleId);
            state.RecordDoor(PuzzleId, locked, door != null && door.Open);
        }

        void OnOpenChanged(bool open)
        {
            var state = State;
            if (state == null || !IsDoor || string.IsNullOrEmpty(PuzzleId)) return;
            var door = state.GetDoor(PuzzleId);
            state.RecordDoor(PuzzleId, door != null && door.Locked, open);
        }

        /// <summary>显式记录门的原子双状态（供无事件装配点直接调用）。</summary>
        public void RecordDoor(bool locked, bool open)
        {
            if (!IsDoor || string.IsNullOrEmpty(PuzzleId)) return;
            if (State != null) State.RecordDoor(PuzzleId, locked, open);
        }

        /// <summary>UnityEvent<bool,bool> 入口，可接 TavernDoor.Restore(bool,bool)。</summary>
        public void RecordDoorState(bool locked, bool open) { RecordDoor(locked, open); }

        /// <summary>UnityEvent&lt;bool&gt; 入口：门开合变化，接门的 OnOpenChanged。</summary>
        public void RecordDoorStateOpen(bool open)
        {
            var state = State;
            if (state == null || !IsDoor || string.IsNullOrEmpty(PuzzleId)) return;
            var door = state.GetDoor(PuzzleId);
            state.RecordDoor(PuzzleId, door != null && door.Locked, open);
        }

        /// <summary>UnityEvent&lt;bool&gt; 入口：门锁变化，接门的 OnLockedChanged。</summary>
        public void RecordDoorStateLocked(bool locked)
        {
            var state = State;
            if (state == null || !IsDoor || string.IsNullOrEmpty(PuzzleId)) return;
            var door = state.GetDoor(PuzzleId);
            state.RecordDoor(PuzzleId, locked, door != null && door.Open);
        }

        /// <summary>把当前状态推回模块；由 RestoreAll 调用，不触发完成事件。</summary>
        public void Restore()
        {
            var state = State;
            if (state == null || string.IsNullOrEmpty(PuzzleId)) return;
            if (IsDoor)
            {
                var door = state.GetDoor(PuzzleId);
                bool locked = door == null || door.Locked;
                bool open = door != null && door.Open;
                if (locked && open) throw new InvalidOperationException("门 " + PuzzleId + " 状态非法：不能既锁着又开着。");
                if (ApplyRestoredDoorAtomic != null) ApplyRestoredDoorAtomic.Invoke(locked, open);
            }
            else if (ApplyRestoredSolved != null) ApplyRestoredSolved.Invoke(state.IsSolved(PuzzleId));
        }

        /// <summary>
        /// 逐桥恢复并汇总失败；返回空数组表示全部成功。调用方（LoadFrom）必须据返回值决定
        /// 是否回滚，不能把局部失败吞成读档成功（#90 复审）。
        /// </summary>
        public static string[] RestoreAll()
        {
            var errors = new List<string>();
            var bridges = Resources.FindObjectsOfTypeAll<AlphaPuzzleBridge>();
            for (int i = 0; i < bridges.Length; i++)
            {
                var bridge = bridges[i];
                if (bridge == null || !bridge.gameObject.scene.IsValid()) continue;
                try { bridge.Restore(); }
                catch (Exception error) { errors.Add("AlphaPuzzleBridge " + bridge.PuzzleId + ": " + error.Message); }
            }
            if (errors.Count > 0) Debug.LogError("α0.1 状态恢复失败：\n" + string.Join("\n", errors));
            return errors.ToArray();
        }
    }
}
