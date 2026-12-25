using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static UnityEngine.Mathf;

namespace Group9.MVD.Editor
{
    public static class ResidenceTextiles
    {
        const string Lab="Assets/MVD/MechanicHomeLab/";
        const string Path=Lab+"Meshes/Textiles/";
        const string Home=Lab+"Prefabs/RepairmanResidence.prefab";
        const string Rug="flatweave-diamond-rug";

        [MenuItem("Tools/Group 9/住宅/更新门垫与挂布")]
        public static void Bake()
        {
            var root=PrefabUtility.LoadPrefabContents(Home);
            try
            {
                Apply(root);
                if (!PrefabUtility.SaveAsPrefabAsset(root,Home)) throw new IOException(Home);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            Debug.Log("RESIDENCE_TEXTILES_SAVED");
        }

        static T Require<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        static T Save<T>(T item,string name,string ext) where T:Object
        {
            string path=Path+name+ext;
            item.name=name;
            var saved=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!saved) { AssetDatabase.CreateAsset(item,path); return item; }
            EditorUtility.CopySerialized(item,saved);
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(item);
            return saved;
        }

        static Material Textile(string name,string color,string diffuse,string normal,float scale)
        {
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap",Require<Texture2D>(diffuse));
            mat.SetTexture("_BumpMap",Require<Texture2D>(normal));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetColor("_BaseColor",BVUi.Hex(color));
            mat.SetFloat("_Metallic",0);
            mat.SetFloat("_Smoothness",.14f);
            mat.SetFloat("_BumpScale",scale);
            mat.SetFloat("_Cull",0);
            return Save(mat,name,".mat");
        }

        static Transform Place(Transform parent,string name,Mesh mesh,params Material[] materials)
        {
            var t=parent.Find(name);
            if(!t)
            {
                t=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                t.SetParent(parent,false);
            }
            t.GetComponent<MeshFilter>().sharedMesh=mesh;
            t.GetComponent<MeshRenderer>().sharedMaterials=materials;
            return t;
        }

