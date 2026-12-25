using System;
using System.Text;

namespace Group9.MVD
{
    /// <summary>
    /// 4×4 数独盘面（#78）。纯 C#，不碰 Unity 运行时：视图、输入、存档都只通过这里改状态。
    /// 约定：行优先 0–15；值 0 表示空；1–4 为候选数字；宫为 2×2。
    /// givens（固定格）由题面字符串给出，<see cref="Set"/> 对固定格返回 false 且不改状态——
    /// 这条是 #78 验收项「固定格不可改」的唯一实现点，视图层不再各写一份判断。
    /// </summary>
    public sealed class SudokuBoard
    {
        public const int Size = 4;
        public const int CellCount = Size * Size;

        readonly int[] cells = new int[CellCount];
        readonly bool[] fixedCells = new bool[CellCount];

        /// <summary>用题面字符串建盘（16 个字符，'0' 或 '.' 为空）。</summary>
        public SudokuBoard(string puzzle = null) { Reset(puzzle); }

        public int this[int index] => cells[index];
        public int At(int row, int col) => cells[row * Size + col];
        public bool IsGiven(int index) => fixedCells[index];
        public bool IsEmpty(int index) => cells[index] == 0;
        public bool IsFull
        {
            get
            {
                for (int i = 0; i < CellCount; i++) if (cells[i] == 0) return false;
                return true;
            }
        }
        /// <summary>盘面已填满且无冲突。这是「解开了」的唯一判据。</summary>
        public bool IsSolved
        {
            get
            {
                if (!IsFull) return false;
                for (int i = 0; i < CellCount; i++) if (HasConflict(i)) return false;
                return true;
            }
        }

        /// <summary>重置为题面：清空全部格子，再把题面非零位设为固定格。题面格式非法时抛异常（错误应早暴露）。</summary>
        public void Reset(string puzzle)
        {
            Array.Clear(cells, 0, cells.Length);
            Array.Clear(fixedCells, 0, fixedCells.Length);
            if (string.IsNullOrEmpty(puzzle)) return;
            if (puzzle.Length != CellCount)
                throw new ArgumentException("4×4 题面必须是 " + CellCount + " 个字符，实际 " + puzzle.Length + "。", nameof(puzzle));
            for (int i = 0; i < CellCount; i++)
            {
                char c = puzzle[i];
                if (c == '0' || c == '.') continue;
                if (c < '1' || c > '4')
                    throw new ArgumentException("题面第 " + i + " 位不是 0–4：" + c, nameof(puzzle));
                cells[i] = c - '0';
                fixedCells[i] = true;
            }
        }

        /// <summary>写一格。value 0 = 清除。固定格、越界、未变化都返回 false，且不产生任何副作用。</summary>
        public bool Set(int index, int value)
        {
            if (index < 0 || index >= CellCount) return false;
            if (value < 0 || value > Size) return false;
            if (fixedCells[index]) return false;
            if (cells[index] == value) return false;
            cells[index] = value;
            return true;
        }

        public bool Set(int row, int col, int value) => Set(row * Size + col, value);
        public bool Clear(int index) => Set(index, 0);
        public bool Clear(int row, int col) => Set(row * Size + col, 0);

        /// <summary>该格当前值是否与同行/同列/同宫的另一格重复。空格永远不冲突。</summary>
        public bool HasConflict(int index)
        {
            int value = cells[index];
            if (value == 0) return false;
            int row = index / Size, col = index % Size;
            for (int k = 0; k < Size; k++)
            {
                int inRow = row * Size + k, inCol = k * Size + col;
                if (inRow != index && cells[inRow] == value) return true;
                if (inCol != index && cells[inCol] == value) return true;
            }
            int boxRow = row / 2 * 2, boxCol = col / 2 * 2;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                {
                    int other = (boxRow + r) * Size + boxCol + c;
                    if (other != index && cells[other] == value) return true;
                }
            return false;
        }

