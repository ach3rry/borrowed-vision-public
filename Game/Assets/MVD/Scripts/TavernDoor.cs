using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>酒馆入口的厚木门。两套入口，契约不同。普通操作（<see cref="Interact"/>、<see cref="Unlock"/>、
    /// <see cref="Lock"/>）受锁态和物理约束：闩着不开，门扇不穿过人，没关严不能闩。读档恢复（<see cref="Restore"/>）
    /// 是强制的：不管门在不在动、门扇旁边有没有人，立刻落到给定的状态。门锁面板（#72）接通后由剧情层调
    /// <see cref="Unlock"/>。</summary>
    public sealed class TavernDoor : MonoBehaviour, IInteractable
    {
        public PrototypeGameManager Game;
        public GridLinePanel LockPanel;
        public Transform[] Hinges;
        /// <summary>每扇门开启后绕自身铰链的本地 Y 角，与 Hinges 一一对应。</summary>
        public float[] OpenAngles = { -95f, 95f };
        public float Duration = .8f;
        [TextArea] public string LockedMessage = "门从里面闩住了。锁面上是一块划满格线的铜板。";
        [TextArea] public string ClearingMessage = "先退开一点，再带上门。";
        [TextArea] public string CrowdedMessage = "门往这边开，先让开一点再推。";
        /// <summary>门扇停住时离人物胶囊留的空隙。</summary>
        public float Clearance = .05f;

        [SerializeField] bool locked = true;
        [SerializeField] bool open;

        /// <summary>锁/开变化通知，供 #71 桥接记录状态（原子恢复由 Restore 一次完成）。</summary>
        public UnityEvent<bool> OnLockedChanged = new UnityEvent<bool>();
        public UnityEvent<bool> OnOpenChanged = new UnityEvent<bool>();

        /// <summary>门扇的一块碰撞体：中心和朝向都相对铰链，半尺寸已算进缩放。</summary>
        struct LeafPart
        {
            public Vector3 Center, Half;
            public Quaternion Turn;
        }

        const float Step = 2f; // 每查一次最多转过的角度：门扇最外端约 3 cm
        LeafPart[][] parts;
        float[] angle;
        float[] reach;

        public bool Locked => locked;
        public bool IsOpen => open;
        /// <summary>门扇还没转到目标：在动，或者被人挡着在等。</summary>
        public bool Moving { get; private set; }
        /// <summary>再转就要蹭到人，门扇停着等人让开。</summary>
        public bool Held { get; private set; }
        public string Prompt => locked ? LockPanel != null ? "查看酒馆铜板锁" : "推门（闩着）" : open ? "带上门" : "推门";

        void Awake()
        {
            if (Hinges == null || Hinges.Length == 0 || OpenAngles == null || OpenAngles.Length != Hinges.Length)
                throw new System.InvalidOperationException("酒馆门需要至少一扇门，且 OpenAngles 与 Hinges 数量一致。");
            angle = new float[Hinges.Length];
            reach = new float[Hinges.Length];
            parts = new LeafPart[Hinges.Length][];
            for (int i = 0; i < Hinges.Length; i++)
            {
                angle[i] = open ? OpenAngles[i] : 0f;
                Hinges[i].localRotation = Quaternion.Euler(0f, angle[i], 0f);
                ReadParts(i);
            }
        }

        void ReadParts(int i)
        {
            var hinge = Hinges[i];
            // 部件数据都记在「转角 0」的框架里：场景带着开着的状态启动时，先摆回 0 再读，读完恢复。
            var keep = hinge.localRotation;
            hinge.localRotation = Quaternion.identity;
            var boxes = hinge.GetComponentsInChildren<BoxCollider>();
            parts[i] = new LeafPart[boxes.Length];
            reach[i] = 0f;
            for (int b = 0; b < boxes.Length; b++)
            {
                parts[i][b].Center = Quaternion.Inverse(hinge.rotation) * (boxes[b].transform.position - hinge.position);
                parts[i][b].Turn = Quaternion.Inverse(hinge.rotation) * boxes[b].transform.rotation;
                parts[i][b].Half = Vector3.Scale(boxes[b].size, boxes[b].transform.lossyScale) * .5f;
                Vector3 corner = new Vector3(Mathf.Abs(parts[i][b].Center.x) + parts[i][b].Half.x, 0f,
                    Mathf.Abs(parts[i][b].Center.z) + parts[i][b].Half.z);
                reach[i] = Mathf.Max(reach[i], corner.magnitude);
            }
            hinge.localRotation = keep;
        }

        void Update()
        {
            if (angle == null) return;
            var body = PlayerBody();
            bool moving = false, held = false;
            float frame = Time.deltaTime / Mathf.Max(Duration, .01f);
            for (int i = 0; i < Hinges.Length; i++)
            {
                float target = open ? OpenAngles[i] : 0f;
                if (angle[i] == target) continue;
                moving = true;
                float stepTarget = Mathf.MoveTowards(angle[i], target, Mathf.Abs(OpenAngles[i]) * frame);
                float clear = FurthestClearTurn(i, angle[i], stepTarget, body);
                held |= clear != stepTarget;
                if (clear != angle[i]) Turn(i, clear);
            }
            Moving = moving;
            Held = held;
        }

        public void Interact()
        {
            if (locked)
            {
                if (LockPanel != null) LockPanel.Interact();
                else Notify(LockedMessage);
                return;
            }
            var body = PlayerBody();
            if (open)
            {
                // 合拢的整段路先走一遍：任何一扇沿途会贴到人，就不动，免得门扇追着人走。
                for (int i = 0; i < Hinges.Length; i++)
                    if (FurthestClearTurn(i, angle[i], 0f, body) != 0f)
                    {
                        Notify(ClearingMessage);
                        return;
                    }
            }
            else if (BlockedAtStart(body))
            {
                Notify(CrowdedMessage);
                return;
            }
            open = !open;
            OnOpenChanged.Invoke(open);
        }

        /// <summary>开门时每扇都转不动第一步：人就贴在门后。</summary>
        bool BlockedAtStart(CharacterController body)
        {
            for (int i = 0; i < Hinges.Length; i++)
                if (FurthestClearTurn(i, angle[i], OpenAngles[i], body) != angle[i]) return false;
            return true;
        }

        public void Unlock()
        {
            if (!locked) return;
            locked = false;
            OnLockedChanged.Invoke(false);
        }

        /// <summary>闩门。门扇关严、门不在动，才闩得上。</summary>
        public bool Lock()
        {
            if (open || !Shut()) return false;
            if (locked) return true;
            locked = true;
            OnLockedChanged.Invoke(true);
            return true;
        }

        /// <summary>读档后恢复门的状态（#71 存档接入）。强制：不受锁态约束，不管门在不在动、门扇旁边有没有人，
        /// 立刻落到给定的状态，不重发存档事件。</summary>
        public void Restore(bool isLocked, bool isOpen)
        {
            if (isLocked && isOpen) throw new System.InvalidOperationException("门不能既锁着又开着。");
            locked = isLocked;
            open = isOpen;
            Moving = Held = false;
            if (angle == null) return;
            for (int i = 0; i < Hinges.Length; i++) Turn(i, open ? OpenAngles[i] : 0f);
            Physics.SyncTransforms();
        }

        void Turn(int i, float value)
        {
            angle[i] = value;
            Hinges[i].localRotation = Quaternion.Euler(0f, value, 0f);
        }

        bool Shut()
        {
            if (angle == null) return !open;
            for (int i = 0; i < Hinges.Length; i++)
                if (angle[i] != 0f) return false;
            return true;
        }

        /// <summary>从 from 转到 to，沿途每一小步都量门扇离人有多远，返回走得到的最远角度。
        /// 只有继续转会让门扇更靠近人（近过 <see cref="Clearance"/>）才停：人贴着门扇、门往远处转的，照转。</summary>
        float FurthestClearTurn(int i, float from, float to, CharacterController body)
        {
            if (body == null || from == to) return to;
            float last = from, gap = LeafGap(i, from, body);
            for (float next = from; next != to;)
            {
                next = Mathf.MoveTowards(next, to, Step);
                float nextGap = LeafGap(i, next, body);
                if (nextGap < Clearance && nextGap < gap) break;
                gap = nextGap;
                last = next;
            }
            return last;
        }

        /// <summary>门扇转到 at 时离人物胶囊多远（表面到表面）。人离铰链远、门扇够不着时是无穷远。</summary>
        float LeafGap(int i, float at, CharacterController body)
        {
            var hinge = Hinges[i];
            Vector3 pivot = hinge.parent.TransformPoint(hinge.localPosition);
            var turn = hinge.parent.rotation * Quaternion.Euler(0f, at, 0f);
            Vector3 foot = body.transform.TransformPoint(body.center) - Vector3.up * (body.height * .5f - body.radius);
            Vector3 flat = foot - pivot;
            flat.y = 0f;
            if (flat.magnitude > reach[i] + body.radius + Clearance) return float.PositiveInfinity;
            float span = body.height - body.radius * 2f, gap = float.PositiveInfinity;
            foreach (var part in parts[i])
                gap = Mathf.Min(gap, Gap(foot, span, body.radius, pivot + turn * part.Center, turn * part.Turn, part.Half));
            return gap;
        }

        /// <summary>竖直胶囊的表面到一块绕竖轴摆放的门板有多远。</summary>
        static float Gap(Vector3 foot, float span, float radius, Vector3 center, Quaternion turn, Vector3 half)
        {
            var frame = Quaternion.Inverse(turn);
            Vector3 low = frame * (foot - center);
            float top = (frame * (foot + Vector3.up * span - center)).y;
            float x = Mathf.Max(Mathf.Abs(low.x) - half.x, 0f), z = Mathf.Max(Mathf.Abs(low.z) - half.z, 0f);
            float y = top < -half.y ? -half.y - top : low.y > half.y ? low.y - half.y : 0f;
            return Mathf.Sqrt(x * x + y * y + z * z) - radius;
        }

        void Notify(string message)
        {
            if (!Game) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Game) Game.Notify(message);
        }

        /// <summary>没显式接游戏管理器时，自己找场景里那一个：装配进正式地图时漏接，提示和阻挡也不至于悄悄失效。</summary>
        CharacterController PlayerBody()
        {
            if (!Game) Game = FindAnyObjectByType<PrototypeGameManager>();
            return Game && Game.Player ? Game.Player.Body : null;
        }
    }
}
