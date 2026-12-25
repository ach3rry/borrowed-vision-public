using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 住宅三扇窗的窗框网格去共面。窗台板与窗框、窗套与墙洞、石套与过梁底原本落在同一平面上，画面上会闪。
    /// 从 Home_C.asset 的原始网格克隆后改顶点，存成独立网格再换到住宅 Prefab 上；原网格不动，可以重复执行。
    /// </summary>
    public static class ResidenceWindowFrames
    {
        const string Home = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
        const string Source = "Assets/MVD/MechanicHomeLab/Meshes/Home_C.asset";
        const string Parent = "Assets/MVD/MechanicHomeLab/Meshes";
        const string Folder = Parent + "/WindowFrames/";
        const int Paint = 0, Board = 1, Trim = 2, Stone = 3;
        const float Nudge = .005f;

        [MenuItem("Tools/Group 9/住宅/修复窗框共面")]
        public static void Run()
        {
            var originals = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Mesh>().ToArray();
            var root = PrefabUtility.LoadPrefabContents(Home);
            try
            {
                var building = root.transform.Find("Building");
                if (!building) throw new InvalidOperationException("住宅 Prefab 缺少 Building。");
                foreach (var filter in building.GetComponentsInChildren<MeshFilter>(true)
                             .Where(f => f.name == "WN1_Frame" || f.name == "WS1_Frame" || f.name == "WW1_Frame"))
                {
                    var source = originals.SingleOrDefault(m => m.name == filter.name);
                    if (!source) throw new InvalidOperationException("Home_C.asset 里没有网格 " + filter.name);
                    var mesh = UnityEngine.Object.Instantiate(source);
                    mesh.name = filter.name;
                    Fix(mesh, building.worldToLocalMatrix * filter.transform.localToWorldMatrix, filter.name);
                    filter.sharedMesh = Store(mesh);
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, Home)) throw new System.IO.IOException("无法保存住宅 Prefab。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[ResidenceWindowFrames] FRAMES_FIXED");
        }

        /// <summary>所有判断都在 Building 局部坐标里做，改完再写回网格自己的坐标。</summary>
        static void Fix(Mesh mesh, Matrix4x4 toBuilding, string name)
        {
            var vertices = mesh.vertices;
            var toLocal = toBuilding.inverse;
            var world = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) world[i] = toBuilding.MultiplyPoint3x4(vertices[i]);
            int[] Sub(int submesh) => mesh.GetTriangles(submesh).Distinct().ToArray();
            var paint = Sub(Paint);
            float Low(int axis) => paint.Min(i => Axis(world[i], axis));
            float High(int axis) => paint.Max(i => Axis(world[i], axis));

            // 墙法线是窗框包围盒最薄的那根轴；室内一侧是窗台板伸出窗框包围盒的那一侧。
            var size = new Vector3(High(0) - Low(0), High(1) - Low(1), High(2) - Low(2));
            int normal = size.x < size.y && size.x < size.z ? 0 : size.y < size.z ? 1 : 2;
            var board = Sub(Board);
            int room = board.Max(i => Axis(world[i], normal)) > High(normal) ? 1
                : board.Min(i => Axis(world[i], normal)) < Low(normal) ? -1 : 0;
            if (room == 0) throw new InvalidOperationException(name + "：窗台板没有伸出窗框，判断不了室内朝向。");
            float face = room > 0 ? High(normal) : Low(normal);

            // 窗台板伸进窗框的那一截齐平到窗框朝室内的面；高度不变，窗套仍然站在板上。
            int trimmed = 0;
            foreach (var i in board)
                if ((Axis(world[i], normal) - face) * room < -.001f)
                {
                    world[i] = With(world[i], normal, face);
                    trimmed++;
                }
            if (trimmed < 4)
                throw new InvalidOperationException(name + "：窗台板伸进窗框的顶点只有 " + trimmed + " 个，网格结构变了。");

            // 窗套向室内让 5 mm，离开墙洞侧面和顶面。
            var casing = Sub(Trim);
            if (casing.Any(i => (Axis(world[i], normal) - face) * room < 0f))
                throw new InvalidOperationException(name + "：窗套没有整段在室内一侧。");
            foreach (var i in casing) world[i] = With(world[i], normal, Axis(world[i], normal) + Nudge * room);

            // 石套过梁底与墙洞顶面同高，压低 5 mm 盖住窗框上沿。
            float top = High(1);
            int lowered = 0;
            foreach (var i in Sub(Stone))
                if (Mathf.Abs(world[i].y - top) < .001f)
                {
                    world[i] = With(world[i], 1, top - Nudge);
                    lowered++;
                }
            if (lowered < 4)
                throw new InvalidOperationException(name + "：石套过梁底的顶点只有 " + lowered + " 个，网格结构变了。");

            for (int i = 0; i < vertices.Length; i++) vertices[i] = toLocal.MultiplyPoint3x4(world[i]);
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            Debug.Log($"[ResidenceWindowFrames] {name}：窗台板 {trimmed} 个顶点，石套 {lowered} 个顶点");
        }

        static Mesh Store(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder(Parent + "/WindowFrames")) AssetDatabase.CreateFolder(Parent, "WindowFrames");
            string path = Folder + mesh.name + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!saved)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, saved);
            EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(mesh);
            return saved;
        }

        static float Axis(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;

        static Vector3 With(Vector3 v, int axis, float value) => axis == 0 ? new Vector3(value, v.y, v.z)
            : axis == 1 ? new Vector3(v.x, value, v.z)
            : new Vector3(v.x, v.y, value);
    }
}
