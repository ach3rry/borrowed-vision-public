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
    public sealed class WhitePerceptionPlayTests
    {
        const string Scene = "Assets/MVD/Experiments/WhitePerception/WhitePerceptionHall.unity";

        [UnityTest]
        public IEnumerator WalkSwitchAndRestoreTheActualHall()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var routing = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return new WaitForSecondsRealtime(.16f);
                var preview = Object.FindAnyObjectByType<WhitePerceptionPreview>();
                var hall = preview.Hall;
                var camera = preview.View;
                var shafts = hall.GetComponentsInChildren<MeshRenderer>().Where(mesh => mesh.name.EndsWith("Shaft")).ToArray();
                Assert.That(shafts, Has.Length.EqualTo(3));
                Assert.That(shafts.All(shaft => !shaft.enabled), Is.True);
                var colliders = hall.GetComponentsInChildren<Collider>();
                int playableColliders = colliders.Count(collider => collider.enabled);
                Vector3 startingEye = camera.transform.position;
                string evidence = Path.Combine(Application.dataPath, "../Logs/VisualAudit/WhitePerceptionLive",
                    System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
                Directory.CreateDirectory(evidence);
                float everyday = Capture(camera, evidence, "01-everyday.png");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
                yield return new WaitForSecondsRealtime(.55f);
                Assert.That(hall.Target, Is.EqualTo(WhitePerceptionHall.Mode.Sculpture));
                Assert.That(hall.IsSettled, Is.False);
                Capture(camera, evidence, "02-wave-in.png");
                yield return Settled(hall, WhitePerceptionHall.Mode.Sculpture);
                Assert.That(Vector3.Distance(startingEye, camera.transform.position), Is.LessThan(.025f));
                float sculpture = Capture(camera, evidence, "03-sculpture.png");
                Assert.That(sculpture, Is.GreaterThan(everyday + .025f));
                Assert.That(shafts.All(shaft => !shaft.enabled), Is.True);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit3));
                yield return Settled(hall, WhitePerceptionHall.Mode.Revelation);
                Assert.That(Vector3.Distance(startingEye, camera.transform.position), Is.LessThan(.025f));
                float revelation = Capture(camera, evidence, "04-revelation.png");
                Assert.That(shafts.All(shaft => shaft.enabled), Is.True);
                Assert.That(colliders.Count(collider => collider.enabled), Is.EqualTo(playableColliders));
                Assert.That(Mathf.Abs(revelation - sculpture), Is.GreaterThan(.006f));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return new WaitForSecondsRealtime(1.2f);
                Assert.That(Vector3.Distance(startingEye, camera.transform.position), Is.GreaterThan(1.4f));
                Capture(camera, evidence, "05-walk-forward.png");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return new WaitForSecondsRealtime(.57f);
                Assert.That(hall.Target, Is.EqualTo(WhitePerceptionHall.Mode.Everyday));
                Assert.That(hall.IsSettled, Is.False);
                Capture(camera, evidence, "06-wave-out.png");
                yield return Settled(hall, WhitePerceptionHall.Mode.Everyday);
                Assert.That(shafts.All(shaft => !shaft.enabled), Is.True);
                Assert.That(colliders.Count(collider => collider.enabled), Is.EqualTo(playableColliders));
                Capture(camera, evidence, "07-restored.png");

                hall.SetImmediate(WhitePerceptionHall.Mode.Revelation);
                preview.SendMessage("OnApplicationFocus", false);
                Assert.That(hall.IsSettled, Is.True);
                Assert.That(shafts.All(shaft => !shaft.enabled), Is.True);
                hall.SetImmediate(WhitePerceptionHall.Mode.Revelation);
                hall.enabled = false;
                Assert.That(hall.Target, Is.EqualTo(WhitePerceptionHall.Mode.Everyday));
                Assert.That(shafts.All(shaft => !shaft.enabled), Is.True);
                Debug.Log($"[WhitePerceptionPlay] {evidence}; luminance {everyday:F3}, {sculpture:F3}, {revelation:F3}");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = routing;
                settings.backgroundBehavior = background;
            }
        }

        [UnityTest]
        public IEnumerator MouseCapturePreservesScenePitchUntilTheFirstLookDelta()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var routing = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var preview = Object.FindAnyObjectByType<WhitePerceptionPreview>();
                Transform view = preview.View.transform;
                Quaternion initialRotation = view.localRotation;
                Quaternion initialBody = preview.transform.rotation;
                float initialPitch = Mathf.DeltaAngle(0, view.localEulerAngles.x);
                Assert.That(Mathf.Abs(initialPitch), Is.GreaterThan(1f), "验收机位必须具备实际初始俯仰");

                InputSystem.QueueStateEvent(mouse,
                    new MouseState { delta = new Vector2(26f, 35f) }.WithButton(MouseButton.Left));
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(mouse.leftButton.isPressed, Is.True);
                Assert.That(Quaternion.Angle(initialRotation, view.localRotation), Is.LessThan(.05f));
                Assert.That(Quaternion.Angle(initialBody, preview.transform.rotation), Is.LessThan(.05f));

                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(0f, 10f) });
                yield return new WaitForSecondsRealtime(.06f);
                float firstLook = Mathf.DeltaAngle(0, view.localEulerAngles.x);
                Assert.That(firstLook, Is.EqualTo(initialPitch - 1.2f).Within(.05f));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return new WaitForSecondsRealtime(.06f);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                yield return new WaitForSecondsRealtime(.06f);
                Assert.That(Mathf.DeltaAngle(0, view.localEulerAngles.x), Is.EqualTo(firstLook).Within(.05f));
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = routing;
                settings.backgroundBehavior = background;
            }
        }

        static IEnumerator Settled(WhitePerceptionHall hall, WhitePerceptionHall.Mode mode)
        {
            float until = Time.realtimeSinceStartup + 5f;
            while ((hall.Target != mode || !hall.IsSettled) && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(hall.Target, Is.EqualTo(mode));
            Assert.That(hall.IsSettled, Is.True);
        }

        static float Capture(Camera camera, string directory, string file)
        {
            var previous = RenderTexture.active;
            var lastTarget = camera.targetTexture;
            var target = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(directory, file), image.EncodeToPNG());
                double luminance = 0;
                for (int y = 15; y < 900; y += 30)
                    for (int x = 15; x < 1600; x += 30)
                        luminance += image.GetPixel(x, y).grayscale;
                return (float)(luminance / (53 * 30));
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = lastTarget;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(image);
            }
        }
    }
}
#endif
