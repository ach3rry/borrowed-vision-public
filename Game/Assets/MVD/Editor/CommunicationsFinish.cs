using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    internal static class CommunicationsFinish
    {
        const string Folder = "Assets/Art/Props/RotaryPhone/Engravings/";
        const string Output = "Assets/MVD/Resources/Communications/";
        const string House = "Assets/MVD/Materials/MechanicHomeLab/";
        static T Asset<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        static T Store<T>(string name, T value) where T : Object
        {
            string path = Folder + name;
            var saved = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!saved) { AssetDatabase.CreateAsset(value, path); return value; }
            EditorUtility.CopySerialized(value, saved);
            Object.DestroyImmediate(value);
            EditorUtility.SetDirty(saved);
            return saved;
        }

        static Material Finish(string name, string hex, float polish, float metallic = 0, string original = null)
        {
            var m = original == null ? new Material(Shader.Find("Universal Render Pipeline/Lit")) : new Material(Asset<Material>(original));
            m.name = name;
            if (hex != null) m.SetColor("_BaseColor", BVUi.Hex(hex));
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_MetallicGlossMap", null);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", polish);
            return Store(name+".mat", m);
        }

        // 使用 Blender 文件中的三个基向量，消除 FBX 转轴和厘米单位差异。正面为局部 -Z。
        static Mesh Import(string name) => Store(name+".asset",ReadModel(Folder+"Communications.fbx",name));

        internal static Mesh ReadModel(string path,string name)
        {
            var root = Asset<GameObject>(path).transform;
            var axes = new Matrix4x4();
            for (int i=0; i<3; i++) axes.SetColumn(i, root.Find("Axis"+i).localPosition);
            axes.m33 = 1;
            var part = root.Find(name);
            var matrix = Matrix4x4.Scale(new Vector3(1,1,-1)) * axes.inverse * root.worldToLocalMatrix * part.localToWorldMatrix;
            var mesh = Object.Instantiate(part.GetComponent<MeshFilter>().sharedMesh);
            mesh.name = name;
            mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            if (matrix.determinant < 0)
                for (int sub=0; sub<mesh.subMeshCount; sub++)
                    mesh.SetTriangles(mesh.GetTriangles(sub).Reverse().ToArray(), sub);
            mesh.RecalculateNormals();
            if (mesh.uv.Length > 0) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Debug.Log($"[Communications] {name} {mesh.bounds.size:F5}");
            return mesh;
        }

        static Transform Part(Transform parent, string name, Mesh mesh, params Material[] mats)
        {
            var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            t.SetParent(parent, false);
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            t.GetComponent<MeshRenderer>().sharedMaterials = mats;
            return t;
        }

        static Transform Box(Transform parent, string name, Vector3 size, Vector3 center, Material material)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Object.DestroyImmediate(t.GetComponent<Collider>());
            t.name = name;
            t.SetParent(parent, false);
            t.localPosition = center;
            t.localScale = size;
            t.GetComponent<Renderer>().sharedMaterial = material;
            return t;
        }

        static Material Incision(string name, Material surface, Mesh mesh, string bed, string lip,
            float grainX, float grainY, float variation, float polish, float metal=0)
        {
            var m=new Material(Asset<Shader>(Folder+"Incision.shader")) { name=name };
            var vertices=mesh.vertices;
            var indices=mesh.GetTriangles(1);
            float depth=indices.Max(i=>vertices[i].z);
            if(!indices.Any(i=>vertices[i].z>.0001f && vertices[i].z<depth*.85f))
                throw new InvalidOperationException(mesh.name+" 缺少槽口斜面");
            if(depth<=0 || depth>=mesh.bounds.size.z) throw new InvalidOperationException(mesh.name+" 槽深异常 "+depth);
            m.SetFloat("_Depth",depth);
            m.SetColor("_BaseColor",BVUi.Hex(bed));
            m.SetColor("_Lip",BVUi.Hex(lip));
            m.SetTexture("_BaseMap",surface.GetTexture("_BaseMap"));
            m.SetVector("_Grain",new Vector4(grainX,grainY,variation,0));
            m.SetFloat("_Smoothness",polish);
            m.SetFloat("_Metallic",metal);
            return Store(name+".mat",m);
        }

        public static void BuildSurfaces()
        {
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            var brass = Finish("Aged foil", "#B19154", .34f, .68f);
            var cover = Finish("Bookcloth", "#173E41", .17f, 0, "Assets/Art/Props/RotaryPhone/DirectoryCloth.mat");
            var wood = Finish("Veneer", "#819B9E", .26f, 0, "Assets/Art/Environment/Residences/RepairmanResidence/Stained dark wood.mat");
            var plaster = Finish("Wall skim", null, .18f, 0, House+"Residence/ResidencePlaster.mat");
            var steel = Finish("Enamel", "#69736D", .35f, .22f);
            foreach (var (id, surface) in new[] { ("Aries",wood), ("Scorpio",plaster), ("Libra",steel), ("Aquarius",cover) })
            {
                string path = Folder + id + "Normal.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                surface.SetTexture("_BumpMap", Asset<Texture2D>(path));
                surface.SetFloat("_BumpScale", .52f);
                surface.EnableKeyword("_NORMALMAP");
                surface.SetTextureScale("_BaseMap", Vector2.one);
                surface.SetTextureOffset("_BaseMap", Vector2.zero);
                EditorUtility.SetDirty(surface);
                var mesh = id=="Aries" ? DeskMesh() : Import(id);
                if (mesh.subMeshCount != 2 || mesh.bounds.size.z > .01f || mesh.bounds.size.x < .15f)
                    throw new InvalidOperationException(id + " 刻槽或单位异常");
                var cut = id switch
                {
                    "Aries" => Incision("Oxide",surface,mesh,"#764422","#D7A16B",175,2200,.50f,.22f),
                    "Scorpio" => Incision("Chalk",surface,mesh,"#8F8273","#ECE1C7",1550,1650,.78f,.10f),
                    "Libra" => Incision("Cut steel",surface,mesh,"#84827A","#E0D9BC",600,1900,.31f,.52f,.36f),
                    _ => Incision("Pressed cloth",surface,mesh,"#10251F","#859B7F",2300,1850,.42f,.29f)
                };
                var part = Part(null, id, mesh, surface, cut);
                var mark = new GameObject("EngravingAnchor").transform;
                mark.SetParent(part,false);
                mark.localPosition = id == "Aries" ? new Vector3(.013f,-.17f,0) :
                    id == "Aquarius" ? new Vector3(0,-.038f,0) : Vector3.zero;
                var view = new GameObject("InspectionView").transform;
                view.SetParent(mark,false);
                float distance = id=="Aquarius" ? .195f : id=="Libra" ? .176f : .225f;
                view.localPosition = distance * new Vector3(-.23f,-.39f,-1);
                view.LookAt(mark,part.up);
                if (id == "Aquarius")
                {
                    Part(part,"Title",Import("Title"),brass);
                    Part(part,"SubTitle",Import("SubTitle"),brass);
                    foreach (float s in new[]{-1f,1f})
                    {
                        Box(part,"Foil",new Vector3(.182f,.0007f,.00018f),new Vector3(0,s*.066f,-.00008f),brass);
                        Box(part,"Foil",new Vector3(.0007f,.132f,.00018f),new Vector3(s*.091f,0,-.00008f),brass);
                    }
                    for (int i=-2;i<=2;i++)
                        Box(part,"Binding",new Vector3(.011f,.003f,.0017f),new Vector3(.102f,i*.028f,-.0004f),brass);
                }
                if (id=="Scorpio") WallGroove(part);
                if (id=="Libra") GlassGroove(part);
                if (id=="Aquarius") BindCover();
                if (!PrefabUtility.SaveAsPrefabAsset(part.gameObject,Output+id+".prefab")) throw new IOException(id);
                Object.DestroyImmediate(part.gameObject);
            }
            AssetDatabase.SaveAssets();
        }

        // 原墙负责灰泥表面，仅保留凹槽的斜面和槽底。放大平面尺寸，槽深保持毫米级。
        static void WallGroove(Transform part)
        {
            var mesh=Object.Instantiate(Asset<Mesh>(Folder+"Scorpio.asset"));
            var indices=mesh.GetTriangles(1);
            var points=mesh.vertices;
            for(int i=0;i<points.Length;i++) points[i]=Vector3.Scale(points[i],new Vector3(5.1f,5.1f,1));
            mesh.vertices=points;
            mesh.subMeshCount=1;
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var bounds=new Bounds(Vector3.zero,Vector3.zero);
            foreach(var i in indices) bounds.Encapsulate(points[i]);
            mesh.bounds=bounds;
            mesh.name="Scorpio groove";
            part.GetComponent<MeshFilter>().sharedMesh=Store("Scorpio groove.asset",mesh);
            var chalk=Asset<Material>(Folder+"Chalk.mat");
            chalk.SetColor("_BaseColor",BVUi.Hex("#554437"));
            chalk.SetColor("_Lip",BVUi.Hex("#FFF1CE"));
            EditorUtility.SetDirty(chalk);
            part.GetComponent<MeshRenderer>().sharedMaterials=new[]{chalk};
            part.Find("EngravingAnchor/InspectionView").localPosition=new Vector3(-.23f,-.39f,-1)*.816f;
            Debug.Log("Scorpio groove "+bounds.size.ToString("F5"));
        }

        internal static void GlassGroove(Transform part)
        {
            var mesh = Object.Instantiate(Asset<Mesh>(Folder+"Libra.asset"));
            var cuts = mesh.GetTriangles(1);
            mesh.subMeshCount = 1;
            mesh.SetTriangles(cuts, 0);
            var vertices = mesh.vertices;
            var bounds = new Bounds(vertices[cuts[0]], Vector3.zero);
            foreach (int i in cuts) bounds.Encapsulate(vertices[i]);
            const float width = .42f;
            float scale = width / bounds.size.x;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                vertices[i] = new Vector3((p.x-bounds.center.x)*scale,(p.y-bounds.center.y)*scale,p.z-bounds.min.z);
            }
            mesh.vertices = vertices;
            mesh.bounds = new Bounds(Vector3.forward * bounds.extents.z, new Vector3(width, bounds.size.y*scale, bounds.size.z));
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.name = "Libra groove";
            part.GetComponent<MeshFilter>().sharedMesh = Store("Libra groove.asset", mesh);
            var glass = Incision("Frosted glass", Asset<Material>(Folder+"Enamel.mat"), Asset<Mesh>(Folder+"Libra.asset"),
                "#B9CDD1","#FAF5DD",600,1900,.31f,.16f,0f);
            part.GetComponent<MeshRenderer>().sharedMaterials = new[]{glass};
            var view = part.Find("EngravingAnchor/InspectionView");
            view.localPosition = new Vector3(0,-.035f,-.48f);
            view.LookAt(view.parent,part.up);
        }

        static Mesh DeskMesh()=>Store("Desk veneer.asset",ReadModel(Folder+"Communications.fbx","Aries"));

        static void BindCover()
        {
            var cloth=Asset<Material>(Folder+"Bookcloth.mat");
            const string weave="Assets/Art/PBR/PolyHaven/rough_linen/rough_linen_nor_gl_1k.jpg";
            cloth.SetColor("_BaseColor",BVUi.Hex("#315849"));
            cloth.SetTexture("_BaseMap",Asset<Texture2D>("Assets/MVD/MechanicHomeLab/Textures/Derived/linen_neutral_diff_1k.jpg"));
            cloth.SetTexture("_DetailNormalMap",Asset<Texture2D>(weave));
            cloth.SetTextureScale("_DetailAlbedoMap",new Vector2(1.6f,1.16f));
            cloth.SetFloat("_DetailNormalMapScale",1.05f);
            cloth.SetFloat("_Smoothness",.27f);
            cloth.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(cloth);
            var press=Asset<Material>(Folder+"Pressed cloth.mat");
            press.SetColor("_BaseColor",BVUi.Hex("#211B12"));
            press.SetColor("_Lip",BVUi.Hex("#C49D62"));
            EditorUtility.SetDirty(press);
        }

        public static void BakeReadingSurfaces()
        {
            string path=Output+"Scorpio.prefab";
            using(var scope=new PrefabUtility.EditPrefabContentsScope(path)) WallGroove(scope.prefabContentsRoot.transform);
            using(var scope=new PrefabUtility.EditPrefabContentsScope(Output+"Aries.prefab"))
                scope.prefabContentsRoot.GetComponent<MeshFilter>().sharedMesh=DeskMesh();
            Import("Aquarius");
            BindCover();
            AssetDatabase.SaveAssets();
            Debug.Log("READING_SURFACES_SAVED");
        }

        public static void Wheel(RotaryPhone phone, Transform plate)
        {
            var wheel = phone.Wheel;
            plate.SetParent(wheel,true);
            var surface = wheel.Find("GEO-FingerWheel").GetComponent<MeshFilter>();
            float top = surface.sharedMesh.vertices.Select(p=>wheel.InverseTransformPoint(surface.transform.TransformPoint(p)))
                .Where(p=>new Vector2(p.x,p.z).magnitude > .024f).Max(p=>p.y);
            var ivory = Finish("Ivory", "#E7DAC2", .29f);
            var ink = Finish("Numeral ink", "#4B1B10", .18f);
            var brass = Finish("Dial bezel", "#89673D", .37f, .68f);
            plate.GetComponent<Renderer>().sharedMaterial = ivory;
            var rim = Lathe("Finger rim", new[]{(.0053f,-.0018f),(.00535f,.0001f),(.00555f,.00045f),(.00615f,.00045f),(.00635f,0f),(.00635f,-.0003f)});
            // 指孔里的字盘做成浅碟并贴着孔缘（旧值下沉 0.65–1.05 mm）：深腔会在孔沿投下一圈月牙形黑影，
            // 低分辨率下像数字旁多了一块黑色菱形。字模也随碟面抬到 -0.12 mm，避免被浅碟盖住。
            var disc = Lathe("Finger recess", new[]{(.00534f,-.00002f),(.00495f,-.00011f),(.0041f,-.00017f),(0f,-.00018f)});
            for (int i=0; i<10; i++)
            {
                var hole = phone.Holes[i];
                hole.SetParent(wheel,true);
                var pos = hole.localPosition;
                hole.localPosition = new Vector3(pos.x,top,pos.z);
                hole.localRotation = Quaternion.identity;
                hole.localScale = Vector3.one;
                Part(hole,"Rim",rim,brass);
                Part(hole,"Recess",disc,ivory);
                var number = Part(hole,"Digit "+i,Import("Numeral"+i),ink);
                number.localRotation = Quaternion.Euler(90,180,0);
                number.localPosition = Vector3.down * .00012f;
            }
            phone.PulsesPerSecond = 10;
            phone.ViewBlend = .36f;
            Debug.Log($"[Communications] finger rim {top}");
        }

        public static void Lighting(Transform home)
        {
            var fittings=home.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="Fittings and wiring");
            var source=AssetDatabase.LoadAllAssetsAtPath("Assets/MVD/MechanicHomeLab/Meshes/Home_C.asset")
                .OfType<Mesh>().Single(m=>m.name==fittings.name);
            var verts=source.vertices;
            int wire=Array.FindIndex(fittings.GetComponent<Renderer>().sharedMaterials,m=>m.name=="Wick");
            bool Lead(Vector3 v)=>v.x>4.04f && v.x<4.66f && v.z>7.81f && v.z<8.09f && v.y>.78f && v.y<1.08f;
            var indices=source.GetTriangles(wire);
            var kept=new System.Collections.Generic.List<int>();
            for(int i=0;i<indices.Length;i+=3)
            {
                if(Lead(verts[indices[i]]) && Lead(verts[indices[i+1]]) && Lead(verts[indices[i+2]])) continue;
                kept.Add(indices[i]); kept.Add(indices[i+1]); kept.Add(indices[i+2]);
            }
            if(kept.Count==indices.Length) throw new InvalidOperationException("未找到合并网格中的电话引线");
            var mesh=Object.Instantiate(source);
            mesh.name="Room fittings";
            mesh.SetTriangles(kept,wire);
            fittings.sharedMesh=Store("Room fittings.asset",mesh);
            var socket=home.Find("Anchor_WallSocket");
            if(!socket)
            {
                socket=new GameObject("Anchor_WallSocket").transform;
                socket.SetParent(home,false);
            }
            socket.localPosition=new Vector3(4.08f,1.06f,8.064f);
            var glass = Store("Glazing.mat",new Material(Asset<Shader>(Folder+"ResidenceGlass.shader")) {name="Glazing"});
            var brass = Finish("Burner","#654225",.26f,.82f);
            var wick = Finish("Wick","#30251B",.08f);
            foreach(var r in home.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.EndsWith("_LowerGlass") || r.name.EndsWith("_UpperGlass")) r.sharedMaterial=glass;
                if (r.name=="vintage_oil_lamp_glass") r.enabled=false;
            }
            var chimney = Lathe("Glass chimney", new[]{(.014f,-.010f),(.017f,-.009f),(.019f,-.005f),
                (.023f,.004f),(.024f,.011f),(.0235f,.017f),(.021f,.024f),(.017f,.032f),
                (.014f,.04f),(.0125f,.051f),(.012f,.088f),(.013f,.104f),(.015f,.11f),
                (.015f,.111f),(.014f,.112f),(.013f,.111f),(.011f,.094f)});
            var seat = Lathe("Burner collar", new[]{(.011f,-.021f),(.018f,-.017f),(.019f,-.014f),
                (.017f,-.013f),(.018f,-.011f),(.018f,-.009f),(.009f,-.009f),(.006f,-.005f),(0f,-.005f)});
            foreach(var lamp in home.GetComponentsInChildren<LabLamp>(true))
            {
                if(!lamp.Fire) continue;
                lamp.Glow=lamp.Glow.Where(g=>g && g.name!="vintage_oil_lamp_glass").ToArray();
                var root=lamp.Fire.transform;
                root.localScale = Vector3.one / root.parent.lossyScale.y;
                root.rotation=home.rotation;
                var volume=lamp.Fire.Volume.transform;
                volume.localScale=new Vector3(.026f,.039f,.023f);
                volume.localPosition=Vector3.up*.0195f;
                if(!root.Find("Chimney"))
                {
                    var shell=Part(root,"Chimney",chimney,glass).GetComponent<MeshRenderer>();
                    shell.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    Part(root,"Burner",seat,brass);
                    Box(root,"Cotton wick",new Vector3(.0045f,.006f,.002f),Vector3.down*.002f,wick);
                }
                var burner=root.Find("Burner").GetComponent<MeshRenderer>();
                burner.receiveShadows=false;
                burner.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                root.Find("Cotton wick").GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var light=lamp.Light;
                light.transform.position=root.position+home.up*.021f;
                light.intensity=.39f;
                light.range=1.65f;
                light.color=Color.white;
                light.useColorTemperature=true;
                light.colorTemperature=2140;
                light.shadows=LightShadows.Soft;
                light.shadowNearPlane=.035f;
            }
        }

        static Mesh Lathe(string name, (float radius,float y)[] profile)
        {
            const int n=48;
            var v = new Vector3[n*profile.Length];
            var tris = new System.Collections.Generic.List<int>();
            for(int j=0;j<profile.Length;j++)
            for(int i=0;i<n;i++)
            {
                int k=j*n+i, next=j*n+(i+1)%n;
                float theta=2*Mathf.PI*i/n;
                v[k]=new Vector3(Mathf.Cos(theta)*profile[j].radius,profile[j].y,Mathf.Sin(theta)*profile[j].radius);
                if(j==0)continue;
                if (name!="Finger rim") tris.AddRange(new[]{k,next-n,k-n,next,next-n,k});
                else tris.AddRange(new[]{k-n,next-n,k,k,next-n,next});
            }
            var mesh=new Mesh{name=name,vertices=v,triangles=tris.ToArray()};
            mesh.RecalculateNormals();
            return Store(name+".asset",mesh);
        }
    }
}
