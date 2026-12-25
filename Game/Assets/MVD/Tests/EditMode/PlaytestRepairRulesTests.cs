using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Tests
{
    /// <summary>12 月 17 日试玩反馈修复包的纯数据/来源契约（2026-12-17）。</summary>
    public sealed class PlaytestRepairRulesTests
    {
        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, "缺少正式资产 " + path);
            return asset;
        }

        [Test]
        public void Diary_HasTwoPagesAndClueOnlyAtTheDiagramPage()
        {
            var diary = Load<ItemDocumentData>("Assets/MVD/Resources/Puzzles/Doc_Diary.asset");
            Assert.AreEqual(2, diary.Pages.Length, "§7.5 的两类信息 → 两页：目击记录 + 教堂盒记录");
            Assert.AreEqual(2, diary.PageImages.Length, "PageImages 必须与 Pages 等长");
            Assert.IsNull(diary.PageImages[0], "第一页只有文字");
            Assert.IsNotNull(diary.PageImages[1], "第二页使用生成的教堂盒目标图");
            Assert.AreEqual(2, diary.PageClueIds.Length);
            Assert.IsTrue(string.IsNullOrEmpty(diary.PageClueIds[0]));
            Assert.AreEqual("clue.box_projection", diary.PageClueIds[1]);
            Assert.IsFalse(diary.Pages.Any(p => p.Contains("如果我哪天忘了怎么开盒")), "第三页及签名应删除");
            var clue = Load<Sprite>("Assets/MVD/Resources/Puzzles/Doc_Diary_Clue.png");
            Assert.AreSame(clue, diary.PageImages[1], "第二页插图应来自同源 Doc_Diary_Clue.png");
            var box = Load<BoxProjectionData>("Assets/MVD/Resources/Puzzles/Box_ChurchKey.asset");
            Assert.IsFalse(box.TargetVisibleFromStart);
            Assert.IsFalse(diary.RevealClueIds.Contains("clue.box_projection"), "线索只随第二页展示，不应在翻开第一页时全量发放");
        }

        [Test]
        public void Bible_HasTheThreeDialogueCandidatesInOrder_WithUniformOriginalArt()
        {
            var bible = Load<ItemDocumentData>("Assets/MVD/Resources/Puzzles/Doc_Bible.asset");
            Assert.AreEqual(3, bible.Pages.Length, "§7.9 三名圣经人物");
            CollectionAssert.AreEqual(new[] { "摩西", "约伯", "亚伯拉罕" },
                bible.Pages.Select(p => p.Split('\n')[0].Trim()).ToArray());
            Assert.IsFalse(bible.Pages.Any(p => p.Contains("约拿")), "约拿不属于正式三选一，不能留在正式题册");
            foreach (var person in new[] { "Job", "Moses", "Abraham" })
                Assert.That(Resources.Load<Texture2D>("UI/Figma/Read/" + person), Is.Not.Null, "圣经人物插图：" + person);
            var job = Resources.Load<Texture2D>("UI/Figma/Read/Job");
            var abraham = Resources.Load<Texture2D>("UI/Figma/Read/Abraham");
            Assert.AreEqual(job.height, abraham.height, "亚伯拉罕沿用原稿相同大小的宗教版画");
            Assert.AreEqual("doc.bible", bible.Id);
        }

        [Test]
        public void StoryTexts_FollowTheApprovedRepairWording_WithoutAddingNewDialogue()
        {
            var call = Load<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/D_call.intro.asset");
            Assert.AreEqual("得用那台电话向镇中心报告。", call.Lines.Single().Text);

            foreach (var file in new[] { "D_bishop.1.asset", "D_bishop.1b.asset" })
            {
                var script = Load<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/" + file);
                var label = file.Contains("1b") ? "bishop.leave2" : "bishop.leave";
                var leave = script.Lines.Single(l => l.Label == label);
                Assert.AreEqual("我可以翻一翻伊万给的那个本子。", leave.Text, "暂时离开分支的独白原句");
            }

            var god = Load<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/D_god.asset");
            var choiceLine = god.Lines.Single(l => l.Choices != null && l.Choices.Any(c => c.Goto == "god.cc"));
            Assert.AreEqual("我不知道修好巨钟究竟是不是正确的决定", choiceLine.Choices.Single(c => c.Goto == "god.cc").Text);
            Assert.AreEqual("你不必等到理解世间的一切，才决定自己今天该做什么。",
                god.Lines.Single(l => l.Label == "god.cc").Text, "god.cc 的回答不能动");

            var intro = Load<AlphaDialogueScript>("Assets/MVD/Resources/AlphaStory/D_church.key.intro.asset");
            Assert.AreEqual(1, intro.Lines.Length, "钥匙盒首次主动交互只剩一句观察，不直接点破日记");
            Assert.AreEqual("这个结构……和安东尼的积木盒很像。", intro.Lines[0].Text);
        }

        [Test]
        public void StoryStage_ChurchKeyDoesNotAutoPlayIntro_AndUsesMinimalHint()
        {
            var story = Load<AlphaStoryData>("Assets/MVD/Resources/AlphaStory/AlphaStory.asset");
            var stage = story.Stages.Single(s => s.Id == "church.key");
            Assert.IsNull(stage.Intro, "钥匙盒独白改由玩家主动使用盒子触发");
            Assert.AreEqual("寻找教堂内室的钥匙", stage.StepTitle);
            Assert.AreEqual("寻找教堂内室的钥匙。", stage.Hint);
            Assert.AreEqual("box.church_key", stage.Require.Id);
            Assert.That(stage.LockedLine, Is.Null.Or.Empty);
        }

        [Test]
        public void TitleScene_HasExactlyOneBlackBaseCameraAndListener_AndBuildOnlyLoadsFormalScenes()
        {
            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Title.unity", OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());
            var cameras = UnityEngine.Object.FindObjectsByType<Camera>(UnityEngine.FindObjectsSortMode.None);
            Assert.AreEqual(1, cameras.Length, "Title 只能有一台有效 Base Camera");
            var camera = cameras[0];
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.AreEqual(Color.black, camera.backgroundColor);
            Assert.AreEqual(0, camera.cullingMask);
            Assert.AreEqual(0, camera.targetDisplay);
            Assert.IsFalse(camera.allowHDR || camera.allowMSAA);
            Assert.IsNotNull(camera.GetComponent<AudioListener>(), "Title 的 AudioListener 挂在唯一相机上");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AudioListener>(UnityEngine.FindObjectsSortMode.None).Length);

            var scenes = EditorBuildSettings.scenes;
            CollectionAssert.AreEquivalent(new[] { "Assets/MVD/Scenes/Title.unity", "Assets/MVD/Scenes/Town.unity" },
                scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), "正式构建只含 Title/Town");
            Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath("Assets/MVD/Scenes/Town_MVD_V03.unity"), "旧 V03 保留为源码历史，但不在构建列表");
            Assert.AreEqual(-1, SceneUtility.GetBuildIndexByScenePath("Assets/MVD/Scenes/Examples/RotaryPhoneWorkshop.unity"), "工坊不得进入正式构建");
        }

        [Test]
        public void TownStation_ChurchBoxHasNoAutomaticTargetRevealClue()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var flow = UnityEngine.Object.FindAnyObjectByType<AlphaMainlineFlow>(FindObjectsInactive.Include);
            Assert.IsNotNull(flow, "Town 应有 AlphaMainlineFlow");
            var station = flow.Content.Single(s => s.Id == "box.church_key");
            Assert.IsTrue(string.IsNullOrEmpty(station.RevealIfClue), "教堂盒不得因读线索自动 RevealTarget");
            Assert.IsInstanceOf<BoxProjectionPuzzle>(station.Panel);
            Assert.AreEqual("item.church_key", station.RewardId);
            Assert.IsFalse(((BoxProjectionPuzzle)station.Panel).Data.TargetVisibleFromStart);
        }
    }
}