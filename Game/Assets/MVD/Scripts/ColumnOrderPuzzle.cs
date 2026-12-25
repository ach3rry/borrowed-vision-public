using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 四烛机关（Debug BUG-007）：把每根柱子的 ColumnId 按正确顺序排进 Order，
    /// 玩家点亮的顺序必须是它的前缀，按错整排熄灭。规则在 <see cref="ColumnOrderRules"/> 里，可单独测。
    /// 解开后只发一次 OnSolved，并升起圣坛屏的铁栅；内室门仍然上锁，钥匙归钥匙盒。
    /// </summary>
    public sealed class ColumnOrderPuzzle : MonoBehaviour
    {
        public string PuzzleId = "church.columns";
        [Tooltip("正确顺序的柱 id，按先后排列；重复或为空会在运行时抛")]
        public string[] Order = { "col-2", "col-4", "col-3", "col-1" };
        public ChurchColumn[] Columns = new ChurchColumn[0];
        public PrototypeGameManager Game;
        [Tooltip("圣坛屏开口的铁栅：矮柱不再挡路，由它在解开前拦住玩家。")]
        public ChurchBarrier Barrier;
        public UnityEvent OnSolved = new UnityEvent();
        public UnityEvent OnReset = new UnityEvent();

        ColumnOrderRules rules;
        public ColumnOrderRules Rules => rules ?? (rules = new ColumnOrderRules(Order));
        public bool Solved => Rules.Solved;

        void Awake()
        {
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            foreach (var column in Columns)
                if (column != null) column.Puzzle = this;
            _ = Rules; // 配置错误在进场时就暴露，而不是等玩家按下第一根
        }

        public void Press(string id)
        {
            var result = Rules.Press(id);
            switch (result)
            {
                case ColumnPress.Ignored:
                    return;

                case ColumnPress.AlreadySolved:
                    return;

                case ColumnPress.Advance:
                    SyncColumns();
                    return;

                case ColumnPress.Reset:
                    SyncColumns();
                    if (Game != null) Game.Notify("点火顺序有误");
                    OnReset.Invoke();
                    return;

                case ColumnPress.Solved:
                    SyncColumns();
                    if (Barrier != null) Barrier.OpenGate();
                    if (Game != null) Game.Notify("内室的门仍锁着。");
                    OnSolved.Invoke();
                    return;
            }
        }

        /// <summary>读档：按已保存的进度摆好柱子。</summary>
        public void RestoreProgress(int progress)
        {
            Rules.Restore(progress, false);
            SyncColumns(snap: true);
        }

        /// <summary>读档：直接置为已解开。</summary>
        public void RestoreSolved(bool solved)
        {
            Rules.Restore(solved ? Rules.Count : 0, solved);
            SyncColumns(snap: true);
            if (Barrier != null) Barrier.Restore(solved);
        }

        /// <summary>把每根柱子的按下状态对齐到当前前缀。前缀外的柱子一律抬起。</summary>
        void SyncColumns(bool snap = false)
        {
            foreach (var column in Columns)
            {
                if (column == null) continue;
                bool wanted = false;
                for (int i = 0; i < Rules.Progress; i++)
                    if (Rules.IdAt(i) == column.ColumnId) { wanted = true; break; }
                if (snap) column.SnapToPressed(wanted);
                else column.SetPressed(wanted);
            }
        }
    }
}