        internal static void Apply(GameObject root)
        {
            if(!AssetDatabase.IsValidFolder(Path.TrimEnd('/')))
                AssetDatabase.CreateFolder(Lab+"Meshes","Textiles");
            var originals=AssetDatabase.LoadAllAssetsAtPath(Lab+"Meshes/Home_C.asset").OfType<Mesh>();
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            // 只分离源网格中对应的布料槽，保留窗帘杆、洗漱台和原碰撞。
            Transform Separate(string node,string source,int slot,int count,string output)
            {
                var filter=filters.Single(f=>f.name==node);
                var mesh=Object.Instantiate(originals.Single(m=>m.name==source));
                if(mesh.GetIndexCount(slot)!=count) throw new InvalidDataException(node+" 的布料分组已变化");
                mesh.SetTriangles(Array.Empty<int>(),slot);
                mesh.RecalculateBounds();
                filter.sharedMesh=Save(mesh,output,".asset");
                return filter.transform;
            }
            var entry=Separate("Curtains and rugs","C curtains without striped rugs",4,2436,"Curtain fittings");
            var wash=Separate("Enamel basin and washstand","Enamel basin and washstand",5,2688,"Washstand fittings");
            const string normal="Assets/Art/PBR/PolyHaven/rough_linen/rough_linen_nor_gl_1k.jpg";
            const string towel="Assets/Art/Environment/Residences/RepairmanResidence/Textures/LinenTowel/";
            var flax=Textile("Flax","#D4C5A7",towel+"Color.jpg",towel+"NormalGL.jpg",.86f);
            var indigo=Textile("Ink stripe","#405669",towel+"Color.jpg",towel+"NormalGL.jpg",.78f);
            const string bump=Path+"Apron_normal.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(bump);
            if(importer.textureType!=TextureImporterType.NormalMap)
            {
                importer.textureType=TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var canvas=Textile("Olive duck","#FFFFFF",Path+"Apron_diffuse.png",bump,.95f);
            canvas.SetTexture("_DetailNormalMap",Require<Texture2D>(normal));
            canvas.SetTextureScale("_DetailAlbedoMap",Vector2.one*6);
            canvas.SetFloat("_DetailNormalMapScale",.58f);
            canvas.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(canvas);
            var apronMesh=CommunicationsFinish.ReadModel(Path+"HookApron.fbx","Apron");
            var apron=Place(entry,"Hanging work apron",Save(apronMesh,"Work apron",".asset"),canvas);
            apron.localPosition=new Vector3(3.76f,1.6f,8.016f);
            var cloth=Place(wash,"Draped hand towel",Save(Towel(),"Hand towel",".asset"),flax,indigo);
            cloth.localPosition=new Vector3(5.33f,.695f,2.23f);
            cloth.localRotation=Quaternion.Euler(0,90,0);

            // vinish.dev 的 Flatweave Diamond Rug，保留原来的流苏和包边。
            const string rugPath="Assets/Art/Props/Vinish/"+Rug+"/";
            var weave=Textile("Entry kilim","#AC987D",rugPath+"textures/base_Kilim.png",normal,.65f);
            Material Trim(string id)=>Require<Material>("Assets/MVD/Materials/AnthonyResidence/Vinish/"+Rug+"_"+id+".mat");
            var mat=Place(entry,"Entrance kilim",Require<Mesh>(rugPath+"Meshes/"+Rug+"_m0.asset"),
                Trim("Fringe"),weave,Trim("Kilim_Edge"));
            mat.localPosition=new Vector3(2.9f,.001f,7.665f);
            mat.localScale=new Vector3(.49f,1.55f,.47f);
        }

        sealed class Cloth
        {
            readonly List<Vector3> vertices=new();
            readonly List<Vector2> uv=new();
            readonly List<int>[] faces={new(),new(),new()};

            public void Patch(int slot,int w,int h,Func<float,float,Vector3> point,float width,float height)
            {
                int stride=w+1;
                for(int j=0;j<=h;j++)
                for(int i=0;i<=w;i++)
                {
                    float u=(float)i/w,v=(float)j/h;
                    int k=vertices.Count;
                    vertices.Add(point(u,v));
                    uv.Add(new Vector2(u*width,-v*height)/.28f);
                    if(i==w || j==h)continue;
                    var f=faces[slot];
                    f.Add(k);f.Add(k+1);f.Add(k+stride);
                    f.Add(k+1);f.Add(k+stride+1);f.Add(k+stride);
                }
            }

            public Mesh Finish(int slots)
            {
                var mesh=new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount=slots;
                for(int s=0;s<slots;s++)mesh.SetTriangles(faces[s],s);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }


        static Mesh Towel()
        {
            var cloth=new Cloth();
            // 沿黄铜杆绕半圈，两层毛巾错落下垂。
            Vector3 Drop(float u,float v,bool front)
            {
                float x=(u-.5f)*.284f;
                float sag=.008f*Sin(u*8+1.5f)+.005f*Sin(17*u)-.014f*u;
                float z=.012f+v*(.017f+.012f*Sin(16*u+v)+.006f*Sin(29*u-2*v)+.003f*Cos(43*u+v));
                return new Vector3(x+.006f*v*Sin(v*4+u),v*(sag-(front ? .365f : .298f)),front ? -z : z);
            }
            cloth.Patch(0,64,16,(u,v)=>new Vector3((u-.5f)*.284f,.012f*Sin(v*PI),.012f*Cos(v*PI)),.284f,.038f);
            cloth.Patch(0,64,55,(u,v)=>Drop(u,v,true),.284f,.365f);
            cloth.Patch(0,64,43,(u,v)=>Drop(1-u,v,false),.284f,.298f);
            foreach(var (at,size,slot) in new[]{(.848f,.012f,1),(.879f,.036f,1),(.934f,.009f,1),(.969f,.031f,0)})
                cloth.Patch(slot,64,3,(u,v)=>Drop(u,at+v*size,true)+Vector3.back*(.0011f+.0006f*Sin(v*PI)),.284f,size*.365f);
            return cloth.Finish(2);
        }
    }
}
