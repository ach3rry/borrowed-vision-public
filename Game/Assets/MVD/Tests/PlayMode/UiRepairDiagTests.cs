using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    // TEMPORARY diagnostic (U01-U07 repair): deleted before the round ends.
    public sealed class UiRepairDiagTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/RepairUi"));
        static void Say(string line) => File.AppendAllText(Path.Combine(Folder, "diag.txt"), line + "\n", Encoding.UTF8);
        static string Tree(Transform t) => t.parent ? Tree(t.parent) + "/" + t.name : t.name;

        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInput;
        Mouse mouse;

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
            File.WriteAllText(Path.Combine(Folder, "diag.txt"), "");
            AlphaProgressFile.Path = Path.Combine(Folder, "diag_save.json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            AlphaProgressFile.Delete();
            for (int slot = 1; slot <= AlphaProgressFile.ManualSlotCount; slot++)
                File.Delete(Path.Combine(Folder, "diag_save.slot-" + slot + ".json"));
            AlphaProgressFile.Path = previousSavePath;
            AlphaPuzzleRuntime.ResetSession();
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInput;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator DiagQuitDialog()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var game = flow.Game;
            var view = game.Player.View;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                yield return null;
                if (!flow.Story.Busy && flow.Story.StageId == "day1") break;
            }
            flow.Input.Clear();
            game.SetMode(GameplayMode.Pause);
            yield return null;
            yield return null;
            var hud = Object.FindAnyObjectByType<FigmaHud>();
            var quit = hud.transform.Find("PauseMenu/QuitGame").gameObject;
            Say($"Screen {Screen.width}x{Screen.height}  view pixelRect {view.pixelRect} target {view.targetTexture} pos {view.transform.position}");
            Dump("before quit");
            ExecuteEvents.Execute(quit, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return null;
            yield return null;
            Dump("dialog open");

            var cancel = GameObject.Find("Cancel");
            var rt = (RectTransform)cancel.transform;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvasCam = rt.GetComponentInParent<Canvas>().worldCamera;
            var rootCam = rt.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            Say($"cancel own-canvas camera={(canvasCam ? canvasCam.name : "null")} root camera={(rootCam ? rootCam.name : "null")} " +
                $"localScale={rt.lossyScale:F4} rect={rt.rect} worldCenter={rt.TransformPoint(rt.rect.center)}");
            for (int i = 0; i < 4; i++)
                Say($"  corner {i} world={corners[i]} viaRootCam={RectTransformUtility.WorldToScreenPoint(rootCam, corners[i])} viaOverlay={RectTransformUtility.WorldToScreenPoint(null, corners[i])}");
            var center = RectTransformUtility.WorldToScreenPoint(rootCam, rt.TransformPoint(rt.rect.center));
            Say($"  center via root cam {center}; via overlay {RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center))}");
            var confirm = GameObject.Find("Confirm");
            Say($"  confirm center via root cam {RectTransformUtility.WorldToScreenPoint(rootCam, confirm.transform.TransformPoint(((RectTransform)confirm.transform).rect.center))}");

            foreach (var point in new[] { center, (Vector2)RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)) })
            {
                var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Say($"  RaycastAll at {point}: {hits.Count} hit(s)");
                foreach (var hit in hits) Say($"    {hit.gameObject.name} module={hit.module.GetType().Name} depth={hit.depth} sort={hit.sortingLayer}/{hit.sortingOrder}");
            }

            // Real pointer through the input module: hover, press, release.
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
            yield return null;
            yield return null;
            var module = EventSystem.current.currentInputModule;
            Say($"module {module.GetType().Name}; pointer over GO={EventSystem.current.IsPointerOverGameObject()}; actions {(module is InputSystemUIInputModule ui ? ui.point.action.enabled.ToString() + " enabled, device " + ui.point.action.activeControl?.device?.displayName : "n/a")}");
            Say($"mouse.current={(Mouse.current != null ? Mouse.current.name : "null")} virtual position {mouse.position.ReadValue()}");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = center }.WithButton(MouseButton.Left));
            yield return null;
            Say($"after press: selected={(EventSystem.current.currentSelectedGameObject ? EventSystem.current.currentSelectedGameObject.name : "null")}");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = center });
            yield return null;
            yield return null;
            Say($"after real click: dialog={Object.FindAnyObjectByType<FigmaConfirmationDialog>()} mode={game.Mode} top='{flow.Input.TopOwner}'");
        }

        void Dump(string when)
        {
            Say($"--- canvases {when} ---");
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var rt = (RectTransform)c.transform;
                var scaler = c.GetComponent<CanvasScaler>();
                var raycaster = c.GetComponent<GraphicRaycaster>();
                Say($"Canvas {Tree(c.transform)} root={c.isRootCanvas} mode={c.renderMode} cam={(c.worldCamera ? c.worldCamera.name : "null")} " +
                    $"scale={c.scaleFactor:F4} override={c.overrideSorting} order={c.sortingOrder} rect={rt.rect} lossy={rt.lossyScale:F4} " +
                    $"scaler={(scaler ? scaler.uiScaleMode + "/" + scaler.screenMatchMode + "/" + scaler.matchWidthOrHeight : "none")} raycaster={(raycaster ? raycaster.GetType().Name + " blocking=" + raycaster.blockingObjects : "none")}");
            }
            var raycasters = RaycasterManager.GetRaycasters();
            Say($"raycasters registered: {string.Join(", ", raycasters.Select(r => Tree(r.transform)))}");
            Say($"eventSystem={(EventSystem.current ? Tree(EventSystem.current.transform) : "null")} module={(EventSystem.current ? EventSystem.current.currentInputModule.GetType().Name : "-")}");
        }
    }
}
