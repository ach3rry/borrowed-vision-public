using System;
using System.Collections.Generic;

namespace Group9.MVD
{
    /// <summary>
    /// 约伯知识锁的三选一规则（#78）。纯 C#，与题面文案、UI 和存档解耦。
    /// 只认 optionId，不认显示序号：题面换顺序、换语言都不影响存档。
    /// 不检查「是否先读过某本书」——#78 明确允许玩家直接知道答案。
    /// </summary>
    public sealed class KnowledgeLockRules
    {
        readonly List<string> ids = new List<string>();
        readonly List<string> labels = new List<string>();
        string correctId;

        /// <summary>玩家已选中的 optionId；未选为 null。</summary>
        public string ChosenId { get; private set; }
        public bool Solved { get; private set; }
        public int Count => ids.Count;
        public string IdAt(int index) => ids[index];

        /// <summary>选项必须至少两个、id 非空且不重复、正确答案必须在选项里——配置错误在 Awake 就炸，不留到玩到一半。</summary>
        public KnowledgeLockRules(string[] optionIds, string[] optionLabels, string answerId)
        {
            if (optionIds == null || optionLabels == null || optionIds.Length != optionLabels.Length)
                throw new ArgumentException("知识锁选项的 id 与显示文本数量必须一致。");
            if (optionIds.Length < 2) throw new ArgumentException("知识锁至少需要两个选项。");
            if (string.IsNullOrEmpty(answerId)) throw new ArgumentException("知识锁缺少正确 optionId。");
            var seen = new HashSet<string>();
            for (int i = 0; i < optionIds.Length; i++)
            {
                if (string.IsNullOrEmpty(optionIds[i])) throw new ArgumentException("知识锁第 " + i + " 个选项缺 id。");
                if (!seen.Add(optionIds[i])) throw new ArgumentException("知识锁 optionId 重复：" + optionIds[i]);
                ids.Add(optionIds[i]);
                labels.Add(optionLabels[i] ?? "");
            }
            if (!seen.Contains(answerId)) throw new ArgumentException("知识锁正确答案不在选项里：" + answerId);
            correctId = answerId;
        }

        /// <summary>显示文本（题面占位，可用于占位符；正式文案由策划给）。</summary>
        public string LabelAt(int index) => labels[index];

        /// <summary>选一个 optionId。未知 id、已解开、重复选同一项都返回 false。正确答案只解一次。</summary>
        public bool Choose(string optionId)
        {
            if (Solved || string.IsNullOrEmpty(optionId) || !ids.Contains(optionId)) return false;
            if (ChosenId == optionId) return false;
            ChosenId = optionId;
            if (optionId == correctId) Solved = true;
            return true;
        }

        public bool ChooseAt(int index)
        {
            if (index < 0 || index >= ids.Count) return false;
            return Choose(ids[index]);
        }

        /// <summary>读档恢复：只置状态，不触发「解开」事件，也不清掉已选记录。</summary>
        public void RestoreSolved(bool solved, string chosenId = null)
        {
            Solved = solved;
            ChosenId = chosenId != null && ids.Contains(chosenId) ? chosenId : (solved ? correctId : null);
        }
    }
}
