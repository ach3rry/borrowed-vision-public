using System;
using System.Collections.Generic;

namespace Group9.MVD
{
    /// <summary>
    /// 4×4 数独纯逻辑（不依赖 Unity，EditMode 直接测）。
    ///
    /// 规则：1–4 每行、每列、每个 2×2 宫各出现一次；印好的给定数不可改。
    /// 唯一解检查在离线做（烘焙时 + 测试里），运行时不搜索——玩家的每一步只查合法性。
    /// </summary>
    public sealed class Sudoku4x4Rules
    {
        public const int Size = 4;
        public const int CellCount = Size * Size;

        readonly int[] values = new int[CellCount];
        readonly int[] givens = new int[CellCount];

        public Sudoku4x4Rules(int[] given)
        {
            if (given == null || given.Length != CellCount)
                throw new ArgumentException("4×4 数独需要 16 个给定数（0 = 空格）。", nameof(given));
            for (int i = 0; i < CellCount; i++) givens[i] = given[i];
            Array.Copy(givens, values, CellCount);
            for (int i = 0; i < CellCount; i++)
                if (givens[i] != 0 && ConflictsAt(values, i))
                    throw new ArgumentException($"给定数在第 {i} 格与同行/同列/同宫的另一个数重复。", nameof(given));
            Reset();
        }

        public int this[int index] => values[index];
        public int Given(int index) => givens[index];
        public bool IsGiven(int index) => givens[index] != 0;
        public int Filled
        {
            get
            {
                int count = 0;
                foreach (int value in values) if (value != 0) count++;
                return count;
            }
        }

        public bool Set(int index, int value, out string reason)
        {
            if (index < 0 || index >= CellCount) { reason = "格子越界。"; return false; }
            if (IsGiven(index)) { reason = "这一格是报纸上印好的数字，改不了。"; return false; }
            if (value < 0 || value > Size) { reason = "只能填 1–4。"; return false; }
            int previous = values[index];
            values[index] = value;
            if (value != 0 && Duplicate(index, value))
            {
                values[index] = previous;
                reason = ConflictReason(index, value);
                return false;
            }
            reason = "";
            return true;
        }

        public bool Set(int index, int value) => Set(index, value, out _);

        public void Clear(int index)
        {
            if (index < 0 || index >= CellCount || IsGiven(index)) return;
            values[index] = 0;
        }

        public void Reset()
        {
            for (int i = 0; i < CellCount; i++) values[i] = givens[i];
        }

        public bool IsComplete()
        {
            foreach (int value in values) if (value == 0) return false;
            return true;
        }

        /// <summary>全部填满且没有重复。</summary>
        public bool IsSolved()
        {
            if (!IsComplete()) return false;
            for (int i = 0; i < CellCount; i++)
                if (Duplicate(i, values[i])) return false;
            return true;
        }

        /// <summary>把当前盘面写进数组（存档、测试、恢复用）。</summary>
        public int[] Snapshot() => (int[])values.Clone();

        public void Load(int[] board)
        {
            if (board == null || board.Length != CellCount) throw new ArgumentException("盘面需要 16 格。");
            for (int i = 0; i < CellCount; i++)
                values[i] = IsGiven(i) ? givens[i] : Math.Clamp(board[i], 0, Size);
        }

        bool Duplicate(int index, int value)
        {
            int row = index / Size, column = index % Size;
            for (int i = 0; i < CellCount; i++)
            {
                if (i == index || values[i] != value) continue;
                if (i / Size == row || i % Size == column || SameBox(i, index)) return true;
            }
            return false;
        }

        string ConflictReason(int index, int value)
        {
            int row = index / Size, column = index % Size;
            for (int i = 0; i < CellCount; i++)
            {
                if (i == index || values[i] != value) continue;
                if (i / Size == row) return $"这一行已经有 {value} 了。";
                if (i % Size == column) return $"这一列已经有 {value} 了。";
                if (SameBox(i, index)) return $"这个 2×2 宫里已经有 {value} 了。";
            }
            return $"这一格不能填 {value}。";
        }

        static bool SameBox(int a, int b) =>
            a / Size / 2 == b / Size / 2 && a % Size / 2 == b % Size / 2;

        /// <summary>离线唯一解检查：数到 limit 个解就停。烘焙与测试用，运行时不用。</summary>
        public static int CountSolutions(int[] given, int limit = 2)
        {
            if (given == null || given.Length != CellCount) throw new ArgumentException("盘面需要 16 格。");
            var board = (int[])given.Clone();
            for (int i = 0; i < CellCount; i++)
                if (board[i] != 0 && ConflictsAt(board, i)) return 0;
            return Search(board, limit);
        }

        public static bool HasUniqueSolution(int[] given) => CountSolutions(given, 2) == 1;

        static int Search(int[] board, int limit)
        {
            int best = -1, bestCount = 5;
            for (int i = 0; i < CellCount; i++)
            {
                if (board[i] != 0) continue;
                int count = 0;
                for (int value = 1; value <= Size; value++)
                {
                    board[i] = value;
                    if (!ConflictsAt(board, i)) count++;
                    board[i] = 0;
                }
                if (count == 0) return 0;
                if (count < bestCount) { bestCount = count; best = i; }
            }
            if (best < 0) return 1;
            int solutions = 0;
            for (int value = 1; value <= Size; value++)
            {
                board[best] = value;
                if (ConflictsAt(board, best)) { board[best] = 0; continue; }
                solutions += Search(board, limit - solutions);
                board[best] = 0;
                if (solutions >= limit) return solutions;
            }
            return solutions;
        }

        static bool ConflictsAt(int[] board, int index)
        {
            int row = index / Size, column = index % Size;
            for (int i = 0; i < CellCount; i++)
            {
                if (i == index || board[i] == 0 || board[i] != board[index]) continue;
                if (i / Size == row || i % Size == column || SameBox(i, index)) return true;
            }
            return false;
        }
    }
}
