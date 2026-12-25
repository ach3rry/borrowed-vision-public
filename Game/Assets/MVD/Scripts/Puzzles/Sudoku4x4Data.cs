using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 报纸上的 4×4 数独题面（#78）。给定数不可改，解唯一；唯一性由烘焙和测试离线检查。
    /// 题面文字属策划未定内容，字段里放占位并标明待确认，不写成定稿。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Sudoku 4x4", fileName = "Sudoku4x4")]
    public sealed class Sudoku4x4Data : ScriptableObject
    {
        [Tooltip("稳定 PuzzleId，如 sudoku.tavern")]
        public string PuzzleId = "sudoku.tavern";
        public string Label = "读报纸上的数独";
        public string Headline = "镇报 · 中缝";
        public string Title = "四格数独";
        [TextArea] public string Note = "（题面文字待策划确认）每一行、每一列、每个方框里，1 到 4 各出现一次。";
        [Tooltip("报纸上印好的数字，0 = 空格")]
        public int[] Given = new int[16];
        [Tooltip("唯一解。用于「已解开」状态的重建与提示，不参与判定。")]
        public int[] Solution = new int[16];
        public string RewardId = "";

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(PuzzleId)) { error = "缺 PuzzleId。"; return false; }
            if (Given == null || Given.Length != Sudoku4x4Rules.CellCount) { error = "给定数需要 16 格。"; return false; }
            if (Solution == null || Solution.Length != Sudoku4x4Rules.CellCount) { error = "解需要 16 格。"; return false; }
            try { _ = new Sudoku4x4Rules(Given); }
            catch (ArgumentException exception) { error = exception.Message; return false; }
            int solutions = Sudoku4x4Rules.CountSolutions(Given, 2);
            if (solutions == 0) { error = "题面无解。"; return false; }
            if (solutions > 1) { error = "题面不止一个解，不能当正式题。"; return false; }
            for (int i = 0; i < Sudoku4x4Rules.CellCount; i++)
            {
                if (Solution[i] < 1 || Solution[i] > Sudoku4x4Rules.Size) { error = $"解的第 {i} 格不是 1–4。"; return false; }
                if (Given[i] != 0 && Given[i] != Solution[i]) { error = $"解与给定数在第 {i} 格冲突。"; return false; }
            }
            var check = new Sudoku4x4Rules(Given);
            check.Load(Solution);
            if (!check.IsSolved()) { error = "给定的「解」本身不满足数独规则。"; return false; }
            error = "";
            return true;
        }
    }
}
