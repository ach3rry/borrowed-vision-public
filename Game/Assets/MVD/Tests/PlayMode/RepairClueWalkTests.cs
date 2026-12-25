using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 维修师住所电话线索的走查：从玩家真实站位（脚在地面上、眼高）去选中和查看四处刻痕、电话簿、电话机身，
    /// 截图落到 Logs/RepairClues/。相机 → RenderTexture → ReadPixels，不用 ScreenCapture。
    /// </summary>
    public sealed class RepairClueWalkTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RepairClues"));
        static readonly string[] Captions = { "查看桌面", "查看墙面", "查看窗玻璃", "查看封面" };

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
            AlphaProgressFile.Path = Path.Combine(Folder, "save_" + Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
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

        [UnityTest, Timeout(180000)]
        public IEnumerator A_StandingReach_ReportAndBoxes()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            flow.Input.Clear();
            flow.Game.SetMode(GameplayMode.Explore);
            yield return null;
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            var view = flow.Player.View;
            int solid = Physics.DefaultRaycastLayers & ~(1 << flow.Player.gameObject.layer);
            float floor = flow.Game.RespawnPoint.y - .13f;
            float eye = flow.Player.EyeHeight;
            var report = new StringBuilder();
            report.AppendLine($"house root {home.transform.position} euler {home.transform.eulerAngles} lossy {home.transform.lossyScale}");
            report.AppendLine($"floor y {floor:F3} eye height {eye:F2}");

            var directory = flow.PhoneClues[3];
            report.AppendLine($"phone {flow.Phone.transform.position} euler {flow.Phone.transform.eulerAngles} lossy {flow.Phone.transform.lossyScale}");
            foreach (var collider in flow.Phone.GetComponentsInChildren<Collider>(true))
                report.AppendLine($"  phone collider {Trail(collider.transform)} enabled={collider.enabled} trigger={collider.isTrigger} layer={collider.gameObject.layer} center={collider.bounds.center} size={collider.bounds.size}");
            report.AppendLine($"directory {directory.transform.position} euler {directory.transform.eulerAngles} prompt {directory.Prompt}");
            foreach (var collider in directory.GetComponentsInChildren<Collider>(true))
                report.AppendLine($"  directory collider {Trail(collider.transform)} enabled={collider.enabled} center={collider.bounds.center} size={collider.bounds.size}");
            var marks = home.GetComponentsInChildren<MeshRenderer>(true).Where(item => item.transform.Find("EngravingAnchor")).ToArray();
            Assert.AreEqual(4,marks.Length);
            var renderers = home.GetComponentsInChildren<MeshRenderer>().Where(item => item.enabled).ToArray();
            foreach (var mark in marks)
            {
                report.AppendLine($"mark {mark.name} parent={Trail(mark.transform.parent)}");
                report.AppendLine($"  position {mark.transform.position} euler {mark.transform.eulerAngles} lossy {mark.transform.lossyScale} bounds {mark.bounds.center} size {mark.bounds.size}");
                foreach (var renderer in renderers.Where(item => item.bounds.SqrDistance(mark.transform.position) < .08f * .08f))
                    report.AppendLine($"  near {Trail(renderer.transform)} distance={Mathf.Sqrt(renderer.bounds.SqrDistance(mark.transform.position)):F4} center={renderer.bounds.center} size={renderer.bounds.size}");
            }
            var relays = home.GetComponentsInChildren<InteractRelay>(true).Where(item => Captions.Contains(item.PromptText)).ToArray();
            foreach (var relay in relays)
            {
                var box = relay.GetComponent<BoxCollider>();
                report.AppendLine($"relay {relay.PromptText} position {relay.transform.position} euler {relay.transform.eulerAngles} bounds {box.bounds.center} size {box.bounds.size}");
            }

            flow.Player.enabled = false;
            var wanted = new (string caption, Vector3 at, Vector3 face, IInteractable want)[]
            {
                (Captions[0], Point(Captions[0]), -Facing(Captions[0]), Relay(Captions[0])),
                (Captions[1], Point(Captions[1]), -Facing(Captions[1]), Relay(Captions[1])),
                (Captions[2], Point(Captions[2]), -Facing(Captions[2]), Relay(Captions[2])),
                (Captions[3], Point(Captions[3]), -Facing(Captions[3]), Relay(Captions[3])),
                ("电话簿 " + directory.Prompt, directory.transform.position + Vector3.up * .02f, flow.Phone.transform.forward, directory),
                ("电话机身", flow.Phone.transform.position + Vector3.up * .09f, flow.Phone.transform.forward, flow.Phone),
            };
            foreach (var item in wanted)
            {
                report.AppendLine($"== {item.caption} at {item.at} face {item.face}");
                var flat = Vector3.ProjectOnPlane(item.face, Vector3.up);
                if (flat.sqrMagnitude < .01f) flat = home.transform.forward;
                flat.y = 0;
                foreach (float distance in new[] { .65f, .8f, 1f, 1.3f, 1.6f, .5f, .4f })
                {
                    var line = new StringBuilder($"  d={distance:F2} yaw(0,+15,-15,+30,-30,+45,-45,+60,-60,+75,-75): ");
                    foreach (float yaw in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 75f, -75f })
                    {
                        var feet = item.at + Quaternion.Euler(0f, yaw, 0f) * Inward(home, item.at) * distance;
                        feet.y = floor;
                        var position = feet + Vector3.up * eye;
                        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(item.at - position));
                        Physics.SyncTransforms();
                        bool blocked = Physics.CheckCapsule(feet + Vector3.up * .35f, feet + Vector3.up * 1.3f, .28f, solid,
                            QueryTriggerInteraction.Ignore);
                        bool hit = interactor.Scan();
                        string mark = hit && ReferenceEquals(interactor.Target, item.want) ? "OK" : hit ? "x" : "-";
                        if (blocked) mark = mark == "OK" ? "o" : "B";
                        line.Append(mark.PadLeft(3));
                    }
                    report.AppendLine(line.ToString());
                }
                foreach (float distance in new[] { .8f, 1.3f })
                {
                    var stand = item.at + Inward(home, item.at) * distance;
                    stand.y = floor;
                    var origin = stand + Vector3.up * eye;
                    view.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(item.at - origin));
                    Physics.SyncTransforms();
                    interactor.Scan();
                    var hits = Physics.RaycastAll(origin, view.transform.forward, 3f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore).OrderBy(hit => hit.distance).Take(4).ToArray();
                    report.AppendLine($"  straight {distance:F1} m: target={(interactor.Target != null ? Name(interactor.Target) : "none")}; hits: " +
                        string.Join(" | ", hits.Select(hit => $"{Trail(hit.collider.transform)}@{hit.distance:F3}")));
                }
            }
            File.WriteAllText(Path.Combine(Folder, "reach-A.txt"), report.ToString());

            // 交互盒可视化：红 = 刻痕与底部的中继，蓝 = 电话机身碰撞，绿 = 电话簿碰撞，黄 = 刻痕本身
            var drawn = new List<GameObject>();
            try
            {
                foreach (var relay in relays) drawn.Add(MakeBox(relay.GetComponent<BoxCollider>().bounds, new Color(1f, .2f, .2f, .5f)));
                foreach (var collider in flow.Phone.GetComponentsInChildren<Collider>(true).Where(item => item.enabled && !item.isTrigger))
                    drawn.Add(MakeBox(collider.bounds, new Color(.2f, .4f, 1f, .4f)));
                foreach (var collider in directory.GetComponentsInChildren<Collider>(true).Where(item => item.enabled))
                    drawn.Add(MakeBox(collider.bounds, new Color(.2f, 1f, .3f, .4f)));
                foreach (var mark in marks) drawn.Add(MakeBox(mark.bounds, new Color(1f, .9f, .2f, .85f)));
                var desk = flow.Phone.transform.position;
                yield return Snap(view, desk + home.transform.forward * .95f + home.transform.right * .55f + Vector3.up * 1.3f,
                    desk + Vector3.up * .02f, "boxes-desk");
                yield return Snap(view, desk + home.transform.right * .9f + home.transform.forward * .25f + Vector3.up * 1.05f,
                    desk + Vector3.up * .02f, "boxes-desk-side");
                var photo = Point(Captions[1]);
                yield return Snap(view, photo + home.transform.forward * 1.4f + home.transform.right * 1.2f + Vector3.up * .25f, photo, "boxes-photo");
                var window = Point(Captions[2]);
                yield return Snap(view, window + home.transform.forward * 1.7f + home.transform.right * 1.3f + Vector3.up * .45f, window, "boxes-window");
            }
            finally
            {
                foreach (var box in drawn) Object.DestroyImmediate(box);
            }
            flow.Player.enabled = true;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator B_OpenTranslateClose_FromStanding_Captures()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return SettleStory(flow.Story, "day1");
            flow.Input.Clear();
            flow.Game.SetMode(GameplayMode.Explore);
            yield return null;
            var interactor = flow.Player.GetComponent<PlayerInteractor>();
            var view = flow.Player.View;
            var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
            float floor = flow.Game.RespawnPoint.y - .13f;
            float eye = flow.Player.EyeHeight;
            flow.Player.enabled = false;
            var log = new StringBuilder();
            var clues = new[] { flow.PhoneClues[0], flow.PhoneClues[1], flow.PhoneClues[2], flow.PhoneClues[3].ExtraClue, flow.PhoneClues[3] };
            for (int index = 0; index < clues.Length; index++)
            {
                var clue = clues[index];
                string caption = index < 4 ? Captions[index] : "电话簿 " + clue.Prompt;
                var at = Point(Captions[Mathf.Min(index, 3)]);
                var face = index == 1 ? -home.transform.right : index == 2 ? home.transform.right : flow.Phone.transform.forward;
                var want = (IInteractable)Relay(Captions[Mathf.Min(index, 3)]);
                Vector3 approach = Inward(home, at);
                foreach (var candidate in new[] { face, Inward(home, at) })
                {
                    var probe = at + candidate * .8f;
                    probe.y = floor + eye;
                    view.transform.SetPositionAndRotation(probe, Quaternion.LookRotation(at - probe));
                    Physics.SyncTransforms();
                    if (interactor.Scan() && ReferenceEquals(interactor.Target, want)) { approach = candidate; break; }
                }
                var feet = at + approach * .8f;
                feet.y = floor;
                var origin = feet + Vector3.up * eye;
                view.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(at - origin));
                Physics.SyncTransforms();
                int canvases = CanvasCount();
                var carrier = clue.EngravingAnchor ? clue.EngravingAnchor : clue.transform;
                var before = Pose(carrier);
                yield return Snap(view, null, Vector3.zero, $"B{index + 1}-before");
                log.AppendLine($"[{caption}] stand {feet} aim {at} scan={(interactor.Scan() ? Name(interactor.Target) : "none")}");
                Assert.That(interactor.Target, Is.Not.Null, caption + " 从真实站位应能选中");
                Assert.That(interactor.Target, Is.EqualTo(want), caption + " 应命中所要查看的线索，而不是别的物件");
                yield return Press(Key.E);
                yield return new WaitForSecondsRealtime(.6f);
                if(index==4)
                {
                    Assert.IsTrue(clue.ExtraClue.Reading);
                    Assert.IsFalse(clue.Reading);
                    yield return Press(Key.E);
                    yield return new WaitForSecondsRealtime(.6f);
                }
                log.AppendLine($"  after E: reading={clue.Reading} depth={flow.Input.Depth} top={flow.Input.TopOwner} canvases={CanvasCount()} [{string.Join(",", CanvasNames())}] (was {canvases}) pose={Pose(carrier)}");
                Assert.That(clue.Reading, Is.True, caption + " 按 E 应打开");
                Assert.That(flow.Input.Depth, Is.GreaterThan(0), caption + " 打开时应占住输入层");
                yield return Snap(view, null, Vector3.zero, $"B{index + 1}-open");
                yield return Press(Key.V);
                yield return new WaitForSecondsRealtime(.15f);
                var controls = GameObject.Find("Read " + clue.Caption).transform.Find("Reading controls");
                Assert.AreEqual(index==3 ? "E 翻开电话簿    ·    Esc 收起" : index < 4 ? "Esc 收起" : "Esc 合上", controls.GetComponent<UnityEngine.UI.Text>().text);
                yield return Snap(view, null, Vector3.zero, $"B{index + 1}-meaning");
                yield return Press(Key.Escape);
                yield return new WaitForSecondsRealtime(.6f);
                log.AppendLine($"  after Esc: reading={clue.Reading} depth={flow.Input.Depth} mode={flow.Game.Mode} canvases={CanvasCount()} [{string.Join(",", CanvasNames())}] pose={Pose(carrier)} (before {before})");
                Assert.That(clue.Reading, Is.False, caption + " Esc 应合上");
                Assert.That(flow.Input.Depth, Is.Zero, caption + " 合上后输入层应清空");
                Assert.That(Pose(carrier), Is.EqualTo(before), caption + " 合上后物件姿态应复原");
                if (flow.Game.Mode != GameplayMode.Explore) flow.Game.SetMode(GameplayMode.Explore);   // 兜底：别让后面几步在暂停里扫空
                yield return Snap(view, null, Vector3.zero, $"B{index + 1}-after");
            }
            File.WriteAllText(Path.Combine(Folder, "open-B.txt"), log.ToString());
            flow.Player.enabled = true;
        }

        static string Trail(Transform node)
        {
            if (!node) return "(none)";
            string path = node.name;
            for (var parent = node.parent; parent; parent = parent.parent) path = parent.name + "/" + path;
            return path.Length > 120 ? "…" + path[^120..] : path;
        }

        static string Name(IInteractable target) => target is Component component ? component.name : target?.GetType().Name;

        static string Pose(Transform node)
        {
            if (!node) return "(no inspection target)";
            return $"{node.position:F4}/{node.rotation.eulerAngles:F2} local {node.localPosition:F4}/{node.localEulerAngles:F2}";
        }

        static int CanvasCount() => CanvasNames().Length;

        static string[] CanvasNames() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.gameObject.scene.IsValid())
            .Select(canvas => canvas.name + (canvas.gameObject.activeInHierarchy ? "" : "(off)")).OrderBy(n => n).ToArray();

        static InteractRelay Relay(string caption) => GameObject.Find(caption).GetComponent<InteractRelay>();

        static Vector3 Point(string caption) => GameObject.Find(caption).GetComponent<BoxCollider>().bounds.center;

        static Vector3 Facing(string caption) => GameObject.Find(caption).transform.forward;

        /// <summary>从线索所在位置指向屋内中心的水平方向：站人要在房间里，不是墙外。</summary>
        static Vector3 Inward(RepairmanResidence home, Vector3 at)
        {
            var direction = Vector3.ProjectOnPlane(home.transform.position - at, Vector3.up);
            if (direction.sqrMagnitude < .04f) direction = Vector3.ProjectOnPlane(-home.transform.forward, Vector3.up);
            direction.y = 0f;
            return direction.normalized;
        }

        static GameObject MakeBox(Bounds bounds, Color color)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<Collider>());
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent + 100;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            box.transform.localScale = bounds.size + Vector3.one * .002f;
            return box;
        }

        IEnumerator Snap(Camera view, Vector3? eye, Vector3 lookAt, string name)
        {
            var previousPosition = view.transform.position;
            var previousRotation = view.transform.rotation;
            try
            {
                if (eye.HasValue) view.transform.SetPositionAndRotation(eye.Value, Quaternion.LookRotation(lookAt - eye.Value));
                var target = new RenderTexture(1920, 1080, 24);
                var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var active = RenderTexture.active;
                var previousTarget = view.targetTexture;
                try
                {
                    view.targetTexture = target;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    view.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = active;
                    view.targetTexture = previousTarget;
                    Object.DestroyImmediate(image);
                    Object.DestroyImmediate(target);
                }
            }
            finally
            {
                view.transform.SetPositionAndRotation(previousPosition, previousRotation);
            }
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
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
    }
}
