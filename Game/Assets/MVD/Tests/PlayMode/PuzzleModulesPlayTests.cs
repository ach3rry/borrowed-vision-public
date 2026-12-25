using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 谜题模块的真实运行验证（#73 / #78 / #77 / #8）。
    /// 每个用例自己搭最小场景：真相机、真组件、真帧循环，走打开→操作→完成→恢复→关闭的完整生命周期，
    /// 并把玩家视角画面写到 Game/Logs/PuzzleCapture（本机证据，不进仓库）。
    /// </summary>
    public sealed class PuzzleModulesPlayTests
    {
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode route;

        [SetUp]
        public void EnableBatchInput()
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

        static string CaptureDir
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "PuzzleCapture"));
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        static Camera MakeCamera(Vector3 at, Quaternion rotation)
        {
            var go = new GameObject("Test view");
            go.transform.SetPositionAndRotation(at, rotation);
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 58f;
            camera.nearClipPlane = .02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.05f, .06f, .07f);
            return camera;
        }

        static void Light()
        {
            var go = new GameObject("Test light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.32f, .34f, .38f);
            RenderSettings.ambientEquatorColor = new Color(.20f, .20f, .20f);
            RenderSettings.ambientGroundColor = new Color(.12f, .11f, .10f);
        }

        static void Capture(Camera camera, string file)
        {
            // 1600×900：720p 下 17–21 px 的小字缩到聊天窗口里就糊成一片，看不出对比度。
            const int W = 1600, H = 900;
            var target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(W, H, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(CaptureDir, file), texture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = previous;
            Object.Destroy(target);
            Object.Destroy(texture);
        }

        /// <summary>按格坐标按下、拖到另一个格坐标松手（都取格心；积木盒的格心）。</summary>
        static IEnumerator DragBox(Mouse mouse, Camera camera, BoxProjectionPuzzle puzzle, Vector3 from, Vector3 to)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = BoxPoint(camera, puzzle, from) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = BoxPoint(camera, puzzle, from) }.WithButton(MouseButton.Left));
            yield return null;
            Assert.That(mouse.leftButton.isPressed, Is.True);
            Assert.That(AlphaInputCoordinator.InputAllowed(puzzle), Is.True);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = BoxPoint(camera, puzzle, to) }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = BoxPoint(camera, puzzle, to) });
            yield return null;
            yield return null;
        }

        /// <summary>格心落到屏幕上的位置（积木盒的格心）。</summary>
        static Vector2 BoxPoint(Camera camera, BoxProjectionPuzzle puzzle, Vector3 cell) => camera.WorldToScreenPoint(
            puzzle.BoxRoot.TransformPoint((cell + Vector3.one * .5f) * puzzle.CellSize));

        /// <summary>近景里再按一次 E。</summary>
        static IEnumerator PressBox(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static IEnumerator TurnBox(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(.42f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Box_OpensInTwoStages_SlidesStacksFlat_AndRestoresCamera()
        {
            var scene = SceneManager.CreateScene("BoxPlay");
            SceneManager.SetActiveScene(scene);
            var input = Object.FindAnyObjectByType<AlphaInputCoordinator>();
            if (input) yield return SceneManager.UnloadSceneAsync(input.gameObject.scene);
            Light();
            var camera = MakeCamera(new Vector3(1.4f, 1.2f, -.8f), Quaternion.LookRotation(new Vector3(-.6f, -.4f, .8f)));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Art/Props/Puzzles/Box_Anthony.prefab");
            Assert.That(prefab, Is.Not.Null);
            var root = Object.Instantiate(prefab);
            var puzzle = root.GetComponent<BoxProjectionPuzzle>();
            var boxRoot = puzzle.BoxRoot;
            int solved = 0, rewards = 0;
            puzzle.OnSolved.AddListener(() => solved++);
            puzzle.OnReward.AddListener(() => rewards++);

            var pose = camera.transform.position;
            Assert.That(puzzle.Open(camera), Is.True);
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // 第一段：只是合着的盒子的近景，托盘还收在盒里。
                Assert.That(puzzle.TrayOpened, Is.False);
                Assert.Less(Vector3.Distance(puzzle.Lift.localPosition, puzzle.LiftRestPosition), .001f);
                yield return new WaitForSecondsRealtime(1f);
                Assert.That(camera.orthographic, Is.True, "推到盒前后应压成正交平面。");
                Assert.That(camera.transform.forward.y, Is.EqualTo(0f).Within(.001f), "应完全平视，不俯视。");
                var toward = camera.transform.position - root.transform.position;
                toward.y = 0f;
                Assert.That(Vector3.Dot(toward.normalized, root.transform.right), Is.EqualTo(1f).Within(.001f),
                    "盒子离视线最近的那个面应正对镜头。");
                Capture(camera, "box_anthony_closed.png");

                // 第二段：进近景的那一下 E 不能顺便升起托盘；再按 E 托盘才转着升出来，不是瞬间到位。
                Assert.That(puzzle.TrayOpened, Is.False);
                yield return PressBox(keyboard, Key.E);
                Assert.That(puzzle.TrayOpened, Is.True, "近景里再按 E 才升起托盘。");
                yield return new WaitForSecondsRealtime(.35f);
                // 托盘的父节点是模型自带的 Z-up 节点，升降量不能拿本地 y 量。
                float travel = Vector3.Distance(puzzle.Lift.localPosition, puzzle.LiftRestPosition);
                Assert.That(travel, Is.GreaterThan(.001f).And.LessThan(Vector3.Distance(puzzle.LiftRaisedPosition, puzzle.LiftRestPosition) - .001f),
                    "托盘应在升起的半路上。");
                yield return new WaitForSecondsRealtime(1.5f);
                Assert.That(Vector3.Distance(puzzle.Lift.localPosition, puzzle.LiftRaisedPosition), Is.LessThan(.001f));
                Assert.That(camera.transform.forward.y, Is.EqualTo(0f).Within(.001f), "升起后仍然完全平视。");
                Assert.That(camera.nearClipPlane, Is.EqualTo(.02f).Within(.0001f), "托盘升出盒身，四面都没有盒壳挡视线，不切。");
                toward = camera.transform.position - root.transform.position;
                toward.y = 0f;
                Assert.That(Vector3.Dot(toward.normalized, root.transform.right), Is.EqualTo(1f).Within(.001f),
                    "转一整圈落定后还是同一个面正对镜头。");
                Capture(camera, "box_anthony_front.png");

                // 这一面的横轴是 z。同一排上 (2,0) 那一摞挡着：整摞滑到它旁边就停住。
                yield return DragBox(mouse, camera, puzzle, new Vector3(2f, 1f, 2f), new Vector3(2f, 0f, 0f));
                Assert.That(puzzle.Rules.TopOf(2, 1), Is.EqualTo(1), "被挡住的两块应一起停在旁边那一格。");
                Assert.That(puzzle.Rules.TopOf(2, 2), Is.EqualTo(-1));
                Assert.That(puzzle.Rules.TopOf(2, 0), Is.Zero, "挡路的那一摞原地不动。");

                // 往盒子外拖也只停在边上的格；拖动时贴着托盘平面滑，不上浮。
                Vector2 outside = BoxPoint(camera, puzzle, new Vector3(2f, 1f, 2f));
                outside += Vector2.right * 900f * Mathf.Sign(outside.x - BoxPoint(camera, puzzle, new Vector3(2f, 1f, 1f)).x);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = BoxPoint(camera, puzzle, new Vector3(2f, 1f, 1f)) }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = outside }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Assert.That(puzzle.Rules.TopOf(2, 1), Is.EqualTo(1), "按住没松手时逻辑不提交。");
                foreach (Transform block in boxRoot.Find("Blocks"))
                    Assert.That(block.localPosition.y, Is.EqualTo(.5f * puzzle.CellSize).Within(.002f).Or.EqualTo(1.5f * puzzle.CellSize).Within(.002f),
                        "拖动时积木应留在自己原来那一层，不上浮。");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = outside });
                yield return null;
                yield return null;
                Assert.That(puzzle.Rules.TopOf(2, 2), Is.EqualTo(1), "拖出盒子也只停在边上的格。");
                Assert.That(puzzle.Rules.TopOf(2, 1), Is.EqualTo(-1));

                // 没有摞挡着的一排：往盒子外拖，停在边上第一格。
                yield return DragBox(mouse, camera, puzzle, new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -2f));
                Assert.That(puzzle.Rules.TopOf(0, 0), Is.Zero, "拖出盒子只停在边上的格。");
                Assert.That(puzzle.Rules.TopOf(0, 1), Is.EqualTo(-1));

                puzzle.ResetPuzzle();
                yield return null;
                var blockRoot = boxRoot.Find("Blocks");
                Assert.That(blockRoot, Is.Not.Null, "重置后所有积木仍应挂在原盒内");
                Assert.That(blockRoot.childCount, Is.EqualTo(puzzle.Rules.Count));
                Assert.That(puzzle.Rules.TopOf(2, 2), Is.EqualTo(1));
                Assert.That(puzzle.Rules.TopOf(0, 1), Is.Zero);

                // 平视只换格、不换排：这一面沿 z 拖。转到正面（沿 x 拖）把整摞挪到中间一列，再转回来接着挪。
                yield return TurnBox(keyboard, Key.D);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Front));
                Assert.That(Mathf.Abs(Vector3.Dot(toward.normalized, root.transform.forward)), Is.GreaterThan(.999f),
                    "转向后应换下一个面正对镜头。");
                yield return DragBox(mouse, camera, puzzle, new Vector3(2f, 1f, 2f), new Vector3(1f, 0f, 2f));
                Assert.That(puzzle.Rules.TopOf(1, 2), Is.EqualTo(1));
                yield return TurnBox(keyboard, Key.A);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Side));
                yield return DragBox(mouse, camera, puzzle, new Vector3(1f, 1f, 2f), new Vector3(1f, 0f, 0f));
                Assert.That(puzzle.Rules.TopOf(1, 0), Is.EqualTo(1));
                yield return DragBox(mouse, camera, puzzle, new Vector3(2f, 0f, 0f), new Vector3(2f, 0f, 2f));
                Assert.That(puzzle.Rules.TopOf(2, 2), Is.Zero);
            }
            finally { InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keyboard); }

            Assert.That(puzzle.Solved, Is.True, "按目标高度搬完应当判为解开。");
            Assert.That(solved, Is.EqualTo(1), "OnSolved 只触发一次。");
            int configuredRewards = string.IsNullOrEmpty(puzzle.RewardId) ? 0 : 1;
            Assert.That(rewards, Is.EqualTo(configuredRewards));

            puzzle.RestoreSolved(true);
            yield return null;
            Assert.That(solved, Is.EqualTo(1), "读档恢复不能重发完成事件。");
            Assert.That(rewards, Is.EqualTo(configuredRewards), "读档恢复不能补发其他物品。");

            puzzle.Close();
            yield return null;
            Assert.That(camera.orthographic, Is.False, "关闭后必须还原相机投影方式。");
            Assert.That(Vector3.Distance(camera.transform.position, pose), Is.LessThan(.01f), "关闭后必须还原位姿。");
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.That(puzzle.TrayOpened, Is.False);
            Assert.That(Vector3.Distance(puzzle.Lift.localPosition, puzzle.LiftRestPosition), Is.LessThan(.001f), "离开后托盘落回盒口。");
            Assert.That(Quaternion.Angle(root.transform.rotation, Quaternion.identity), Is.LessThan(.01f), "离开后盒子转回原来的朝向。");
            Assert.That(boxRoot.Find("Blocks"), Is.Null, "合盒后积木收走。");
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ChurchBox_SameTwoStagePlay_AndRewardsKeyOnce()
        {
            var scene = SceneManager.CreateScene("ChurchBoxPlay");
            SceneManager.SetActiveScene(scene);
            var input = Object.FindAnyObjectByType<AlphaInputCoordinator>();
            if (input) yield return SceneManager.UnloadSceneAsync(input.gameObject.scene);
            Light();
            var camera = MakeCamera(new Vector3(.35f, 1.2f, -1f), Quaternion.LookRotation(new Vector3(-.35f, -1.2f, 1f)));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Art/Props/Puzzles/Box_ChurchKey.prefab");
            Assert.That(prefab, Is.Not.Null);
            var root = Object.Instantiate(prefab);
            var puzzle = root.GetComponent<BoxProjectionPuzzle>();
            int rewards = 0;
            puzzle.OnReward.AddListener(() => rewards++);

            Assert.That(puzzle.Open(camera), Is.True);
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Assert.That(puzzle.TargetRevealed, Is.False, "教堂盒开局不该显示目标轮廓。");
                Assert.That(puzzle.TrayOpened, Is.False);
                yield return new WaitForSecondsRealtime(1f);
                Capture(camera, "box_church_closed.png");

                puzzle.RevealTarget(true);
                Assert.That(puzzle.TargetRevealed, Is.True);
                Assert.That(puzzle.Solved, Is.False, "揭示目标不等于解开。");
                yield return PressBox(keyboard, Key.E);
                Assert.That(puzzle.TrayOpened, Is.True, "近景里再按 E 升起托盘。");
                yield return new WaitForSecondsRealtime(1.8f);
                Assert.That(camera.orthographic, Is.True);
                Assert.That(camera.transform.forward.y, Is.EqualTo(0f).Within(.001f));
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Front));
                Assert.IsNotNull(puzzle.Lift);
                Assert.That(puzzle.LiftStages.Length, Is.EqualTo(4));
                Assert.That(puzzle.LiftStages[3].position.y - puzzle.LiftStages[0].position.y, Is.EqualTo(.102f).Within(.001f));
                Assert.Less(Vector3.Distance(puzzle.Lift.localPosition,puzzle.LiftRaisedPosition),.001f);
                Assert.That(puzzle.BoxRoot.position.y, Is.InRange(.175f,.185f));
                Capture(camera, "box_church_revealed.png");
                yield return TurnBox(keyboard, Key.A);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Side));
                Assert.That(puzzle.BoxRoot.position.y, Is.InRange(.175f,.185f));
                Capture(camera, "box_church_cut.png");
                yield return TurnBox(keyboard, Key.D);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Front));

                // 开局 x=0..3：前排 [2,3,2,1]，后排 [1,2,0,0]。正面沿 x 拖，右侧面沿 z 拖。
                yield return TurnBox(keyboard, Key.D);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Side));
                yield return DragBox(mouse, camera, puzzle, new Vector3(2f, 1f, 0f), new Vector3(2f, 0f, 2f));
                Assert.That(puzzle.Rules.TopOf(2, 2), Is.EqualTo(1), "教堂盒同样整摞平移。");
                // 转到正面，3 块的那摞沿前排滑到 x=2。
                yield return TurnBox(keyboard, Key.A);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Front));
                yield return DragBox(mouse, camera, puzzle, new Vector3(1f, 2f, 0f), new Vector3(2f, 0f, 0f));
                Assert.That(puzzle.Rules.TopOf(2, 0), Is.EqualTo(2));
                yield return TurnBox(keyboard, Key.D);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Side));
                yield return DragBox(mouse, camera, puzzle, new Vector3(1f, 1f, 1f), new Vector3(1f, 0f, 0f));
                Assert.That(puzzle.Rules.TopOf(1, 0), Is.EqualTo(1));
                yield return DragBox(mouse, camera, puzzle, new Vector3(3f, 0f, 0f), new Vector3(3f, 0f, 1f));
                Assert.That(puzzle.Rules.TopOf(3, 1), Is.Zero);
                yield return TurnBox(keyboard, Key.A);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Front));
                yield return DragBox(mouse, camera, puzzle, new Vector3(3f, 0f, 1f), new Vector3(1f, 0f, 1f));
                Assert.That(puzzle.Rules.TopOf(1, 1), Is.Zero);
                yield return TurnBox(keyboard, Key.D);
                Assert.That(puzzle.CurrentFace, Is.EqualTo(BoxProjectionFace.Side));
                yield return DragBox(mouse, camera, puzzle, new Vector3(2f, 1f, 2f), new Vector3(2f, 0f, 1f));
                Assert.That(puzzle.Solved, Is.True, "教堂盒必须能用实际拖动完成");
                Assert.That(rewards, Is.EqualTo(1));
                puzzle.RestoreSolved(true);
                Assert.That(rewards, Is.EqualTo(1), "读档恢复不能重发钥匙");
            }
            finally { InputSystem.RemoveDevice(mouse); InputSystem.RemoveDevice(keyboard); }

            puzzle.Close();
            yield return new WaitForSecondsRealtime(2f);
            Assert.Less(Vector3.Distance(puzzle.Lift.localPosition,puzzle.LiftRestPosition),.001f);
            Assert.That(Quaternion.Angle(root.transform.rotation, Quaternion.identity), Is.LessThan(.01f), "离开后盒子转回原来的朝向。");
            Assert.Less(Vector3.Distance(root.transform.position, Vector3.zero), .0001f, "离开后盒子回到原来的位置。");
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Sudoku_RejectsIllegalEntry_ThenCompletes()
        {
            var scene = SceneManager.CreateScene("SudokuPlay");
            SceneManager.SetActiveScene(scene);
            var camera = MakeCamera(new Vector3(0f, 1.2f, -1f), Quaternion.LookRotation(Vector3.forward));
            var data = Resources.Load<Sudoku4x4Data>("Puzzles/Sudoku_Newspaper");
            var root = new GameObject("Sudoku");
            var puzzle = root.AddComponent<Sudoku4x4Puzzle>();
            puzzle.Data = data;
            int solved = 0;
            puzzle.OnSolved.AddListener(() => solved++);

            Assert.That(puzzle.Open(camera), Is.True);
            yield return null;
            Capture(camera, "sudoku_open.png");

            // 给定数不可改：点第一格再按 2 应当被拒绝。
            puzzle.Select(0);
            puzzle.Enter(2);
            Assert.That(puzzle.Rules[0], Is.EqualTo(data.Given[0]), "给定数不能被改掉。");

            // 按唯一解填完。
            for (int i = 0; i < Sudoku4x4Rules.CellCount; i++)
            {
                if (puzzle.Rules.IsGiven(i)) continue;
                puzzle.Select(i);
                puzzle.Enter(data.Solution[i]);
            }
            yield return null;
            Assert.That(puzzle.Solved, Is.True, "按解填完应当判为解开。");
            Assert.That(solved, Is.EqualTo(1));
            Capture(camera, "sudoku_solved.png");

            puzzle.Close();
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator KnowledgeLock_WrongAnswerDoesNotSolve()
        {
            var scene = SceneManager.CreateScene("LockPlay");
            SceneManager.SetActiveScene(scene);
            var camera = MakeCamera(new Vector3(0f, 1.2f, -1f), Quaternion.LookRotation(Vector3.forward));
            var data = Resources.Load<KnowledgeLockData>("Puzzles/KnowledgeLock_Job");
            var root = new GameObject("Lock");
            var puzzle = root.AddComponent<KnowledgeLockPuzzle>();
            puzzle.Data = data;
            int solved = 0;
            puzzle.OnSolved.AddListener(() => solved++);

            Assert.That(puzzle.Open(camera), Is.True);
            yield return null;

            var card = root.transform.Find("KnowledgeHud/Card");
            Assert.That(card, Is.Not.Null);
            var question = card.Find("Question").GetComponent<Text>();
            var first = card.Find("Option 0").GetComponent<Button>();
            var firstRect = (RectTransform)first.transform;
            Assert.That(question.text, Is.EqualTo(data.Question));
            Assert.That(question.preferredHeight, Is.LessThanOrEqualTo(question.rectTransform.rect.height), "确认题面必须完整显示");
            Assert.That(question.rectTransform.anchoredPosition.y + question.rectTransform.rect.yMin,
                Is.GreaterThan(firstRect.anchoredPosition.y + firstRect.rect.yMax), "题面不能遮挡第一项");

            puzzle.Answer((data.Correct + 1) % data.Options.Length);
            Assert.That(puzzle.Solved, Is.False, "答错不能算解开。");
            Assert.That(solved, Is.Zero);
            Capture(camera, "lock_wrong.png");

            puzzle.Answer(data.Correct);
            Assert.That(puzzle.Solved, Is.True, "知道答案应当能直接答对，不需要先读书。");
            Assert.That(solved, Is.EqualTo(1));
            yield return null;
            Capture(camera, "lock_solved.png");

            puzzle.Close();
            yield return null;
            Assert.That(puzzle.Open(camera), Is.True);
            yield return null;
            Assert.That(root.transform.Find("KnowledgeHud/Card/Option 0").GetComponent<Button>().interactable, Is.False);
            Assert.That(solved, Is.EqualTo(1), "重新打开已解锁面板不得重复报告完成");

            puzzle.Close();
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Pillars_WrongOrderResets_CorrectOrderSolves()
        {
            var scene = SceneManager.CreateScene("PillarPlay");
            SceneManager.SetActiveScene(scene);
            Light();
            var camera = MakeCamera(new Vector3(0f, 1.65f, -4.6f), Quaternion.Euler(6f, 0f, 0f));
            // 用独立实例，避免测试改到 Resources 里的正式题面资产。
            var data = ScriptableObject.CreateInstance<PillarSequenceData>();
            data.PuzzleId = "pillar.test";
            data.Answer = new[] { "B", "D", "A", "C" };
            data.KeepCorrectPrefix = false;

            var root = new GameObject("Pillars");
            var puzzle = root.AddComponent<PillarSequencePuzzle>();
            puzzle.Data = data;
            puzzle.ResetDelay = .05f;
            var pillars = new SequencedPillar[4];
            for (int i = 0; i < pillars.Length; i++)
            {
                var go = new GameObject("Pillar " + i);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f), 0f, i < 2 ? -1f : 1f);
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Shaft";
                body.transform.SetParent(go.transform, false);
                body.transform.localScale = new Vector3(.3f, 1.3f, .3f);
                body.transform.localPosition = new Vector3(0f, .65f, 0f);
                var pillar = go.AddComponent<SequencedPillar>();
                pillar.Controller = puzzle;
                pillar.Sink = go.transform;
                pillar.Seal = body.GetComponent<Renderer>();
                pillars[i] = pillar;
            }
            puzzle.Pillars = pillars;
            for (int i = 0; i < pillars.Length; i++) pillars[i].PillarId = ((char)('A' + i)).ToString();

            int solved = 0;
            puzzle.OnSolved.AddListener(() => solved++);
            Assert.That(puzzle.Open(camera), Is.True);
            yield return null;
            Capture(camera, "pillars_open.png");

            puzzle.Click(pillars[0]);   // A：不是第一根
            Assert.That(puzzle.Solved, Is.False);
            Assert.That(puzzle.Entered.Count, Is.Zero, "答错后整组复位。");
            yield return new WaitForSeconds(.12f);

            foreach (var id in data.Answer)
            {
                var pillar = System.Array.Find(pillars, p => p.PillarId == id);
                puzzle.Click(pillar);
                yield return null;
            }
            Assert.That(puzzle.Solved, Is.True, "按正确顺序点完应当解开。");
            Assert.That(solved, Is.EqualTo(1));
            yield return new WaitForSeconds(.3f);
            Capture(camera, "pillars_solved.png");

            puzzle.RestoreSolved(true);
            Assert.That(solved, Is.EqualTo(1), "恢复不能重发完成事件。");
            puzzle.Close();
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
            Object.Destroy(data);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator InventoryPanel_CollectsRewardsAndDocuments()
        {
            var scene = SceneManager.CreateScene("BagPlay");
            SceneManager.SetActiveScene(scene);
            var camera = MakeCamera(new Vector3(0f, 1.2f, -1f), Quaternion.LookRotation(Vector3.forward));
            var root = new GameObject("Bag");
            var inventory = root.AddComponent<PuzzleInventory>();
            var panel = root.AddComponent<PuzzleInventoryPanel>();
            panel.Inventory = inventory;
            panel.View = camera;
            yield return null;

            Assert.That(inventory.Grant("item.church_key"), Is.True);
            Assert.That(inventory.Grant("item.church_key"), Is.False, "同一件物品不能发两份。");
            inventory.Record(Resources.Load<ItemDocumentData>("Puzzles/Doc_Diary"));
            inventory.Record(Resources.Load<ItemDocumentData>("Puzzles/Doc_Newspaper"));
            inventory.Record(Resources.Load<ItemDocumentData>("Puzzles/Doc_Key"));
            Assert.That(root.transform.Find("ItemAcquired/Receipt").gameObject.activeInHierarchy, Is.True);
            var receiptIcon = root.transform.Find("ItemAcquired/Receipt/Icon/Item sprite").GetComponent<UnityEngine.UI.Image>();
            Assert.That(receiptIcon.sprite, Is.Not.Null, "道具获得卡应使用 Figma 导入的图标。");
            Capture(camera, "item_acquired_figma.png");

            Assert.That(panel.Open(camera), Is.True);
            yield return null;
            Assert.That(panel.IsOpen, Is.True);
            var content = root.transform.Find("InventoryHud/Panel");
            var title = content.Find("Title").GetComponent<UnityEngine.UI.Text>();
            Assert.That(title.font.name, Is.EqualTo("Huiwenmincho-improved"));
            Assert.That(title.font.HasCharacter('背') && title.font.HasCharacter('包'), Is.True);
            Assert.That(content.Find("Slot 16"), Is.Not.Null, "原稿的背包为 4×4。");
            var slot = content.Find("Slot 1").GetComponent<UnityEngine.UI.Button>();
            slot.onClick.Invoke();
            Assert.That(content.Find("Item detail/Item preview").GetComponent<UnityEngine.UI.Image>().sprite, Is.Not.Null);
            Capture(camera, "inventory_open.png");
            content.Find("Item detail/Read").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            var book = root.transform.Find("InventoryHud/Book reader");
            Assert.That(book.gameObject.activeInHierarchy, Is.True);
            book.Find("Next page").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(book.Find("Spread/Illustration").GetComponent<UnityEngine.UI.Image>().sprite, Is.Not.Null, "日记的真实钥匙盒线索图仍可翻到。");
            book.Find("Close book").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(book.gameObject.activeInHierarchy, Is.False);
            panel.Close();
            Assert.That(panel.IsOpen, Is.False);
            Object.Destroy(root);
            Object.Destroy(camera.gameObject);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FigmaDialogue_UsesStoryChoicesAndNativeButtons()
        {
            var scene = SceneManager.CreateScene("FigmaDialoguePlay");
            SceneManager.SetActiveScene(scene);
            var camera = MakeCamera(Vector3.zero, Quaternion.identity);
            var script = Resources.Load<AlphaDialogueScript>("AlphaStory/D_god");
            Assert.That(script, Is.Not.Null);
            var line = System.Array.Find(script.Lines, item => item?.Choices?.Length > 0);
            Assert.That(line, Is.Not.Null);
            var hud = new AlphaDialogueHud(camera, camera.transform);
            hud.Present(line, 0, 1);
            hud.SetRevealed(line.Text.Length);
            int choice = -1;
            hud.SetChoices(line.Choices, index => choice = index);
            yield return null;
            var first = camera.transform.Find("AlphaDialogueHud/Choices/Choice 1");
            var speaker = camera.transform.Find("AlphaDialogueHud/Box/Name").GetComponent<UnityEngine.UI.Text>();
            Assert.That(speaker.font.name, Is.EqualTo("Huiwenmincho-improved"));
            foreach (char character in speaker.text)
                Assert.That(speaker.font.HasCharacter(character), Is.True, $"人物名缺字：{character}");
            Assert.That(first.GetComponent<UnityEngine.UI.Button>().interactable, Is.True);
            Assert.That(first.Find("Text").GetComponent<UnityEngine.UI.Text>().text, Is.EqualTo(line.Choices[0].Text));
            Capture(camera, "dialogue_figma.png");
            first.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Assert.That(choice, Is.Zero);
            Object.Destroy(camera.gameObject);
        }
    }
}
