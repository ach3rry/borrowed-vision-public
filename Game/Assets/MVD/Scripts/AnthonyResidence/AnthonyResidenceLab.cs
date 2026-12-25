using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 实验室启动件：把控制权交给玩家（探索模式、锁鼠标），Esc 释放鼠标、点画面重新锁定。
    /// 正式地图不用它——正式图由 AlphaMainlineFlow / AlphaInputCoordinator 管输入。
    /// </summary>
    public sealed class AnthonyResidenceLab : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public PlayerInteractor Interactor;
        public AlphaInputCoordinator Input;
        public Camera View;
        public AnthonyResidenceHud Hud;

        void Start()
        {
            Wire();
            // 只进入探索模式，不自动锁鼠标：批处理里自动锁会抢走正在用电脑的人的鼠标。
            // 在 Game 视图里点一下才锁定并开始转视角。
            Game.SetMode(GameplayMode.Explore);
        }

        /// <summary>把近景面板接到输入层：E 打开、Esc 关闭、关掉后回到探索。正式图由 AlphaMainlineFlow 负责，这里给实验室兜底。</summary>
        void Wire()
        {
            foreach (var panel in FindObjectsByType<FocusPanel>(FindObjectsSortMode.None))
                Connect(panel, panel.OnUse, panel.OnClosed, panel.Close, panel.Open);
            foreach (var panel in FindObjectsByType<GridLinePanel>(FindObjectsSortMode.None))
                Connect(panel, panel.OnUse, panel.OnClosed, panel.Close, panel.Open);
            foreach (var door in FindObjectsByType<HouseDoor>(FindObjectsSortMode.None))
            {
                door.Game = Game;
                var latch = FindObjectsByType<GridLinePanel>(FindObjectsSortMode.None)
                    .FirstOrDefault(panel => panel.name.Contains("lock"));
                if (latch) door.Latch = latch;
            }
        }

        void Connect(MonoBehaviour panel, UnityEngine.Events.UnityEvent use, UnityEngine.Events.UnityEvent closed,
            System.Action close, System.Func<Camera, bool> open)
        {
            string owner = panel.name;
            use.AddListener(() =>
            {
                if (!Input.Push(owner, GameplayMode.Inspect, close, panel)) return;
                if (!open(View)) Input.Pop();
            });
            closed.AddListener(() =>
            {
                if (Input.TopOwnerObject == panel) Input.Pop();
            });
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (Hud != null) { Hud.Toggle(); return; }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Game.SetMode(GameplayMode.Pause);
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked
                && (Hud == null || !Hud.Paused))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                Game.SetMode(GameplayMode.Explore);
            }
        }

    }
}
