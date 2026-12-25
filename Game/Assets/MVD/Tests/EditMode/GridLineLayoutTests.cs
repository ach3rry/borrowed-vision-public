using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 连线面板的数据层验收：不渲染、不进 PlayMode，直接校验 Prefab 里的 GridLineLayout、
    /// 必经点 Mesh 是否持久化、轨道几何是否与允许边一一对应。用来替代会触发 GPU 崩溃的截屏型测试。
    /// </summary>
    public sealed class GridLineLayoutTests
    {
        static readonly string[] ClockPanels =
            { "ClockDay1", "ClockDay2", "ClockDay3", "ClockDay4", "ClockFinal", "ClockRepairPanel" };
        static IEnumerable<string> ClockPanelNames() => ClockPanels;

        static GridLinePanel Panel(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/GridLinePanels/{name}.prefab");
            Assert.IsNotNull(prefab, "缺面板 Prefab：" + name);
            var panel = prefab.GetComponent<GridLinePanel>() ?? prefab.GetComponentInChildren<GridLinePanel>(true);
            Assert.IsNotNull(panel, name + " 上没有 GridLinePanel");
            Assert.IsNotNull(panel.Layout, name + " 没有布局数据");
            return panel;
        }

        [TestCase("ClockRepairPanel")]
        [TestCase("ResidenceLineLock")]
        [TestCase("TavernLineLock")]
        public void LayoutValidates(string name)
        {
            var panel = Panel(name);
            // 构造函数会校验网格、格子标记、起终点、允许边；非法数据直接抛异常。
            var rules = new GridLineRules(panel.Layout);
            Assert.GreaterOrEqual(rules.RouteCount, 1, name + " 没有线路");
        }

        [Test]
        public void ResidenceAndTavernKeepThePartitionRule()
        {
            Assert.AreEqual(GridLineRule.Partition, Panel("ResidenceLineLock").Layout.Rule);
            Assert.AreEqual(GridLineRule.Partition, Panel("TavernLineLock").Layout.Rule);
            Assert.That(Panel("ResidenceLineLock").Layout.Cells.Any(mark => mark >= 0), Is.True);
            Assert.That(Panel("TavernLineLock").Layout.Cells.Any(mark => mark >= 0), Is.True);
        }

        [TestCase("ClockDay1")]
        [TestCase("ClockDay2")]
        [TestCase("ClockDay3")]
        [TestCase("ClockDay4")]
        [TestCase("ClockFinal")]
        [TestCase("ResidenceLineLock")]
        [TestCase("TavernLineLock")]
        public void TerminalsAreDirectionlessAndHaveNoPrestartedStub(string name)
        {
            var panel = Panel(name);
            var children = panel.GetComponentsInChildren<Transform>(true);
            Assert.IsFalse(children.Any(t => t.name == "Terminal stub"), name + " 不应再有带方向的伪短线");
            var route = panel.Layout.Routes[0];
            var start = panel.WorldNode(route.Start);
            var end = panel.WorldNode(route.End);
            Assert.IsTrue(children.Any(t => t.name == "Start terminal" && (t.position - start).sqrMagnitude < .0004f),
                name + " 起点应有实心端子");
            Assert.IsTrue(children.Any(t => t.name == "End socket" && (t.position - end).sqrMagnitude < .0004f),
                name + " 终点应有空心插槽");
            Assert.AreEqual(0, panel.Traces[0].positionCount, name + " 新局不应有半截线路");
        }

        [Test]
        public void TavernHasSingleSolvableStart()
        {
            var panel = Panel("TavernLineLock");
            Assert.IsTrue(panel.Layout.AlternateStarts == null || panel.Layout.AlternateStarts.Length == 0,
                "酒馆不应再保留无解的上方起点");
            var rules = new GridLineRules(panel.Layout);
            Assert.AreEqual(1, rules.RouteCount, "酒馆应只有一条线路");
        }

        [TestCaseSource(nameof(ClockPanelNames))]
        public void ClockPanelIsARequiredPathWithAReplayableSolution(string name)
        {
            var panel = Panel(name);
            Assert.AreEqual(GridLineRule.RequiredPath, panel.Layout.Rule, name + " 应使用必经点规则");
            Assert.IsFalse(panel.Layout.Cells.Any(mark => mark >= 0), name + " 不应该有黑白格");
            StringAssert.Contains("金色标记", panel.Instruction);
            StringAssert.Contains("按 R 重试", panel.Instruction);
            StringAssert.DoesNotContain("白环", panel.Instruction);

            var solution = Solve(panel.Layout);
            Assert.IsNotNull(solution, name + " 找不到合法参考解");
            var rules = new GridLineRules(panel.Layout);
            Assert.AreEqual(solution[0], rules.Tip(0));
            for (int i = 1; i < solution.Count; i++)
                Assert.IsTrue(rules.TryStep(0, solution[i]), name + " 参考解在 " + solution[i] + " 被拒绝");
            Assert.IsTrue(rules.EndpointsReached, name + " 参考解没有到终点");
            Assert.IsTrue(rules.IsSolved(), name + " 参考解没有通过判定");
            Assert.AreEqual(0, rules.RemainingRequired());
        }

        [TestCaseSource(nameof(ClockPanelNames))]
        public void ClockPanelRequiredMarkersArePersistentAssets(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/GridLinePanels/{name}.prefab");
            var panel = prefab.GetComponent<GridLinePanel>();
            int expected = panel.Layout.Routes.Sum(route => route.Required?.Length ?? 0);
            var markers = prefab.GetComponentsInChildren<MeshFilter>(true)
                .Where(filter => filter.name == "Required node").ToArray();
            Assert.AreEqual(expected, markers.Length, name + " 的必经标记数量应与 Layout 一致");
            Assert.Greater(expected, 0, name + " 应至少有一个必经点");
            foreach (var marker in markers)
            {
                var mesh = marker.sharedMesh;
                Assert.IsNotNull(mesh, name + " 的必经点 Mesh 引用为空");
                Assert.IsTrue(AssetDatabase.Contains(mesh), name + " 的必经点 Mesh 没有保存成资产");
                Assert.AreEqual(18, mesh.triangles.Length, name + " 的六边形应是 6 个三角形");
                Assert.That(mesh.normals.All(normal => normal.z < -.5f), Is.True,
                    name + " 的六边形绕序没有朝向面板相机");
                Assert.IsNotNull(marker.GetComponent<MeshRenderer>().sharedMaterial, name + " 的必经点没有材质");
            }
            Assert.AreEqual(expected, panel.RequiredMarkers?.Length ?? 0, name + " 没有把标记挂到 GridLinePanel 上");
        }

        [TestCaseSource(nameof(ClockPanelNames))]
        public void ClockPanelTrackGeometryMatchesAllowedEdges(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Props/GridLinePanels/{name}.prefab");
            var panel = prefab.GetComponent<GridLinePanel>();
            var transforms = prefab.GetComponentsInChildren<Transform>(true);
            Assert.IsFalse(transforms.Any(t => t.name is "Track junction" or "Black terminal pin"),
                name + " 仍残留普通节点圆盘或黑色针头");
            Assert.IsFalse(transforms.Any(t => t.name == "Boundary marker"), name + " 巨钟不应出现黑白方块");

            int expected = panel.Layout.AllowedEdges?.Length > 0
                ? panel.Layout.AllowedEdges.Length
                : CountEdges(panel.Layout.Width, panel.Layout.Height);
            var tracks = transforms.Where(t => t.name == "Conductor track").ToArray();
            Assert.AreEqual(expected, tracks.Length, name + " 的轨道段数应等于允许边数");
            foreach (var track in tracks)
            {
                var scale = track.localScale;
                Assert.That(Mathf.Min(scale.x, scale.y), Is.EqualTo(panel.Spacing * .11f).Within(.0005f),
                    name + " 的轨道宽度应为 0.11×格距");
            }
            Assert.Greater(transforms.Count(t => t.name == "Track node pad"), 0, name + " 缺少节点方块");
        }

        [Test]
        public void RequiredPathIgnoresColorPartitionButStillNeedsRequiredNodes()
        {
            var layout = new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = 2, Height = 1, Cells = new[] { 0, 1 },
                Routes = new[]
                {
                    new GridLineRoute
                    {
                        Start = new Vector2Int(0, 0), End = new Vector2Int(2, 0),
                        Required = new[] { new Vector2Int(1, 0) }
                    }
                }
            };
            var rules = new GridLineRules(layout);
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(1, 0)));
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(2, 0)));
            Assert.IsTrue(rules.IsSolved(), "巨钟只要求过点，不应再被黑白格卡住");
        }

        [Test]
        public void MissingRequiredNodeFailsAndReportsHowManyRemain()
        {
            var layout = new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = 1, Height = 1, Cells = new[] { -1 },
                Routes = new[]
                {
                    new GridLineRoute
                    {
                        Start = new Vector2Int(0, 0), End = new Vector2Int(1, 0),
                        Required = new[] { new Vector2Int(0, 1), new Vector2Int(1, 1) }
                    }
                }
            };
            var rules = new GridLineRules(layout);
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(1, 0)));
            Assert.IsTrue(rules.EndpointsReached);
            Assert.IsFalse(rules.IsSolved(), "漏掉必经点不能算接通");
            Assert.AreEqual(2, rules.RemainingRequired());
        }

        [Test]
        public void DuplicateNodeIsRejectedWithoutChangingThePath()
        {
            var layout = new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = 2, Height = 1, Cells = new[] { -1, -1 },
                Routes = new[]
                {
                    new GridLineRoute { Start = new Vector2Int(0, 0), End = new Vector2Int(2, 1) }
                }
            };
            var rules = new GridLineRules(layout);
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(1, 0)));
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(1, 1)));
            Assert.IsTrue(rules.TryStep(0, new Vector2Int(0, 1)));
            int count = rules.Path(0).Count;
            Assert.IsFalse(rules.TryStep(0, new Vector2Int(0, 0)), "重复节点不算一步");
            Assert.AreEqual(count, rules.Path(0).Count);
        }

        [Test]
        public void EdgeMissingFromAllowedEdgesIsRejected()
        {
            var layout = new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = 2, Height = 1, Cells = new[] { -1, -1 },
                AllowedEdges = new[] { new GridLineEdge(new Vector2Int(0, 0), new Vector2Int(1, 0)) },
                Routes = new[]
                {
                    new GridLineRoute { Start = new Vector2Int(0, 0), End = new Vector2Int(2, 0) }
                }
            };
            var rules = new GridLineRules(layout);
            Assert.IsFalse(rules.TryStep(0, new Vector2Int(0, 1)), "缺失的导槽不能走");
            Assert.AreEqual(1, rules.Path(0).Count);
        }

        [Test]
        public void PartitionStillFailsWhenTwoColorsEndUpTogether()
        {
            var layout = new GridLineLayout
            {
                Width = 3, Height = 1,
                Cells = new[] { 0, 1, -1 },
                Routes = new[] { new GridLineRoute { Start = new Vector2Int(0, 0), End = new Vector2Int(2, 0) } }
            };
            var rules = new GridLineRules(layout);
            rules.TryStep(0, new Vector2Int(1, 0));
            rules.TryStep(0, new Vector2Int(2, 0));
            Assert.IsTrue(rules.EndpointsReached);
            Assert.IsFalse(rules.IsSolved(), "黑白分界玩法不能回退");
        }

        // ── 参考解：从起点做受允许边约束的简单路径 DFS，找到一条过齐必经点的解 ──

        static readonly Vector2Int[] Directions =
            { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

        static List<Vector2Int> Solve(GridLineLayout layout)
        {
            var route = layout.Routes[0];
            var required = route.Required ?? Array.Empty<Vector2Int>();
            var allowed = layout.AllowedEdges?.Length > 0
                ? new HashSet<GridLineEdge>(layout.AllowedEdges)
                : new HashSet<GridLineEdge>(AllEdges(layout.Width, layout.Height));
            var path = new List<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            List<Vector2Int> found = null;

            bool Inside(Vector2Int node) =>
                node.x >= 0 && node.x <= layout.Width && node.y >= 0 && node.y <= layout.Height;

            bool Search(Vector2Int here)
            {
                path.Add(here);
                visited.Add(here);
                if (here == route.End)
                {
                    if (required.All(visited.Contains))
                    {
                        found = new List<Vector2Int>(path);
                        path.RemoveAt(path.Count - 1);
                        visited.Remove(here);
                        return true;
                    }
                    path.RemoveAt(path.Count - 1);
                    visited.Remove(here);
                    return false;
                }
                var remaining = required.Where(point => !visited.Contains(point)).ToArray();
                var target = remaining.Length > 0
                    ? remaining.OrderBy(point => Math.Abs(point.x - here.x) + Math.Abs(point.y - here.y)).First()
                    : route.End;
                foreach (var next in Directions
                             .Select(direction => here + direction)
                             .Where(next => Inside(next) && !visited.Contains(next) &&
                                            allowed.Contains(new GridLineEdge(here, next)))
                             .OrderBy(next => Math.Abs(next.x - target.x) + Math.Abs(next.y - target.y)))
                    if (Search(next)) return true;
                path.RemoveAt(path.Count - 1);
                visited.Remove(here);
                return false;
            }

            Search(route.Start);
            return found;
        }

        static IEnumerable<GridLineEdge> AllEdges(int width, int height)
        {
            for (int y = 0; y <= height; y++)
            for (int x = 0; x <= width; x++)
            {
                var node = new Vector2Int(x, y);
                if (x < width) yield return new GridLineEdge(node, node + Vector2Int.right);
                if (y < height) yield return new GridLineEdge(node, node + Vector2Int.up);
            }
        }

        static int CountEdges(int width, int height) => width * (height + 1) + height * (width + 1);
    }
}
