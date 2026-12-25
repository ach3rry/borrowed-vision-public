using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    public sealed class TitleEntryTests
    {
        string originalSave;

        [SetUp]
        public void UseTestSave()
        {
            AlphaPuzzleRuntime.ResetSession();
            originalSave = AlphaProgressFile.Path;
            var folder = Path.Combine(Application.dataPath, "../Logs/FigmaConfirmation");
            Directory.CreateDirectory(folder);
            AlphaProgressFile.Path = Path.Combine(folder, System.Guid.NewGuid().ToString("N") + ".json");
        }

        [TearDown]
        public void RestoreSave()
        {
            AlphaPuzzleRuntime.ResetSession();
            AlphaProgressFile.Delete();
            File.Delete(AlphaProgressFile.BackupOf(AlphaProgressFile.Path));
            AlphaProgressFile.Path = originalSave;
        }

        [UnityTest]
        public IEnumerator ConfirmationButtonsPreserveSaveUntilAccepted()
        {
            Assert.IsTrue(AlphaProgressFile.Save(new AlphaPuzzleState()));
            string original = File.ReadAllText(AlphaProgressFile.Path);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Assert.IsTrue(Cursor.visible);
            var cases = new[] { ("Btn_退出", "退出游戏"), ("Btn_开始", "覆盖存档"), ("Btn_继续", "读取存档") };
            foreach (var (button, heading) in cases)
            {
                Click(GameObject.Find(button));
                yield return null;
                var modal = Object.FindAnyObjectByType<FigmaConfirmationDialog>();
                Assert.IsNotNull(modal);
                var label = System.Array.Find(modal.GetComponentsInChildren<Text>(), item => item.name == "Title");
                Assert.AreEqual(heading, label.text);
                Assert.AreEqual("Huiwenmincho-improved", label.font.name);
                if (heading == "覆盖存档") CaptureTitle(modal.GetComponentInParent<SimpleTitleUI>(), "overwrite");
                Click(GameObject.Find("Cancel"));
                yield return null;
                Assert.IsNull(Object.FindAnyObjectByType<FigmaConfirmationDialog>());
                Assert.AreEqual(original, File.ReadAllText(AlphaProgressFile.Path));
            }
            Click(GameObject.Find("Btn_继续"));
            yield return null;
            Click(GameObject.Find("Confirm"));
            Assert.IsFalse(AlphaMainlineFlow.StartNewGameRequested);
            yield return WaitForScene("Town");
        }

        [UnityTest]
        public IEnumerator DamagedAutoSave_RequiresConsentAndRestoresBackupInTown()
        {
            var good = new AlphaPuzzleState();
            good.MarkSolved("grid.day1");
            good.AddEvent("outro.day1");
            Assert.IsTrue(AlphaProgressFile.Save(good));
            Assert.IsTrue(AlphaProgressFile.Save(new AlphaPuzzleState()));
            File.WriteAllText(AlphaProgressFile.Path, "{bad");
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            Click(GameObject.Find("Btn_继续"));
            yield return null;
            var dialog = Object.FindAnyObjectByType<FigmaConfirmationDialog>();
            Assert.AreEqual("恢复备份", dialog.transform.Find("Modal scrim/Panel/Title").GetComponent<Text>().text);
            Click(GameObject.Find("Cancel"));
            yield return null;
            Assert.AreEqual("{bad", File.ReadAllText(AlphaProgressFile.Path));
            Click(GameObject.Find("Btn_继续"));
            yield return null;
            Click(GameObject.Find("Confirm"));
            Assert.AreEqual("{bad", File.ReadAllText(AlphaProgressFile.Path));
            yield return WaitForScene("Town");
            Assert.IsTrue(AlphaPuzzleRuntime.Current.IsSolved("grid.day1"));
            Assert.IsTrue(AlphaProgressFile.Load().IsSolved("grid.day1"));
        }

        static void CaptureTitle(SimpleTitleUI title, string filename)
        {
            var canvas = title.GetComponent<Canvas>();
            var camera = new GameObject("UI capture camera").AddComponent<Camera>();
            var target = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Application.dataPath,
                    "../Logs/FigmaConfirmation/" + filename + ".png"), image.EncodeToPNG());
            }
            finally
            {
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Canvas.ForceUpdateCanvases();
                RenderTexture.active = active;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target);
            }
        }

        [UnityTest]
        public IEnumerator StartButtonReceivesPointerAndLoadsLayoutB()
        {
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            var start = GameObject.Find("Btn_开始");
            Assert.IsNotNull(start);
            var button = start.GetComponent<FigmaMenuButton>();
            Assert.IsTrue(button.Chosen && button.Stroke.enabled);
            Assert.AreEqual("MenuSelected", button.Stroke.sprite.texture.name);
            Click(start);
            Assert.IsNotNull(Object.FindAnyObjectByType<IrisTransition>(), "开始键应触发闭瞳转场");
            var title = Object.FindAnyObjectByType<SimpleTitleUI>();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!title.transform.Find("Loading") && Time.realtimeSinceStartup < deadline) yield return null;
            var board = title.transform.Find("Loading");
            Assert.IsNotNull(board);
            Assert.AreEqual("目之所及", board.Find("Title").GetComponent<Text>().text);
            var progress = board.Find("Progress").GetComponent<RectTransform>();
            float previous = 0;
            while (progress && progress.sizeDelta.x < 420 && Time.realtimeSinceStartup < deadline)
            {
                Assert.GreaterOrEqual(progress.sizeDelta.x, previous);
                previous = progress.sizeDelta.x;
                yield return null;
            }
            Assert.AreEqual(420, progress.sizeDelta.x);
            CaptureTitle(title, "loading");
            yield return WaitForScene("Town");
        }

        [UnityTest]
        public IEnumerator TitleHasNoWorkshopOrLegacyEntry_AndBuildOnlyLoadsFormalScenes()
        {
            yield return SceneManager.LoadSceneAsync("Title");
            yield return null;
            Assert.IsNull(GameObject.Find("Btn_旧版试玩"));
            Assert.IsNull(GameObject.Find("Btn_工坊试玩"));
            Assert.IsFalse(Application.CanStreamedLevelBeLoaded("Town_MVD_V03"), "旧版 V03 不得留在玩家构建列表");
            Assert.IsFalse(Application.CanStreamedLevelBeLoaded(AlphaWorkshopNavigation.Phone), "工坊试玩场景不得进玩家构建列表");
            Assert.IsFalse(AlphaWorkshopNavigation.Available, "正式构建不能把工坊入口算成可用");
            Assert.AreEqual("Title", SceneManager.GetActiveScene().name);
        }

        static void Click(GameObject button)
        {
            Assert.IsNotNull(button);
            Assert.IsNotNull(EventSystem.current);
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(
                    button.GetComponentInParent<Canvas>().worldCamera,
                    button.transform.TransformPoint(((RectTransform)button.transform).rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits);
            var target = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.AreSame(button, target, "按钮必须收到最上层图形的点击");
        }

        static IEnumerator WaitForScene(string scene)
        {
            var end = Time.realtimeSinceStartup + 20f;
            while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            yield return null;
        }
    }
}
