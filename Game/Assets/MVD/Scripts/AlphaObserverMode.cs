using UnityEngine;
using UnityEngine.SceneManagement;

namespace Group9.MVD
{
    /// <summary>
    /// 自由漫游（观察者）会话（#30/#6/#71）。与正式剧情「同图同角色」，但进度完全隔离：
    /// - 进入时把正式会话换成一份临时副本，期间所有谜题/物品/门都只写在副本上；
    /// - 全程不落盘（<see cref="AlphaMainlineFlow.Save"/> 在观察者会话里直接返回 false）；
    /// - 所有已制作的门临时解除锁具，玩家照常用 E 推门，不把谜题全局设为完成；
    /// - 退出时丢弃副本、恢复正式会话并重载当前场景，角色回到进入前的位置，剧情档没有被污染。
    /// 这样不需要第二张地图，也不需要第二套存档格式。
    /// </summary>
    public static class AlphaObserverMode
    {
        public enum Stop { Workshop, Clock, Anthony, Tavern, Church, InnerRoom }

        public static bool Active { get; private set; }

        /// <summary>标题页点「自由漫游」：进图后由 AlphaMainlineFlow 接手。</summary>
        public static bool RequestedFromTitle;

        static AlphaPuzzleState story;
        static Vector3 pendingPosition;
        static float pendingYaw;
        static bool pendingReturn;

        /// <summary>进入观察者模式。fromTitle 时不做位置回填（本来就刚出生）。</summary>
        public static void Enter(AlphaMainlineFlow flow, bool fromTitle)
        {
            if (Active || flow == null || flow.Game == null || flow.Player == null) return;
            pendingPosition = fromTitle ? flow.Game.RespawnPoint : flow.Player.transform.position;
            pendingYaw = fromTitle ? flow.Game.RespawnYaw : flow.Player.transform.eulerAngles.y;
            story = AlphaPuzzleRuntime.Current;
            if (!fromTitle && story != null) flow.SyncInventory(story);
            AlphaPuzzleRuntime.ReplaceState(story != null ? story.Clone() : new AlphaPuzzleState());
            AlphaPuzzleRuntime.BeginSession(flow);
            Active = true;
            GrantAccess();
            flow.Game.SetMode(GameplayMode.Explore);
            flow.Game.Notify(fromTitle
                ? "自由漫游：按 Esc 选择地点。"
                : "自由漫游：按 Esc 选择地点，或回到进入前的位置。");
            Debug.Log("[AlphaObserver] 进入自由漫游：临时副本 " +
                      (AlphaPuzzleRuntime.Current != null ? AlphaPuzzleRuntime.Current.Solved.Count : 0) + " 项已完成。");
        }

        /// <summary>退出观察者：丢弃副本、恢复正式会话，重载当前场景并回到进入前的位置。</summary>
        public static void Exit(AlphaMainlineFlow flow)
        {
            if (!Active || flow == null || flow.Player == null) return;
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !Application.CanStreamedLevelBeLoaded(scene.name))
            {
                Debug.LogError("[AlphaObserver] 当前场景不在构建列表，无法重载以恢复剧情档。");
                return;
            }
            if (!flow.TryLoadScene(scene.name)) return;
            pendingReturn = true;
            RestoreStory();
            Active = false;
        }

        public static bool JumpTo(AlphaMainlineFlow flow, Stop stop)
        {
            if (!Active || flow == null || flow.Player == null || flow.Game == null || flow.Game.Mode != GameplayMode.Pause) return false;
            // 安东尼住宅的门口现在有真实门扇/家具碰撞：先试门内，再试门外，别让落脚点落在门板上。
            if (stop == Stop.Anthony)
            {
                var anchor = Anchor(flow, "Alpha_AnthonyHouse", "Anchor_Entry");
                if (anchor == null) return false;
                foreach (float z in new[] { .83f, 1.55f, -.65f })
                {
                    if (!TryFindSafeFeet(flow.Player, anchor.TransformPoint(0f, 0f, z), out var spot)) continue;
                    flow.Player.Place(spot, 180f);
                    flow.Game.SetMode(GameplayMode.Explore);
                    return true;
                }
                return false;
            }
            var (at, yaw) = stop switch
            {
                Stop.Workshop => ((Vector3?)flow.Game.RespawnPoint, flow.Game.RespawnYaw),
                Stop.Clock => (flow.Landmark?.PlayerStand?.position, YawTo(flow.Landmark?.PlayerStand, flow.Landmark?.PanelAnchor)),
                Stop.Anthony => (Anchor(flow, "Alpha_AnthonyHouse", "Anchor_Entry")?.TransformPoint(0f, 0f, .83f), 180f),
                Stop.Tavern => (flow.TavernDoor?.transform.TransformPoint(0f, .04f, 1.85f), 0f),
                Stop.Church => (Anchor(flow, "Alpha_ChurchNave", "Anchor_NaveCenter")?.position, 0f),
                Stop.InnerRoom => (Anchor(flow, "Alpha_ChurchNave", "Anchor_InnerRoom")?.position, 0f),
                _ => (null, 0f)
            };
            if (at == null || !TryFindSafeFeet(flow.Player, at.Value, out var feet)) return false;
            flow.Player.Place(feet, yaw);
            flow.Game.SetMode(GameplayMode.Explore);
            return true;
        }

