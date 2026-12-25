using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>12 月 17 日修复包的 PlayMode 合同：获得通知排队、对话多行选项、教堂盒首次主动交互。</summary>
    public sealed class PlaytestRepairPlayTests
    {
        AlphaContentTests host;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            host = new AlphaContentTests();
            yield return host.Load();
        }

        [TearDown]
        public void Cleanup() => host.Cleanup();

        [UnityTest, Timeout(120000)]
        public IEnumerator Receipt_IsQueuedDuringBlockedState_AndShownOnlyInExplore()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow);
            flow.Game.SetMode(GameplayMode.Explore);
            yield return null;
            var bible = Resources.Load<ItemDocumentData>("Puzzles/Doc_Bible");
            var newspaper = Resources.Load<ItemDocumentData>("Puzzles/Doc_Newspaper");
            Assert.IsNotNull(bible);
            Assert.IsNotNull(newspaper);
            Assert.IsFalse(flow.Inventory.Documents.Contains(bible), "测试前不应已经拿走圣经");
            Assert.IsFalse(flow.Inventory.Documents.Contains(newspaper), "测试前不应已经拿走报纸副本");

            Assert.IsTrue(flow.Bag.Open(flow.Player.View), "打开背包（阅读阻塞态）");
            yield return null;
            Assert.IsTrue(flow.Bag.IsOpen);
            Assert.IsTrue(flow.Inventory.Record(bible), "记录圣经应触发一次 ItemAcquired");
            yield return null;
            var acquired = flow.Bag.transform.Find("ItemAcquired");
            Assert.IsTrue(acquired == null || !acquired.gameObject.activeInHierarchy,
                "背包/阅读期间通知必须缓存，不能盖住正文");
            flow.Bag.Close();
            yield return null;
            yield return null;
            var receipt = flow.Bag.transform.Find("ItemAcquired/Receipt");
            Assert.IsNotNull(receipt, "退出阅读回到探索后应创建并显示缓存的获得通知");
            Assert.IsTrue(receipt.gameObject.activeInHierarchy, "退出阅读后通知应出现");
            Assert.AreEqual("圣经人物", receipt.Find("Name").GetComponent<Text>().text);
            Assert.AreEqual(266.4f, ((RectTransform)receipt).rect.width, .05f, "BV-02/03 Figma 266.4 宽");
            Assert.AreEqual(99.6f, ((RectTransform)receipt).rect.height, .05f, "BV-02/03 Figma 99.6 高");

            // 打开背包会立即收起通知；关掉后剩余显示时间不被阻塞耗时偷走。
            Assert.IsTrue(flow.Bag.Open(flow.Player.View));
            yield return null;
            Assert.IsFalse(receipt.gameObject.activeInHierarchy, "打开背包时通知不能还盖在阅读界面上");
            flow.Bag.Close();
            yield return null;
            yield return null;
            Assert.IsTrue(receipt.gameObject.activeInHierarchy, "关闭背包返回探索后通知恢复");

            // 通知显示期间又得第二件物品：不替换当前通知，等当前 3.6 秒结束后按序显示。
            Assert.IsTrue(flow.Inventory.Record(newspaper));
            Assert.AreEqual("圣经人物", receipt.Find("Name").GetComponent<Text>().text);
            float deadline = Time.realtimeSinceStartup + 6f;
            while (receipt.Find("Name").GetComponent<Text>().text != "镇报（副本）" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual("镇报（副本）", receipt.Find("Name").GetComponent<Text>().text,
                "前一张通知结束后应按序显示报纸副本通知");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator DialogueChoices_AllMeasureToFit_WithoutOverlap_At432Width()
        {
            var cameraObject = new GameObject("ChoiceLayoutCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            cameraObject.transform.position = Vector3.zero;
            var hud = new AlphaDialogueHud(camera, cameraObject.transform);
            int choiceLines = 0; int longest = 0; AlphaDialogueLine longestLine = null;
            try
            {
                foreach (var script in Resources.LoadAll<AlphaDialogueScript>("AlphaStory"))
                {
                    foreach (var line in script.Lines)
                    {
                        if (line == null || line.Choices == null || line.Choices.Length == 0) continue;
                        choiceLines++;
                        hud.Present(line, 0, 1);
                        hud.SetRevealed(line.Text.Length);
                        hud.SetChoices(line.Choices, null);
                        yield return null;
                        var choiceRoot = cameraObject.transform.Find("AlphaDialogueHud/Choices");
                        var rows = choiceRoot.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToArray();
                        Assert.AreEqual(line.Choices.Length, rows.Length, "每个选项都应有一行");
                        for (int i = 0; i < rows.Length; i++)
                        {
                            var rect = (RectTransform)rows[i];
                            var text = rows[i].Find("Text").GetComponent<Text>();
                            longest = Mathf.Max(longest, text.text.Length);
                            if (text.text.Replace("\n", "").Length >= 18) longestLine = line;
                            Assert.LessOrEqual(text.preferredHeight, rect.rect.height + .5f,
                                "选项文字完整落在自己的行内（不被裁切）：" + text.text);
                            Assert.GreaterOrEqual(rect.rect.height, 36f);
                            Assert.AreEqual(line.Style == AlphaLineStyle.Narration ? 952f : 432f,
                                text.rectTransform.rect.width, .1f, "Figma ChoiceText 432 / 旁白 952");
                            if (i > 0)
                            {
                                var prev = (RectTransform)rows[i - 1];
                                var prevBottom = prev.anchoredPosition.y - prev.rect.height * .5f;
                                var curTop = rect.anchoredPosition.y + rect.rect.height * .5f;
                                Assert.LessOrEqual(curTop, prevBottom + .01f, "相邻选项不得重叠：" + line.Text);
                                Assert.GreaterOrEqual(prevBottom - curTop, 7.5f, "选项间保留 8px 间距");
                            }
                        }
                        hud.SetChoices(null, null);
                    }
                }
                Assert.AreEqual(12, choiceLines, "现在有 12 条带选项的对白要过布局检查");
                Assert.GreaterOrEqual(longest, 18, "最长选项（18 字，无句号）必须经过实测");
                Assert.IsNotNull(longestLine);
                yield return null;
                hud.Present(longestLine, 0, 1);
                hud.SetChoices(new[] { new AlphaDialogueChoice { Text = new string('长', 40) } }, null);
                yield return null;
                var multiRoot = cameraObject.transform.Find("AlphaDialogueHud/Choices");
                var multiRow = multiRoot.Cast<Transform>().First(x => x != null && x.gameObject.activeSelf);
                var multiText = multiRow.Find("Text").GetComponent<Text>();
                Assert.Greater(((RectTransform)multiRow).rect.height, 36.5f, "超过 432px 的文本必须按实际 preferredHeight 撑高");
                Assert.LessOrEqual(multiText.preferredHeight, ((RectTransform)multiRow).rect.height + .5f,
                    "人工加长的文本也必须完整落在自己的行内，不得溢到下一选项");
                hud.SetChoices(null, null);
            }
            finally
            {
                Object.Destroy(cameraObject);
            }
        }
    }
}
