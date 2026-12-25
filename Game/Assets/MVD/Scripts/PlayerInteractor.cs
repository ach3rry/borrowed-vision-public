using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public Camera View;
        public float Range=3;
        public IInteractable Target { get; private set; }
        public bool Scan()
        {
            Target = null;
            if (Game.Mode != GameplayMode.Explore) return false;
            if (Physics.Raycast(View.transform.position, View.transform.forward, out var hit, Range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                Target = hit.collider.GetComponentInParent<IInteractable>();
            return Target != null;
        }
        public bool TryInteract()
        {
            if (!Scan()) return false;
            Target.Interact();
            return true;
        }
        void Update()
        {
            Scan();
            if (!AlphaInputCoordinator.InputConsumedThisFrame && Keyboard.current != null &&
                Keyboard.current.eKey.wasPressedThisFrame) TryInteract();
        }
    }
}
