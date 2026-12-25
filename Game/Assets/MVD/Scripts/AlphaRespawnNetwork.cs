using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 分区跌落恢复（α0.1 遗留项）。旧实现只有 <see cref="PrototypeGameManager.FallSafePoint"/> 一个兜底点，
    /// 在哪儿掉下去都回旅馆门口；这里改成「按区域记住最后站得住的地方」：
    /// 1) 只在 Explore、真正贴地、地面坡度可站、且没在坠落时采样，0.4 s 或走满 0.9 m 记一次；
    /// 2) 采样点按时间排队，最多 6 个，跌落时用「0.45 s 之前」的那个，避免正好站在崖沿上重复掉；
    /// 3) 落点先做胶囊净空检查，被新几何占住就往更旧的样本退，全都不行才交回 FallSafePoint；
    /// 4) 区域名只用于提示（「已回到钟表广场」），由场景里的建筑根节点包围球算出来，不写死坐标。
    /// 观察者（自由漫游）会话不采样也不改剧情档。
    /// </summary>
    public sealed class AlphaRespawnNetwork : MonoBehaviour
    {
        [Serializable]
        public sealed class Sample
        {
            public Vector3 Position;
            public float Yaw;
            public float Time;
        }

        [Serializable]
        public sealed class Area
        {
            public string Id;
            public string Label;
            public Vector3 Center;
            public float Radius;
            public float MinY = -999f;
            public float MaxY = 999f;

            public bool Contains(Vector3 p)
            {
                if (p.y < MinY || p.y > MaxY) return false;
                float dx = p.x - Center.x, dz = p.z - Center.z;
                return dx * dx + dz * dz <= Radius * Radius;
            }
        }

        public PrototypeGameManager Game;
        public FirstPersonController Player;

        [Tooltip("两次采样之间的最短时间")]
        public float SampleInterval = .4f;
        [Tooltip("离上一个采样点至少走这么远才记新的（防止原地踏步刷样本）")]
        public float MinTravel = .9f;
        [Tooltip("保留的样本数量")]
        public int MaxSamples = 6;
        [Tooltip("跌落时优先用这么久之前的样本，避开崖沿与刚踩过的台阶棱")]
        public float RewindSeconds = .45f;
        [Tooltip("落点胶囊净空半径")]
        public float BodyRadius = .28f;
        [Tooltip("落点胶囊净空高度（自脚下算起）")]
        public float BodyHeight = 1.7f;

        public readonly List<Sample> Samples = new List<Sample>();
        readonly List<Area> areas = new List<Area>();
        float nextSampleAt;

        public string LastLabel { get; private set; } = "街面";

        public void AddArea(string id, string label, Vector3 center, float radius, float minY = -999f, float maxY = 999f)
        {
            if (string.IsNullOrEmpty(label) || radius <= 0f) return;
            areas.Add(new Area { Id = id, Label = label, Center = center, Radius = radius, MinY = minY, MaxY = maxY });
        }

        /// <summary>按建筑根节点的渲染包围盒补区域：中心取包围盒中心，半径取水平半宽 + 6 m。</summary>
        public void AddAreaFromRoot(GameObject root, string id, string label, float padding = 6f, float maxRadius = 45f)
        {
            if (root == null) return;
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (renderer == null || !renderer.enabled) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!any) return;
            float radius = Mathf.Min(maxRadius, Mathf.Max(bounds.extents.x, bounds.extents.z) + padding);
            AddArea(id, label, bounds.center, radius, bounds.min.y - 8f, bounds.max.y + 8f);
        }

        /// <summary>最具体的区域优先：同时包含该点的区域里取半径最小的那个。</summary>
        public string LabelAt(Vector3 position)
        {
            string best = null;
            float bestRadius = float.MaxValue;
            foreach (var area in areas)
            {
                if (!area.Contains(position) || area.Radius >= bestRadius) continue;
                best = area.Label;
                bestRadius = area.Radius;
            }
            return best ?? "街面";
        }

        /// <summary>
        /// 从样本里挑落点：优先「够旧」的最新样本；没有够旧的，就用最旧的那个。
        /// 纯函数，EditMode 可直接验（不需要场景）。
        /// </summary>
        public static bool PickRestore(List<Sample> samples, float now, float rewind, out int index)
        {
            index = -1;
            if (samples == null || samples.Count == 0) return false;
            for (int i = samples.Count - 1; i >= 0; i--)
            {
                if (samples[i] == null) continue;
                if (now - samples[i].Time < rewind) continue;
                index = i;
                return true;
            }
            for (int i = 0; i < samples.Count; i++)
            {
                if (samples[i] == null) continue;
                index = i;
                return true;
            }
            return false;
        }

        public bool TryGetRestore(out Vector3 position, out float yaw, out string label)
        {
            position = Vector3.zero;
            yaw = 0f;
            label = LastLabel;
            if (!PickRestore(Samples, Time.time, RewindSeconds, out int index)) return false;

            // 从选中的样本往更旧的方向退，用第一个净空的点；都不净空就交给 FallSafePoint。
            for (int i = index; i >= 0; i--)
            {
                var sample = Samples[i];
                if (sample == null || Blocked(sample.Position)) continue;
                position = sample.Position;
                yaw = sample.Yaw;
                label = LabelAt(sample.Position);
                // 把落点之后（含落点）的样本丢掉：那些正是把人带下去的崖沿，留着会在原地反复掉。
                if (i < Samples.Count) Samples.RemoveRange(i, Samples.Count - i);
                return true;
            }
            return false;
        }

        bool Blocked(Vector3 feet)
        {
            var bottom = feet + Vector3.up * (BodyRadius + .02f);
            var top = feet + Vector3.up * Mathf.Max(BodyRadius + .05f, BodyHeight - BodyRadius);
            return Physics.CheckCapsule(bottom, top, BodyRadius, ~0, QueryTriggerInteraction.Ignore);
        }

        public void Clear()
        {
            Samples.Clear();
            nextSampleAt = 0f;
            LastLabel = "街面";
        }

        /// <summary>放一个采样点（测试与读档复位用；不做净空检查）。</summary>
        public void Remember(Vector3 position, float yaw, float time)
        {
            Samples.Add(new Sample { Position = position, Yaw = yaw, Time = time });
            while (Samples.Count > Mathf.Max(1, MaxSamples)) Samples.RemoveAt(0);
        }

        void Update()
        {
            if (Game == null || Player == null || Player.Body == null) return;
            if (AlphaObserverMode.BlocksSave) return;             // 自由漫游不写剧情，也不改恢复点
            if (Game.Mode != GameplayMode.Explore) return;        // 近景/暂停时不采：那时相机被挪过
            if (Time.time < nextSampleAt) return;
            if (!Player.IsGrounded) return;

            var position = Player.transform.position;
            if (position.y < -6f) return;                         // 已经在掉了
            if (!Standable(position, out _)) return;

            if (Samples.Count > 0)
            {
                var last = Samples[Samples.Count - 1];
                if (last != null)
                {
                    float dx = position.x - last.Position.x, dz = position.z - last.Position.z;
                    if (dx * dx + dz * dz < MinTravel * MinTravel) { nextSampleAt = Time.time + .1f; return; }
                }
            }

            Remember(position, Player.transform.eulerAngles.y, Time.time);
            LastLabel = LabelAt(position);
            nextSampleAt = Time.time + SampleInterval;
        }

        /// <summary>脚下 1.2 m 内有实地、且法线够平才算站得住；忽略玩家自己的胶囊和所有触发器。</summary>
        bool Standable(Vector3 feet, out RaycastHit hit)
        {
            hit = default;
            var origin = feet + Vector3.up * .6f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 1.9f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var candidate = hits[i];
                if (candidate.collider == null) continue;
                if (candidate.collider.transform.IsChildOf(Player.transform)) continue;
                if (candidate.collider is CharacterController) continue;
                if (candidate.normal.y < .7f) continue;
                if (candidate.distance >= best) continue;
                best = candidate.distance;
                hit = candidate;
                found = true;
            }
            return found && Mathf.Abs(hit.point.y - feet.y) < 1.2f;
        }

        /// <summary>挂到主线根节点下，并把场景里的建筑与地标登记成区域。</summary>
        public static AlphaRespawnNetwork Attach(PrototypeGameManager game, FirstPersonController player, Transform parent,
            TownClockLandmark landmark, TavernDoor tavernDoor)
        {
            var go = new GameObject("AlphaRespawn");
            if (parent != null) go.transform.SetParent(parent, false);
            var network = go.AddComponent<AlphaRespawnNetwork>();
            network.Game = game;
            network.Player = player;

            foreach (var entry in new[]
                     {
                         (name: "Alpha_RepairmanHouse", id: "home", label: "维修师住所", radius: 26f),
                         (name: "Alpha_AnthonyHouse", id: "anthony", label: "安东尼住宅", radius: 26f),
                         (name: "Alpha_ChurchNave", id: "church", label: "教堂", radius: 40f)
                     })
            {
                // 这些建筑是 AlphaContent / AlphaMainline 的子物体，不是场景根，所以按名字找而不是扫根节点。
                var building = GameObject.Find(entry.name);
                if (building != null) network.AddAreaFromRoot(building, entry.id, entry.label, 4f, entry.radius);
            }
            if (landmark != null) network.AddArea("square", "钟表广场", landmark.transform.position, 26f);
            if (tavernDoor != null) network.AddArea("tavern", "金匙酒馆", tavernDoor.transform.position, 22f, -12f, 2f);

            if (game != null) game.Respawn = network;
            return network;
        }
    }
}
