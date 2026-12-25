using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    public enum BoxProjectionFace { Front, Side, Top }

    /// <summary>
    /// 积木盒的轴向投影。表现层和判定共用这一份计算，避免「看到的轮廓」和「判定的轮廓」两套。
    ///
    /// 索引约定（与烘焙在盒内壁画的覆盖图一致）：
    ///   Front 正视图  从 -Z 朝 +Z 看：宽 Width、高 Height，index = x + Width * y
    ///   Side  侧视图  从 +X 朝 -X 看：宽 Depth、高 Height，index = z + Depth * y
    ///   Top   俯视图  从上朝下看  ：宽 Width、高 Depth，index = x + Width * z
    /// 判定只看布尔轮廓，不看具体堆法——同一个轮廓可以由不同堆法满足，那也是解。
    /// </summary>
    public static class BoxProjectionLayout
    {
        public static int Index(Vector3Int size, int x, int y, int z) => x + size.x * (y + size.y * z);

        public static bool InBounds(Vector3Int size, Vector3Int cell) =>
            cell.x >= 0 && cell.y >= 0 && cell.z >= 0 &&
            cell.x < size.x && cell.y < size.y && cell.z < size.z;

        public static Vector2Int ProjectionSize(Vector3Int size, BoxProjectionFace face) => face switch
        {
            BoxProjectionFace.Front => new Vector2Int(size.x, size.y),
            BoxProjectionFace.Side => new Vector2Int(size.z, size.y),
            _ => new Vector2Int(size.x, size.z),
        };

        /// <summary>把占用格投影成布尔矩阵。false = 该投影位置没有积木。</summary>
        public static bool[] Project(Vector3Int size, IEnumerable<Vector3Int> cells, BoxProjectionFace face)
        {
            var extent = ProjectionSize(size, face);
            var mask = new bool[extent.x * extent.y];
            foreach (var cell in cells)
            {
                if (!InBounds(size, cell)) throw new ArgumentOutOfRangeException(nameof(cells), cell.ToString());
                int column = face switch
                {
                    BoxProjectionFace.Front => cell.x,
                    BoxProjectionFace.Side => cell.z,
                    _ => cell.x,
                };
                int row = face == BoxProjectionFace.Top ? cell.z : cell.y;
                mask[column + extent.x * row] = true;
            }
            return mask;
        }

        public static bool Same(bool[] left, bool[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] != right[i]) return false;
            return true;
        }

        /// <summary>检查一组格是否合法：不越界、不重复、不悬空（y=0 或正下方有块）。</summary>
        public static bool Validate(Vector3Int size, IReadOnlyList<Vector3Int> cells, out string error)
        {
            error = "";
            if (size.x <= 0 || size.y <= 0 || size.z <= 0) { error = "格子尺寸必须为正。"; return false; }
            var seen = new HashSet<Vector3Int>();
            if (cells != null)
                foreach (var cell in cells)
                {
                    if (!InBounds(size, cell)) { error = $"积木 {cell} 越界。"; return false; }
                    if (!seen.Add(cell)) { error = $"积木 {cell} 重复。"; return false; }
                }
            foreach (var cell in seen)
                if (cell.y > 0 && !seen.Contains(new Vector3Int(cell.x, cell.y - 1, cell.z)))
                {
                    error = $"积木 {cell} 悬空。";
                    return false;
                }
            return true;
        }
    }

    /// <summary>
    /// 积木盒的纯逻辑（不引用场景对象，EditMode 直接测）。
    ///
    /// 规则（试作，见 Docs/Engineering/Puzzles.md）：
    ///   · 整数格坐标 + 占用表，积木是 1×1×1；
    ///   · 不能悬空：y=0，或正下方有积木；
    ///   · 只能搬「顶上没有压着别的积木」的那一块；
    ///   · 搬动是抬起—放置，不检查水平路径（盒子足够深，手可以抬过去）；
    ///   · 越界、目标格已占用、原地不动都直接拒绝并给出原因。
    /// 判定：三面投影同时与目标轮廓一致即解开。
    /// </summary>
    public sealed class BoxProjectionRules
    {
        public readonly Vector3Int Size;
        readonly bool[] occupied;
        readonly Vector3Int[] initial;

        public BoxProjectionRules(Vector3Int size, IReadOnlyList<Vector3Int> initialCells)
        {
            if (!BoxProjectionLayout.Validate(size, initialCells, out string error))
                throw new ArgumentException(error, nameof(initialCells));
            Size = size;
            occupied = new bool[size.x * size.y * size.z];
            initial = new Vector3Int[initialCells.Count];
            for (int i = 0; i < initial.Length; i++) initial[i] = initialCells[i];
            Reset();
        }

        public int Count { get; private set; }

        bool At(Vector3Int c) => occupied[BoxProjectionLayout.Index(Size, c.x, c.y, c.z)];

        public bool IsOccupied(Vector3Int cell) =>
            BoxProjectionLayout.InBounds(Size, cell) && At(cell);

        /// <summary>该列最高的积木层，没有则 -1。</summary>
        public int TopOf(int x, int z)
        {
            for (int y = Size.y - 1; y >= 0; y--)
                if (At(new Vector3Int(x, y, z))) return y;
            return -1;
        }

        public bool CanPlace(Vector3Int cell, out string reason)
        {
            if (!BoxProjectionLayout.InBounds(Size, cell)) { reason = "超出盒子的格子。"; return false; }
            if (At(cell)) { reason = "那一格已经有积木。"; return false; }
            if (cell.y > 0 && !At(new Vector3Int(cell.x, cell.y - 1, cell.z)))
            {
                reason = "积木不能悬空，下面要有支撑。";
                return false;
            }
            reason = "";
            return true;
        }

        public bool CanTake(Vector3Int cell, out string reason)
        {
            if (!BoxProjectionLayout.InBounds(Size, cell)) { reason = "超出盒子的格子。"; return false; }
            if (!At(cell)) { reason = "那一格没有积木。"; return false; }
            var above = new Vector3Int(cell.x, cell.y + 1, cell.z);
            if (BoxProjectionLayout.InBounds(Size, above) && At(above))
            {
                reason = "上面还压着积木，先把它搬走。";
                return false;
            }
            reason = "";
            return true;
        }

        public bool TryMove(Vector3Int from, Vector3Int to, out string reason)
        {
            if (from == to) { reason = "积木没有移动。"; return false; }
            if (!CanTake(from, out reason)) return false;
            if (!CanPlace(to, out reason)) return false;
            if (to == from + Vector3Int.up)
            {
                reason = "移走这块积木后，上方就没有支撑了。";
                return false;
            }
            occupied[BoxProjectionLayout.Index(Size, from.x, from.y, from.z)] = false;
            occupied[BoxProjectionLayout.Index(Size, to.x, to.y, to.z)] = true;
            return true;
        }

        public bool TryMove(Vector3Int from, Vector3Int to) => TryMove(from, to, out _);

        /// <summary>把一列最上面的积木搬到另一列的最上面。</summary>
        public bool TryDropOnto(Vector2Int fromColumn, Vector2Int toColumn, out string reason)
        {
            if (fromColumn == toColumn) { reason = "已经在这一列了。"; return false; }
            int fromTop = TopOf(fromColumn.x, fromColumn.y);
            if (fromTop < 0) { reason = "那一列没有积木。"; return false; }
            int toTop = TopOf(toColumn.x, toColumn.y);
            if (toTop + 1 >= Size.y) { reason = "那一列已经到顶了。"; return false; }
            var target = new Vector3Int(toColumn.x, toTop + 1, toColumn.y);
            return TryMove(new Vector3Int(fromColumn.x, fromTop, fromColumn.y), target, out reason);
        }

        /// <summary>
        /// 一摞沿着它所在的排（alongX）或列能滑到的格号范围：到盒子边为止，
        /// 同一排 / 列上别的摞挡着就停在它旁边。积木贴着托盘滑，不会抬起来从别的摞上面越过。
        /// </summary>
        public void Reach(Vector2Int column, bool alongX, out int low, out int high)
        {
            int limit = alongX ? Size.x : Size.z;
            low = high = alongX ? column.x : column.y;
            while (low > 0 && TopOf(alongX ? low - 1 : column.x, alongX ? column.y : low - 1) < 0) low--;
            while (high < limit - 1 && TopOf(alongX ? high + 1 : column.x, alongX ? column.y : high + 1) < 0) high++;
        }

        /// <summary>
        /// 玩家的搬法：一列里摞着的积木是钉死的一摞，贴着托盘沿所在的排或列滑到另一个空格，上下关系不变。
        /// 只能沿一个方向滑，中间的格子要空着；目标格已经有积木就当碰撞，过不去。失败不改任何状态。
        /// </summary>
        public bool TryMoveStack(Vector2Int fromColumn, Vector2Int toColumn, out string reason)
        {
            if (fromColumn == toColumn) { reason = "已经在这一格了。"; return false; }
            int top = TopOf(fromColumn.x, fromColumn.y);
            if (top < 0) { reason = "那一格没有积木。"; return false; }
            bool alongX = fromColumn.y == toColumn.y;
            if (!alongX && fromColumn.x != toColumn.x) { reason = "积木只能沿着排或列滑。"; return false; }
            if (toColumn.x < 0 || toColumn.x >= Size.x || toColumn.y < 0 || toColumn.y >= Size.z)
            { reason = "超出盒子的格子。"; return false; }
            Reach(fromColumn, alongX, out int low, out int high);
            int target = alongX ? toColumn.x : toColumn.y;
            if (target < low || target > high)
            {
                reason = TopOf(toColumn.x, toColumn.y) >= 0 ? "格子已占用" : "有积木挡住了去路";
                return false;
            }
            for (int y = 0; y <= top; y++)
            {
                occupied[BoxProjectionLayout.Index(Size, fromColumn.x, y, fromColumn.y)] = false;
                occupied[BoxProjectionLayout.Index(Size, toColumn.x, y, toColumn.y)] = true;
            }
            reason = "";
            return true;
        }

        public void Reset()
        {
            Array.Clear(occupied, 0, occupied.Length);
            foreach (var cell in initial) occupied[BoxProjectionLayout.Index(Size, cell.x, cell.y, cell.z)] = true;
            Count = initial.Length;
        }

        public Vector3Int[] Snapshot()
        {
            var cells = new List<Vector3Int>(Count);
            for (int z = 0; z < Size.z; z++)
            for (int y = 0; y < Size.y; y++)
            for (int x = 0; x < Size.x; x++)
            {
                var cell = new Vector3Int(x, y, z);
                if (At(cell)) cells.Add(cell);
            }
            return cells.ToArray();
        }

        public bool[] Project(BoxProjectionFace face) => BoxProjectionLayout.Project(Size, Snapshot(), face);

        /// <summary>三面轮廓同时与目标一致。目标为 null 的面不参与判定。</summary>
        public bool Matches(bool[] front, bool[] side, bool[] top)
        {
            if (front != null && !BoxProjectionLayout.Same(Project(BoxProjectionFace.Front), front)) return false;
            if (side != null && !BoxProjectionLayout.Same(Project(BoxProjectionFace.Side), side)) return false;
            if (top != null && !BoxProjectionLayout.Same(Project(BoxProjectionFace.Top), top)) return false;
            return true;
        }
    }
}
