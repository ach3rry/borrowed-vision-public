using System;
using System.Collections.Generic;

namespace Group9.MVD
{
    /// <summary>一次按键的结果。视图层据此决定「下沉这一根 / 整排退回 / 解开」。</summary>
    public enum ColumnPress
    {
        /// <summary>空 id，不产生任何变化。</summary>
        Ignored,
        /// <summary>接上了序列的下一位，还差后面的。</summary>
        Advance,
        /// <summary>按错，整排退回原位（包括按的恰好是首柱：一律全清空，从头再来）。</summary>
        Reset,
        /// <summary>最后一位按对，机关解开。</summary>
        Solved,
        /// <summary>已经解开，再按不再变化。</summary>
        AlreadySolved
    }

    /// <summary>
    /// 石柱顺序机关的纯规则（#77）。只认柱 id，不关心场景、动画与材质，
    /// 因此可以在 EditMode 下直接验：顺序数组 + 前缀校验 + 错则整排复位。
    /// 顺序里有重复 id、空 id 或为空数组，都在构造时抛——配置错误不该在玩家按下去时才发现。
    /// </summary>
    public sealed class ColumnOrderRules
    {
        readonly string[] order;

        public ColumnOrderRules(string[] order)
        {
            if (order == null || order.Length == 0)
                throw new ArgumentException("石柱顺序不能为空");
            if (order.Length > 16)
                throw new ArgumentException("石柱顺序过长：" + order.Length);

            var seen = new HashSet<string>();
            foreach (var id in order)
            {
                if (string.IsNullOrWhiteSpace(id))
                    throw new ArgumentException("石柱顺序里有空 id");
                if (!seen.Add(id))
                    throw new ArgumentException("石柱顺序里 id 重复：" + id);
            }
            this.order = (string[])order.Clone();
        }

        public int Count => order.Length;

        /// <summary>已经按对了几根（前缀长度）。</summary>
        public int Progress { get; private set; }

        public bool Solved { get; private set; }

        /// <summary>还差的那一根；解开后为 null。</summary>
        public string NextId => Solved ? null : order[Progress];

        public string IdAt(int index) => index >= 0 && index < order.Length ? order[index] : null;

        /// <summary>按下一根柱子。</summary>
        public ColumnPress Press(string id)
        {
            if (Solved) return ColumnPress.AlreadySolved;
            if (string.IsNullOrEmpty(id)) return ColumnPress.Ignored;

            if (id == order[Progress])
            {
                Progress++;
                if (Progress < order.Length) return ColumnPress.Advance;
                Progress = order.Length;
                Solved = true;
                return ColumnPress.Solved;
            }

            // 按错：整排熄灭，从头再来。哪怕是首柱也不行——Debug BUG-007 明确要求全清空。
            Progress = 0;
            return ColumnPress.Reset;
        }

        /// <summary>读档：直接摆到目标进度，不产生按键结果。</summary>
        public void Restore(int progress, bool solved)
        {
            Progress = Math.Max(0, Math.Min(order.Length, progress));
            Solved = solved || Progress >= order.Length;
            if (Solved) Progress = order.Length;
        }

        public void ResetProgress()
        {
            Progress = 0;
            Solved = false;
        }
    }
}
