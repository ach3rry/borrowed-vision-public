using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>连线谜题的判定方式。旧布局没有这个字段，Unity 会读成默认的 Partition，保持原玩法。</summary>
    public enum GridLineRule
    {
        /// <summary>线把黑格和白格分开（安东尼住宅、酒馆）。</summary>
        Partition = 0,
        /// <summary>只要求一条合法线路从起点到终点并经过全部必经点（巨钟）。</summary>
        RequiredPath = 1,
    }

    [Serializable]
    public sealed class GridLineLayout
    {
        [Min(1)] public int Width;
        [Min(1)] public int Height;
        public int[] Cells;
        public GridLineRoute[] Routes;
        public GridLineEdge[] AllowedEdges;
        [Tooltip("单路线面板可使用的其他起点，共用该路线的终点。")]
        public Vector2Int[] AlternateStarts;
        [Tooltip("巨钟用过点规则；住宅和酒馆保持黑白分界。旧资产缺省为 Partition。")]
        public GridLineRule Rule = GridLineRule.Partition;
    }

    [Serializable]
    public struct GridLineRoute
    {
        public Vector2Int Start;
        public Vector2Int End;
        public Vector2Int[] Required;
    }

    [Serializable]
    public struct GridLineEdge : IEquatable<GridLineEdge>
    {
        public Vector2Int A, B;
        public GridLineEdge(Vector2Int a, Vector2Int b) => (A, B) = (a, b);
        public bool Equals(GridLineEdge other) => A == other.A && B == other.B || A == other.B && B == other.A;
        public override bool Equals(object other) => other is GridLineEdge edge && Equals(edge);
        public override int GetHashCode() => A.GetHashCode() ^ B.GetHashCode();
    }

    public sealed class GridLineRules
    {
        readonly GridLineLayout layout;
        readonly List<Vector2Int>[] paths;
        readonly HashSet<GridLineEdge> allowed;
        static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        public GridLineRules(GridLineLayout layout)
        {
            if (layout == null || layout.Width < 1 || layout.Height < 1 ||
                layout.Routes == null || layout.Routes.Length == 0 ||
                layout.AlternateStarts?.Length > 0 && layout.Routes.Length != 1 ||
                layout.Cells == null || layout.Cells.Length != layout.Width * layout.Height ||
                Array.Exists(layout.Cells, mark => mark < -1 || mark > 1))
                throw new ArgumentException("连线须提供有效网格、格子标记和起终点。");
            this.layout = layout;
            paths = new List<Vector2Int>[layout.Routes.Length];
            var endpoints = new HashSet<Vector2Int>();
            for (int i = 0; i < paths.Length; i++)
            {
                var route = layout.Routes[i];
                if (!Inside(route.Start) || !Inside(route.End) || !endpoints.Add(route.Start) || !endpoints.Add(route.End) ||
                    route.Required != null && Array.Exists(route.Required, point => !Inside(point)))
                    throw new ArgumentException("路线的端点须互斥，所有点须在网格内。");
                paths[i] = new List<Vector2Int> { route.Start };
            }
            if (layout.AlternateStarts != null)
                foreach (var start in layout.AlternateStarts)
                    if (!Inside(start) || !endpoints.Add(start))
                        throw new ArgumentException("可选起点须位于网格内，各起终点不得重合。");
            if (layout.AllowedEdges?.Length > 0)
            {
                allowed = new HashSet<GridLineEdge>(layout.AllowedEdges);
                foreach (var edge in allowed)
                    if (!Inside(edge.A) || !Inside(edge.B) || !Adjacent(edge.A, edge.B))
                        throw new ArgumentException("允许边必须连接网格内相邻的节点。");
            }
        }

        public int RouteCount => paths.Length;
        public GridLineRule Rule => layout.Rule;
        public IReadOnlyList<Vector2Int> Path(int route) => paths[route];
        public Vector2Int Tip(int route) => paths[route][^1];
        public bool HasRequired => Array.Exists(layout.Routes, route => route.Required?.Length > 0);

        /// <summary>还差多少个必经点没走到；巨钟的失败提示用它报数量。</summary>
        public int RemainingRequired()
        {
            int remaining = 0;
            for (int route = 0; route < paths.Length; route++)
            {
                var required = layout.Routes[route].Required;
                if (required == null) continue;
                foreach (var point in required)
                    if (!paths[route].Contains(point)) remaining++;
            }
            return remaining;
        }

        public bool SelectStart(Vector2Int start)
        {
            if (layout.AlternateStarts?.Length is not > 0) return false;
            var path = paths[0];
            if (start == path[0] || start != layout.Routes[0].Start && !Array.Exists(layout.AlternateStarts, point => point == start))
                return false;
            path.Clear();
            path.Add(start);
            return true;
        }

        /// <summary>按住线上已画的某个节点时，把这条路退回该节点，玩家可从那里续接或改道。</summary>
        public bool TrimTo(int route, Vector2Int node)
        {
            var path = paths[route];
            int index = path.IndexOf(node);
            if (index <= 0 || index == path.Count - 1) return false;
            path.RemoveRange(index + 1, path.Count - index - 1);
            return true;
        }
        public bool EndpointsReached
        {
            get
            {
                for (int i = 0; i < paths.Length; i++)
                    if (paths[i][^1] != layout.Routes[i].End) return false;
                return true;
            }
        }

        public void Reset()
        {
            for (int i = 0; i < paths.Length; i++)
            {
                paths[i].RemoveRange(1, paths[i].Count - 1);
                paths[i][0] = layout.Routes[i].Start;
            }
        }

        public bool TryStep(int route, Vector2Int node)
        {
            var path = paths[route];
            var tip = path[^1];
            if (!Inside(node) || !Adjacent(tip, node)) return false;
            if (path.Count > 1 && node == path[^2])
            {
                path.RemoveAt(path.Count - 1);
                return true;
            }
            if (tip == layout.Routes[route].End || path.Contains(node) ||
                allowed != null && !allowed.Contains(new GridLineEdge(tip, node))) return false;
            for (int other = 0; other < paths.Length; other++)
                if (other != route && (paths[other].Contains(node) || layout.Routes[other].End == node))
                    return false;
            path.Add(node);
            return true;
        }

        public bool IsSolved()
        {
            if (!EndpointsReached) return false;
            var walls = new HashSet<GridLineEdge>();
            for (int i = 0; i < paths.Length; i++)
            {
                var path = paths[i];
                var required = layout.Routes[i].Required;
                if (required != null)
                    foreach (var point in required)
                        if (!path.Contains(point)) return false;
                for (int j = 1; j < path.Count; j++) walls.Add(new GridLineEdge(path[j - 1], path[j]));
            }
            // 巨钟只要求过点；Cells 全是 -1 时旧的分区检查没有约束力，反而把提示引向黑白分界。
            if (layout.Rule == GridLineRule.RequiredPath) return true;
            return RegionsAgree(walls);
        }

        bool RegionsAgree(HashSet<GridLineEdge> walls)
        {
            var visited = new bool[layout.Cells.Length];
            var pending = new Queue<Vector2Int>();
            for (int cell = 0; cell < visited.Length; cell++)
            {
                if (visited[cell]) continue;
                int color = -1;
                visited[cell] = true;
                pending.Enqueue(new Vector2Int(cell % layout.Width, cell / layout.Width));
                while (pending.Count > 0)
                {
                    var here = pending.Dequeue();
                    int mark = layout.Cells[here.x + here.y * layout.Width];
                    if (mark != -1 && color != -1 && color != mark) return false;
                    if (mark != -1) color = mark;
                    foreach (var direction in Directions)
                    {
                        var next = here + direction;
                        if (next.x < 0 || next.y < 0 || next.x >= layout.Width || next.y >= layout.Height) continue;
                        int index = next.x + next.y * layout.Width;
                        var edge = direction.x != 0
                            ? new GridLineEdge(new Vector2Int(Math.Max(here.x, next.x), here.y),
                                new Vector2Int(Math.Max(here.x, next.x), here.y + 1))
                            : new GridLineEdge(new Vector2Int(here.x, Math.Max(here.y, next.y)),
                                new Vector2Int(here.x + 1, Math.Max(here.y, next.y)));
                        if (visited[index] || walls.Contains(edge)) continue;
                        visited[index] = true;
                        pending.Enqueue(next);
                    }
                }
            }
            return true;
        }

        bool Inside(Vector2Int node) => node.x >= 0 && node.x <= layout.Width && node.y >= 0 && node.y <= layout.Height;
        static bool Adjacent(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) == 1;
    }
}
