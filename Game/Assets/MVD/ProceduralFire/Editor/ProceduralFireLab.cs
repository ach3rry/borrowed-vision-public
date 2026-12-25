using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Group9.MVD.ProceduralFire;
namespace Group9.MVD.EditorTools
{
    public static class ProceduralFireLab
    {
        const string Folder="Assets/MVD/ProceduralFire/Generated";
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Brazier")]
        static void Brazier()=>Create(FireUse.Brazier);
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Hearth")]
        static void Hearth()=>Create(FireUse.Hearth);
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Candle")]
        static void Candle()=>Create(FireUse.Candle);
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Oil lamp")]
        static void OilLamp()=>Create(FireUse.OilLamp);
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Torch")]
        static void Torch()=>Create(FireUse.Torch);
        [MenuItem("Tools/MVD/Fire/Create selected preset preview/Furnace")]
        static void Furnace()=>Create(FireUse.Furnace);
        static void Create(FireUse use)
        {
            string name=use.ToString(); Vector3 size=FirePresetDefaults.Size(use);
            var shader=Shader.Find("MVD/Procedural Fire/Volume");
            if(!shader||ShaderUtil.ShaderHasError(shader)){Debug.LogError("Fire shader missing or compile error");return;}
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/MVD/ProceduralFire","Generated");
            string mpath=Folder+"/Volume.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(mpath); if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,mpath);}
            string ppath=Folder+"/"+name+".asset";
            var profile=AssetDatabase.LoadAssetAtPath<ProceduralFireProfile>(ppath);
            if(!profile){profile=ScriptableObject.CreateInstance<ProceduralFireProfile>(); FirePresetDefaults.ConfigureNew(profile,use); AssetDatabase.CreateAsset(profile,ppath);}
            var root=new GameObject("ProceduralFire_"+name); Undo.RegisterCreatedObjectUndo(root,"Create Fire Preview");
            if(Selection.activeTransform){root.transform.SetParent(Selection.activeTransform,false);}
            var proxy=GameObject.CreatePrimitive(PrimitiveType.Cube);proxy.name="Unit volume (no collider)";proxy.transform.SetParent(root.transform,false);proxy.transform.localPosition=Vector3.up*size.y*.5f;proxy.transform.localScale=size;
            Object.DestroyImmediate(proxy.GetComponent<Collider>());var r=proxy.GetComponent<Renderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            var light=new GameObject("Local warm light");light.transform.SetParent(root.transform,false);light.transform.localPosition=Vector3.up*size.y*.3f;
            var l=light.AddComponent<Light>();l.type=LightType.Point;l.color=profile.LightColor;l.range=profile.LightRange;l.intensity=profile.LightIntensity;l.shadows=profile.CastLightShadows?LightShadows.Soft:LightShadows.None;
            var ctrl=root.AddComponent<ProceduralFireController>();ctrl.Profile=profile;ctrl.Volume=r;ctrl.Glow=l;ctrl.StartLit=true;
            if(profile.SmokeStrength>0||profile.CoolingSmoke>0||profile.SparksPerSecond>0){
                var smoke=GameObject.CreatePrimitive(PrimitiveType.Cube);smoke.name="Smoke volume (optional)";smoke.transform.SetParent(root.transform,false);smoke.transform.localPosition=Vector3.up*size.y*1.1f;smoke.transform.localScale=new Vector3(size.x*.85f,size.y*1.3f,size.z*.85f);Object.DestroyImmediate(smoke.GetComponent<Collider>());ctrl.SmokeVolume=smoke.GetComponent<Renderer>();ctrl.SmokeVolume.sharedMaterial=mat;ctrl.SmokeVolume.shadowCastingMode=ShadowCastingMode.Off;ctrl.SmokeVolume.receiveShadows=false;
                var sp=new GameObject("Analytic sparks");sp.transform.SetParent(root.transform,false);sp.transform.localPosition=Vector3.up*size.y*.18f;var ps=sp.AddComponent<ParticleSystem>();var main=ps.main;main.playOnAwake=false;main.loop=true;main.startLifetime=new ParticleSystem.MinMaxCurve(.3f,.9f);main.startSpeed=new ParticleSystem.MinMaxCurve(.2f,.65f);main.startSize=new ParticleSystem.MinMaxCurve(.004f,.009f);main.maxParticles=32;main.simulationSpace=ParticleSystemSimulationSpace.World;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=18;shape.radius=size.x*.22f;shape.rotation=new Vector3(-90,0,0);var em=ps.emission;em.rateOverTime=0;var color=ps.colorOverLifetime;color.enabled=true;var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(1,.28f,.05f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});color.color=grad;
                var sparkShader=Shader.Find("MVD/Procedural Fire/Spark");if(sparkShader&&!ShaderUtil.ShaderHasError(sparkShader)){string sparkPath=Folder+"/Spark.mat";var sm=AssetDatabase.LoadAssetAtPath<Material>(sparkPath);if(!sm){sm=new Material(sparkShader);AssetDatabase.CreateAsset(sm,sparkPath);}sp.GetComponent<ParticleSystemRenderer>().sharedMaterial=sm;ctrl.Sparks=ps;}else{Object.DestroyImmediate(sp);Debug.LogError("Analytic spark shader unavailable");}
            }
            ctrl.Seed=Mathf.Abs(root.GetEntityId().GetHashCode()%10000)+1;
            AssetDatabase.SaveAssets();Selection.activeGameObject=root;
            Debug.Log("Preview created at fuel origin. Enable URP depth texture, enter Play Mode; manually position and inspect. Not a production scene migration.",root);
        }
    }
}
