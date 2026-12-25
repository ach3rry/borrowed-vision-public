// Temporary diagnostic (delete after ART-01): writes the building meshes of the residence prefab as CSV for offline analysis.
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class ResidenceShellDump
    {
        const string PrefabPath = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
        const string Out = "Logs/RepairShell";

        [MenuItem("Tools/Group 9/住宅/墙面/导出墙地网格数据")]
        public static void Run()
        {
            Directory.CreateDirectory(Out);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var building = root.transform.Find("Building");
                int files = 0;
                foreach (var filter in building.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = filter.sharedMesh;
                    if (!mesh || mesh.vertexCount > 20000) continue;
                    var path = HierarchyPath(filter.transform, building);
                    var vertex = new StringBuilder("i,x,y,z,nx,ny,nz,u,v\n");
                    var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv;
                    var m = building.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    for (int i = 0; i < v.Length; i++)
                    {
                        var p = m.MultiplyPoint3x4(v[i]);
                        var d = m.MultiplyVector(n.Length > i ? n[i] : Vector3.up).normalized;
                        vertex.Append(i).Append(',').Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(p.z)).Append(',')
                            .Append(F(d.x)).Append(',').Append(F(d.y)).Append(',').Append(F(d.z)).Append(',')
                            .Append(uv.Length > i ? F(uv[i].x) : "0").Append(',').Append(uv.Length > i ? F(uv[i].y) : "0").Append('\n');
                    }
                    var triangle = new StringBuilder("submesh,i0,i1,i2\n");
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var t = mesh.GetTriangles(s);
                        for (int k = 0; k < t.Length; k += 3)
                            triangle.Append(s).Append(',').Append(t[k]).Append(',').Append(t[k + 1]).Append(',').Append(t[k + 2]).Append('\n');
                    }
                    var name = string.Join("_", path.Split('/').Select(part => part.Split(':').Last()));
                    File.WriteAllText(Path.Combine(Out, name + ".vertices.csv"), vertex.ToString());
                    File.WriteAllText(Path.Combine(Out, name + ".triangles.csv"), triangle.ToString());
                    var renderer = filter.GetComponent<MeshRenderer>();
                    Debug.Log($"[ShellDump] {path} mesh={mesh.name} verts={v.Length} subMeshes={mesh.subMeshCount} " +
                        $"materials={string.Join("|", renderer ? renderer.sharedMaterials.Select(mat => mat ? mat.name : "null") : new string[0])}");
                    files++;
                }
                Debug.Log($"[ShellDump] COMPLETE files={files}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string F(float value) => value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        static string HierarchyPath(Transform node, Transform root) => node == root ? node.name : HierarchyPath(node.parent, root) + "/" + node.GetSiblingIndex() + ":" + node.name;
    }
}
