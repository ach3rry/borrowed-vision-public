using Group9.MVD;
using NUnit.Framework;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>连线规则：合法相邻、回退、按住已画节点退回重画、区域分色判定。
    /// 这些是玩家实际操作会走到的路径（慢拖、拖过头、从中间改道），不只是「一次画对」。</summary>
    public sealed class GridLineRulesTests
    {
        static GridLineLayout Split()
        {
            // 2×2 格：左列一种标记、右列另一种；一条竖线把它们隔开就算接通。
            return new GridLineLayout
            {
                Width = 2,
                Height = 2,
                Cells = new[] { 0, 1, 0, 1 },
                Routes = new[] { new GridLineRoute { Start = new Vector2Int(1, 0), End = new Vector2Int(1, 2) } }
            };
        }

        [Test]
        public void AdjacentStepsReachEndAndSolve()
        {
            var rules = new GridLineRules(Split());
            Assert.That(rules.TryStep(0, new Vector2Int(1, 1)), Is.True);
            Assert.That(rules.TryStep(0, new Vector2Int(1, 2)), Is.True);
            Assert.That(rules.EndpointsReached, Is.True);
            Assert.That(rules.IsSolved(), Is.True);
        }

        [Test]
        public void DiagonalAndOutOfGridAreRejectedWithoutChangingPath()
        {
            var rules = new GridLineRules(Split());
            Assert.That(rules.TryStep(0, new Vector2Int(2, 1)), Is.False, "斜走不算一步");
            Assert.That(rules.TryStep(0, new Vector2Int(3, 0)), Is.False, "网格外不算一步");
            Assert.That(rules.Path(0).Count, Is.EqualTo(1), "非法操作不改变已画线路");
        }

        [Test]
        public void SteppingBackTrimsOnlyTheTip()
        {
            var rules = new GridLineRules(Split());
            rules.TryStep(0, new Vector2Int(1, 1));
            rules.TryStep(0, new Vector2Int(1, 2));
            Assert.That(rules.TryStep(0, new Vector2Int(1, 1)), Is.True);
            Assert.That(rules.Tip(0), Is.EqualTo(new Vector2Int(1, 1)));
            Assert.That(rules.EndpointsReached, Is.False);
        }

        [Test]
        public void TrimToMiddleThenRedrawSolvesAgain()
        {
            var rules = new GridLineRules(Split());
            rules.TryStep(0, new Vector2Int(1, 1));
            rules.TryStep(0, new Vector2Int(1, 2));
            Assert.That(rules.TrimTo(0, new Vector2Int(1, 1)), Is.True);
            Assert.That(rules.Path(0).Count, Is.EqualTo(2));
            Assert.That(rules.TryStep(0, new Vector2Int(1, 2)), Is.True);
            Assert.That(rules.IsSolved(), Is.True);
        }

        [Test]
        public void TrimToStartIsRejectedSoTheStartStays()
        {
            var rules = new GridLineRules(Split());
            rules.TryStep(0, new Vector2Int(1, 1));
            Assert.That(rules.TrimTo(0, new Vector2Int(1, 0)), Is.False);
            Assert.That(rules.Path(0).Count, Is.EqualTo(2));
        }

        [Test]
        public void WrongSideEndpointDoesNotCountAsReached()
        {
            var rules = new GridLineRules(Split());
            rules.TryStep(0, new Vector2Int(0, 0));
            Assert.That(rules.EndpointsReached, Is.False);
            Assert.That(rules.IsSolved(), Is.False);
        }

        [Test]
        public void TwoWronglyJoinedColorsFailRegionCheck()
        {
            // 同一格网里两种标记若被同一条线围在一边，IsSolved 必须为假。
            var layout = new GridLineLayout
            {
                Width = 3,
                Height = 1,
                Cells = new[] { 0, 1, -1 },
                Routes = new[] { new GridLineRoute { Start = new Vector2Int(0, 0), End = new Vector2Int(2, 0) } }
            };
            var rules = new GridLineRules(layout);
            rules.TryStep(0, new Vector2Int(1, 0));
            rules.TryStep(0, new Vector2Int(2, 0));
            Assert.That(rules.EndpointsReached, Is.True);
            Assert.That(rules.IsSolved(), Is.False);
        }
    }
}
