using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    // 独立广场的操作只供样板使用，正式地图直接驱动 TownClockLandmark。
    [DefaultExecutionOrder(40)]
    public sealed class TownClockSquarePreview : MonoBehaviour
    {
        public TownClockLandmark Clock;
        public PrototypeGameManager Game;

        void Start() => Game.SetMode(GameplayMode.Explore);

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || Game.Mode != GameplayMode.Explore) return;
            if (keys.f1Key.wasPressedThisFrame)
            {
                Clock.SetDialTime(8, 0);
                Clock.SetRunning(true);
                Clock.StrikeThree();
            }
            if (keys.f2Key.wasPressedThisFrame)
            {
                Clock.SetRunning(false);
                Clock.SetDialTime(3, 0);
            }
            if (keys.f3Key.wasPressedThisFrame)
            {
                Clock.SetDialTime(8, 1);
                Clock.SetRunning(true);
            }
            if (keys.f4Key.wasPressedThisFrame)
                Clock.SetHatchOpen(!keys.leftShiftKey.isPressed);
        }
    }
}
