using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 内室演出：主教祷告 → 起身 → 转向 → 经真实门口离场 → 摆渡人在地面锚点显现。
    /// 状态机显式区分阶段，根位移/转向由本组件独占；对白、过场与读档只通过公开状态与事件交互。
    /// 不写台词、不判谜题；演出完成事件与 seen.god 分开持久化。
    /// </summary>
    public sealed class InnerRoomTableau : MonoBehaviour
    {
        public const string FinishedEventId = "performance.church.inner.finished";

        public enum TableauPhase
        {
            Dormant, Intro, EndPrayer, TurnToExit, WalkToExit, ExitBehindWall, RevealFerryman, Finished
        }

        public string PerformanceId = "church.inner";
        public Transform Bishop;
        [Tooltip("主教最终的真实遮挡离场点（在门外的墙后）；路线与真实碰撞/地面一起校验。")]
        public Transform BishopExit;
        [Tooltip("内室门洞中心附近的世界锚点；路径途经这里，避免直线穿墙。")]
        public Transform InnerDoorway;
        public Transform Ferryman;
        [Header("旧字段（兼容场景序列化，不再用于埋地升起）")]
        public Vector3 FerrymanRise = new Vector3(0f, -2.1f, 0f);
        // Mixamo Walking：32 帧@30fps=1.033s，2 步，源步长 0.816m/步；按要求把腿摆/足行程压到 50cm 步长。
        public const float WalkStrideScale = .50f / .816f;
        public const float WalkSpeed = 1.58f * WalkStrideScale; // ≈0.968 m/s = 0.50m × 116步/分
        public float RiseDelay = 3.2f;
        public float RiseSeconds = 1.8f;

        [Header("状态机时长")]
        [Tooltip("演出开始到摆渡人显现之间的站定留白；12-19 起主教不做手部动作，只站着。")]
        public float EndPrayerSeconds = .95f;
        public float TurnSpeed = 180f;
        public float RevealSeconds = 1.1f;
        [Tooltip("显现前的一段停滞：主教离场后、摆渡人登场前的留白，避免突然出现。")]
        public float RevealDelay = .55f;
        public float ExitSettleSeconds = .16f;
        public float PlayerBlockRadius = .52f;

        [Tooltip("勾上时，玩家一踏进触发器就开始；关掉则由外部调 Begin")]
        public bool TriggerOnEnter = true;
        public PrototypeGameManager Game;
        public AlphaStoryDirector Story;
        public HouseDoor InnerDoor;
        /// <summary>演出一开始发一次（玩家踏进内室）。开场旁白挂在这上面。</summary>
        public UnityEvent OnBegan = new UnityEvent();
        public UnityEvent OnFinished = new UnityEvent();
        /// <summary>旧的无原因布尔 Hold；新代码用 SetHold(reason, held) / Hold 仍兼容。</summary>
        public Func<bool> Hold;

        public bool Playing { get; private set; }
        public bool Finished { get; private set; }
        public TableauPhase Phase { get; private set; } = TableauPhase.Dormant;
        public bool PreviewAuthorized { get; private set; }
        public bool WaitingForPlayer { get; private set; }
        public bool BishopLeaving => (Playing && Phase != TableauPhase.Intro && Phase != TableauPhase.Dormant) || Finished;
        public bool BishopWalking => Playing && Phase == TableauPhase.WalkToExit;
        public bool BishopPraying => !Playing && !Finished;

        /// <summary>供 AlphaStoryNpc 逐阶段选择动画，不再由它拼接时间阈值。</summary>
        public string BishopAction
        {
            get
            {
                if (!Playing) return "Idle";
                switch (Phase)
                {
                    case TableauPhase.Intro: return "Idle";
                    case TableauPhase.EndPrayer: return "Idle";
                    case TableauPhase.TurnToExit: return "Turn";
                    case TableauPhase.WalkToExit: return WaitingForPlayer ? "Idle" : "Walk";
                    default: return "Idle";
                }
            }
        }

        readonly HashSet<string> holds = new();
        bool shotActive;
        FirstPersonController shotPlayer;
        Transform shotView;
        Vector3 shotSavedLocalPosition;
        Quaternion shotSavedLocalRotation;
        float shotSavedFov;
        float shotStartedAt;
        Canvas shotCanvas;
        Image shotBlackout;
        RawImage shotFilter;
        Texture2D shotFilterTexture;
        float shotBlackoutAlpha, shotFilterAlpha;
        Vector3 shotCamPosition;
        Quaternion shotCamRotation;
        Vector3 bishopStart;
        Quaternion prayerRotation;
        Vector3 ferryRest;
        Quaternion ferryRotation;
        Light[] ferryLights = Array.Empty<Light>();
        float[] ferryLightTargets = Array.Empty<float>();
        readonly List<Vector3> route = new();
        int routeIndex;
        int exitRedirects;
        float phaseClock;
        bool cached;
        BoxCollider volume;
        NpcLocomotion bishopGait;
        bool heldGait;

        void Awake() => Cache();

        void Cache()
        {
            if (cached) return;
            if (Bishop != null)
            {
                bishopStart = Bishop.position;
                prayerRotation = Bishop.rotation;
                var animator = Bishop.GetComponentInChildren<Animator>();
                if (animator != null) bishopGait = animator.GetComponent<NpcLocomotion>();
                if (bishopGait == null && animator != null) bishopGait = animator.gameObject.AddComponent<NpcLocomotion>();
            }
            if (Ferryman != null)
            {
                ferryRest = GroundSnapped(Ferryman.position);
                ferryRotation = Ferryman.rotation;
                ferryLights = Ferryman.GetComponentsInChildren<Light>(true);
                ferryLightTargets = new float[ferryLights.Length];
                for (int i = 0; i < ferryLights.Length; i++) ferryLightTargets[i] = ferryLights[i].intensity;
                // 12-20 用户：站姿里右脚脚尖略抬、左脚略低，只靠根节点高度会看起来悬浮。
                // 复用步态层的双脚地面 IK，把两只脚都锁到真实地面（不走动也持续生效）。
                var ferryAnimator = Ferryman.GetComponentInChildren<Animator>();
                if (ferryAnimator != null && ferryAnimator.isHuman)
                {
                    var ferryGait = ferryAnimator.GetComponent<NpcLocomotion>();
                    if (ferryGait == null) ferryGait = ferryAnimator.gameObject.AddComponent<NpcLocomotion>();
                    ferryGait.FootLockEnabled = true;
                    ferryGait.MaxCorrection = .28f;
                    ferryGait.StandForwardShift = .16f;
                }
            }
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Story == null) Story = FindAnyObjectByType<AlphaStoryDirector>();
            if (InnerDoor == null)
            {
                foreach (var door in FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (door != null && !string.IsNullOrEmpty(door.KeyId)) { InnerDoor = door; break; }
            }
            if (InnerDoorway == null)
            {
                var anchor = GameObject.Find("Anchor_InnerDoor");
                if (anchor != null) InnerDoorway = anchor.transform;
            }
            volume = GetComponent<BoxCollider>();
            cached = true;
            if (Finished) ApplyFinished();
            else if (!Playing) ApplyIdle();
        }

        /// <summary>
        /// 把显现锚点吸附到真实地面：从锚点上方下射，取命中点，再用模型自身脚底高度补偿。
        /// 锚点若已落在地面上（含台阶），不会下移；找不到地面时保留原高度并记一条警告，绝不埋到地下。
        /// </summary>
        Vector3 GroundSnapped(Vector3 anchor)
        {
            Vector3 origin = anchor + Vector3.up * 1.2f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Debug.LogWarning("[InnerRoomTableau] 摆渡人锚点下方没有地面，保留锚点高度：" + anchor);
                return anchor;
            }
            float sole = 0f;
            var anim = Ferryman != null ? Ferryman.GetComponentInChildren<Animator>() : null;
            if (anim != null && anim.isHuman) sole = anim.rightFeetBottomHeight;
            float y = hit.point.y + sole;
            // 只允许向下修正悬空，且不超过 1.5m；锚点若已在地面之上不多动，避免突然下沉。
            y = Mathf.Clamp(y, anchor.y - 1.5f, anchor.y);
            return new Vector3(anchor.x, y, anchor.z);
        }

        /// <summary>独立样板或镜头测试可以显式授权，不走正式剧情门槛；正式 Town 不调用。</summary>
        public void AuthorizePreview() => PreviewAuthorized = true;

        /// <summary>显式原因的 Hold：对话/暂停/叠层谁持有谁释放；Abort / 完成 / 销毁时统一清空。</summary>
        public void SetHold(string reason, bool held)
        {
            if (string.IsNullOrEmpty(reason)) return;
            if (held) holds.Add(reason); else holds.Remove(reason);
        }

        void ReleaseHolds() => holds.Clear();

        bool IsHeld()
        {
            if (holds.Count > 0) return true;
            if (Hold != null && Hold()) return true;
            // 开场对白正在播时演出必须停住；对话取消/结束下一帧自动释放（不依赖外部闭包）。
            if (Phase == TableauPhase.Intro && Story != null && Story.Dialogue != null && Story.Dialogue.IsPlaying) return true;
            // 暂停/设置/阅读/观察者等叠层期间也不得偷偷推进演出。
            if (Story != null && Game != null && Game.Mode != GameplayMode.Explore && Game.Mode != GameplayMode.Dialogue) return true;
            return false;
        }

        bool PlayerInside()
        {
            if (volume == null) return false;
            var player = Game != null ? Game.Player : FindAnyObjectByType<FirstPersonController>();
            if (player == null) return false;
            Vector3 p = player.transform.position;
            Bounds area = volume.bounds;
            if (p.x < area.min.x || p.x > area.max.x) return false;
            if (p.z < area.min.z || p.z > area.max.z) return false;
            if (p.y < area.min.y - 2.2f || p.y > area.max.y) return false;
            return true;
        }

        /// <summary>正式触发必须同时：church.inner 阶段、内室门已解锁且已打开、玩家在合法触发体内；非观察者。</summary>
        public bool AuthorizedToBegin()
        {
            if (PreviewAuthorized) return true;
            if (Story == null) return true; // 独立 ChurchNave 样板/演出镜头测试，无正式主线
            if (AlphaObserverMode.Active) return false;
            if (Story.StageId != "church.inner") return false;
            if (InnerDoor != null && (InnerDoor.IsLocked || !InnerDoor.IsOpen)) return false;
            return PlayerInside();
        }

        void OnTriggerEnter(Collider other)
        {
            if (!TriggerOnEnter) return;
            if (other.GetComponentInParent<FirstPersonController>() == null) return;
            Begin();
        }

        void WatchPlayer()
        {
            if (!PlayerInside()) return;
            Begin();
        }

        public void Begin()
        {
            if (Finished || Playing) return;
            Cache();
            if (!AuthorizedToBegin()) return;
            Playing = true;
            Phase = TableauPhase.Intro;
            phaseClock = 0f;
            WaitingForPlayer = false;
            ReleaseHolds();
            if (Bishop != null)
            {
                Bishop.position = bishopStart;
                Bishop.rotation = prayerRotation;
                Bishop.gameObject.SetActive(true);
            }
            if (Ferryman != null)
            {
                Ferryman.position = ferryRest;
                Ferryman.rotation = ferryRotation;
                Ferryman.localScale = Vector3.one;
                Ferryman.gameObject.SetActive(false);
            }
            OnBegan.Invoke();
        }

        public void Abort()
        {
            if (Finished) return;
            EndShot();
            Playing = false;
            Phase = TableauPhase.Dormant;
            WaitingForPlayer = false;
            heldGait = false;
            ReleaseHolds();
            ApplyIdle();
        }

        void Update()
        {
            if (!Playing)
            {
                TickShotWhenIdle();
                if (TriggerOnEnter && !Finished) WatchPlayer();
                return;
            }
            if (AlphaObserverMode.Active) return;
            if (shotActive) ReassertShotCamera();
            if (IsHeld())
            {
                // 暂停/对话/叠层期间：舞台计时停住；无行走流程下只需保持脚锁关闭。
                if (!heldGait) { heldGait = true; SetGait(false, false); }
                return;
            }
            if (heldGait)
            {
                heldGait = false;
                SetGait(false, true);
            }
            phaseClock += Time.deltaTime;
            switch (Phase)
            {
                case TableauPhase.Intro:
                    Phase = TableauPhase.EndPrayer;
                    phaseClock = 0f;
                    break;
                case TableauPhase.EndPrayer:
                    if (phaseClock >= Mathf.Max(.05f, EndPrayerSeconds))
                    {
                        BeginReveal();
                    }
                    break;
                case TableauPhase.TurnToExit:
                    StepTurn();
                    break;
                case TableauPhase.WalkToExit:
                    StepWalk();
                    break;
                case TableauPhase.ExitBehindWall:
                    StepExit();
                    break;
                case TableauPhase.RevealFerryman:
                    StepReveal();
                    break;
            }
        }

        /// <summary>用世界空间锚点拼路线：优先直线走到门内中轴，再沿中心穿门；直线被挡才走左侧通道折线。</summary>
        void BuildRoute()
        {
            route.Clear();
            routeIndex = 0;
            exitRedirects = 0;
            if (Bishop == null) return;
            Vector3 doorway = InnerDoorway != null ? InnerDoorway.position : (BishopExit != null ? BishopExit.position : bishopStart);
            doorway.y = bishopStart.y;
            Vector3 insideCenter = new Vector3(doorway.x, bishopStart.y, doorway.z + 1.55f);
            Vector3 lane = new Vector3(bishopStart.x, bishopStart.y, Mathf.Max(doorway.z + .9f, bishopStart.z - 1.5f));
            Vector3 hidden = FindHiddenExit(doorway);
            var exitArc = DoorExitArc(doorway, hidden);
            var direct = new List<Vector3> { insideCenter, doorway };
            direct.AddRange(exitArc);
            var around = new List<Vector3> { lane, insideCenter, doorway };
            around.AddRange(exitArc);
            // 兜底：如果圆弧被家具挡，使用经过碰撞校验的直线到遮挡点（可能触发停步 Turn）。
            var legacy = new List<Vector3> { insideCenter, doorway, hidden };
            var chosen = direct;
            foreach (var option in new[] { direct, around, legacy })
            {
                bool blocked = false;
                Vector3 prev = bishopStart;
                foreach (var point in option)
                {
                    if (SegmentBlocked(prev, point)) { blocked = true; break; }
                    prev = point;
                }
                if (!blocked) { chosen = option; break; }
            }
            Vector3 cursor = bishopStart;
            foreach (var point in chosen)
            {
                if ((point - cursor).sqrMagnitude < .01f) continue;
                route.Add(point);
                if (SegmentBlocked(cursor, point)) Debug.LogWarning("[InnerRoomTableau] 离场路线段被静态碰撞阻挡：" + cursor + " → " + point);
                cursor = point;
            }
            float total = 0f;
            Vector3 prevPoint = bishopStart;
            foreach (var point in route) { total += Vector3.Distance(prevPoint, point); prevPoint = point; }
            Debug.Log("[InnerRoomTableau] route points=" + route.Count + " length=" + total.ToString("F2") + " speed=" + WalkSpeed.ToString("F2") + " direct=" + (chosen == direct));
        }

        /// <summary>
        /// 门洞外的平滑右/左转：从门槛沿门洞切线（向南）出发，用二次 Bezier 转到墙后遮挡点。
        /// 采样 5 点，方向从南平滑转到西/东，不出现原地停步拧根节点。
        /// </summary>
        List<Vector3> DoorExitArc(Vector3 doorway, Vector3 hidden)
        {
            var points = new List<Vector3>();
            Vector3 ctrl = doorway + new Vector3(0f, 0f, -1.0f);
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                float u = 1f - t;
                points.Add(u * u * doorway + 2f * u * t * ctrl + t * t * hidden);
            }
            return points;
        }

        Vector3 FindHiddenExit(Vector3 doorway)
        {
            if (TryFindHiddenExit(doorway, out var hidden)) return hidden;
            Debug.LogWarning("[InnerRoomTableau] 没有找到被真实遮挡的离场点，退回门洞左侧：" + doorway);
            return doorway + new Vector3(-1.55f, 0f, -.08f);
        }

        bool TryFindHiddenExit(Vector3 doorway, out Vector3 hidden)
        {
            Vector3 insideCenter = new Vector3(doorway.x, bishopStart.y, doorway.z + 1.55f);
            // 原来的 1.55m 侧移从内室中轴看正好穿过门洞，挡不住；沿两侧墙根放大到 2.0–3.2m。
            foreach (float sign in new[] { -1f, 1f })
            {
                foreach (float dist in new[] { 2.0f, 2.4f, 2.8f, 3.2f })
                {
                    Vector3 candidate = doorway + new Vector3(sign * dist, 0f, -.08f);
                    if (BlockedByWorld(candidate)) continue;
                    if (IsVisibleFromPlayer(candidate + Vector3.up * 1.3f)) continue;
                    if (SegmentBlocked(doorway, candidate)) continue;
                    hidden = candidate; return true;
                }
            }
            // 玩家若已退到中殿/门外：从门内两侧墙后找；路径要绕回门内中轴，不能斜穿墙。
            foreach (float dz in new[] { 1.55f, 1.75f, 1.95f, 2.3f })
            foreach (float dist in new[] { 1.5f, 1.7f, 2.0f, 2.4f })
            foreach (float sign in new[] { -1f, 1f })
            {
                Vector3 candidate = doorway + new Vector3(sign * dist, 0f, dz);
                if (BlockedByWorld(candidate)) continue;
                if (IsVisibleFromPlayer(candidate + Vector3.up * 1.3f)) continue;
                if (SegmentBlocked(doorway, insideCenter)) continue;
                if (SegmentBlocked(insideCenter, candidate)) continue;
                hidden = candidate; return true;
            }
            hidden = default;
            return false;
        }

        /// <summary>到“墙后点”时若玩家已换位置能看见，就按当前视线再选一个遮挡点，并走回门内中轴；不允许原地硬消失。</summary>
        bool RedirectAfterSeen()
        {
            if (exitRedirects >= 1) return false;
            Vector3 doorway = InnerDoorway != null ? InnerDoorway.position : BishopExit != null ? BishopExit.position : bishopStart;
            doorway.y = bishopStart.y;
            Vector3 insideCenter = new Vector3(doorway.x, bishopStart.y, doorway.z + 1.55f);
            if (!TryFindHiddenExit(doorway, out var alt)) return false;
            if ((alt - Bishop.position).sqrMagnitude < .25f) return false;
            var proposal = new List<Vector3>();
            if (alt.z > doorway.z + 1.55f) { proposal.Add(doorway); proposal.Add(insideCenter); }
            proposal.Add(alt);
            Vector3 prev = Bishop.position;
            foreach (var point in proposal)
            {
                if (SegmentBlocked(prev, point)) return false;
                prev = point;
            }
            route.Clear();
            route.AddRange(proposal);
            routeIndex = 0;
            exitRedirects++;
            BeginTurn();
            WaitingForPlayer = false;
            Debug.Log("[InnerRoomTableau] 玩家换位后原遮挡点已可见，重选遮挡点并绕行：" + string.Join("; ", proposal));
            return true;
        }

        /// <summary>胶囊扫掠验证一段路线是否会撞到静态墙体/家具（玩家挡路由 StepWalk 单独停步处理）。</summary>
        bool SegmentBlocked(Vector3 from, Vector3 to)
        {
            Vector3 delta = Vector3.ProjectOnPlane(to - from, Vector3.up);
            float distance = delta.magnitude;
            if (distance < .01f) return false;
            Vector3 direction = delta / distance;
            var hits = Physics.CapsuleCastAll(from + Vector3.up * .55f, from + Vector3.up * 1.35f, .30f,
                direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var t = hit.transform;
                if (t == null || hit.collider == null) continue;
                if (t.IsChildOf(transform) || (Bishop != null && t.IsChildOf(Bishop))) continue;
                if (Game != null && Game.Player != null && t.IsChildOf(Game.Player.transform)) continue;
                return true;
            }
            return false;
        }

        bool BlockedByWorld(Vector3 feet)
        {
            var hits = Physics.OverlapCapsule(feet + Vector3.up * .55f, feet + Vector3.up * 1.35f, .30f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (hit != null && !hit.transform.IsChildOf(transform) && (Bishop == null || !hit.transform.IsChildOf(Bishop)))
                    if (Game == null || Game.Player == null || !hit.transform.IsChildOf(Game.Player.transform)) return true;
            return false;
        }

        Vector3 PlayerEye()
        {
            var player = Game != null ? Game.Player : null;
            if (player == null) return transform.position;
            return player.View != null ? player.View.transform.position : player.transform.position + Vector3.up * 1.6f;
        }

        bool IsVisibleFromPlayer(Vector3 target)
        {
            Vector3 eye = PlayerEye();
            Vector3 d = target - eye;
            float dist = d.magnitude;
            if (dist < .01f) return true;
            if (!Physics.Linecast(eye, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return hit.transform.IsChildOf(transform) || (Bishop != null && hit.transform.IsChildOf(Bishop));
        }

        Quaternion turnStart;
        Quaternion turnTarget;
        float turnAngle;
        const float RampTime = .24f;

        /// <summary>步行/转身的播放同步与支撑脚锁定统一入口； Stand 阶段脚锁开、倍率回 1。</summary>
        void SetGait(bool walking, bool lockFeet)
        {
            if (bishopGait == null) return;
            bishopGait.SetWalking(walking);
            bishopGait.FootLockEnabled = lockFeet;
        }

        void BeginTurn()
        {
            turnStart = Bishop.rotation;
            Vector3 d = Vector3.ProjectOnPlane(
                (route.Count > Mathf.Max(0, routeIndex) ? route[Mathf.Clamp(routeIndex, 0, route.Count - 1)] : bishopStart + Bishop.forward)
                - Bishop.position, Vector3.up);
            turnTarget = d.sqrMagnitude > .0004f ? Quaternion.LookRotation(d.normalized, Vector3.up) : turnStart;
            turnAngle = Quaternion.Angle(turnStart, turnTarget);
            Phase = TableauPhase.TurnToExit;
            phaseClock = 0f;
            // 兜底停步转身：不锁脚，让 Turn 片段自己的脚步完成枢轴（正常路线不再走到这里）。
            SetGait(false, false);
        }

        void StepTurn()
        {
            // 目标角度在 BeginTurn 锁定：途中玩家换位不会让转身目标跟着跳（反复扭头的来源）。
            if (turnAngle <= 1f) { Bishop.rotation = turnTarget; StartWalk(); return; }
            float duration = Mathf.Max(.32f, turnAngle * 1.5f / Mathf.Max(1f, TurnSpeed));
            float t = Mathf.Clamp01(phaseClock / duration);
            Bishop.rotation = Quaternion.Slerp(turnStart, turnTarget, Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f) StartWalk();
        }

        void StartWalk()
        {
            Phase = TableauPhase.WalkToExit;
            phaseClock = 0f;
            WaitingForPlayer = false;
            SetGait(true, true);
        }

        bool PlayerBlocksAhead(Vector3 next)
        {
            var player = Game != null ? Game.Player : null;
            if (player == null) return false;
            Vector3 p = player.transform.position;
            Vector3 a = Bishop.position;
            Vector3 seg = Vector3.ProjectOnPlane(next - a, Vector3.up);
            float len = seg.magnitude;
            if (len < .001f) return Vector3.Distance(p, a) < PlayerBlockRadius;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, seg) / (len * len));
            Vector3 closest = a + seg * t;
            return Vector3.Distance(new Vector3(p.x, closest.y, p.z), closest) < PlayerBlockRadius;
        }

        void StepWalk()
        {
            while (routeIndex < route.Count)
            {
                Vector3 target = route[routeIndex];
                Vector3 delta = Vector3.ProjectOnPlane(target - Bishop.position, Vector3.up);
                float distance = delta.magnitude;
                if (distance < .001f) { routeIndex++; continue; }
                if (PlayerBlocksAhead(target))
                {
                    // 玩家挡路：停步但脚保持锁定、姿态自然；不原地空转，也不穿过玩家。
                    if (!WaitingForPlayer) SetGait(false, true);
                    WaitingForPlayer = true;
                    phaseClock = 0f;
                    return;
                }
                if (WaitingForPlayer)
                {
                    // 让开后重新起步：先零速起步，再加速，避免猛然窜出。
                    SetGait(true, true);
                    phaseClock = 0f;
                }
                WaitingForPlayer = false;
                Vector3 direction = delta / distance;
                // 正常路线全部在走动中转身（初始 83°、门洞弧每段 ≤22.5°）；仅 >100° 的异常重定向才停步 Turn。
                if (Vector3.Angle(Bishop.forward, direction) > 100f)
                {
                    BeginTurn();
                    return;
                }
                // 只在急转和终点制动，门洞中轴上的直行锚点保持巡航。
                bool brake = routeIndex + 1 == route.Count ||
                    Vector3.Angle(direction, Vector3.ProjectOnPlane(route[routeIndex + 1] - target, Vector3.up)) > 100f;
                float speed = WalkSpeed * Mathf.Clamp01(phaseClock / RampTime);
                if (brake) speed = Mathf.Min(speed, Mathf.Sqrt(2f * WalkSpeed * distance / RampTime));
                float advance = Mathf.Min(speed * Time.deltaTime, distance);
                Bishop.position = new Vector3(Bishop.position.x + direction.x * advance, Bishop.position.y,
                    Bishop.position.z + direction.z * advance);
                Bishop.rotation = Quaternion.RotateTowards(Bishop.rotation, Quaternion.LookRotation(direction, Vector3.up), TurnSpeed * Time.deltaTime);
                if (advance < distance - .001f) return;
                routeIndex++;
                if (routeIndex < route.Count)
                {
                    if (brake) BeginTurn();
                    return;
                }
            }
            if (routeIndex >= route.Count)
            {
                Phase = TableauPhase.ExitBehindWall;
                phaseClock = 0f;
                WaitingForPlayer = false;
                SetGait(false, true); // 到达墙后停步：脚锁保持，避免最后两步滑行。
            }
        }

        void StepExit()
        {
            // 只有走到墙后实体遮挡点才隐藏；若玩家绕到能看见的位置，停住不突然消失。
            if (phaseClock < ExitSettleSeconds) return;
            bool visible = IsVisibleFromPlayer(Bishop.position + Vector3.up * 1.3f);
            if (visible && RedirectAfterSeen()) return;
            if (visible && phaseClock < 1.2f) return;
            if (visible)
                Debug.LogWarning("[InnerRoomTableau] 主教到达墙后锚点仍被玩家看到，按路线完成离场。位置=" + Bishop.position);
            Bishop.gameObject.SetActive(false);
            BeginReveal();
        }

        void BeginReveal()
        {
            Phase = TableauPhase.RevealFerryman;
            phaseClock = 0f;
            if (Ferryman != null)
            {
                Ferryman.position = ferryRest;
                Ferryman.rotation = ferryRotation;
                Ferryman.localScale = Vector3.one;
                SetFerryLights(0f);
                Ferryman.gameObject.SetActive(false);
            }
            // 12-19：不再由小到大/从地下冒出来。黑场切到固定机位，摆渡人直接以完整站姿出现。
            BeginShot();
        }

        void StepReveal()
        {
            float blackIn = Mathf.Max(.05f, RevealDelay);
            if (phaseClock < blackIn)
            {
                shotBlackoutAlpha = Mathf.SmoothStep(0f, 1f, phaseClock / blackIn);
                shotFilterAlpha = 0f;
                SetFerryLights(0f);
                ApplyShotFx();
                return;
            }
            if (Ferryman != null && !Ferryman.gameObject.activeSelf)
            {
                Ferryman.position = ferryRest;
                Ferryman.rotation = ferryRotation;
                Ferryman.localScale = Vector3.one;
                Ferryman.gameObject.SetActive(true);
            }
            float k = Mathf.Clamp01((phaseClock - blackIn) / Mathf.Max(.05f, RevealSeconds));
            shotBlackoutAlpha = 1f - Mathf.SmoothStep(0f, 1f, k);
            shotFilterAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.4f));
            SetFerryLights(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.8f)));
            ApplyShotFx();
            if (k >= 1f)
            {
                shotBlackoutAlpha = 0f;
                shotFilterAlpha = 1f;
                ApplyShotFx();
                Complete();
            }
        }

        // ── 摆渡人固定机位 + 滤镜（12-19 用户：说话时镜头不能动，加滤镜） ─────────────

        void BeginShot()
        {
            if (shotActive) EndShot();
            shotPlayer = Game != null ? Game.Player : FindAnyObjectByType<FirstPersonController>();
            shotView = shotPlayer != null && shotPlayer.View != null ? shotPlayer.View.transform : null;
            if (shotView == null) return;
            shotSavedLocalPosition = shotView.localPosition;
            shotSavedLocalRotation = shotView.localRotation;
            shotSavedFov = shotPlayer.View.fieldOfView;
            ComputeShotPose();
            shotActive = true;
            shotStartedAt = Time.unscaledTime;
            shotBlackoutAlpha = 0f;
            shotFilterAlpha = 0f;
            if (shotPlayer != null) shotPlayer.enabled = false;
            CreateShotOverlay();
            ReassertShotCamera();
            ApplyShotFx();
        }

        void ComputeShotPose()
        {
            Vector3 centre = ferryRest + Vector3.up * 1.16f;
            Quaternion yaw = Quaternion.Euler(0f, ferryRotation.eulerAngles.y, 0f);
            Vector3 forward = yaw * Vector3.forward, right = yaw * Vector3.right;
            // 先试 3/4 中景，再向更宽、更居中退；要求机位不在墙里且到胸口无遮挡。
            var candidates = new[]
            {
                centre + forward * 2.40f + right * .20f + Vector3.up * .12f,
                centre + forward * 2.40f - right * .20f + Vector3.up * .12f,
                centre + forward * 2.95f + right * .20f + Vector3.up * .15f,
                centre + forward * 2.95f - right * .20f + Vector3.up * .15f,
                centre + forward * 3.25f + Vector3.up * .16f,
            };
            shotCamPosition = candidates[0];
            foreach (var c in candidates)
            {
                if (Physics.CheckSphere(c, .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    // 自己/玩家/主教不算挡镜头。
                    var hs = Physics.OverlapSphere(c, .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    foreach (var h in hs)
                    {
                        if (h == null) continue;
                        if (h.transform.IsChildOf(transform) || (Ferryman != null && h.transform.IsChildOf(Ferryman))) continue;
                        if (shotPlayer != null && h.transform.IsChildOf(shotPlayer.transform)) continue;
                        blocked = true; break;
                    }
                    if (blocked) continue;
                }
                if (Physics.Linecast(c, centre, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != null && !hit.transform.IsChildOf(transform) &&
                        (Ferryman == null || !hit.transform.IsChildOf(Ferryman)) &&
                        (shotPlayer == null || !hit.transform.IsChildOf(shotPlayer.transform))) continue;
                }
                shotCamPosition = c;
                break;
            }
            shotCamRotation = Quaternion.LookRotation(centre - shotCamPosition, Vector3.up);
            Debug.Log($"[InnerRoomTableau] fixed ferryman shot at {shotCamPosition} looking {centre}");
        }

        void ReassertShotCamera()
        {
            if (!shotActive || shotView == null) return;
            shotView.position = shotCamPosition;
            shotView.rotation = shotCamRotation;
            if (shotPlayer != null && shotPlayer.View != null) shotPlayer.View.fieldOfView = 42f;
        }

        void CreateShotOverlay()
        {
            shotCanvas = BVUi.CreateCanvas(transform, "InnerRoomRevealFx", null);
            shotCanvas.sortingOrder = 26; // 对话框是 30：滤镜在 3D 之上、文字之下
            shotBlackout = BVUi.Img(shotCanvas.transform, "Blackout", null, Color.black);
            BVUi.Stretch(shotBlackout.rectTransform);
            shotBlackout.raycastTarget = false;
            shotBlackout.color = new Color(0f, 0f, 0f, 0f);
            shotFilterTexture = MakeFilterTexture();
            var fgo = new GameObject("FerrymanFilter", typeof(RectTransform));
            fgo.transform.SetParent(shotCanvas.transform, false);
            shotFilter = fgo.AddComponent<RawImage>();
            shotFilter.texture = shotFilterTexture;
            shotFilter.raycastTarget = false;
            shotFilter.color = new Color(1f, 1f, 1f, 0f);
            BVUi.Stretch(shotFilter.rectTransform);
        }

        static Texture2D MakeFilterTexture()
        {
            const int w = 96, h = 54;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { name = "InnerRoomRevealFilter", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x / (w - 1f) - .5f) * 2f, dy = (y / (h - 1f) - .5f) * 2f;
                float v = Mathf.SmoothStep(.25f, 1.04f, Mathf.Sqrt(dx * dx + dy * dy * .72f));
                var c = Color.Lerp(new Color(.11f, .15f, .16f), new Color(.025f, .035f, .04f), v);
                c.a = Mathf.Lerp(.03f, .66f, v);
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        void ApplyShotFx()
        {
            if (shotBlackout != null) shotBlackout.color = new Color(0f, 0f, 0f, Mathf.Clamp01(shotBlackoutAlpha));
            if (shotFilter != null) shotFilter.color = new Color(1f, 1f, 1f, Mathf.Clamp01(shotFilterAlpha));
        }

        void EndShot()
        {
            if (!shotActive) return;
            shotActive = false;
            if (shotCanvas != null) Destroy(shotCanvas.gameObject);
            shotCanvas = null; shotBlackout = null; shotFilter = null;
            if (shotFilterTexture != null) Destroy(shotFilterTexture);
            shotFilterTexture = null;
            if (shotPlayer != null)
            {
                if (shotPlayer.View != null && shotView != null)
                {
                    shotPlayer.View.transform.localPosition = shotSavedLocalPosition;
                    shotPlayer.View.transform.localRotation = shotSavedLocalRotation;
                    shotPlayer.View.fieldOfView = shotSavedFov;
                }
                shotPlayer.enabled = true;
                shotPlayer.SettleView();
            }
            shotPlayer = null; shotView = null;
        }

        void TickShotWhenIdle()
        {
            if (!shotActive) return;
            if (shotView != null) ReassertShotCamera();
            var state = AlphaPuzzleRuntime.Current;
            if (state != null && state.HasEvent("seen.god")) { EndShot(); return; }
            bool dialogue = Story != null && Story.Dialogue != null && Story.Dialogue.IsPlaying;
            if (dialogue) { shotStartedAt = Time.unscaledTime; return; }
            // 固定机位期间玩家控制被锁；若自动对白迟迟没来（或被玩家取消），不能永远锁着相机。
            if (Time.unscaledTime - shotStartedAt > 8f) EndShot();
        }

        void OnDialogueEnded(AlphaDialogueScript played)
        {
            if (shotActive && played != null && played.Id == "god") EndShot();
        }

        void SetFerryLights(float factor)
        {
            for (int i = 0; i < ferryLights.Length; i++)
                if (ferryLights[i] != null) ferryLights[i].intensity = ferryLightTargets[i] * factor;
        }

        void Complete()
        {
            Playing = false;
            Finished = true;
            Phase = TableauPhase.Finished;
            WaitingForPlayer = false;
            SetGait(false, false);
            heldGait = false;
            ReleaseHolds();
            shotBlackoutAlpha = 0f;
            shotFilterAlpha = 1f;
            ApplyShotFx();
            SetFerryLights(1f);
            PersistFinished();
            OnFinished.Invoke();
        }

        void PersistFinished()
        {
            if (AlphaObserverMode.Active) return;
            var state = AlphaPuzzleRuntime.Current;
            if (state != null) state.AddEvent(FinishedEventId);
            var flow = FindAnyObjectByType<AlphaMainlineFlow>();
            if (flow != null) flow.Save();
        }

        /// <summary>读档：播过就摆成「主教不在了、摆渡人站着」，没播过就复位。读档不补写完成事件。</summary>
        public void RestoreFinished(bool finished)
        {
            Cache();
            EndShot();
            Finished = finished;
            Playing = false;
            Phase = finished ? TableauPhase.Finished : TableauPhase.Dormant;
            phaseClock = 0f;
            WaitingForPlayer = false;
            ReleaseHolds();
            if (finished) ApplyFinished();
            else ApplyIdle();
        }

        void ApplyIdle()
        {
            EndShot();
            SetGait(false, false);
            heldGait = false;
            if (Bishop != null)
            {
                Bishop.position = bishopStart;
                Bishop.rotation = prayerRotation;
                Bishop.gameObject.SetActive(true);
            }
            if (Ferryman != null)
            {
                SetFerryLights(0f);
                Ferryman.position = ferryRest;
                Ferryman.rotation = ferryRotation;
                Ferryman.localScale = Vector3.one;
                Ferryman.gameObject.SetActive(false);
            }
        }

        void ApplyFinished()
        {
            EndShot();
            SetGait(false, false);
            heldGait = false;
            // 12-19：主教不再离场。完成态与读档都保留他站在祷告位（Idle，轻微头颈动作）。
            if (Bishop != null)
            {
                Bishop.position = bishopStart;
                Bishop.rotation = prayerRotation;
                Bishop.gameObject.SetActive(true);
            }
            if (Ferryman != null)
            {
                Ferryman.position = ferryRest;
                Ferryman.rotation = ferryRotation;
                Ferryman.localScale = Vector3.one;
                SetFerryLights(1f);
                Ferryman.gameObject.SetActive(true);
            }
        }

        void OnEnable()
        {
            AlphaDialogueRunner.Ended += OnDialogueEnded;
        }

        void OnDisable()
        {
            AlphaDialogueRunner.Ended -= OnDialogueEnded;
            EndShot();
            ReleaseHolds();
            if (Playing && !Finished) { Playing = false; Phase = TableauPhase.Dormant; }
        }
    }
}
