using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 住宅门的最小可开合实现（#76B）。正式门锁、钥匙与门的公共规则归 #72；
    /// 这里只做「推门 / 带门 + 门扇动画 + 状态事件」，并且不依赖 ImmersiveExperience
    /// （SwingDoor 需要它，住宅样板间里没有那套沉浸系统）。
    /// 读档走 <see cref="RestoreOpen"/>：只置状态，不发事件。
    /// </summary>
    public sealed class HouseDoor : MonoBehaviour, IInteractable
    {
        [Tooltip("绕这个变换的本地 Y 轴转。留空则用本物体。")]
        public Transform Leaf;
        public float OpenAngle = 92f;
        public float Duration = .55f;
        public string PromptText = "推开房门";
        public PrototypeGameManager Game;

        [Header("可选门锁（留空 KeyId 就是普通门）")]
        [Tooltip("需要的钥匙 id；玩家身上有这把才推得开")]
        public string KeyId;
        public string RequiredEvent;
        public Keyring Keys;
        public GridLinePanel Latch;
        [Tooltip("门锁着时被推")]
        public UnityEvent OnLocked = new UnityEvent();

        public UnityEvent OnOpenChanged = new UnityEvent();

        public bool IsOpen { get; private set; }

        public bool IsLocked
        {
            get
            {
                if (Latch != null && !Latch.Solved) return true;
                if (!string.IsNullOrEmpty(RequiredEvent) && !AlphaObserverMode.Active &&
                    AlphaPuzzleRuntime.Current?.HasEvent(RequiredEvent) != true) return true;
                if (string.IsNullOrEmpty(KeyId)) return false;
                var ring = Keys != null ? Keys : Keyring.Find();
                return ring == null || !ring.Has(KeyId);
            }
        }

        public string Prompt
        {
            get
            {
                if (IsOpen) return "关门";
                return IsLocked ? "门已锁" : PromptText;
            }
        }

        Quaternion basis;
        float angle;
        Collider[] leafColliders;
        Collider[] bodyColliders;
        BoxCollider interactionProxy;
        Bounds closedBounds;
        bool cached;

        void Awake() => Cache();

        void Cache()
        {
            if (cached) return;
            if (Leaf == null) Leaf = transform;
            basis = Leaf.localRotation;
            leafColliders = Leaf.GetComponentsInChildren<Collider>(true);
            bodyColliders = GetComponentsInChildren<Collider>(true);
            bool any = false;
            foreach (var collider in leafColliders)
            {
                if (!collider) continue;
                if (!any) { closedBounds = collider.bounds; any = true; }
                else closedBounds.Encapsulate(collider.bounds);
            }
            // 门开着时门扇碰撞要收起来，否则 1 m 的门洞会被门扇吃掉一半。
            // 留一枚薄代理在门扇自由边，玩家仍能对着门边按 E 关门。
            if (interactionProxy == null)
            {
                var proxy = new GameObject("Door interaction proxy");
                proxy.transform.SetParent(Leaf, false);
                proxy.transform.localPosition = new Vector3(-.85f, 1f, 0f);
                interactionProxy = proxy.AddComponent<BoxCollider>();
                interactionProxy.size = new Vector3(.16f, 1.8f, .12f);
            }
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            cached = true;
        }

        void ApplyCollision(bool open)
        {
            // 门打开时收起整扇门上的碰撞（门叶、把手、信箱口、铰链盖都可能不在 Leaf 下），
            // 只留门边薄代理，避免 1m 门洞被任意五金件卡住。
            if (bodyColliders != null)
                foreach (var collider in bodyColliders)
                    if (collider && collider != interactionProxy) collider.enabled = !open;
            else if (leafColliders != null)
                foreach (var leafCollider in leafColliders)
                    if (leafCollider && leafCollider != interactionProxy) leafCollider.enabled = !open;
            if (interactionProxy) interactionProxy.enabled = true;
        }

        public void Interact() => SetOpen(!IsOpen);

        /// <summary>开关门。关门前若玩家还站在门扇里，拒绝并提示，避免把人夹进墙里。</summary>
        public bool SetOpen(bool open)
        {
            Cache();
            if (IsOpen == open) return false;
            if (open && IsLocked)
            {
                if (Game != null) Game.Notify("门锁着。");
                OnLocked.Invoke();
                return false;
            }
            if (!open && WouldTrapPlayer())
            {
                if (Game != null) Game.Notify("先退开一点，再带上门。");
                return false;
            }
            IsOpen = open;
            ApplyCollision(open);
            OnOpenChanged.Invoke();
            return true;
        }

        /// <summary>读档：直接摆到目标状态，不播动画、不发事件。</summary>
        public void RestoreOpen(bool open)
        {
            Cache();
            IsOpen = open;
            angle = open ? OpenAngle : 0f;
            Leaf.localRotation = basis * Quaternion.Euler(0, angle, 0);
            ApplyCollision(open);
            Physics.SyncTransforms();
        }

        bool WouldTrapPlayer()
        {
            var player = Game != null ? Game.Player : FindAnyObjectByType<FirstPersonController>();
            if (player == null || player.Body == null) return false;
            return closedBounds.Intersects(player.Body.bounds);
        }

        void Update()
        {
            Cache();
            float target = IsOpen ? OpenAngle : 0f;
            if (Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, Mathf.Abs(OpenAngle) * Time.deltaTime / Mathf.Max(.05f, Duration));
            Leaf.localRotation = basis * Quaternion.Euler(0, angle, 0);
        }
    }
}
