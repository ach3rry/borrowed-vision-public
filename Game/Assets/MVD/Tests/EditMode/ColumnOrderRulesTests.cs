using System;
using NUnit.Framework;

namespace Group9.MVD.Tests
{
    /// <summary>#77 石柱顺序机关的纯规则验收：前缀校验、按错复位、解开后幂等、配置错误早暴露。</summary>
    public sealed class ColumnOrderRulesTests
    {
        static readonly string[] Order = { "col-2", "col-4", "col-3", "col-1" };

        [Test]
        public void Rules_CorrectPrefixAdvances()
        {
            var rules = new ColumnOrderRules(Order);
            Assert.AreEqual("col-2", rules.NextId);
            Assert.AreEqual(ColumnPress.Advance, rules.Press("col-2"));
            Assert.AreEqual(1, rules.Progress);
            Assert.AreEqual("col-4", rules.NextId);
            Assert.AreEqual(ColumnPress.Advance, rules.Press("col-4"));
            Assert.AreEqual(2, rules.Progress);
            Assert.IsFalse(rules.Solved);
        }

        [Test]
        public void Rules_WrongColumnResetsEverything()
        {
            var rules = new ColumnOrderRules(Order);
            rules.Press("col-2");
            rules.Press("col-4");
            Assert.AreEqual(ColumnPress.Reset, rules.Press("col-1"), "第三步应为 col-3，按 col-1 是错的");
            Assert.AreEqual(0, rules.Progress);
            Assert.AreEqual("col-2", rules.NextId, "复位后要从头开始");
        }

        [Test]
        public void Rules_WrongPressOnFirstColumnRestartsImmediately()
        {
            var rules = new ColumnOrderRules(Order);
            Assert.AreEqual(ColumnPress.Reset, rules.Press("col-3"), "首柱是 col-2，按 col-3 直接复位");
            Assert.AreEqual(0, rules.Progress);

            rules.Press("col-2");
            rules.Press("col-4");
            // 已经走到第三步，此时再按首柱：不是「接着走」，而是整排熄灭，从零开始。
            Assert.AreEqual(ColumnPress.Reset, rules.Press("col-2"));
            Assert.AreEqual(0, rules.Progress, "按错首柱也要回到零，不能保留第一步");
        }

        [Test]
        public void Rules_CompletesOnlyOnLastStep()
        {
            var rules = new ColumnOrderRules(Order);
            Assert.AreEqual(ColumnPress.Advance, rules.Press("col-2"));
            Assert.AreEqual(ColumnPress.Advance, rules.Press("col-4"));
            Assert.AreEqual(ColumnPress.Advance, rules.Press("col-3"));
            Assert.IsFalse(rules.Solved, "少一根不算解开");
            Assert.AreEqual("col-1", rules.NextId);

            Assert.AreEqual(ColumnPress.Solved, rules.Press("col-1"));
            Assert.IsTrue(rules.Solved);
            Assert.AreEqual(rules.Count, rules.Progress);
            Assert.IsNull(rules.NextId);
        }

        [Test]
        public void Rules_SolvedIsIdempotent()
        {
            var rules = new ColumnOrderRules(Order);
            foreach (var id in Order) rules.Press(id);
            Assert.AreEqual(ColumnPress.AlreadySolved, rules.Press("col-3"));
            Assert.AreEqual(ColumnPress.AlreadySolved, rules.Press("col-9"));
            Assert.IsTrue(rules.Solved);
            Assert.AreEqual(rules.Count, rules.Progress, "再按不该让进度变化");
        }

        [Test]
        public void Rules_EmptyIdIsIgnored()
        {
            var rules = new ColumnOrderRules(Order);
            Assert.AreEqual(ColumnPress.Ignored, rules.Press(null));
            Assert.AreEqual(ColumnPress.Ignored, rules.Press(""));
            Assert.AreEqual(0, rules.Progress);
        }

        [Test]
        public void Rules_RestoreClampsAndKeepsSolvedConsistent()
        {
            var rules = new ColumnOrderRules(Order);
            rules.Restore(99, false);
            Assert.IsTrue(rules.Solved, "进度到顶就是解开");
            Assert.AreEqual(rules.Count, rules.Progress);

            rules.Restore(-3, false);
            Assert.IsFalse(rules.Solved);
            Assert.AreEqual(0, rules.Progress);

            rules.Restore(2, true);
            Assert.IsTrue(rules.Solved);
            Assert.AreEqual(rules.Count, rules.Progress, "已解开时进度要顶满，下一次按键才是 AlreadySolved");
        }

        [Test]
        public void Rules_RejectsBadConfiguration()
        {
            Assert.Throws<ArgumentException>(() => new ColumnOrderRules(null));
            Assert.Throws<ArgumentException>(() => new ColumnOrderRules(new string[0]));
            Assert.Throws<ArgumentException>(() => new ColumnOrderRules(new[] { "col-3", "col-3" }));
            Assert.Throws<ArgumentException>(() => new ColumnOrderRules(new[] { "col-3", " " }));
        }

        [Test]
        public void Rules_DoesNotMutateCallerArray()
        {
            var order = new[] { "col-3", "col-1" };
            var rules = new ColumnOrderRules(order);
            order[0] = "col-9";
            Assert.AreEqual("col-3", rules.IdAt(0), "规则应持有自己的副本");
        }
    }
}
