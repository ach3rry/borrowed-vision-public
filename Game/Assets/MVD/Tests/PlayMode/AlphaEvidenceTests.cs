using System.Collections;
using System.IO;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 交互取证：酒馆铜板锁的实际取景、旋转电话的近景与拨盘行程。
    /// 只做「打开面板 / 开始拖动」这类玩家动作，不调用完成接口，也不改场景。
    /// 截图写到 Deliverables/Media/Alpha01/evidence，供远端审片。
    /// </summary>
    public sealed class AlphaEvidenceTests
    {
        // 编辑器 PlayMode 下注入的设备事件会被「Game 视图没焦点」挡掉：批处理里没有真实焦点，
        // 不放开这两项，测试塞进去的按键状态一律读成 false（RotaryPhonePlayTests 也是这么做的）。
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editorInput;

        static string Folder =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../Deliverables/Media/Alpha01/evidence"));

        [SetUp]
        public void RouteInput()
        {
            background = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
        }

        [UnityTest]
        public IEnumerator TavernLockFraming_PanelFillsView()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "正式图缺少 AlphaMainlineFlow");
            var player = flow.Player;
            var interactor = player.GetComponent<PlayerInteractor>();
            flow.Game.SetMode(GameplayMode.Explore);

            var gate = flow.Content.Find(station => station.Id == "grid.tavern").Grid;
            var leaf = flow.TavernDoor.Hinges[0].Find("Leaf").GetComponent<BoxCollider>();
            player.Place(StandAt(new Vector3(10f, 0f, -5.1f)), 0f);
            yield return null;
            player.View.transform.LookAt(leaf.bounds.center + Vector3.up * .18f);
            Physics.SyncTransforms();
            Assert.IsTrue(interactor.Scan(), "站在门前应能瞄准门扇");
            Assert.AreSame(flow.TavernDoor, interactor.Target);

            flow.TavernDoor.Interact();
            yield return null;
            Assert.IsTrue(gate.IsOpen, "E 应打开铜板锁");
            yield return new WaitForSeconds(.25f);
            float distance = Vector3.Distance(player.View.transform.position, gate.Face.position);
            Assert.That(distance, Is.LessThan(1.6f), "取景应贴到铜板前，而不是停在 2.75m 让人找 3cm 的节点");
            Capture(player.View, "tavern_lock_open");

            var shot = Path.Combine(Folder, "tavern_lock_open.png");
            Assert.IsTrue(File.Exists(shot), "取证截图未写出：" + shot);
        }

        [UnityTest]
        public IEnumerator PhoneDial_ShowsWheelAndDigits()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var player = flow.Player;
            var phone = flow.Phone;
            flow.Game.SetMode(GameplayMode.Explore);

            // 站位从电话自己的近景机位倒推，保证站的是「桌子这一侧」而不是窗外或墙里。
            var at = phone.transform.position;
            var close = phone.CloseView;
            var forward = Vector3.ProjectOnPlane(close.forward, Vector3.up).normalized;
            player.Place(StandAt(close.position - forward * 1.2f), 0f);
            yield return null;
            player.View.transform.LookAt(at + Vector3.up * .02f);
            Physics.SyncTransforms();

            // 走玩家的路：瞄准、按 E 交给主线，由主线接管相机和输入层。
            // 直接 phone.Enter() 会绕开 AlphaInputCoordinator 的层所有权，Update 里 InputAllowed 不放行，
            // 拨盘永远不动——测试就不能这样抄近路。
            var interactor = player.GetComponent<PlayerInteractor>();
            bool aimed = interactor.Scan();
            if (!aimed && Physics.Raycast(player.View.transform.position, player.View.transform.forward,
                    out var blocked, interactor.Range))
                Debug.LogWarning($"[Evidence] 瞄准电话失败：射线先打到 {blocked.collider.name}（电话在 {at}）");
            Assert.IsTrue(aimed, "站在通信桌前应能瞄准电话");
            phone.Interact();
            yield return null;
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(phone.Active, "E 应打开电话近景");
            Capture(player.View, "phone_closeup");

            // 真实鼠标：按住 1 号孔，拖到挡位附近再松手，确认拨盘真的转过、数字进栈。
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var hole = phone.Holes[1].position;
                var stop = phone.StopPoint;
                var camera = player.View;
                Vector2 from = camera.WorldToScreenPoint(hole);
                Vector2 to = camera.WorldToScreenPoint(stop);
                Hold(mouse, from, false);
                yield return null;
                Hold(mouse, from, true);
                yield return null;
                if (!phone.Dragging)
                {
                    var ray = camera.ScreenPointToRay(from);
                    bool hitPlate = new Plane(phone.Wheel.up, phone.Wheel.position).Raycast(ray, out float plateDistance);
                    var plate = hitPlate ? ray.GetPoint(plateDistance) : Vector3.zero;
                    Debug.LogWarning($"[Evidence] 抓孔失败 feedback='{phone.Feedback}' from={from} to={to} " +
                                     $"screen={Screen.width}x{Screen.height} 命中盘面={hitPlate} 距离={plateDistance:F3} " +
                                     $"到 1 号孔={Vector3.Distance(plate, phone.Holes[1].position):F3} " +
                                     $"按下={mouse.leftButton.isPressed} 当前鼠标={Mouse.current?.name}");
                }
                Assert.IsTrue(phone.Dragging, "落指在 1 号孔上应抓住拨盘");
                for (int i = 1; i <= 8; i++)
                {
                    Hold(mouse, Vector2.Lerp(from, to, i / 8f), true);
                    yield return null;
                }
                Capture(player.View, "phone_mid_drag");
                Hold(mouse, to, false);
                yield return null;
                yield return new WaitForSeconds(1.2f);
                Assert.That(phone.Dialed, Is.EqualTo("1"), "拨 1 后应记下一位数字");
                Capture(player.View, "phone_after_digit");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
            }
        }

        static void Hold(Mouse mouse, Vector2 position, bool held)
        {
            var state = new MouseState { position = position };
            InputSystem.QueueStateEvent(mouse, held ? state.WithButton(MouseButton.Left) : state);
        }

        static Vector3 StandAt(Vector3 planar)
        {
            float y = Physics.Raycast(new Vector3(planar.x, planar.y + 6f, planar.z), Vector3.down, out var hit, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
            return new Vector3(planar.x, y + .08f, planar.z);
        }

        static void Capture(Camera camera, string name)
        {
            Directory.CreateDirectory(Folder);
            const int width = 1280, height = 720;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = camera.targetTexture;
            var old = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = old;
                Object.Destroy(image);
                Object.Destroy(target);
            }
        }
    }
}
