using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>旅馆照片检查点：靠近后按 E 触发（P0 版只打日志 + 预留镜头推近，
    /// 推近动画在 UI 接线阶段实现）。照片内容留白——文案由小组填（基调宪法：受控冒犯，不写死）。</summary>
    public class PhotoInspect : MonoBehaviour
    {
        public float range = 2.2f;

        private FirstPersonController player;
        private InputAction inspect;

        private void OnEnable()
        {
            inspect = new InputAction("InspectPhoto", InputActionType.Button, "<Keyboard>/e");
            inspect.performed += OnInspect;
            inspect.Enable();
        }

        private void OnDisable()
        {
            inspect.Dispose();
            inspect = null;
        }

        private void OnInspect(InputAction.CallbackContext context)
        {
            if (player == null)
            {
                var game = FindAnyObjectByType<PrototypeGameManager>();
                if (game) player = game.Player;
            }
            bool near = player && player.Game.Mode == GameplayMode.Explore
                && Vector3.Distance(player.transform.position, transform.position) < range;
            if (near)
                Debug.Log("[PhotoInspect] 触发：照片里的街道就是窗外这条。（镜头推近在 UI 阶段接线）");
        }
    }
}
