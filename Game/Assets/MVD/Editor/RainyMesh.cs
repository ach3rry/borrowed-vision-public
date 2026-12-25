using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public sealed class RainyMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        public float MetresPerTile = 2;
        public int VertexCount => vertices.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = vertices.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            foreach (var p in new[] { a, b, c, d })
            {
                vertices.Add(p);
                normals.Add(n);
                Vector2 coords = Mathf.Abs(n.y) > .65f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > .65f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                uv.Add(coords / MetresPerTile);
            }
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = vertices.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            foreach (var p in new[] { a, b, c }) { vertices.Add(p); normals.Add(n); uv.Add(new Vector2(p.x, p.y) / MetresPerTile); }
            triangles.AddRange(new[] { i, i + 1, i + 2 });
        }
        public void Box(Vector3 c, Vector3 s)
        {
            Vector3 p = c - s / 2, q = c + s / 2;
            Quad(new Vector3(p.x,p.y,p.z), new Vector3(p.x,q.y,p.z), new Vector3(q.x,q.y,p.z), new Vector3(q.x,p.y,p.z));
            Quad(new Vector3(q.x,p.y,q.z), new Vector3(q.x,q.y,q.z), new Vector3(p.x,q.y,q.z), new Vector3(p.x,p.y,q.z));
            Quad(new Vector3(p.x,p.y,q.z), new Vector3(p.x,q.y,q.z), new Vector3(p.x,q.y,p.z), new Vector3(p.x,p.y,p.z));
            Quad(new Vector3(q.x,p.y,p.z), new Vector3(q.x,q.y,p.z), new Vector3(q.x,q.y,q.z), new Vector3(q.x,p.y,q.z));
            Quad(new Vector3(p.x,q.y,p.z), new Vector3(p.x,q.y,q.z), new Vector3(q.x,q.y,q.z), new Vector3(q.x,q.y,p.z));
            Quad(new Vector3(p.x,p.y,q.z), new Vector3(p.x,p.y,p.z), new Vector3(q.x,p.y,p.z), new Vector3(q.x,p.y,q.z));
        }
        public void Beam(Vector3 a, Vector3 b, float radius, int sides = 8)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            for (int k = 0; k < sides; k++)
            {
                float t0 = 2 * Mathf.PI * k / sides, t1 = 2 * Mathf.PI * (k + 1) / sides;
                Vector3 r0 = (u * Mathf.Cos(t0) + v * Mathf.Sin(t0)) * radius;
                Vector3 r1 = (u * Mathf.Cos(t1) + v * Mathf.Sin(t1)) * radius;
                Quad(a + r0, a + r1, b + r1, b + r0);
                Triangle(a, a + r1, a + r0);
                Triangle(b, b + r0, b + r1);
            }
        }
        public void Lathe(Vector2[] radiusHeight, Vector3 centre, int sides = 16)
        {
            for (int row = 0; row < radiusHeight.Length - 1; row++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2 / sides, b = (j + 1) * Mathf.PI * 2 / sides;
                    var low = radiusHeight[row]; var high = radiusHeight[row + 1];
                    Quad(centre + new Vector3(low.x * Mathf.Cos(a), low.y, low.x * Mathf.Sin(a)),
                        centre + new Vector3(high.x * Mathf.Cos(a), high.y, high.x * Mathf.Sin(a)),
                        centre + new Vector3(high.x * Mathf.Cos(b), high.y, high.x * Mathf.Sin(b)),
                        centre + new Vector3(low.x * Mathf.Cos(b), low.y, low.x * Mathf.Sin(b)));
                }
        }
        public void Stone(float x0, float x1, float z0, float z1, float y, float bevel)
        {
            float low = y - .04f, edge = y - .012f;
            Vector3 a = new Vector3(x0 + bevel,y,z0 + bevel), b = new Vector3(x0 + bevel,y,z1 - bevel), c = new Vector3(x1 - bevel,y,z1 - bevel), d = new Vector3(x1 - bevel,y,z0 + bevel);
            Vector3 e = new Vector3(x0,edge,z0), f = new Vector3(x0,edge,z1), g = new Vector3(x1,edge,z1), h = new Vector3(x1,edge,z0);
            Quad(a,b,c,d); Quad(e,f,b,a); Quad(f,g,c,b); Quad(g,h,d,c); Quad(h,e,a,d);
            Quad(new Vector3(x0,low,z0),new Vector3(x0,low,z1),f,e);
            Quad(new Vector3(x1,low,z1),new Vector3(x1,low,z0),h,g);
            Quad(new Vector3(x0,low,z1),new Vector3(x1,low,z1),g,f);
            Quad(new Vector3(x1,low,z0),new Vector3(x0,low,z0),e,h);
        }
        public void Append(Mesh mesh, Matrix4x4 transform)
        {
            var p = mesh.vertices;
            var n = mesh.normals;
            int offset = vertices.Count;
            for (int i = 0; i < p.Length; i++)
            {
                Vector3 v = transform.MultiplyPoint3x4(p[i]);
                Vector3 normal = transform.inverse.transpose.MultiplyVector(n[i]).normalized;
                vertices.Add(v); normals.Add(normal);
                uv.Add((Mathf.Abs(normal.y) > .65f ? new Vector2(v.x,v.z) : Mathf.Abs(normal.x) > .65f ? new Vector2(v.z,v.y) : new Vector2(v.x,v.y)) / MetresPerTile);
            }
            foreach (int index in mesh.triangles) triangles.Add(index + offset);
        }
        public void WaterOval(float radiusX,float radiusZ,int seed)
        {
            var random=new System.Random(seed);
            int start=vertices.Count;
            vertices.Add(Vector3.zero);normals.Add(Vector3.up);uv.Add(new Vector2(.5f,.5f));
            const int edges=40;
            for (int i=0;i<edges;i++)
            {
                float angle=i*Mathf.PI*2/edges;
                float variation=.88f+(float)random.NextDouble()*.12f;
                vertices.Add(new Vector3(Mathf.Cos(angle)*radiusX*variation,0,Mathf.Sin(angle)*radiusZ*variation));
                normals.Add(Vector3.up);uv.Add(new Vector2(.5f+Mathf.Cos(angle)*.5f,.5f+Mathf.Sin(angle)*.5f));
            }
            for (int i=0;i<edges;i++) triangles.AddRange(new[] {start,start+1+(i+1)%edges,start+1+i});
        }
        public Mesh Save(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles,0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
    public sealed class RainyModel
    {
        public readonly Transform Root;
        readonly string meshFolder;
        readonly Dictionary<Material,RainyMesh> parts = new Dictionary<Material,RainyMesh>();
        public RainyModel(string id, Transform parent, Vector3 position, float yaw = 0,string folder=null)
        {
            meshFolder=folder??RainyMaterialLibrary.Root+"Meshes/";
            Root = new GameObject(id).transform; Root.SetParent(parent, false);
            Root.localPosition = position; Root.localRotation = Quaternion.Euler(0,yaw,0);
        }
        public RainyMesh Part(Material mat)
        {
            if (!parts.TryGetValue(mat,out var draft)) { draft = new RainyMesh(); parts.Add(mat,draft); }
            return draft;
        }
        public void Box(Material mat, Vector3 centre, Vector3 size, bool collider = false, int layer = 9)
        {
            Part(mat).Box(centre,size);
            if (collider) Collider("Solid", centre,size,layer);
        }
        public void Collider(string id, Vector3 centre, Vector3 size, int layer = 9)
        {
            var t = new GameObject(id).transform; t.SetParent(Root,false); t.localPosition = centre; t.gameObject.layer = layer;
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }
        public void Finish()
        {
            System.IO.Directory.CreateDirectory(meshFolder);
            foreach (var part in parts)
            {
                if (part.Value.VertexCount == 0) continue;
                var child = new GameObject("Mesh_" + part.Key.name); child.transform.SetParent(Root,false);
                child.AddComponent<MeshFilter>().sharedMesh = part.Value.Save(meshFolder + Root.name + "_" + part.Key.name + ".asset");
                child.AddComponent<MeshRenderer>().sharedMaterial = part.Key;
                GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.BatchingStatic);
            }
        }
    }
}
