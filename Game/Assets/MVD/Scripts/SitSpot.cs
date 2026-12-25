using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 非任务性交互：坐下 / 起身（#6 生活化交互）。按 E 坐下，视角降低、移动锁定、仍可环顾；
    /// 再按 E 或 Esc 起身，回到原来的站位与眼高。不写存档、不发奖励、不影响谜题。
    /// 挂在椅子本身即可：交互射线打到椅子就出现「坐下」提示。
    /// </summary>
    public sealed class SitSpot : MonoBehaviour, IInteractable
    {
        public PrototypeGameManager Game;
        public FirstPersonController Player;
        [Tooltip("坐下时的眼高（相对脚底）。普通椅面约 1.15–1.25。")]
        public float SeatedEyeHeight = 1.18f;
        [Tooltip("身体相对椅面往后让开的距离，避免和桌沿挤在一起。")]
        public float BackOff = .10f;
        [Tooltip("坐下时临时关掉的碰撞体（一般是椅子本身），起身再打开。")]
        public Collider SeatCollider;
        public string SitPrompt = "坐下";
        public string StandPrompt = "起身";

        public bool Sitting { get; private set; }
        Vector3 standPosition;
        float standYaw, standEye;

        public string Prompt => Sitting ? StandPrompt : SitPrompt;

        void Awake()
        {
            if (SeatCollider == null) SeatCollider = GetComponent<Collider>();
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Player == null && Game != null) Player = Game.Player;
        }

        public void Interact()
        {
            if (Game == null || Player == null) return;
            if (Sitting) Stand();
            else Sit();
        }

        void Sit()
        {
            if (Player.Seated) return;
            standPosition = Player.transform.position;
            standYaw = Player.transform.eulerAngles.y;
            standEye = Player.EyeHeight;
            var seat = transform.position + transform.forward * -BackOff;
            Player.Place(seat, transform.eulerAngles.y);
            Player.Seated = true;
            Player.SetEyeHeight(SeatedEyeHeight);
            if (SeatCollider != null) SeatCollider.enabled = false;   // 椅子不挡住自己的坐姿
            Sitting = true;
            Game.Notify("坐下了。按 E 起身。");
        }

        void Stand()
        {
            Sitting = false;
            Player.Seated = false;
            if (SeatCollider != null) SeatCollider.enabled = true;
            Player.Place(standPosition, standYaw);
            Player.SetEyeHeight(standEye > 0f ? standEye : 1.65f);
            Game.Notify("起身。");
        }

        void Update()
        {
            // 坐下时 Esc 也能起身；Esc 打开暂停面板时先站起来，避免回来后还坐在椅子里。
            if (!Sitting) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Stand();
        }

        void OnDisable()
        {
            if (!Sitting) return;
            Sitting = false;
            if (SeatCollider != null) SeatCollider.enabled = true;
            if (Player != null)
            {
                Player.Seated = false;
                Player.SetEyeHeight(standEye > 0f ? standEye : 1.65f);
            }
        }
    }
}
