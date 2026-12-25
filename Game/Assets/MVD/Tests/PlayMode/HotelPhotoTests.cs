using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class HotelPhotoTests
    {
        [UnityTest]
        public IEnumerator PhotoRespondsToKeyboardInExploreMode()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var photo = Object.FindAnyObjectByType<PhotoInspect>();
            Assert.IsNotNull(game);
            Assert.IsNotNull(photo);
            // 只定位输入验证起点，楼梯通行性需由另一次真实行走验收。
            game.Player.Place(new Vector3(-38.6f, 3.60f, -17.6f), 270f);
            game.SetMode(GameplayMode.Explore);
            yield return null;
            Assert.Less(Vector3.Distance(game.Player.transform.position, photo.transform.position), photo.range);

            var keyboard = InputSystem.AddDevice<Keyboard>();
            var oldBackground = InputSystem.settings.backgroundBehavior;
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldUpdate = InputSystem.settings.updateMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard.MakeCurrent();
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            try
            {
                yield return null;
                Assert.AreEqual(GameplayMode.Explore, game.Mode);
                InputState.Change(keyboard, new KeyboardState());
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(Key.E));
                Assert.IsTrue(keyboard.eKey.isPressed, "输入系统必须收到 E 键");
                LogAssert.Expect(LogType.Log,
                    "[PhotoInspect] 触发：照片里的街道就是窗外这条。（镜头推近在 UI 阶段接线）");
                yield return null;
                InputState.Change(keyboard, new KeyboardState());
                InputSystem.Update();
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.updateMode = oldUpdate;
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            }
        }
    }
}
