using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class WhitePerceptionPreview : MonoBehaviour
    {
        public WhitePerceptionHall Hall;
        public Camera View;
        public bool ShowControls = true;
        CharacterController body;
        CursorLockMode previousLock;
        bool previousVisible;
        bool ownsCursor;
        float pitch;
        float verticalSpeed;
        GUIStyle hint;

        void Awake() => body = GetComponent<CharacterController>();

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) Hall.Request(WhitePerceptionHall.Mode.Everyday);
            if (keyboard.digit2Key.wasPressedThisFrame) Hall.Request(WhitePerceptionHall.Mode.Sculpture);
            if (keyboard.digit3Key.wasPressedThisFrame) Hall.Request(WhitePerceptionHall.Mode.Revelation);
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                EndPreview(false);
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !ownsCursor)
            {
                pitch = Mathf.DeltaAngle(0f, View.transform.localEulerAngles.x);
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                ownsCursor = true;
            }
            else if (ownsCursor && mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue() * .12f;
                if (look != Vector2.zero)
                {
                    transform.Rotate(0, look.x, 0);
                    pitch = Mathf.Clamp(pitch - look.y, -72f, 72f);
                    View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                }
            }
            Vector2 move = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            float delta = Time.deltaTime;
            verticalSpeed = body.isGrounded ? -2f : Mathf.Max(verticalSpeed - 19f * delta, -14f);
            Vector3 path = (transform.right * move.x + transform.forward * move.y).normalized * 2.55f;
            body.Move((path + Vector3.up * verticalSpeed) * delta);
        }

        void EndPreview(bool immediate)
        {
            if (Hall)
            {
                if (immediate) Hall.SetImmediate(WhitePerceptionHall.Mode.Everyday);
                else Hall.Request(WhitePerceptionHall.Mode.Everyday);
            }
            if (!ownsCursor) return;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
            ownsCursor = false;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) EndPreview(true);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) EndPreview(true);
        }

        void OnDisable() => EndPreview(true);

        void OnGUI()
        {
            if (!ShowControls) return;
            hint ??= new GUIStyle(GUI.skin.label)
            {
                font = MVDHUD.GetFont(),
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(.92f, .88f, .78f) }
            };
            GUI.Label(new Rect(0, Screen.height - 47, Screen.width, 36),
                "WASD 行走  ·  点击后转动视角  ·  1 日常 / 2 白模 / 3 显现  ·  Esc 还原", hint);
        }
    }
}
