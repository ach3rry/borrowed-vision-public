using Group9.MVD;
using NUnit.Framework;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 界面等比缩放：正式界面按 1440×900 设计，任何分辨率都只取一个统一缩放系数并居中留边。
    /// 这条测试守住「不按宽高各自拉伸」——16:10 / 4:3 / 720p 上字不被压扁、画布不出屏。
    /// （窗口化实机截图目前拿不到：本工程 `-Windowed` 跑 PlayMode 会在加载正式图时触发已知原生崩溃。）
    /// </summary>
    public sealed class HudLayoutTests
    {
        [Test]
        public void DesignResolution_IsExactlyOneToOne()
        {
            Assert.That(MVDHUD.LayoutScale(1440f, 900f), Is.EqualTo(1f).Within(1e-5f));
            var origin = MVDHUD.LayoutOrigin(1440f, 900f);
            Assert.That(origin.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(origin.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void SameAspect_ScaledProportionally()
        {
            // 720p 是 1440×900 的等比缩小（16:9 对 16:10 不同，但取小者后整块画布恰好铺满高度）。
            float scale = MVDHUD.LayoutScale(1280f, 720f);
            Assert.That(scale, Is.EqualTo(.8f).Within(1e-4f));
            var origin = MVDHUD.LayoutOrigin(1280f, 720f);
            Assert.That(origin.y, Is.EqualTo(0f).Within(1e-3f), "高度先到边，纵向不该留边");
            Assert.That(origin.x, Is.GreaterThan(0f), "宽度多出来的部分应左右均分为留边");
            Assert.That(origin.x * 2f + 1440f * scale, Is.EqualTo(1280f).Within(.01f));
        }

        [Test]
        public void WideScreen_KeepsAspectInsteadOfStretching()
        {
            // 21:9 超宽：如果按宽高各自缩放，x 会被拉长 1.6 倍；等比之后两个方向必须是同一个系数。
            float scale = MVDHUD.LayoutScale(2560f, 1080f);
            float xScale = 2560f / 1440f;
            float yScale = 1080f / 900f;
            Assert.That(scale, Is.EqualTo(UnityEngine.Mathf.Min(xScale, yScale)).Within(1e-4f));
            Assert.That(scale, Is.LessThan(xScale), "超宽屏上不能把界面横向拉满");
            var origin = MVDHUD.LayoutOrigin(2560f, 1080f);
            Assert.That(origin.x, Is.GreaterThan(0f));
            Assert.That(origin.y, Is.EqualTo(0f).Within(.01f));
        }

        [Test]
        public void Canvas_NeverEscapesTheScreen()
        {
            foreach (var size in new[]
                     {
                         new UnityEngine.Vector2(1280, 720), new UnityEngine.Vector2(1440, 900),
                         new UnityEngine.Vector2(1920, 1080), new UnityEngine.Vector2(1920, 1200),
                         new UnityEngine.Vector2(2560, 1440), new UnityEngine.Vector2(1024, 768)
                     })
            {
                float scale = MVDHUD.LayoutScale(size.x, size.y);
                var origin = MVDHUD.LayoutOrigin(size.x, size.y);
                Assert.That(origin.x, Is.GreaterThanOrEqualTo(0f), size + " 左边露白");
                Assert.That(origin.y, Is.GreaterThanOrEqualTo(0f), size + " 上边露白");
                Assert.That(origin.x * 2f + 1440f * scale, Is.LessThanOrEqualTo(size.x + .01f), size + " 右边超出");
                Assert.That(origin.y * 2f + 900f * scale, Is.LessThanOrEqualTo(size.y + .01f), size + " 下边超出");
            }
        }
    }
}
