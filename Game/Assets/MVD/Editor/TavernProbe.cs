using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>只读：打印 LayoutB 酒馆壳体的世界坐标与现有物件包围盒，供 D 布局落位。
    /// Dump 另外导出三张表（厅内局部坐标）：全部渲染体、全部碰撞体、锚点与光源。放在 Assets 外面，
    /// 用脚本查净空和相交，不必靠出图目测。</summary>
    public static class TavernProbe
    {
        const string Hall = "P0_BasementBar";

        [MenuItem("Tools/Group 9/Tavern/Probe LayoutB Tavern")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var hall = FindHall();
            if (!hall) throw new System.InvalidOperationException("缺 P0_BasementBar");
            Debug.Log($"[Probe] hall {hall.name} pos {hall.transform.position} lossy {hall.transform.lossyScale} rot {hall.transform.eulerAngles}");
            foreach (var child in hall.transform.Cast<Transform>().Take(40))
                Debug.Log($"[Probe] child {child.name} pos {child.position} rot {child.eulerAngles.y:F1} active {child.gameObject.activeSelf}");
            foreach (var renderer in hall.GetComponentsInChildren<Renderer>().Take(400))
            {
                if (!renderer.enabled) continue;
                var b = renderer.bounds;
                if (b.size.x * b.size.z < 4f) continue;               // 只看大面：地板/墙/吧台
                Debug.Log($"[Probe] {Trail(renderer.transform, hall.transform)} bounds c{b.center} s{b.size}");
            }
            foreach (var piano in Object.FindObjectsByType<UprightPiano>(FindObjectsInactive.Include))
            {
                var b = piano.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                Debug.Log($"[Probe] piano {piano.name} pos {piano.transform.position} bounds c{b.center} s{b.size} rot {piano.transform.eulerAngles}");
            }
            foreach (var door in Object.FindObjectsByType<TavernDoor>(FindObjectsInactive.Include))
                Debug.Log($"[Probe] tavern door {door.name} pos {door.transform.position} rot {door.transform.eulerAngles}");
        }

        /// <summary>
        /// 导出厅内（含入口楼梯段）的渲染体、碰撞体、锚点和光源，坐标一律是厅内局部值：
        /// 原点在前左内角的地面上，X 向右、Z 向深处、Y 向上，单位米。
        /// </summary>
        [MenuItem("Tools/Group 9/Tavern/Dump LayoutB Tavern Inventory")]
        public static void Dump()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = FindHall();
            if (!hall) throw new System.InvalidOperationException("缺 P0_BasementBar");
            var floor = hall.GetComponentsInChildren<Renderer>()
                .Where(r => r.name.Equals("Floor", System.StringComparison.OrdinalIgnoreCase)).Select(r => r.bounds).First();
            var hallT = hall.transform;
            var localOrigin = hallT.InverseTransformPoint(new Vector3(floor.min.x, floor.max.y, floor.min.z));
            var unit = hallT.lossyScale;
            Vector3 Local(Vector3 world) => Vector3.Scale(hallT.InverseTransformPoint(world) - localOrigin,
                new Vector3(1f / Mathf.Max(.01f, unit.x), 1f / Mathf.Max(.01f, unit.y), 1f / Mathf.Max(.01f, unit.z)));
            Vector3 Min(Bounds b) => Vector3.Min(Local(b.min), Local(b.max));
            Vector3 Max(Bounds b) => Vector3.Max(Local(b.min), Local(b.max));
            // 厅体加门外的楼梯段；再往外（街面、楼上）不要。
            bool Near(Bounds b)
            {
                var a = Min(b);
                var c = Max(b);
                return c.x > -1f && a.x < 13f && c.z > -6f && a.z < 10f && c.y > -.6f && a.y < 4.2f;
            }
            // 逗号会破坏 CSV：物件和材质名里可能有逗号，统一换成斜杠。
            string S(string text) => string.IsNullOrEmpty(text) ? "" : text.Replace(',', '/').Replace('\n', ' ').Replace('\r', ' ');
            string F(Vector3 v) => v.x.ToString("F3") + "," + v.y.ToString("F3") + "," + v.z.ToString("F3");
            string TrailOf(Transform t)
            {
                var parts = new List<string>();
                for (var current = t; current != null; current = current.parent) parts.Insert(0, current.name);
                return string.Join("/", parts);
            }

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TavernCapture"));
            Directory.CreateDirectory(folder);

            var renderers = new List<string> { "path,active,enabled,minX,minY,minZ,maxX,maxY,maxZ,scale,materials,shader" };
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = renderer.bounds;
                if (!Near(b)) continue;
                var mats = renderer.sharedMaterials;
                renderers.Add(string.Join(",",
                    S(TrailOf(renderer.transform)), renderer.gameObject.activeInHierarchy ? 1 : 0, renderer.enabled ? 1 : 0,
                    F(Min(b)), F(Max(b)), F(renderer.transform.lossyScale),
                    mats.Length == 0 ? "" : S(string.Join(";", mats.Select(m => m ? m.name : "<null>"))),
                    mats.Length == 0 || !mats[0] ? "" : S(mats[0].shader.name)));
            }
            File.WriteAllLines(Path.Combine(folder, "renderers.csv"), renderers);

            var colliders = new List<string> { "path,active,type,isTrigger,minX,minY,minZ,maxX,maxY,maxZ" };
            foreach (var collider in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var b = collider.bounds;
                if (!Near(b)) continue;
                colliders.Add(string.Join(",", S(TrailOf(collider.transform)), collider.gameObject.activeInHierarchy ? 1 : 0,
                    collider.GetType().Name, collider.isTrigger ? 1 : 0, F(Min(b)), F(Max(b))));
            }
            File.WriteAllLines(Path.Combine(folder, "colliders.csv"), colliders);

            var points = new List<string> { "path,active,minX,minY,minZ,maxX,maxY,maxZ,kind,detail" };
            var roots = scene.GetRootGameObjects();
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var p = Local(light.transform.position);
                if (p.x < -1f || p.x > 13f || p.z < -6f || p.z > 10f || p.y < -.6f || p.y > 4.2f) continue;
                points.Add(string.Join(",", S(TrailOf(light.transform)), light.gameObject.activeInHierarchy ? 1 : 0,
                    F(p), F(p), "Light", light.type + " intensity=" + light.intensity.ToString("F2") + " range=" + light.range.ToString("F2")
                    + " shadows=" + light.shadows + " spot=" + light.spotAngle.ToString("F0")));
            }
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!behaviour) continue;
                string kind = behaviour.GetType().Name;
                if (!kind.StartsWith("Anchor") && kind != "TavernDoor" && kind != "Sudoku4x4Puzzle" && kind != "TavernReflection"
                    && kind != "UprightPiano" && kind != "Seat" && !kind.Contains("Interact") && !kind.Contains("Station")) continue;
                var p = Local(behaviour.transform.position);
                if (p.x < -1f || p.x > 13f || p.z < -6f || p.z > 10f || p.y < -.6f || p.y > 4.2f) continue;
                points.Add(string.Join(",", S(TrailOf(behaviour.transform)), behaviour.gameObject.activeInHierarchy ? 1 : 0,
                    F(p), F(p), kind, "forward=" + behaviour.transform.forward.ToString("F2")));
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.parent == null || t.parent.name != "Anchors") continue;
                var p = Local(t.position);
                points.Add(string.Join(",", S(TrailOf(t)), t.gameObject.activeInHierarchy ? 1 : 0, F(p), F(p), "AnchorTransform",
                    "forward=" + t.forward.ToString("F2") + " euler=" + t.eulerAngles.ToString("F1")));
            }
            File.WriteAllLines(Path.Combine(folder, "points.csv"), points);
            Debug.Log($"[TavernProbe] DUMPED {renderers.Count - 1} renderers, {colliders.Count - 1} colliders, {points.Count - 1} points to {folder}; hall local pos {localOrigin}");
        }

        static GameObject FindHall() => GameObject.Find(BVBuilder.RootName + "/" + Hall) ?? GameObject.Find(Hall);

        static string Trail(Transform t, Transform stop)
        {
            var parts = new List<string>();
            for (var current = t; current && current != stop; current = current.parent) parts.Insert(0, current.name);
            return string.Join("/", parts);
        }
    }
}
