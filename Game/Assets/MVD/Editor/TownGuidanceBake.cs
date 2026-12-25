using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Group9.MVD.Guidance;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 引导烘焙（开发包 5.1-4）：给正式 Town 建立并烘焙 NavMeshSurface（来源=物理碰撞体，
    /// 与玩家 CharacterController 行走同一套几何），把 TownGuidanceController 落到场景保存。
    /// 生成器重建 Town 之后需要重跑本批处理。附带两条核心路线的寻路验收。
    /// -executeMethod Group9.MVD.Editor.TownGuidanceBake.Run
    /// </summary>
    public static class TownGuidanceBake
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var root = GameObject.Find("TownGuidanceRoot");
            if (root == null) root = new GameObject("TownGuidanceRoot");
            var surface = root.GetComponent<NavMeshSurface>();
            if (surface == null) surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            // 地面拼块接缝只有几厘米的缝，默认体素缝不上会切成孤岛；细化体素让接缝融合。
            surface.overrideVoxelSize = true;
            surface.voxelSize = .12f;
            Physics.SyncTransforms();
            // 宅院地面（实际几何修复）：紧凑化把住宅搬到了新址，但旧铺装没有跟随，房子四周留着一圈无地面
            // 的沟（东侧实测 3.7m，胶囊扫掠与光尘都过不去）。放一块物理宅院地板让 navmesh 连上街面。
            // 不再做门槛坡：贴着地基的门槛顶会被屋檐净空（agentHeight 车削）吃掉，烘不上；
            // 地基级的高差交给门内与台阶，光尘路线从门外地面起测。
            bool geometryAdded = EnsureHouseYard(surface);
            if (geometryAdded)
            {
                if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("宅院几何保存失败。");
                scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
                root = GameObject.Find("TownGuidanceRoot");
                surface = root != null ? root.GetComponent<NavMeshSurface>() : null;
                if (surface == null) throw new System.InvalidOperationException("场景重开后丢失 TownGuidanceRoot/NavMeshSurface。");
                surface.collectObjects = CollectObjects.All;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                Physics.SyncTransforms();
            }
            foreach (var legacy in root.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("GuidanceThreshold")).ToList())
                Object.DestroyImmediate(legacy.gameObject);   // 旧门槛坡：屋檐净空下烘不出 navmesh，留着只会挡玩家
            surface.BuildNavMesh();
            if (surface.navMeshData == null) throw new System.InvalidOperationException("NavMesh 烘焙失败：无数据。");
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(surface.navMeshData)))
            {
                AssetDatabase.CreateAsset(surface.navMeshData, "Assets/MVD/Scenes/Town_NavMeshData.asset");
                surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>("Assets/MVD/Scenes/Town_NavMeshData.asset");
                EditorUtility.SetDirty(surface);
            }
            EnsureDoorLink(surface);

            if (root.GetComponent<TownGuidanceController>() == null)
                root.AddComponent<TownGuidanceController>();

            bool saved = EditorSceneManager.SaveScene(scene);
            if (!saved) throw new System.IO.IOException("Town 导航保存失败。");

            // 核心路线验收：语义锚点（住宅入口/巨钟地标/教堂前街/酒馆门），不依赖旧地图固定坐标。
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            if (residence?.Entry != null && flow?.Landmark != null)
            {
                // 门外地面才是光尘寻路的合法起点：住宅带地基，室内岛被门/墙隔开是正确行为。
                if (TrySampleOutsideGround(residence.Entry.position, out var outside))
                {
                    var doorClock = Check("门外 → 巨钟", outside + Vector3.up * .2f, flow.Landmark.transform.position + Vector3.up * .2f);
                    if (doorClock != null && doorClock.status != NavMeshPathStatus.PathComplete)
                    {
                        if (doorClock.corners.Length > 0)
                        {
                            var last = doorClock.corners[doorClock.corners.Length - 1];
                            Debug.Log($"[GuidanceBake] 路线中断于 {last:F2}");
                            foreach (var near in Physics.OverlapBox(last + Vector3.up * .3f, new Vector3(.6f, .6f, .6f)))
                                Debug.Log($"[GuidanceBake]   附近collider: {near.gameObject.name} c={near.bounds.center:F2} s={near.bounds.size:F2} layer={LayerMask.LayerToName(near.gameObject.layer)}");
                        }
                        PrintDoorMap(outside);
                        throw new System.InvalidOperationException("住宅外至巨钟的导航不完整。");
                    }
                }
                else throw new System.InvalidOperationException("住宅门外无导航面。");
            }
            else throw new System.InvalidOperationException("住宅入口或巨钟锚点缺失。");
            var churchRoad = GameObject.Find("Anchor_Road");
            if (!churchRoad || !flow.TavernApproach || !flow.TavernDoor)
                throw new System.InvalidOperationException("教堂前街或酒馆入口锚点缺失。");
            var clock = flow.Landmark.PlayerStand.position;
            var approach = flow.TavernApproach.TransformPoint(Vector3.up * .5f);
            var churchPath = Check("巨钟 → 教堂前街", clock, churchRoad.transform.position);
            var tavernPath = Check("巨钟 → 酒馆门外台阶", clock, approach);
            if (churchPath?.status != NavMeshPathStatus.PathComplete || tavernPath?.status != NavMeshPathStatus.PathComplete)
                throw new System.InvalidOperationException("教堂或酒馆入口导航不完整。");
            Debug.Log($"[GuidanceBake] NavMesh 数据={(surface.navMeshData != null)}，场景保存={saved}");
        }

        static NavMeshPath Check(string label, Vector3 from, Vector3 to)
        {
            var a = Probe(from);
            var b = Probe(to);
            if (a == null) { Debug.LogError($"[GuidanceBake] {label}：起点采不到 NavMesh @ {from}"); return null; }
            if (b == null) { Debug.LogError($"[GuidanceBake] {label}：终点采不到 NavMesh @ {to}"); return null; }
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.Value, b.Value, NavMesh.AllAreas, path);
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            Debug.Log($"[GuidanceBake] {label}: status={path.status} 折线长 {length:F1}m（起点 {a.Value:F1} → 终点 {b.Value:F1}）");
            return path;
        }

        /// <summary>路线中断诊断（只在 Partial 时触发）：打印中断点和门口周边导航面网格。</summary>
        static void PrintDoorMap(Vector3 entry)
        {
            Debug.Log($"[GuidanceBake] 门口路线中断诊断 @ 入口 {entry:F1}");
            var map = new System.Text.StringBuilder();
            for (float z = entry.z + 8f; z >= entry.z - 3f; z -= .5f)
            {
                for (float x = entry.x - 3f; x <= entry.x + 7f; x += .5f)
                    map.Append(NavMesh.SamplePosition(new Vector3(x, .2f, z), out _, .6f, NavMesh.AllAreas) ? '■' : '×');
                map.AppendLine($"  z={z:F1}");
            }
            Debug.Log("[GuidanceBake] 门口导航网格（■=有面 ×=无，列 x 从左到右 = 入口-3m → 入口+7m）：\n" + map);
        }

        // 验收用大半径探测：记录导航面实际落点，帮助发现广场面缺失。
        static Vector3? Probe(Vector3 p)
        {
            foreach (float r in new[] { .6f, 1.2f, 2.5f, 5f, 10f })
                if (NavMesh.SamplePosition(p, out var hit, r, NavMesh.AllAreas)) return hit.position;
            return null;
        }

        /// <summary>
        /// 门口台阶孤岛（住宅预制体地坪）与街面地坪之间有一条 navmesh 缝（实测约在 -11.4,-8.5 一带）。
        /// 玩家实际跨得过去（主线走得通），按开发包 4.6-3 用短 NavMeshLink 连接这段真实过渡。
        /// 锚点驱动：以住宅 Entry 锚点为起点沿门口朝向动态探测两块导航面的边缘；锚点缺失才退回实测常量。幂等。
        /// NavMeshLink 的 startPoint/endPoint 是世界坐标（组件所在 Transform 只作容器）。
        /// </summary>
        static void EnsureDoorLink(NavMeshSurface surface)
        {
            const string linkName = "GuidanceLink_HomeDoorstep";
            var root = surface.gameObject;
            foreach (var existing in root.GetComponentsInChildren<NavMeshLink>())
                if (existing.gameObject.name == linkName) { Object.DestroyImmediate(existing.gameObject); break; }

            // 起点：门外地面。住宅是带地基的整体（室内地板 navmesh 高出街面 ~0.3-0.5m），门口还有门/墙——
            // 从室内岛出发的链接永远过不了 Walkable（胶囊扫掠撞门/墙，这是正确行为）。
            // 所以补链与验收都从「门外地面」出发：在入口锚点环上找高度接近地面的导航采样点。
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            if (!residence || !residence.Entry) throw new System.InvalidOperationException("住宅入口缺失。");
            Vector3 entry = residence.Entry.position;

            Vector3 origin;
            if (!TrySampleOutsideGround(entry, out origin))
            {
                Debug.LogWarning($"[GuidanceBake] 入口 {entry:F1} 周围采不到门外地面的 navmesh，跳过补链。");
                return;
            }

            // 连通性基准：巨钟地标所在的岛。对岸必须能走到主岛才算真缝，防止把门侧的小凹岛错当街面。
            Vector3? plaza = null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var landmark = flow != null ? flow.Landmark : null;
            if (landmark != null && NavMesh.SamplePosition(landmark.transform.position, out var plazaHit, 3f, NavMesh.AllAreas))
                plaza = plazaHit.position;
            if (plaza == null) { Debug.LogWarning("[GuidanceBake] 巨钟地标采不到 navmesh，跳过补链（无法校验对岸主岛）。"); return; }

            var current = new NavMeshPath();
            if (NavMesh.CalculatePath(origin,plaza.Value,NavMesh.AllAreas,current) &&
                current.status == NavMeshPathStatus.PathComplete) return;
            NavMeshLink placed = null;
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                bool seamFound = FindSeam(origin, dir, plaza.Value, out var doorEdge, out var street);
                var acrossProbe = new NavMeshPath();
                NavMesh.CalculatePath(origin, plaza.Value, NavMesh.AllAreas, acrossProbe);
                Debug.Log($"[GuidanceBake] 缝探测 {dir}: found={seamFound}" +
                          (seamFound ? $" edge={doorEdge:F1}→{street:F1}" : "") +
                          $"，入口→街面现状={acrossProbe.status}");
                if (!seamFound) continue;
                var candidate = new GameObject(linkName + "_candidate");
                candidate.transform.SetParent(root.transform, false);
                var link = candidate.AddComponent<NavMeshLink>();
                link.startPoint = doorEdge;   // NavMeshLink 端点是组件本地坐标；根在原点即等于世界坐标
                link.endPoint = street;
                link.width = 1.6f;
                link.bidirectional = true;
                var test = new NavMeshPath();
                NavMesh.CalculatePath(origin, plaza.Value, NavMesh.AllAreas, test);
                if (test.status == NavMeshPathStatus.PathComplete && Walkable(doorEdge, street))
                {
                    placed = link;
                    placed.gameObject.name = linkName;
                    Debug.Log($"[GuidanceBake] 门口补链（朝向 {dir}）：{doorEdge:F1} → {street:F1}");
                    break;
                }
                Object.DestroyImmediate(candidate);   // 候选链没把路接通或玩家过不去，丢弃
            }
            if (placed != null) return;

            // 不做固定世界坐标回退（TownCompact 审查 3）：探不到可通行缝说明布局有问题，报警让布局修，不静默补假链。
            Debug.LogWarning("[GuidanceBake] 动态探测未找到玩家可通行的门口缝，未补链。请检查住宅门口地坪/台阶的碰撞与高度差。");
        }

        /// <summary>
        /// 物理可通行校验：按玩家真实 CharacterController 参数（半径/高度/台阶）做胶囊扫掠 +
        /// 三点脚下地面连续性。不用硬编码尺寸与单射线。
        /// </summary>
        static bool Walkable(Vector3 a, Vector3 b)
        {
            var controller = Object.FindAnyObjectByType<FirstPersonController>()?.GetComponent<CharacterController>();
            float radius = controller != null ? controller.radius : .35f;
            float height = controller != null ? controller.height : 1.8f;
            float step = controller != null ? controller.stepOffset + .05f : .5f;
            if (Mathf.Abs(a.y - b.y) > step) return false;   // 台阶高度差
            foreach (float t in new[] { 0f, .5f, 1f })
            {
                var eye = Vector3.Lerp(a, b, t) + Vector3.up * (height * .6f);
                if (!Physics.Raycast(eye, Vector3.down, out var ground, height * 1.4f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return false;   // 脚下无地面
                if (Mathf.Abs(ground.point.y - Mathf.Lerp(a.y, b.y, t)) > step) return false;
            }
            // 胶囊扫掠：玩家胶囊从 a 推到 b，中途撞墙即不可通行。
            // 胶囊底抬高一个台阶高度：低于 CharacterController stepOffset 的障碍（门槛坡就是）可跨过，
            // 不算阻挡；也避免胶囊底与门槛盒顶同高时「起点重叠 → 判死」的假阳性。
            var span = b - a; span.y = 0f;
            float dist = span.magnitude;
            if (dist < .05f) return true;
            var dir = span / dist;
            var p1 = a + Vector3.up * (radius + step);
            var p2 = a + Vector3.up * Mathf.Max(radius + step + .05f, height - radius);
            return !Physics.CapsuleCast(p1, p2, radius, dir, dist,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// 住宅四周的宅院地面：住宅是带地基的整体（室内地板 navmesh 高出街面 0.3-0.5m），旧铺装没有
        /// 跟随紧凑化延伸到新址。放一块物理宅院地板（顶面 ≈ 街面高度，包围住宅collider 包围盒外扩 3m），
        /// 玩家脚下有真实地面、navmesh 经它连上街面。幂等：先清旧宅院再重放。返回是否放置（需要重烘）。
        /// </summary>
        static bool EnsureHouseYard(NavMeshSurface surface)
        {
            const string yardName = "GuidanceYard_Home";
            var root = surface.gameObject;
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            if (residence == null) return false;
            var bounds = CollidersBounds(residence.gameObject);
            if (bounds.size == Vector3.zero) return false;
            const float top = .15f;
            var wantedSize = new Vector3(bounds.size.x + 6f, .2f, bounds.size.z + 6f);
            var existing = root.GetComponentsInChildren<BoxCollider>().FirstOrDefault(b => b.gameObject.name == yardName);
            if (existing != null && Vector3.Distance(existing.transform.position, new Vector3(bounds.center.x, top - .1f, bounds.center.z)) < .01f &&
                (existing.size - wantedSize).magnitude < .01f)
                return false;   // 已有同样式的宅院：不再重建重烘（幂等）
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject(yardName);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(bounds.center.x, top - .1f, bounds.center.z);
            var box = go.AddComponent<BoxCollider>();
            box.size = wantedSize;
            Debug.Log($"[GuidanceBake] 宅院地面：中心 {bounds.center:F1}，尺寸 {box.size:F1}（顶 y={top:F2}），重烘缝合。");
            return true;
        }

        static Bounds CollidersBounds(GameObject root)
        {
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            bool has = false;
            foreach (var collider in root.GetComponentsInChildren<Collider>())
            {
                var b = collider.bounds;
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            return bounds;
        }

        /// <summary>
        /// 找「门外地面」的导航采样点：从入口锚点逐级外扩（2/4/6/9m）环形采样，
        /// 只收住宅 collider 包围盒（外扩 1m）之外的点，取高度最低者——宅院/街面低于屋内地面。
        /// </summary>
        static bool TrySampleOutsideGround(Vector3 entry, out Vector3 ground)
        {
            ground = default;
            var residence = Object.FindAnyObjectByType<RepairmanResidence>();
            var footprint = new Bounds();
            bool hasFootprint = false;
            if (residence != null)
            {
                footprint = CollidersBounds(residence.gameObject);
                footprint.Expand(1f);
                hasFootprint = footprint.size != Vector3.zero;
            }
            float bestY = float.MaxValue;
            bool found = false;
            foreach (var radius in new[] { 2f, 4f, 6f, 9f })
            {
                foreach (var offset in RingOffsets(radius))
                {
                    var p = entry + offset;
                    if (hasFootprint && footprint.Contains(new Vector3(p.x, footprint.center.y, p.z))) continue;   // 还在屋里
                    if (!NavMesh.SamplePosition(p, out var hit, .5f, NavMesh.AllAreas)) continue;
                    if (hit.position.y < bestY)
                    {
                        bestY = hit.position.y;
                        ground = hit.position;
                        found = true;
                    }
                }
                if (found) return found;   // 最内圈找到的已是紧贴门口的地面
            }
            return found;
        }

        static IEnumerable<Vector3> RingOffsets(float radius)
        {
            const int points = 16;
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                yield return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
        }

        /// <summary>沿 dir 小步推进：小半径采样丢失前记为离岛边缘，其后第一个「连通主岛」的采样点为对岸边缘。</summary>
        static bool FindSeam(Vector3 origin, Vector3 dir, Vector3 plaza, out Vector3 doorEdge, out Vector3 street)
        {
            doorEdge = street = default;
            const float step = .25f, maxDistance = 8f, radius = .6f;
            Vector3? lastHit = origin;
            for (float d = step; d <= maxDistance; d += step)
            {
                Vector3 p = origin + dir * d;
                if (NavMesh.SamplePosition(p, out var hit, radius, NavMesh.AllAreas))
                {
                    lastHit = hit.position;
                    continue;
                }
                // 采样丢失：lastHit 就是本岛边缘。往后找对岸第一块与主岛连通的面。
                doorEdge = lastHit ?? origin;
                for (float e = d; e <= maxDistance; e += step)
                {
                    Vector3 q = origin + dir * e;
                    if (!NavMesh.SamplePosition(q, out var far, radius, NavMesh.AllAreas)) continue;
                    var toPlaza = new NavMeshPath();
                    NavMesh.CalculatePath(far.position, plaza, NavMesh.AllAreas, toPlaza);
                    if (toPlaza.status != NavMeshPathStatus.PathComplete) continue;   // 侧凹岛，不是街面主岛
                    var across = new NavMeshPath();
                    NavMesh.CalculatePath(doorEdge, far.position, NavMesh.AllAreas, across);
                    if (across.status == NavMeshPathStatus.PathComplete) return false;   // 已连通，不是缝
                    street = far.position;
                    return Vector3.Distance(doorEdge, street) <= 4f;                     // 只补短过渡
                }
                return false;
            }
            return false;
        }
    }
}
