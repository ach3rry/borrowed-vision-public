#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class GridLinePlayTests
    {
        const string ScenePath = "Assets/MVD/Scenes/Examples/GridLineWorkshop.unity";
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode route;

        [SetUp]
        public void RouteInput()
        {
            background = InputSystem.settings.backgroundBehavior;
            route = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = route;
        }

        [UnityTest]
        public IEnumerator RepairTracksBlockInvalidEdgesAndAllowRetracingAndFastDrags()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var workshop = Object.FindAnyObjectByType<GridLineWorkshop>();
            var panel = workshop.Active;
            var board = panel.transform.Find("Chamfered enamel board");
            Assert.That(board.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            Assert.That(board.GetComponent<MeshRenderer>().sharedMaterial.name, Is.EqualTo("ClockGreenVitreousEnamel"));
            Assert.That(panel.Layout.Rule, Is.EqualTo(GridLineRule.RequiredPath));
            StringAssert.Contains("金色标记", panel.Instruction);
            StringAssert.DoesNotContain("白环", panel.Instruction);
            var markers = panel.GetComponentsInChildren<MeshFilter>(true)
                .Where(filter => filter.name == "Required node").ToArray();
            Assert.That(markers.Length, Is.EqualTo(1), "维修面板只有一个必经点");
            Assert.That(markers[0].sharedMesh, Is.Not.Null, "必经点六边形必须引用持久化 Mesh");
            Assert.That(panel.GetComponentsInChildren<Transform>(true).Any(t => t.name is "Track junction" or "Black terminal pin"),
                Is.False, "巨钟面板不应有普通节点圆盘或黑色针头");
            var labels = panel.Face.Find("Terminal labels");
            Assert.That(labels.GetChild(0).GetComponent<MeshRenderer>().enabled, Is.True, "面板应能从近景看到起点刻字");
            Assert.That(panel.StepSound.name, Is.EqualTo("TerminalContact"));
            Assert.That(panel.SolvedSound.name, Is.EqualTo("TerminalLatch"));
            Assert.That(workshop.ClockMechanism.clip.name, Is.EqualTo("ClockMechanism"));
            Assert.That(workshop.ClockChimes.name, Is.EqualTo("ClockThreeChimes"));
            Assert.That(workshop.ClockMechanism.isPlaying, Is.False, "停摆时机械音应静止");
            Assert.That(workshop.GetComponentInChildren<Canvas>().planeDistance, Is.GreaterThan(workshop.View.nearClipPlane));
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                int solved = 0;
                panel.OnSolved.AddListener(() => solved++);
                yield return Drag(mouse, workshop, 0, 0, 0, 1);
                Assert.That(panel.Rules.Path(0).Count, Is.EqualTo(1), "修理面板不可穿越缺失的导槽");
                yield return Drag(mouse, workshop, 0, 0, 1, 0, 1, 1, 1, 0);
                Assert.That(panel.Rules.Path(0).Count, Is.EqualTo(2), "缩回一步应移除最后一段");
                yield return Tap(keyboard, Key.R);
                yield return Drag(mouse, workshop, 0, 0, 1, 0, 1, 1, 3, 1, 3, 2);
                Assert.That(panel.Rules.EndpointsReached, Is.True);
                Assert.That(panel.Solved, Is.False, "绕过必经接点的通路不可成功");
                StringAssert.Contains("1 个金色标记", panel.Feedback, "漏点时应报剩余数量");
                StringAssert.DoesNotContain("混了两种颜色", panel.Feedback, "巨钟不应提示黑白分界");
                yield return Tap(keyboard, Key.R);
                yield return Drag(mouse, workshop, 0, 0, 1, 0, 1, 2, 3, 2);
                Assert.That(panel.Solved, Is.True, "跨越两格的单次鼠标更新仍须沿导槽经过中间节点");
                Assert.That(panel.RequiredMarkers[0].sharedMaterial.name, Is.EqualTo("ClockRequiredPassed"),
                    "走过的必经点应换成亮金");
                Assert.That(solved, Is.EqualTo(1));
                Assert.That(workshop.ClockMechanism.isPlaying, Is.True, "通过巨钟维修后恢复机械循环");
                yield return Tap(keyboard, Key.Escape);
                Assert.That(panel.IsOpen, Is.False);
                Assert.That(workshop.ClockMechanism.isPlaying, Is.False, "离开巨钟面板停止局部试听");
                yield return Tap(keyboard, Key.Digit1);
                Assert.That(panel.IsOpen && panel.Solved, Is.True);
                Assert.That(solved, Is.EqualTo(1));
                Capture(workshop.View, "01-clock-panel.png");
                panel.RestoreSolved(false);
                panel.RestoreSolved(true);
                Assert.That(panel.LatchedPlate.activeSelf && panel.ConnectedIndicator.activeSelf, Is.True);
                Assert.That(panel.Traces[0].enabled, Is.False, "恢复的进度使用关闭的舱盖，不能呈现空导槽");
                Assert.That(labels.gameObject.activeSelf, Is.False, "闭合舱盖应挡住所有端子刻字");
                Assert.That(solved, Is.EqualTo(1), "载入进度不应重新发出成功事件");
                Capture(workshop.View, "03-clock-panel-restored.png");
                panel.RestoreSolved(false);
                Assert.That(panel.LatchedPlate.activeSelf || panel.ConnectedIndicator.activeSelf, Is.False);
                Assert.That(panel.Traces[0].enabled, Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator ResidenceAndEitherTavernStartSeparateColorsWithOneLine()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var workshop = Object.FindAnyObjectByType<GridLineWorkshop>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Tap(keyboard, Key.Digit2);
                var residence = workshop.Active;
                yield return Drag(mouse, workshop, 0, 0, 0, 1, 0, 2, 0, 3, 1, 3, 2, 3, 3, 3);
                Assert.That(residence.Rules.EndpointsReached, Is.True);
                Assert.That(residence.Solved, Is.False, "接到了终点但分区有两种颜色");
                yield return Tap(keyboard, Key.R);
                yield return Drag(mouse, workshop, 0, 0, 1, 0, 1, 1, 1, 2, 0, 2, 0, 3, 1, 3, 2, 3, 2, 2, 3, 2, 3, 3);
                Assert.That(residence.Solved, Is.True);

                yield return Tap(keyboard, Key.Digit3);
                var tavern = workshop.Active;
                Assert.That(tavern.Rules.RouteCount, Is.EqualTo(1));
                int solved = 0;
                tavern.OnSolved.AddListener(() => solved++);
                yield return Drag(mouse, workshop, 0, 0, 3, 0);
                Assert.That(tavern.Rules.EndpointsReached, Is.True);
                Assert.That(tavern.Solved, Is.False, "连到终点但颜色没有分开");

                // Figma 原稿在 (2,4) 还有一个起点；审阅 D-002 后正式题面只保留左下起点，
                // 按在那里不应把线路换到一个无解起点。
                yield return Tap(keyboard, Key.R);
                yield return Drag(mouse, workshop, 2, 4, 3, 4);
                Assert.That(tavern.Rules.Path(0)[0], Is.EqualTo(new Vector2Int(0, 0)), "非起点不能改换线路起点");
                Assert.That(tavern.Rules.Path(0).Count, Is.EqualTo(1));
                Assert.That(tavern.Solved, Is.False);
                yield return Drag(mouse, workshop, 0, 0, 0, 1, 1, 1, 1, 2, 1, 3, 2, 3, 2, 4, 3, 4, 3, 3, 3, 2, 2, 2, 2, 1, 3, 1, 3, 0);
                Assert.That(tavern.Rules.Path(0)[0], Is.EqualTo(new Vector2Int(0, 0)));
                Assert.That(tavern.Solved, Is.True);
                Assert.That(solved, Is.EqualTo(1));
                Capture(workshop.View, "02-tavern-panel.png");
                yield return Tap(keyboard, Key.Escape);
                yield return Tap(keyboard, Key.Digit3);
                Assert.That(tavern.IsOpen && tavern.Solved, Is.True);
                Assert.That(solved, Is.EqualTo(1));
                tavern.RestoreSolved(false);
                tavern.RestoreSolved(true);
                Assert.That(tavern.LatchedPlate.activeSelf && tavern.ConnectedIndicator.activeSelf, Is.True);
                Assert.That(solved, Is.EqualTo(1), "读档不会重复触发开门");
                tavern.RestoreSolved(false);
                yield return Tap(keyboard, Key.R);
                yield return Drag(mouse, workshop, 0, 0, 0, 1, 1, 1, 1, 2, 1, 3, 2, 3, 2, 4, 3, 4, 3, 3, 3, 2, 2, 2, 2, 1, 3, 1, 3, 0);
                Assert.That(tavern.Solved, Is.True);
                Assert.That(solved, Is.EqualTo(2));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator TerminalLabelsUseTheInterfaceFontAndStayCrisp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var workshop = Object.FindAnyObjectByType<GridLineWorkshop>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                foreach (Key key in new[] { Key.Digit1, Key.Digit2, Key.Digit3 })
                {
                    yield return Tap(keyboard, key);
                    var panel = workshop.Active;
                    var labels = panel.Face.Find("Terminal labels");
                    int expected = panel.ShowTerminalGlyphs
                        ? panel.Rules.RouteCount * 2 + (panel.Layout.AlternateStarts?.Length ?? 0) : 0;
                    Assert.That(labels.childCount, Is.EqualTo(expected),
                        panel.ShowTerminalGlyphs ? "巨钟面板：每条线路一个起点一个终点，备选起点各一个"
                        : "住宅和酒馆按 Figma 只画端点形状，不刻「起」「终」");
                    foreach (Transform label in labels)
                    {
                        var mesh = label.GetComponent<TextMesh>();
                        Assert.That(mesh.font.name, Is.EqualTo("Huiwenmincho-improved"), "端子刻字应和新界面用同一套字体");
                        Assert.That(mesh.fontSize, Is.GreaterThanOrEqualTo(EmHeightOnScreen(workshop.View, mesh)), label.name + " 的字形像素不够，近景会发糊");
                        var viewport = workshop.View.WorldToViewportPoint(label.position);
                        Assert.That(viewport.x, Is.InRange(.02f, .98f), label.name + " 被画面边缘裁掉");
                        Assert.That(viewport.y, Is.InRange(.02f, .98f), label.name + " 被画面边缘裁掉");
                    }
                    Capture(workshop.View, "04-labels-panel-" + key + ".png");
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>一个字在屏幕上占多少像素高（TextMesh 的字高 = 字号 × characterSize × 0.1）。</summary>
        internal static float EmHeightOnScreen(Camera view, TextMesh mesh)
        {
            float half = mesh.characterSize * mesh.fontSize * .05f;
            Vector3 top = mesh.transform.position + view.transform.up * half;
            Vector3 bottom = mesh.transform.position - view.transform.up * half;
            return Vector2.Distance(view.WorldToScreenPoint(top), view.WorldToScreenPoint(bottom));
        }

        static IEnumerator Drag(Mouse mouse, GridLineWorkshop workshop, params int[] xy)
        {
            Vector2 position = default;
            for (int i = 0; i < xy.Length; i += 2)
            {
                position = workshop.View.WorldToScreenPoint(workshop.Active.WorldNode(new Vector2Int(xy[i], xy[i + 1])));
                if (i == 0)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
                    yield return null;
                }
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState { position = position });
            yield return null;
            yield return null;
        }

        static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static void Capture(Camera view, string filename)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/GridLineWorkshop"));
            Directory.CreateDirectory(folder);
            var target = RenderTexture.GetTemporary(1440, 900, 24);
            var prior = view.targetTexture;
            var active = RenderTexture.active;
            var image = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            try
            {
                view.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, filename), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = prior;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }
    }
}
#endif
