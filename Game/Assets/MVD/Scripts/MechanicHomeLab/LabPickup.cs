using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// Tool pick-up for the residence lab (the oil can beside the repair toolbox). Lab only: it keeps its own
    /// collected flag and never touches story progress or the formal inventory.
    /// </summary>
    public sealed class LabPickup : MonoBehaviour, IInteractable
    {
        public string displayName = "注油壶";
        public string itemId = "lab.repair.oilcan";
        public PrototypeGameManager game;
        public UnityEngine.Events.UnityEvent onCollected = new UnityEngine.Events.UnityEvent();

        public bool Collected { get; private set; }
        public string Prompt => Collected ? displayName + "（已拿走）" : "拾起" + displayName;

        void Awake()
        {
            if (!game) game = FindAnyObjectByType<PrototypeGameManager>();
        }

        public void Interact()
        {
            if (Collected) return;
            Restore(true);
            if (game) game.Notify("拿到" + displayName + "。");
            onCollected.Invoke();
        }

        public void Restore(bool collected)
        {
            Collected = collected;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = !collected;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = !collected;
        }
    }
}
