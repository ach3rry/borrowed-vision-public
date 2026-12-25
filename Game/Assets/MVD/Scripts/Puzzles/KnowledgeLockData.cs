using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 约伯知识锁的题面（#78）。三选一，允许知道答案直接答对——不把「读过某本书」设成前置条件。
    /// 题面与反馈文字属策划未定内容，字段里标了「待策划确认」，不当作定稿。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Knowledge Lock", fileName = "KnowledgeLock")]
    public sealed class KnowledgeLockData : ScriptableObject
    {
        [Tooltip("稳定 PuzzleId，如 lock.job")]
        public string PuzzleId = "lock.job";
        public string Label = "读石座上的问题";
        public string Headline = "约伯记";
        [TextArea] public string Question = "（题面待策划确认）约伯在一切被夺去之后，说了什么？";
        [Tooltip("三个选项。顺序就是玩家看到的顺序。")]
        public string[] Options = new string[3];
        [Tooltip("正确选项下标（0 起）")]
        public int Correct = 0;
        [TextArea] public string WrongFeedback = "（待策划确认）石座没有反应。";
        [TextArea] public string RightFeedback = "（待策划确认）石座松开了。";
        public string RewardId = "";

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(PuzzleId)) { error = "缺 PuzzleId。"; return false; }
            if (Options == null || Options.Length < 2) { error = "至少要有两个选项。"; return false; }
            for (int i = 0; i < Options.Length; i++)
                if (string.IsNullOrWhiteSpace(Options[i])) { error = $"第 {i} 个选项是空的。"; return false; }
            if (Correct < 0 || Correct >= Options.Length) { error = "正确选项下标越界。"; return false; }
            error = "";
            return true;
        }
    }
}
