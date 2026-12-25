using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class LabHearthSeat : MonoBehaviour, IInteractable
    {
        public const string Owner = "residence.hearth-seat";
        public Transform Eye;
        public bool NearFire;
        public LabHearthSeat FireView;
        public bool CanInspectFire => FireView && view && !leaving && blend >= 1f &&
            Vector3.Dot(view.transform.forward, (FireView.transform.position - view.transform.position).normalized) > .92f;
        public string Prompt => NearFire ? "凑近看火" : "坐下休息";

        AlphaInputCoordinator input;
        Camera view;
        Vector3 start;
        Quaternion startRotation;
        float blend, yaw, pitch;
        float startFov, standingFov;
        Vector3 standing;
        Quaternion standingRotation;
        bool leaving;

        public void Interact()
        {
            input = FindAnyObjectByType<AlphaInputCoordinator>();
            if (!input || !input.Player) return;
            if (input.InOverlay && !(NearFire && input.TopOwnerObject is LabHearthSeat seat && seat.CanInspectFire)) return;
            if (!input.Push(Owner, GameplayMode.Inspect, Leave, this, BeginExit)) return;
            view = input.Player.View;
            start = standing = view.transform.position;
            startRotation = standingRotation = view.transform.rotation;
            startFov = standingFov = view.fieldOfView;
            leaving = false;
            blend = yaw = pitch = 0f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Leave() => view = null;

        void BeginExit()
        {
            if (leaving || !view) return;
            leaving = true;
            start = view.transform.position;
            startRotation = view.transform.rotation;
            startFov = view.fieldOfView;
            blend = 0f;
        }

        void LateUpdate()
        {
            if (!view || input.TopOwnerObject != this) return;
            if (CanInspectFire && Keyboard.current?.fKey.wasPressedThisFrame == true)
            {
                FireView.Interact();
                return;
            }
            if (Keyboard.current?.eKey.wasPressedThisFrame == true && blend >= 1f)
            {
                BeginExit();
            }
            blend = Mathf.MoveTowards(blend, 1f, Time.unscaledDeltaTime / .48f);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            if (!leaving && !NearFire && blend >= 1f && Mouse.current is Mouse mouse)
            {
                Vector2 delta = mouse.delta.ReadValue() * (input.Player.LookSensitivity * .55f);
                yaw = Mathf.Clamp(yaw + delta.x, -33f, 33f);
                pitch = Mathf.Clamp(pitch - delta.y, -18f, 18f);
            }
            view.transform.SetPositionAndRotation(Vector3.Lerp(start, leaving ? standing : Eye.position, t),
                Quaternion.Slerp(startRotation, leaving ? standingRotation : Eye.rotation * Quaternion.Euler(pitch, yaw, 0f), t));
            view.fieldOfView = Mathf.Lerp(startFov, leaving ? standingFov : Mathf.Min(standingFov, NearFire ? 52f : 58f), t);
            if (leaving && blend >= 1f) input.Pop();
        }
    }
}
