using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Group9.MVD.Guidance
{
    /// <summary>
    /// TownCompact 第二层引导（G 键光尘寻路）：玩家在探索态主动请求，眼前沿真实可行走路径浮现少量暖白光尘，
    /// 8 秒后自动收场；再按 G 取消或刷新。只读剧情状态（AlphaMainlineFlow.CurrentStep.Target），
    /// 不写剧情状态、不推叠层、不动相机、不拦截任何输入；与 H 帮助/跳过完全隔离。
    /// 状态：Hidden / RouteVisible / Arrived；失败回 Hidden 并保留 HUD 任务提示。
    /// </summary>
    public sealed class TownGuidanceController : MonoBehaviour
    {
        public GuidanceVisualProfile Profile;

        AlphaMainlineFlow flow;
        PrototypeGameManager game;
        FirstPersonController player;
        AlphaDialogueRunner dialogue;
        readonly TownGuidanceVisual visual = new();
        // NavMeshPath 不能在 MonoBehaviour 构造器/字段初始化器里创建（会抛 UnityException），懒初始化。
        NavMeshPath path;
        readonly List<Vector3> corners = new();
        Vector3 plannedGoal;
        float nextReplan = -99f;
        float failureLoggedAt = -99f;
        string lastStepId = "";
        bool requested;
        bool newRequestPending;
        float requestDeadline = -99f;

        /// <summary>请求剩余秒数（自动化测试与设置界面用）。</summary>
        public float RemainingRequestSeconds => requested ? Mathf.Max(0f, requestDeadline - Time.unscaledTime) : 0f;

        /// <summary>测试/调试入口：等同玩家按一次 G。</summary>
        public void RequestToggle() => Toggle();

        public bool Requested => requested;

        /// <summary>场景里没有就建一个（正式 Town 由 IntegrationBatch/烘焙批处理落到场景里保存）。</summary>
        public static TownGuidanceController Ensure()
        {
            var found = FindAnyObjectByType<TownGuidanceController>();
            if (found != null) return found;
            var go = new GameObject("TownGuidanceRoot");
            found = go.AddComponent<TownGuidanceController>();
            return found;
        }

        void OnEnable()
        {
            if (Profile == null) Profile = ScriptableObject.CreateInstance<GuidanceVisualProfile>();
        }

        void OnDisable()
        {
            visual.Hide();
            visual.Teardown();
            requested = false;
            lastStepId = "";
        }

        void Update()
        {
            if (path == null) path = new NavMeshPath();
            Cache();
            var profile = Profile;
            if (profile == null || game == null || flow == null || player == null) return;

            Vector3 feet = player.transform.position;
            var step = flow.CurrentStep;
            Vector3? target = step?.Target();

            // 抑制条件：任何叠层、对话、观察者、非探索态都收场（恢复探索后按需模式要重新请求）。
            bool suppressed = AlphaInputCoordinator.OverlayActive || AlphaObserverMode.Active ||
                              (dialogue != null && dialogue.IsPlaying) || game.Mode != GameplayMode.Explore;

            // G 键：只在合法探索态响应，且本帧输入未被别的层消费。
            var keyboard = Keyboard.current;
            if (!suppressed && keyboard != null && keyboard.gKey.wasPressedThisFrame &&
                !AlphaInputCoordinator.InputConsumedThisFrame)
                Toggle();

            // 请求期限到点即撤（按需模式）：不在视觉层判断，Controller 是请求状态的唯一所有者。
            if (requested && Time.unscaledTime >= requestDeadline) Cancel();

            // 抑制期间必须真正取消请求：背包/对话关掉后不得自动冒出旧路线，要重新按 G。
            if (suppressed)
            {
                if (requested) Cancel();
                visual.Update(Camera(), feet, profile);
                return;
            }

            // 步骤推进：旧路线立即撤，按需模式不自动串联下一个谜题。
            if (step != null && step.Id != lastStepId)
            {
                if (lastStepId != "") Cancel();
                lastStepId = step.Id;
            }
            if (step == null || string.IsNullOrEmpty(lastStepId)) Cancel();

            if (suppressed || target == null || !requested)
            {
                if (requested && target == null) Cancel();
                visual.Update(Camera(), feet, profile);
                return;
            }

            // 到站：光点收束消失，需要重新请求才有下一段。
            if (Vector3.Distance(target.Value, feet) <= profile.ArriveRadius)
            {
                Cancel();
                visual.Update(Camera(), feet, profile);
                return;
            }

            float deviation = visual.TrackPlayer(feet);
            if (Time.unscaledTime >= nextReplan && (newRequestPending ||
                deviation > profile.ReplanOffPathDistance ||
                Vector3.Distance(target.Value, plannedGoal) > profile.ReplanOffPathDistance))
                Replan(feet, target.Value, profile);
            visual.Update(Camera(), feet, profile);
        }

        void Toggle()
        {
            if (requested) { Cancel(); return; }
            requested = true;
            requestDeadline = Time.unscaledTime + Profile.RequestSeconds;
            nextReplan = -99f;          // 立即规划
            newRequestPending = true;   // 首条路线按新请求处理：重置 8 秒期限
        }

        void Cancel()
        {
            requested = false;
            newRequestPending = false;
            visual.Hide();
        }

        void Replan(Vector3 feet, Vector3 goal, GuidanceVisualProfile profile)
        {
            nextReplan = Time.unscaledTime + profile.ReplanInterval;
            var from = Sample(feet, profile.SampleRadius);
            var to = Sample(goal, profile.SampleRadius);
            if (!to.HasValue)
            {
                // 桌面、锁面和壁挂物需要寻找同侧的站位，不能把射线穿过墙面或楼板。
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < 12; ++i)
                {
                    var offset = Quaternion.Euler(0, 30*i, 0) * Vector3.forward * 1.1f;
                    if (!Physics.Raycast(goal + offset + Vector3.up * .32f, Vector3.down, out var floor,
                        2.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < .75f) continue;
                    var stand = Sample(floor.point, profile.SampleRadius);
                    if (!stand.HasValue || Mathf.Abs(stand.Value.y - floor.point.y) > .25f) continue;
                    var eye = stand.Value + Vector3.up * player.EyeHeight;
                    var ray = goal - eye;
                    if (Physics.Raycast(eye, ray.normalized, Mathf.Max(0,ray.magnitude-.28f),
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    float distance = (feet - stand.Value).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; to = stand; }
                }
            }
            if (!from.HasValue) { Fail(profile, "起点附近采不到可行走地面"); return; }
            path.ClearCorners();
            bool Reachable(Vector3? destination) => destination.HasValue &&
                NavMesh.CalculatePath(from.Value, destination.Value, NavMesh.AllAreas, path) &&
                path.status == NavMeshPathStatus.PathComplete;
            if (!Reachable(to))
            {
                var home = flow.Phone ? flow.Phone.GetComponentInParent<RepairmanResidence>() : null;
                if (!home || !home.Entry || (goal - flow.Phone.transform.position).sqrMagnitude > .25f)
                { Fail(profile, "目标不连通"); return; }
                to = Sample(home.Entry.position + home.Entry.forward * 1.2f, 1f);
                if (!Reachable(to)) { Fail(profile, "住宅门口不连通"); return; }
            }
            corners.Clear();
            corners.AddRange(path.corners);
            if (corners.Count < 2) { Fail(profile, "空路径"); return; }
            if (Vector3.Distance(corners[corners.Count - 1], to.Value) > profile.TargetEndTolerance)
            { Fail(profile, "路径末端偏离目标站位"); return; }
            // 重规划不重置请求期限（首条路线除外）：路线悄悄续期或换路径闪烁都属于引导缺陷。
            visual.Show(corners, profile, newRequestPending);
            newRequestPending = false;
            plannedGoal = goal;
        }

        static Vector3? Sample(Vector3 nearPoint, float radius)
        {
            // 小半径采样：不接受隔墙/隔楼层的近似点（SamplePosition 不考虑遮挡，必须限制半径）。
            if (NavMesh.SamplePosition(nearPoint, out var hit, radius, NavMesh.AllAreas)) return hit.position;
            return null;
        }

        void Fail(GuidanceVisualProfile profile, string reason)
        {
            visual.Hide();
            newRequestPending = true;
            // 开发期记录失败原因与位置；同一请求期间不刷屏。
            if (Time.unscaledTime - failureLoggedAt > profile.RequestSeconds)
            {
                failureLoggedAt = Time.unscaledTime;
                Debug.Log($"[Guidance] 无路径：{reason} @ {player.transform.position:F1}（保留 HUD 任务提示）");
            }
        }

        void Cache()
        {
            if (game == null) game = FindAnyObjectByType<PrototypeGameManager>();
            if (flow == null) flow = FindAnyObjectByType<AlphaMainlineFlow>();
            if (dialogue == null) dialogue = FindAnyObjectByType<AlphaDialogueRunner>();
            if (player == null && game != null) player = game.Player;
        }

        Camera Camera() => player != null ? player.View : null;
    }
}