        static Transform Anchor(AlphaMainlineFlow flow, string building, string name)
        {
            var root = flow.transform.Find("AlphaContentRoot/" + building);
            if (root == null) return null;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }

        static float YawTo(Transform from, Transform to)
        {
            if (from == null || to == null) return 0f;
            var delta = to.position - from.position;
            return Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        }

        static bool TryFindSafeFeet(FirstPersonController player, Vector3 at, out Vector3 feet)
        {
            feet = default;
            var body = player.Body;
            if (body == null) return false;
            Physics.SyncTransforms();
            float lowest = float.PositiveInfinity;
            foreach (var floor in Physics.RaycastAll(at + Vector3.up * .35f, Vector3.down, .9f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (floor.normal.y < .70f || floor.collider.transform.IsChildOf(player.transform)) continue;
                if (floor.distance >= lowest) continue;
                lowest = floor.distance;
                feet = floor.point + Vector3.up * .035f;
            }
            if (float.IsInfinity(lowest)) return false;
            float radius = Mathf.Max(.05f, body.radius - .025f);
            var bottom = feet + Vector3.up * (radius + .015f);
            var top = feet + Vector3.up * Mathf.Max(radius + .015f, body.height - radius - .015f);
            foreach (var collider in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
                if (!collider.transform.IsChildOf(player.transform)) return false;
            return true;
        }

        /// <summary>
        /// 从观察者直接回标题：不保存、不写档，恢复正式会话后由调用方切场景。
        /// 非观察者会话调用必须是空操作：这里若继续 RestoreStory，会在正式模式没有副本时
        /// ResetSession，把当前剧情会话清掉（Q01）。
        /// </summary>
        public static void LeaveToTitle()
        {
            if (!Active) return;
            RestoreStory();
            Active = false;
            pendingReturn = false;
        }

        static void RestoreStory()
        {
            if (story != null) AlphaPuzzleRuntime.ReplaceState(story);
            else AlphaPuzzleRuntime.ResetSession();
            story = null;
        }

        /// <summary>重载后由主线取走「回到哪里」；没有待恢复位置时返回 false。</summary>
        public static bool TryConsumeReturn(out Vector3 position, out float yaw)
        {
            position = pendingPosition;
            yaw = pendingYaw;
            bool had = pendingReturn;
            pendingReturn = false;
            return had;
        }

        /// <summary>
        /// 观察者访问策略：只解除锁具，不改谜题完成状态、不发奖励、不写存档。
        /// 酒馆闩门直接解锁；住宅/内室门清掉钥匙要求与铜板闩；门槛与碰撞保持原样。
        /// </summary>
        public static void GrantAccess()
        {
            int tavern = 0, houses = 0;
            foreach (var door in Object.FindObjectsByType<TavernDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (door.Locked) { door.Unlock(); tavern++; }
            }
            foreach (var door in Object.FindObjectsByType<HouseDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool changed = false;
                if (door.Latch != null && !door.Latch.Solved) { door.Latch = null; changed = true; }
                if (!string.IsNullOrEmpty(door.KeyId)) { door.KeyId = ""; changed = true; }
                if (changed) houses++;
            }
            foreach (var grid in Object.FindObjectsByType<GridLinePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // 门上的铜板锁在观察者里不该再挡住玩家：面板留着（自愿体验），门已经不受它约束。
                if (grid.Solved) continue;
                var latchDoor = grid.GetComponentInParent<HouseDoor>();
                if (latchDoor != null && latchDoor.Latch == grid) latchDoor.Latch = null;
            }
            Debug.Log($"[AlphaObserver] 访问策略：解锁酒馆门 {tavern} 扇、住宅/内室门 {houses} 扇。");
        }

        /// <summary>观察者会话里禁止写档（给 AlphaMainlineFlow.Save 用）。</summary>
        public static bool BlocksSave => Active || pendingReturn || RequestedFromTitle;
    }
}
