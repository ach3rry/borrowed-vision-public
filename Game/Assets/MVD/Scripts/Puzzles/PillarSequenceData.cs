using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 石柱顺序机关的题面（#77 的石柱部分 / #18 A）。答案按稳定的 PillarId 排列，不用世界坐标——
    /// 柱子被搬动、旋转、重建后仍然按 ID 判定。
    /// 铭文顺序与正确顺序属策划未定内容，这里只放可配置项与占位提示。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Pillar Sequence", fileName = "PillarSequence")]
    public sealed class PillarSequenceData : ScriptableObject
    {
        [Tooltip("稳定 PuzzleId，如 pillar.church")]
        public string PuzzleId = "pillar.church";
        public string Label = "推动石柱";
        public string Title = "石柱";
        [Tooltip("正确顺序，填柱子的稳定 ID（如 I / II / III / IV）")]
        public string[] Answer = Array.Empty<string>();
        [Tooltip("答错时保留已对上的前缀，而不是整组复位")]
        public bool KeepCorrectPrefix;
        [TextArea] public string WrongFeedback = "（待策划确认）石柱沉下去，又被什么推了回来。";
        [TextArea] public string SolvedFeedback = "（待策划确认）四根石柱落定，墓门后面的机括响了。";
        public string RewardId = "";

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(PuzzleId)) { error = "缺 PuzzleId。"; return false; }
            if (Answer == null || Answer.Length < 2) { error = "顺序至少要有两根柱子。"; return false; }
            var seen = new HashSet<string>();
            foreach (var id in Answer)
            {
                if (string.IsNullOrWhiteSpace(id)) { error = "顺序里有空的柱子 ID。"; return false; }
                if (!seen.Add(id)) { error = $"柱子 ID {id} 在答案里重复。"; return false; }
            }
            error = "";
            return true;
        }
    }
}
