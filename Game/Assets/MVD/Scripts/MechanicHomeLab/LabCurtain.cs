using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// A pair of curtains in the residence lab that the walker draws and opens: each panel hangs from its jamb and
    /// spreads along its rod toward the middle of the window. Lab only.
    /// </summary>
    public sealed class LabCurtain : MonoBehaviour, IInteractable
    {
        /// <summary>
        /// The two panels. Each stands on the rod above its jamb with no rotation of its own, so scaling it along
        /// the rod gathers it toward that jamb.
        /// </summary>
        public Transform Left, Right;
        /// <summary>World axis the rod runs along, with its length in it: the panels are scaled along it.</summary>
        public Vector3 Along = Vector3.right;
        /// <summary>Share of its run a panel takes up when drawn open.</summary>
        public float Gathered = .36f;
        /// <summary>Seconds the travel between open and closed takes.</summary>
        public float Seconds = 1.3f;
        /// <summary>State the pair was built in, and goes back to on a reset.</summary>
        public bool DrawnAtStart;

        [SerializeField] bool closed;
        public bool Closed { get => closed; private set => closed = value; }

        public string Prompt => Closed ? "拉开窗帘" : "拉上窗帘";
        public event System.Action<bool> Changed;

        float share, target;
        AudioSource slide;

        void Awake()
        {
            slide = GetComponent<AudioSource>();
            share = target = Closed ? 1f : Gathered;
            Spread(share);
        }

        public void Interact()
        {
            Closed = !Closed;
            target = Closed ? 1f : Gathered;
            if (slide) slide.Play();
            Changed?.Invoke(Closed);
        }

        void Update()
        {
            if (Mathf.Approximately(share, target)) return;
            share = Mathf.MoveTowards(share, target, Time.deltaTime / Mathf.Max(.1f, Seconds));
            Spread(share);
            // the panels are scaled into place, and the physics step leaves a collider whose only change is its scale
            // where it was: without this the walker keeps finding the cloth spread across the whole window
            Physics.SyncTransforms();
        }

        /// <summary>Puts the panels straight where `closed` has them, without motion or sound.</summary>
        public void Restore(bool closed)
        {
            Closed = closed;
            share = target = closed ? 1f : Gathered;
            Spread(share);
        }

        /// <summary>Back to the state the pair was built in.</summary>
        public void Restore() => Restore(DrawnAtStart);

        void Spread(float amount)
        {
            Vector3 scale = Vector3.one - new Vector3(Mathf.Abs(Along.x), 0f, Mathf.Abs(Along.z)) * (1f - amount);
            if (Left) Left.localScale = scale;
            if (Right) Right.localScale = scale;
        }
    }
}
