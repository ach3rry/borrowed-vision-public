// TownCompact 4.8：引导请求状态机回归——超时取消、叠层抑制取消、按需重请求。
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Group9.MVD;
using Group9.MVD.Guidance;

namespace Group9.MVD.Tests
{
    public sealed class GuidanceStateTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator RequestExpires_CancelsOnSuppression_AndRequiresReRequest()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            for (int i = 0; i < 5; i++) yield return null;
            var controller = Object.FindAnyObjectByType<TownGuidanceController>();
            Assert.IsNotNull(controller, "正式 Town 应带引导控制器（IntegrationBatch/TownGuidanceBake 落盘）");
            controller.Profile = ScriptableObject.CreateInstance<GuidanceVisualProfile>();
            controller.Profile.RequestSeconds = .6f;   // 缩短期限以便实测超时

            // 未请求时为 Hidden。
            Assert.IsFalse(controller.Requested, "初始不应处于请求态");

            // 发起请求 → Requested，且期限在走。
            controller.RequestToggle();
            Assert.IsTrue(controller.Requested, "按 G 后应处于请求态");
            Assert.Greater(controller.RemainingRequestSeconds, 0f, "请求应有剩余期限");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.IsFalse(controller.Requested, "8 秒期限（此处 0.6s）到点应自动取消请求");

            // 叠层抑制：请求进行中压入叠层必须真正取消（恢复探索后要重新请求）。
            controller.RequestToggle();
            Assert.IsTrue(controller.Requested);
            var owner = new object();
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "Town 应有主线流程");
            Assert.IsNotNull(flow.Input, "Town 应有输入协调器");
            Assert.IsTrue(flow.Input.Push("guidance-test", GameplayMode.Inspect, null, owner), "测试叠层应能压入");
            yield return null;
            yield return null;
            Assert.IsFalse(controller.Requested, "叠层抑制应取消请求，退出后不得冒旧路线");
            flow.Input.Pop();
            yield return null;
            Assert.IsFalse(controller.Requested, "抑制解除后按需模式要求重新请求");
        }
    }
}