        /// <summary>若把 value 写进 index，是否会立刻冲突。用于落子前提示，不改变盘面。</summary>
        public bool WouldConflict(int index, int value)
        {
            if (value < 1 || value > Size) return false;
            int row = index / Size, col = index % Size;
            for (int k = 0; k < Size; k++)
            {
                if (k != col && cells[row * Size + k] == value) return true;
                if (k != row && cells[k * Size + col] == value) return true;
            }
            int boxRow = row / 2 * 2, boxCol = col / 2 * 2;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                {
                    int other = (boxRow + r) * Size + boxCol + c;
                    if (other != index && cells[other] == value) return true;
                }
            return false;
        }

        /// <summary>16 位字符串快照（0 = 空）。用于存档保存中途进度，不保存题面。</summary>
        public string Snapshot()
        {
            var text = new StringBuilder(CellCount);
            for (int i = 0; i < CellCount; i++) text.Append((char)('0' + cells[i]));
            return text.ToString();
        }

        /// <summary>把快照写回非固定格。长度不符或含固定格改动时抛异常——读档损坏不能静默变成另一局。</summary>
        public void RestoreSnapshot(string snapshot)
        {
            if (snapshot == null || snapshot.Length != CellCount)
                throw new ArgumentException("数独快照必须是 " + CellCount + " 位。", nameof(snapshot));
            for (int i = 0; i < CellCount; i++)
            {
                int value = snapshot[i] - '0';
                if (value < 0 || value > Size) throw new ArgumentException("数独快照含非法字符：" + snapshot[i], nameof(snapshot));
                if (fixedCells[i] && value != cells[i])
                    throw new ArgumentException("数独快照试图改动固定格 " + i + "。", nameof(snapshot));
            }
            for (int i = 0; i < CellCount; i++) cells[i] = snapshot[i] - '0';
        }

        /// <summary>解的数量，最多数到 limit 个就停。候选题验收用：必须恰好 1 个解。</summary>
        public static int CountSolutions(string puzzle, int limit = 2)
        {
            var board = new int[CellCount];
            Parse(puzzle, board);
            return Count(board, Math.Max(1, limit));
        }

        /// <summary>求唯一解；无解返回 null，多解时返回找到的第一个（调用方应先用 CountSolutions 判唯一）。</summary>
        public static string Solve(string puzzle)
        {
            var board = new int[CellCount];
            Parse(puzzle, board);
            return Search(board) ? new string(Array.ConvertAll(board, v => (char)('0' + v))) : null;
        }

        static void Parse(string puzzle, int[] board)
        {
            if (puzzle == null || puzzle.Length != CellCount)
                throw new ArgumentException("4×4 题面必须是 " + CellCount + " 个字符。", nameof(puzzle));
            for (int i = 0; i < CellCount; i++)
            {
                char c = puzzle[i];
                if (c == '0' || c == '.') continue;
                if (c < '1' || c > '4') throw new ArgumentException("题面第 " + i + " 位不是 0–4：" + c, nameof(puzzle));
                board[i] = c - '0';
            }
        }

        static int Count(int[] board, int limit)
        {
            int empty = Array.IndexOf(board, 0);
            if (empty < 0) return 1;
            int total = 0;
            for (int value = 1; value <= Size; value++)
            {
                if (!Fits(board, empty, value)) continue;
                board[empty] = value;
                total += Count(board, limit - total);
                board[empty] = 0;
                if (total >= limit) return total;
            }
            return total;
        }

        static bool Search(int[] board)
        {
            int empty = Array.IndexOf(board, 0);
            if (empty < 0) return true;
            for (int value = 1; value <= Size; value++)
            {
                if (!Fits(board, empty, value)) continue;
                board[empty] = value;
                if (Search(board)) return true;
                board[empty] = 0;
            }
            return false;
        }

        static bool Fits(int[] board, int index, int value)
        {
            int row = index / Size, col = index % Size;
            for (int k = 0; k < Size; k++)
            {
                if (board[row * Size + k] == value) return false;
                if (board[k * Size + col] == value) return false;
            }
            int boxRow = row / 2 * 2, boxCol = col / 2 * 2;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                    if (board[(boxRow + r) * Size + boxCol + c] == value) return false;
            return true;
        }
    }
}
