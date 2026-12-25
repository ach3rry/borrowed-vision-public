using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static class RainyTownGenerator
    {
        public const string ScenePath=TownMVDGenerator.Root + "Scenes/Town_RainyStreet.unity";
        [Serializable] public sealed class Layout { public int seed; public RainyBuildingData[] buildings; public Water[] puddles; }
        [Serializable] public sealed class Water { public float x,z,radiusX,radiusZ; }
        [MenuItem("Tools/Group 9/Rainy Town/Generate")]
        public static void Generate()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("请停止运行后生成。");
            var data=JsonUtility.FromJson<Layout>(File.ReadAllText(TownMVDGenerator.Root + "Data/town_rainy_layout.json"));
            if(!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(SceneCorrectionGenerator.CorrectedScene,ScenePath)) throw new IOException("无法复制基础场景。");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var m=RainyMaterialLibrary.Build();
            var game=UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if(game==null || game.Player==null) throw new InvalidDataException("玩法引用缺失。");
            var inherited=GameObject.Find("InheritedEnvironment");
            if(inherited==null)
            {
                inherited=GameObject.Find("GeneratedEnvironment"); inherited.name="InheritedEnvironment";
                string[] remove={"Bookshop","Hotel","Photo","Grocery","Repairs","Cafe","Tailor","HighlandObservatory","MainStreetAsphalt","ContinuousSidewalk","StreetKerb","DrainChannel"};
                foreach(var t in inherited.GetComponentsInChildren<Transform>(true).ToArray())
                    if(t!=null && (remove.Contains(t.name)||t.name.StartsWith("StreetLamp")||t.name.StartsWith("TreeCanopy")||t.name.StartsWith("TreeCrown")||t.name.StartsWith("PlazaPavingJoint"))) UnityEngine.Object.DestroyImmediate(t.gameObject);
            }
            foreach(string name in new[]{"GeneratedEnvironment","RainyPresentation"}) { var old=GameObject.Find(name);if(old!=null) UnityEngine.Object.DestroyImmediate(old); }
            foreach(var text in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(!text.GetComponentsInParent<Transform>(true).Any(t=>t.name=="ArtOverrides")) UnityEngine.Object.DestroyImmediate(text.gameObject);
            var root=new GameObject("GeneratedEnvironment").transform;
            // 继承建筑保留原碰撞；重新投射米制 UV，避免拉伸的立方体贴图。
            var legacy=new RainyModel("InheritedPbrArchitecture",root,Vector3.zero);
            foreach(var r in inherited.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter=r.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;
                var material=Map(r.sharedMaterial,m);
                legacy.Part(material).Append(filter.sharedMesh,r.transform.localToWorldMatrix);r.enabled=false;
            }
            legacy.Finish();
            var protectedRoot=GameObject.Find("GeneratedTown");
            foreach(var r in protectedRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.name=="npc_station_master" || r.name=="npc_archivist")
                {
                    r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root+"Materials/"+(r.name=="npc_station_master"?"FadedPaint":"Plaster")+".mat");
                    continue;
                }
                if(r.sharedMaterial!=null) r.sharedMaterial=Map(r.sharedMaterial,m);
            }
            var architecture=new RainyArchitecture(m,data.seed);
            foreach(var b in data.buildings)
            {
                architecture.Build(b,root);
            }
            RainyStreetDetails.Paving(root,m,data.seed);
            Vector3[] lamps={new Vector3(-57,0,5.7f),new Vector3(-46,0,5.7f),new Vector3(-31,0,5.7f),new Vector3(-18,0,-5.7f),new Vector3(4,0,6),new Vector3(49,0,5.7f),new Vector3(-85,0,5.7f)};
            for(int i=0;i<lamps.Length;i++)RainyStreetDetails.Lamp(root,m,lamps[i],i);
            RainyStreetDetails.Bench(root,m,new Vector3(-43,0,-5.8f),0);
            RainyStreetDetails.Bench(root,m,new Vector3(-30,0,-5.8f),1);
            RainyStreetDetails.Megastructure(root,m);
            for(int i=0;i<data.puddles.Length;i++)
            {
                var p=data.puddles[i];var mesh=new RainyMesh();mesh.WaterOval(p.radiusX,p.radiusZ,data.seed+i);
                var go=new GameObject("Puddle_"+i);go.layer=11;go.transform.SetParent(root,false);go.transform.position=new Vector3(p.x,.019f,p.z);
                go.AddComponent<MeshFilter>().sharedMesh=mesh.Save(RainyMaterialLibrary.Root+"Meshes/Puddle_"+i+".asset");go.AddComponent<MeshRenderer>().sharedMaterial=m.Puddle;
            }
            var presentation=new GameObject("RainyPresentation");
            presentation.AddComponent<RainyPerformanceRecorder>();
            var weather=presentation.AddComponent<RainyWeather>();weather.PlayerCamera=game.Player.View;weather.Game=game;
            weather.RainMaterial=Effect("Rain","Group9/Rainy/Rain");weather.RippleMaterial=Effect("Ripple","Group9/Rainy/Ripple");
            var reflection=presentation.AddComponent<PlanarPuddleReflection>();reflection.Source=game.Player.View;reflection.WaterMaterials=new[]{m.Puddle};reflection.PlaneY=.019f;
            var ambience=UnityEngine.Object.FindAnyObjectByType<MemoryAmbience>();if(ambience!=null)ambience.enabled=false;
            RenderSettings.skybox=Effect("Sky","Group9/Rainy/Sky");RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.0075f;RenderSettings.fogColor=new Color(.43f,.49f,.52f);
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.48f,.55f,.61f);RenderSettings.ambientEquatorColor=new Color(.33f,.37f,.40f);RenderSettings.ambientGroundColor=new Color(.18f,.19f,.19f);
            foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Directional){light.intensity=.65f;light.color=new Color(.76f,.84f,.94f);light.transform.rotation=Quaternion.Euler(48,-25,0);}
            game.Player.View.farClipPlane=400;
            game.GetComponent<MVDHUD>().Minimal=true;
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
            Debug.Log("RAINY_TOWN_GENERATED houses="+data.buildings.Length+" puddles="+data.puddles.Length);
        }
        static Material Effect(string id,string shaderName)
        {
            var shader=Shader.Find(shaderName);if(shader==null)throw new InvalidDataException(shaderName);
            string path=RainyMaterialLibrary.Root+"Materials/"+id+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}else mat.shader=shader;EditorUtility.SetDirty(mat);return mat;
        }
        static Material Map(Material old,RainyMaterialLibrary m)
        {
            string n=old==null?"":old.name.ToLowerInvariant();
            if(n.Contains("glass")||n.Contains("window"))return n.Contains("warm")?m.WarmGlass:m.Glass;
            if(n.Contains("metal")||n.Contains("paint"))return m.Metal;
            if(n.Contains("roof"))return m.Roof;
            if(n.Contains("timber")||n.Contains("wood"))return m.Wood;
            if(n.Contains("plaster"))return m.Plaster;
            if(n.Contains("pavement")||n.Contains("concrete"))return m.Pavement;
            return m.Stone;
        }
    }
}
