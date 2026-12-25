using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 独立谜题的公共契约。与 #85 的电话/连线面板、#71 的 AlphaPuzzleBridge 一致：
    ///
    ///   PuzzleId        稳定标识（如 box.anthony / sudoku.tavern / lock.job / pillar.church），
    ///                   存档与剧情门控只用它，不用世界坐标也不用场景对象名。
    ///   Solved          只表示「这次会话里已经解开」。读档恢复走 RestoreSolved(bool)。
    ///   OnSolved        玩家亲手解开时触发一次。装配层接到 #71 桥接写存档。
    ///   RewardId/OnReward  奖励物品 ID 与发放事件。恢复路径绝不触发，避免读档重复发奖励。
    ///   RestoreSolved   只同步状态与表现，不触发 OnSolved / OnReward。
    ///   ResetPuzzle     玩家按 R 或装配层重开：回到初始布局；已解开则不撤销。
    ///
    /// 事件都是本地 UnityEvent，答案、奖励和完成态都不进公共管理器。
    /// </summary>
    public abstract class PuzzleModule : FocusPanel
    {
        [Header("谜题契约")]
        [Tooltip("稳定 PuzzleId。存档、剧情门控、桥接只认它。")]
        public string PuzzleId = "";
        [Tooltip("解开后发放的物品 ID（如 item.church_key）。留空表示不发奖励。")]
        public string RewardId = "";

        public UnityEvent OnSolved = new UnityEvent();
        public UnityEvent OnReward = new UnityEvent();

        /// <summary>本会话内已解开。读档恢复同样置位，但不会重发奖励。</summary>
        public bool Solved { get; protected set; }

        /// <summary>只在玩家亲手完成时调用；重复完成不会重复触发。</summary>
        protected void Complete()
        {
            if (Solved) return;
            Solved = true;
            OnSolved.Invoke();
            if (!string.IsNullOrEmpty(RewardId)) OnReward.Invoke();
        }

        /// <summary>读档/重开恢复：同步逻辑与表现，不触发 OnSolved / OnReward。</summary>
        public abstract void RestoreSolved(bool solved);

        /// <summary>回到初始布局。已解开时不做任何事（不撤销完成态）。</summary>
        public abstract void ResetPuzzle();
    }
}
