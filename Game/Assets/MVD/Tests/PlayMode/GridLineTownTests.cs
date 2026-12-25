using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// F09：正式图里的连线面板。游戏取景时整块板都在画面里、端子刻字清楚；
    /// Esc 只关一次面板，关完回到探索，不会顺手弹出暂停菜单。
    /// </summary>
    public sealed class GridLineTownTests
    {
        const string SceneName = "Town";
        const string TavernPanel = "grid.tavern";
        /// <summary>与 AlphaMainlineFlow.UseContent 给连线面板取景时用的数值一致。</summary>
        const float FramingFov = 40f, FramingFill = .58f;

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RepairF09"));

        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInput;
        Keyboard keyboard;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Directory.CreateDirectory(Folder);
            AlphaProgressFile.Path = Path.Combine(Folder, "save_" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            AlphaProgressFile.Delete();
            for (int slot = 1; slot <= AlphaProgressFile.ManualSlotCount; slot++)
                File.Delete(Path.Combine(Folder, Path.GetFileNameWithoutExtension(AlphaProgressFile.Path) + ".slot-" + slot + ".json"));
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInput;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PartitionMarkersFacePlayerAndTavernRouteSolves()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            var flow=Object.FindAnyObjectByType<AlphaMainlineFlow>();
            foreach(var id in new[]{"grid.anthony", TavernPanel})
            {
                var panel=flow.Content.Single(station=>station.Id==id).Grid;
                Assert.IsTrue(panel.FramePose(FramingFov,FramingFill,out var eye,out _));
                var pieces=panel.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r=>r.name=="Boundary marker" || r.name=="Boundary outline").ToArray();
                var layout=panel.Layout;
                for(int i=0;i<layout.Cells.Length;i++)
                {
                    int color=layout.Cells[i];
                    if(color<0) continue;
                    var node=new Vector2Int(i%layout.Width,i/layout.Width);
                    var center=(panel.WorldNode(node)+panel.WorldNode(node+Vector2Int.one))*.5f;
                    var direction=(center-eye).normalized;
                    float closest=float.PositiveInfinity;
                    MeshRenderer visible=null;
                    foreach(var piece in pieces)
                    {
                        var inverse=piece.transform.worldToLocalMatrix;
                        var ray=new Ray(inverse.MultiplyPoint3x4(eye),inverse.MultiplyVector(direction));
                        if(!piece.localBounds.IntersectRay(ray,out var distance)) continue;
                        float depth=Vector3.Distance(eye,piece.transform.TransformPoint(ray.GetPoint(distance)));
                        if(depth>=closest) continue;
                        closest=depth;
                        visible=piece;
                    }
                    Assert.IsNotNull(visible,id+" "+node);
                    Assert.AreEqual("Boundary marker",visible.name,id+" "+node);
                    Assert.AreEqual(color==1?"BoundaryBlack":"BoundaryWhite",visible.sharedMaterial.name,id+" "+node);
                }
                if(id!=TavernPanel) continue;
                var rules=new GridLineRules(layout);
                var point=layout.Routes[0].Start;
                foreach(char step in "↑→↑↑→↑→↓↓←↓→↓")
                {
                    point+=step switch { '↑'=>Vector2Int.up, '→'=>Vector2Int.right, '←'=>Vector2Int.left, _=>Vector2Int.down };
                    Assert.IsTrue(rules.TryStep(0,point),point.ToString());
                }
                Assert.IsTrue(rules.IsSolved());
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EveryPanelFitsTheViewWhenTheGameFramesIt()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return null;
            var panels = Object.FindObjectsByType<GridLinePanel>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Assert.That(panels.Length, Is.GreaterThanOrEqualTo(2), "正式图应至少有巨钟和酒馆两块连线面板");
            var probe = new GameObject("Framing probe").AddComponent<Camera>();
            probe.enabled = false;
            try
            {
                foreach (var panel in panels)
                {
                    string name = panel.name;
                    Assert.That(panel.FramePose(FramingFov, FramingFill, out var position, out var rotation), Is.True, name + " 算不出取景");
                    probe.transform.SetPositionAndRotation(position, rotation);
                    probe.fieldOfView = FramingFov;
                    foreach (float aspect in new[] { 16f / 9f, 16f / 10f, 4f / 3f, 21f / 9f })
                    {
                        probe.aspect = aspect;
                        foreach (var renderer in panel.GetComponentsInChildren<Renderer>())
                        {
                            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer is ParticleSystemRenderer) continue;
                            if (renderer is LineRenderer line && line.positionCount == 0) continue;
                            var bounds = renderer.bounds;
                            for (int corner = 0; corner < 8; corner++)
                            {
                                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                                var viewport = probe.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                                Assert.That(viewport.z, Is.GreaterThan(probe.nearClipPlane), name + " 的 " + renderer.name + " 跑到了相机后面");
                                Assert.That(viewport.x, Is.InRange(0f, 1f), name + " 的 " + renderer.name + " 被画面左右裁掉（宽高比 " + aspect + "）");
                                Assert.That(viewport.y, Is.InRange(0f, 1f), name + " 的 " + renderer.name + " 被画面上下裁掉（宽高比 " + aspect + "）");
                            }
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(probe.gameObject);
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EscClosesTheTavernPanelOnceAndLeavesThePauseMenuClosed()
        {
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            // 酒馆的锁轮到它所在的那一段才开。
            yield return AlphaContentTests.AdvanceTo(flow, "tavern.door");
            flow.Input.Clear();
            flow.Game.SetMode(GameplayMode.Explore);
            var station = flow.Content.FirstOrDefault(item => item != null && item.Id == TavernPanel && item.Grid != null);
            Assert.That(station, Is.Not.Null, "正式图应有酒馆连线面板这一站");
            var grid = station.Grid;
            int closed = 0;
            grid.OnClosed.AddListener(() => closed++);

            flow.UseContent(station);
            yield return null;
            Assert.That(grid.IsOpen, Is.True, "正式图应能打开酒馆的连线面板");
            Assert.That(flow.Input.TopOwner, Is.EqualTo(TavernPanel));
            Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Inspect));
            var view = flow.Player.View;
            foreach (Transform label in grid.Face.Find("Terminal labels"))
            {
                var mesh = label.GetComponent<TextMesh>();
                Assert.That(mesh.font.name, Is.EqualTo("Huiwenmincho-improved"), "端子刻字应和新界面用同一套字体");
                Assert.That(mesh.fontSize, Is.GreaterThanOrEqualTo(GridLinePlayTests.EmHeightOnScreen(view, mesh)), label.name + " 的字形像素不够，近景会发糊");
                var viewport = view.WorldToViewportPoint(label.position);
                Assert.That(viewport.x, Is.InRange(.02f, .98f), label.name + " 被画面边缘裁掉");
                Assert.That(viewport.y, Is.InRange(.02f, .98f), label.name + " 被画面边缘裁掉");
            }
            yield return Snap(view, "10-tavern-panel");

            yield return Press(Key.Escape);
            Assert.That(grid.IsOpen, Is.False, "Esc 应收起面板");
            Assert.That(closed, Is.EqualTo(1), "OnClosed 只处理一次");
            Assert.That(flow.Input.Depth, Is.EqualTo(0), "关掉面板后输入层应清空");
            Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Explore), "关掉谜题后应回到探索");
            var hud = Object.FindAnyObjectByType<FigmaHud>();
            if (hud != null)
                Assert.That(hud.transform.Find("PauseMenu").gameObject.activeSelf, Is.False, "关掉谜题的这一次 Esc 不该顺手弹出暂停菜单");

            // 再按一次 Esc 才轮到暂停菜单。
            yield return Press(Key.Escape);
            Assert.That(flow.Game.Mode, Is.EqualTo(GameplayMode.Pause), "关掉面板之后 Esc 应照常打开暂停菜单");
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        static IEnumerator SettleStory(AlphaStoryDirector director, string stage)
        {
            Assert.IsNotNull(director);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (director.Dialogue.IsPlaying) director.Dialogue.Advance();
                yield return null;
                if (!director.Busy && director.StageId == stage) yield break;
            }
            Assert.Fail($"剧情应进入 {stage}，当前阶段为 {director.StageId}。");
        }

        static IEnumerator Snap(Camera camera, string name)
        {
            var target = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            try
            {
                camera.targetTexture = target;
                yield return null;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = active;
                camera.targetTexture = previousTarget;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }
    }
}
