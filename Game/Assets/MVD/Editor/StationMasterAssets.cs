using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static class StationMasterAssets
    {
        public const string Root=TownMVDGenerator.Root + "Characters/StationMaster/";
        public const string ModelPath=Root+"StationMaster.fbx";
        public const string PrefabPath=Root+"StationMaster.prefab";
        public const string ControllerPath=Root+"StationMaster.controller";
        static readonly string[] Actions={"Idle","LookAround","TalkGesture","Walk","CheckTimetable"};

        [MenuItem("Tools/Group 9/Characters/Import Station Master")]
        public static void Build()
        {
            if(!File.Exists(ModelPath))throw new FileNotFoundException("请先在 Blender 完成并导出真实人物模型。",ModelPath);
            Directory.CreateDirectory(Root+"Materials");AssetDatabase.Refresh();
            var importer=(ModelImporter)AssetImporter.GetAtPath(ModelPath);
            importer.animationType=ModelImporterAnimationType.Human;importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;importer.importBlendShapes=true;importer.optimizeGameObjects=false;
            importer.globalScale=1;importer.useFileUnits=true;importer.addCollider=false;importer.importCameras=false;importer.importLights=false;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();
            var takes=importer.defaultClipAnimations;
            foreach(var take in takes)
            {
                string action=Actions.FirstOrDefault(name=>take.name==name||take.name.EndsWith("|"+name)||take.name.EndsWith("_"+name));
                if(action==null)throw new InvalidDataException("FBX包含未定义的动作："+take.name);
                take.name=action;take.loopTime=action!="TalkGesture";take.loopPose=action!="TalkGesture";
                take.lockRootRotation=true;take.lockRootHeightY=true;take.lockRootPositionXZ=true;
            }
            if(takes.Length!=5||Actions.Any(name=>!takes.Any(t=>t.name==name)))throw new InvalidDataException("FBX必须包含五个有内容的真实动作。");
            importer.clipAnimations=takes;importer.SaveAndReimport();
            var avatar=AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().Single();
            if(!avatar.isValid||!avatar.isHuman)throw new InvalidDataException("自动导入的人体 Avatar 无效，需要修正真实骨架映射。");
            var clips=AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
            foreach(string name in Actions)
            {
                var clip=clips.Single(c=>c.name==name);
                if(clip.empty||clip.length<.5f||!clip.humanMotion)throw new InvalidDataException("动作缺少有效 Humanoid 曲线："+name);
            }
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if(controller==null)controller=AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine=controller.layers[0].stateMachine;
            foreach(var state in machine.states.ToArray())machine.RemoveState(state.state);
            foreach(string action in Actions)
            {
                var state=machine.AddState(action);state.motion=clips.Single(c=>c.name==action);state.writeDefaultValues=true;
                if(action=="Idle")machine.defaultState=state;
            }
            var layers=controller.layers;layers[0].iKPass=true;controller.layers=layers;EditorUtility.SetDirty(controller);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(model);instance.name="StationMaster";
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var animator=instance.GetComponent<Animator>();if(animator==null)animator=instance.AddComponent<Animator>();
                animator.avatar=avatar;animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var meshes=instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                if(meshes.Length<8)throw new InvalidDataException("人物必须具有完整的人体、服装及独立五官网格。");
                foreach(var renderer in meshes)
                {
                    Material material=CharacterMaterial(renderer.name);
                    renderer.sharedMaterials=Enumerable.Repeat(material,renderer.sharedMaterials.Length).ToArray();renderer.updateWhenOffscreen=true;
                    renderer.shadowCastingMode=ShadowCastingMode.On;
                }
                PrefabUtility.SaveAsPrefabAsset(instance,PrefabPath);
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            AssetDatabase.SaveAssets();
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(saved.GetComponent<Animator>().runtimeAnimatorController!=controller||saved.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r=>r.sharedMaterials.Any(m=>m==null||m.mainTexture==null)))
                throw new InvalidDataException("人物 Prefab 的控制器或纹理未完整保存。");
            Debug.Log("STATION_MASTER_HUMANOID_IMPORTED: valid avatar; five non-empty humanoid motions; skinned character prefab");
        }
        static Material CharacterMaterial(string name)
        {
            string id,texture;float rough;bool alpha=false;string normal=null;
            if(name.Contains("male_casualsuit")){id="Uniform";texture="StationMaster_uniform_male_casualsuit01_diffuse.png";rough=.8f;normal="male_casualsuit01_normal.png";}
            else if(name.Contains("shoes")){id="Shoes";texture="shoes03_diffuse.png";rough=.65f;}
            else if(name.Contains("eyebrow")){id="Eyebrows";texture="StationMaster_hair_eyebrow001.png";rough=.9f;alpha=true;}
            else if(name.Contains("eyelash")){id="Eyelashes";texture="eyelashes01.png";rough=.9f;alpha=true;}
            else if(name.Contains("short01")){id="GreyHair";texture="StationMaster_hair_short01_diffuse.png";rough=.85f;alpha=true;}
            else if(name.Contains("high-poly")){id="Eyes";texture="brown_eye.png";rough=.3f;}
            else if(name.Contains("teeth")){id="Teeth";texture="teeth.png";rough=.4f;}
            else if(name.Contains("tongue")){id="Tongue";texture="tongue01_diffuse.png";rough=.5f;}
            else if(name.Contains("Body")){id="Skin";texture="old_lightskinned_male_diffuse2.png";rough=.6f;}
            else throw new InvalidDataException("未识别的人物网格："+name);
            var map=Texture(texture,false);string path=Root+"Materials/"+id+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",Color.white);material.SetTexture("_BaseMap",map);material.SetFloat("_Smoothness",1-rough);material.SetFloat("_Metallic",0);
            if(normal!=null){material.SetTexture("_BumpMap",Texture(normal,true));material.SetFloat("_BumpScale",.6f);material.EnableKeyword("_NORMALMAP");}
            if(alpha){material.SetFloat("_AlphaClip",1);material.SetFloat("_Cutoff",.38f);material.SetFloat("_Cull",0);material.EnableKeyword("_ALPHATEST_ON");material.renderQueue=(int)RenderQueue.AlphaTest;}
            EditorUtility.SetDirty(material);return material;
        }
        static Texture2D Texture(string name,bool normal)
        {
            string path=Root+"Textures/"+name;
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer==null)throw new FileNotFoundException("人物贴图缺失，不能使用纯色替代。",path);
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;importer.sRGBTexture=!normal;importer.maxTextureSize=2048;
            importer.alphaIsTransparency=!normal;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        public static HumanoidNpcBehaviour Place(GameObject identity,PrototypeGameManager game,Transform props,Vector3 feet,float yaw)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab==null)throw new FileNotFoundException("人物 prefab 尚未通过完整导入验证。",PrefabPath);
            identity.transform.position=feet;identity.transform.localScale=Vector3.one;
            var oldRenderer=identity.GetComponent<MeshRenderer>();if(oldRenderer!=null)UnityEngine.Object.DestroyImmediate(oldRenderer);
            var oldMesh=identity.GetComponent<MeshFilter>();if(oldMesh!=null)UnityEngine.Object.DestroyImmediate(oldMesh);
            var collider=identity.GetComponent<CapsuleCollider>();collider.center=Vector3.up*.87f;collider.radius=.29f;collider.height=1.74f;
            foreach(var old in identity.GetComponentsInChildren<HumanoidNpcBehaviour>(true))UnityEngine.Object.DestroyImmediate(old.gameObject);
            var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab,identity.transform);model.transform.localPosition=Vector3.zero;model.transform.localRotation=Quaternion.Euler(0,yaw,0);
            var animator=model.GetComponent<Animator>();var behaviour=model.AddComponent<HumanoidNpcBehaviour>();behaviour.Game=game;behaviour.Root=identity.transform;behaviour.Animator=animator;behaviour.Timetable=props;
            return behaviour;
        }
    }
}
