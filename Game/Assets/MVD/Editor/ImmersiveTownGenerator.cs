using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor.Build.Reporting;

namespace Group9.MVD.Editor
{
    public static class ImmersiveTownGenerator
    {
        public const string ScenePath=TownMVDGenerator.Root + "Scenes/Town_Immersive.unity";
        public const string Art=TownMVDGenerator.Root + "Immersion/";
        static Transform root;
        static ImmersiveExperience experience;
        static RainyMaterialLibrary m;
        static Material paper,ink,cover,skin,coat,cloth,brass;

        [MenuItem("Tools/Group 9/Immersion/Generate Playable Experience")]
        public static void Generate()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("请停止运行后生成。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            StationMasterAssets.Build();
            foreach(string dir in new[]{"Meshes","Materials","Data","Textures"})Directory.CreateDirectory(Art+dir);
            AssetDatabase.Refresh();
            if(!File.Exists(ScenePath)&&!AssetDatabase.CopyAsset(RainyTownGenerator.ScenePath,ScenePath))throw new IOException("无法复制现有雨街场景。");
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var game=UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            var old=GameObject.Find("ImmersionGenerated");if(old!=null)UnityEngine.Object.DestroyImmediate(old);
            foreach(var component in game.GetComponents<Component>())
                if(component is ImmersiveExperience||component is ItemInspection||component is ImmersiveVision||component is ImmersiveHUD||component is SpatialSoundscape)UnityEngine.Object.DestroyImmediate(component);
            root=new GameObject("ImmersionGenerated").transform;
            m=RainyMaterialLibrary.LoadExisting();
            paper=Material("ArchivePaper",new Color(.75f,.70f,.53f),m.Paper);
            ink=Material("Ink",new Color(.07f,.10f,.11f));cover=Material("BookCloth",new Color(.24f,.33f,.29f),m.Wood);
            skin=Material("Skin",new Color(.58f,.44f,.34f));coat=Material("StationCoat",new Color(.19f,.25f,.24f));cloth=Material("ArchiveCoat",new Color(.31f,.28f,.25f));brass=Material("WornBrass",new Color(.38f,.29f,.15f),m.Metal);
            experience=game.gameObject.AddComponent<ImmersiveExperience>();experience.Game=game;game.Experience=experience;
            experience.Interactor=game.Player.GetComponent<PlayerInteractor>();experience.Interactor.Range=2.5f;
            game.Player.Speed=2.6f;game.Player.SmoothMovement=true;game.Player.SprintSpeed=4.2f;
            var body=game.Player.GetComponent<CharacterController>();body.stepOffset=.25f;body.slopeLimit=45;body.skinWidth=.035f;
            game.GetComponent<MVDHUD>().enabled=false;
            var sound=game.gameObject.AddComponent<SpatialSoundscape>();sound.Game=game;ImmersiveAudioAssets.Configure(sound);experience.Sound=sound;
            var weather=UnityEngine.Object.FindAnyObjectByType<RainyWeather>();weather.ExternalAudio=true;
            foreach(var oldSound in UnityEngine.Object.FindObjectsByType<MemoryAmbience>())oldSound.enabled=false;
            var recorder=UnityEngine.Object.FindAnyObjectByType<RainyPerformanceRecorder>();if(recorder!=null)UnityEngine.Object.DestroyImmediate(recorder);
            var hud=game.gameObject.AddComponent<ImmersiveHUD>();hud.Experience=experience;
            experience.Inspection=game.gameObject.AddComponent<ItemInspection>();experience.Inspection.Experience=experience;
            experience.Records=Evidence();
            BuildBookshop();
            var archiveOld=game.Door;archiveOld.SetActive(false);
            experience.ArchiveDoor=Door("ArchiveSwingDoor",new Vector3(64,0,-1.3f),-90,2.6f,2.6f,100,SceneAction.ArchiveDoor);
            ArchiveInterior();
            StreetNotice();
            NPC("npc_station_master",new Vector3(-64,0,8),false,180);
            NPC("npc_archivist",new Vector3(58,0,-7),true,0);
            Shelter("TimetableShelter",new Vector3(-64,0,8),false);
            Shelter("ArchiveReception",new Vector3(58,0,-7),true);
            Vision(game);
            game.Player.View.transform.localPosition=new Vector3(0,1.65f,0);
            EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}.Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
            Debug.Log("IMMERSIVE_TOWN_GENERATED: independent scene, interactions, NPCs, three vision profiles, soundscape and save/UI bindings");
        }
        static Material Material(string id,Color colour,Material template=null)
        {
            string path=Art+"Materials/"+id+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat==null){mat=template==null?new Material(Shader.Find("Universal Render Pipeline/Lit")):new Material(template);AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",colour);mat.SetFloat("_Smoothness",.25f);EditorUtility.SetDirty(mat);return mat;
        }
        static GameObject Box(string name,Transform parent,Vector3 position,Vector3 size,Material mat,bool collision=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=collision?9:2;
            go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;
            if(!collision)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
        static Transform Group(string id,Vector3 position,float yaw=0,Transform parent=null)
        {
            var go=new GameObject(id).transform;go.SetParent(parent??root,false);go.localPosition=position;go.localRotation=Quaternion.Euler(0,yaw,0);return go;
        }
        static void Text(Transform parent,Vector3 pos,string text,float size,Color colour)
        {
            var go=new GameObject("PrintedDetail");go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.layer=2;
            var label=go.AddComponent<TextMesh>();label.font=MVDHUD.GetFont();label.fontSize=48;label.characterSize=size*.1f;label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;label.text=text;label.color=colour;
            go.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Materials/WorldText.mat");go.AddComponent<RuntimeSign>();
        }
        static EvidenceRecord Record(string id,string title,string source,string place,string body,bool contradiction=false)
        {
            string path=Art+"Data/"+id+".asset";var data=AssetDatabase.LoadAssetAtPath<EvidenceRecord>(path);
            if(data==null){data=ScriptableObject.CreateInstance<EvidenceRecord>();AssetDatabase.CreateAsset(data,path);}
            data.Id=id;data.Title=title;data.Source=source;data.Place=place;data.Body=body;data.Contradiction=contradiction;EditorUtility.SetDirty(data);return data;
        }
        static EvidenceRecord[] Evidence()=>new[]{
            Record("town_book","折页的步行手册","书店 · 实物","书店","旧地图里，桥通向观测所的联络台。页边留着铅笔字：‘07，等最后一盏灯。’\n\n纸页边缘被翻得发软，书签却很新。"),
            Record("old_photo","桥上的旧照片","书店 · 照片背面","书店","桥还完整，栏杆边有一盏灯。背面只有一句话：‘那晚也下雨。’日期被水晕开了。"),
            Record("notice","雨季告示","街道 · 公告栏","旧车站","东侧旧通道停止通行。需要查阅旧路线的人，请向站长询问。告示下压着一张被反复对折的时刻表。"),
            Record("broadcast","联络线试音","旧收音机 · 录音","书店","‘观测所联络线试音。末班车通过后，请等候桥上的最后一盏灯熄灭。不要提前摘下听筒。’"),
            Record("past_mark","漆下的编号","管理员的视觉 · 旧墙印记","雨中的广场","07 / 联络台。新的门牌下面，旧编号仍能辨认。通道曾经连接镇内电话与观测所。"),
            Record("station_mark","留给晚归者的灯","站长的视觉 · 旧店檐下","书店","一块磨损的牌子上写着：末班车以后，仍为晚归的人留灯。不是所有记忆都只剩下事故。"),
            Record("clue_a","末班车后的钟声","老站长的视觉 · 桥上站牌","旧桥","旧站台编号07。站长的记录：末班车后鸣钟一次。"),
            Record("clue_b","停用的设备","管理员的视觉 · 东岸壁龛","档案馆","维护登记写着钟楼设备停用，但既有钟体的档案缺失。",true),
            Record("archive_final","未曾安装的钟","档案馆 · 封存抽屉","档案馆","设备清单：钟体未曾安装。\n\n两份记录都提到钟声，却没有一口已经安装的钟。夹页上另有一条通往观测所的电话线编号。\n\n那晚，听筒的另一端是谁？",true)};
        static SceneInteraction Interact(GameObject go,SceneAction action,string caption,string record=null,Transform model=null)
        {
            var item=go.AddComponent<SceneInteraction>();item.Experience=experience;item.Action=action;item.Caption=caption;
            item.Evidence=record==null?null:experience.FindRecord(record);item.InspectionModel=model;return item;
        }
        static SwingDoor Door(string id,Vector3 position,float yaw,float width,float height,float angle,SceneAction action)
        {
            var hinge=Group(id,position,yaw);var leaf=Box(id+"_Leaf",hinge,new Vector3(width/2,height/2,0),new Vector3(width,height,.12f),m.Wood,true);
            // 门扇的局部几何与铰点分离，旋转时碰撞体跟随实际门叶。
            var swing=hinge.gameObject.AddComponent<SwingDoor>();swing.Experience=experience;swing.Leaf=leaf.transform;swing.LeafCollider=leaf.GetComponent<BoxCollider>();swing.OpenAngle=angle;
            Box("Handle",hinge,new Vector3(width-.13f,1.05f,-.10f),new Vector3(.035f,.18f,.045f),brass);
            Interact(leaf,action,"推门");return swing;
        }
        static void BuildBookshop()
        {
            var current=GameObject.Find("StreetHouse_Bookshop");if(current!=null)UnityEngine.Object.DestroyImmediate(current);
            new RainyArchitecture(m,9016,Art+"Meshes/",true,Art+"Materials/").Build(new RainyBuildingData{id="Bookshop",x=-49,z=14,width=7.5f,depth=14,height=9.8f,style="bookshop",roof="mansard"},root);
            experience.BookDoor=Door("BookshopSwingDoor",new Vector3(-52.25f,0,6.91f),0,1.2f,2.7f,-100,SceneAction.BookDoor);
            Box("BookshelfCollision",root,new Vector3(-49,1.5f,10.88f),new Vector3(7.3f,3,.45f),m.Wood,true).GetComponent<Renderer>().enabled=false;
            var book=Group("HistoryBook",new Vector3(-50.35f,1.25f,10.37f));
            var model=Group("BookModel",Vector3.zero,0,book);
            Box("Pages",model,Vector3.zero,new Vector3(.36f,.49f,.064f),paper);
            foreach(float side in new[]{-1f,1f})Box("ClothCover",model,new Vector3(0,0,side*.038f),new Vector3(.40f,.53f,.014f),cover);
            Box("Spine",model,new Vector3(-.195f,0,0),new Vector3(.026f,.53f,.09f),cover);
            Text(model,new Vector3(0,.05f,-.049f),"雨季\n步行手册",.045f,new Color(.68f,.61f,.40f));
            var back=Group("BackImprint",new Vector3(0,0,.049f),180,model);Text(back,Vector3.zero,"07\n等最后一盏灯",.025f,new Color(.68f,.61f,.40f));
            var hit=book.gameObject.AddComponent<BoxCollider>();hit.size=new Vector3(.42f,.55f,.12f);book.gameObject.layer=9;
            Interact(book.gameObject,SceneAction.Inspect,"检查书籍","town_book",model);
            Photo();Radio();
            var life=new RainyModel("RecentlyUsedDesk",root,new Vector3(-46.5f,0,9.2f),0,Art+"Meshes/");
            life.Box(m.Wood,new Vector3(0,.75f,0),new Vector3(1.15f,.09f,.75f),true);
            foreach(float x in new[]{-.46f,.46f})foreach(float z in new[]{-.26f,.26f})life.Box(m.Wood,new Vector3(x,.36f,z),new Vector3(.07f,.72f,.07f),true);
            life.Part(paper).Box(new Vector3(-.2f,.81f,.1f),new Vector3(.22f,.018f,.3f));
            life.Box(m.Wood,new Vector3(.5f,.965f,1.05f),new Vector3(.85f,.05f,1.2f),true);
            life.Part(m.Metal).Beam(new Vector3(.6f,.74f,1.45f),new Vector3(.6f,.94f,.6f),.025f);
            life.Part(brass).Lathe(new[]{new Vector2(.055f,.80f),new Vector2(.07f,.93f)},new Vector3(.25f,0,-.1f));life.Finish();
        }
        static void Photo()
        {
            string path=Art+"Textures/OldBridgePhoto.png";
            if(!File.Exists(path))File.Copy("Documentation/RainyTown/evidence/After/05_View_A.png",path);
            AssetDatabase.ImportAsset(path);var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
            var mat=Material("PhotoImage",new Color(.86f,.78f,.62f));mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));EditorUtility.SetDirty(mat);
            var photo=Group("OldPhotograph",new Vector3(-48.75f,1.25f,10.35f));var model=Group("PhotoModel",Vector3.zero,0,photo);
            Box("Card",model,Vector3.zero,new Vector3(.52f,.34f,.018f),paper);
            Box("SilverPrint",model,new Vector3(0,.015f,-.012f),new Vector3(.47f,.265f,.006f),mat);
            var back=Group("HandwrittenBack",new Vector3(0,0,.013f),180,model);Text(back,Vector3.zero,"那晚也下雨\n日期已被晕开",.022f,new Color(.15f,.18f,.18f));
            var hit=photo.gameObject.AddComponent<BoxCollider>();hit.size=new Vector3(.54f,.36f,.05f);photo.gameObject.layer=9;
            Interact(photo.gameObject,SceneAction.Inspect,"查看照片","old_photo",model);
        }
        static void Radio()
        {
            var go=Group("OldRadio",new Vector3(-46,1.2f,9.8f));
            Box("WoodCase",go,Vector3.zero,new Vector3(.65f,.42f,.25f),m.Wood);
            Box("Speaker",go,new Vector3(-.12f,0,-.135f),new Vector3(.29f,.27f,.015f),cloth);
            for(int i=0;i<8;i++)Box("Grille",go,new Vector3(-.25f+i*.037f,0,-.15f),new Vector3(.01f,.24f,.012f),brass);
            Box("Dial",go,new Vector3(.18f,.07f,-.14f),new Vector3(.14f,.08f,.02f),paper);
            Box("Knob",go,new Vector3(.18f,-.09f,-.16f),new Vector3(.055f,.055f,.03f),ink);
            go.gameObject.layer=9;go.gameObject.AddComponent<BoxCollider>().size=new Vector3(.65f,.42f,.28f);
            Interact(go.gameObject,SceneAction.Radio,"开关收音机","broadcast");
        }
        static void StreetNotice()
        {
            var board=Group("RainNotice",new Vector3(-60,1.45f,3.8f));
            Box("NoticeFrame",board,Vector3.zero,new Vector3(.72f,.94f,.1f),m.Wood);
            Box("RainPaper",board,new Vector3(0,0,-.06f),new Vector3(.60f,.80f,.018f),paper);
            Text(board,new Vector3(0,.1f,-.073f),"雨季告示\n东侧旧通道\n停止通行",.045f,new Color(.14f,.18f,.18f));
            board.gameObject.layer=9;board.gameObject.AddComponent<BoxCollider>().size=new Vector3(.74f,.96f,.15f);
            Interact(board.gameObject,SceneAction.Read,"阅读告示","notice");
        }
        static void ArchiveInterior()
        {
            var cabinet=Group("ArchiveCabinet",new Vector3(76,0,0));
            Box("CabinetBody",cabinet,new Vector3(0,.55f,0),new Vector3(.9f,1.1f,1.8f),m.Wood,true);
            var drawer=Group("ArchiveDrawer",new Vector3(-.49f,.7f,0),0,cabinet);experience.Drawer=drawer;
            var front=Box("DrawerFront",drawer,Vector3.zero,new Vector3(.09f,.42f,1.65f),m.Wood,true);
            Box("DrawerHandle",drawer,new Vector3(-.09f,0,0),new Vector3(.035f,.05f,.28f),brass);
            var folder=Group("EquipmentRecordModel",new Vector3(-.11f,.43f,0),90,drawer);
            Box("Folder",folder,Vector3.zero,new Vector3(.46f,.33f,.025f),paper);
            Text(folder,new Vector3(0,0,-.015f),"设备清单\n钟体：未曾安装\n07 / 联络线",.030f,new Color(.10f,.13f,.14f));
            Interact(front,SceneAction.Drawer,"检查档案抽屉","archive_final",folder);
            RainyArchitecture.Light(root,new Vector3(74,2.7f,-.5f),new Color(1,.78f,.5f),2.8f,7,"ArchiveReadingLamp");
            var room=new RainyModel("ArchiveReadingFurniture",root,Vector3.zero,0,Art+"Meshes/");
            room.Box(m.Wood,new Vector3(82,.78f,7),new Vector3(3,.12f,1.3f),true);
            foreach(float x in new[]{80.8f,83.2f})foreach(float z in new[]{6.5f,7.5f})room.Box(m.Wood,new Vector3(x,.38f,z),new Vector3(.12f,.76f,.12f),true);
            for(int i=0;i<9;i++)room.Box(paper,new Vector3(82,.87f+i*.025f,7),new Vector3(.35f,.018f,.45f));
            room.Finish();
        }
        static void Vision(PrototypeGameManager game)
        {
            var vision=game.gameObject.AddComponent<ImmersiveVision>();experience.Vision=vision;vision.Experience=experience;game.Perspectives.Immersion=vision;
            vision.RevealShader=Shader.Find("Group9/Immersion/MemoryReveal");
            vision.Profiles=new[]{Profile(PerspectiveId.Reality,"自己","潮湿的现在",.012f,new Color(.43f,.49f,.52f),new Color(.78f,.85f,.94f)),Profile(PerspectiveId.StationMaster,"许伯","留给晚归者的灯",.0062f,new Color(.48f,.51f,.50f),new Color(1,.88f,.72f)),Profile(PerspectiveId.Archivist,"林女士","漆下尚未归档的编号",.0082f,new Color(.42f,.49f,.50f),new Color(.77f,.9f,.87f))};
            var station=Mark("StationMemoryMark",new Vector3(-42,2,6.77f),0,"07\n末班车后留灯","station_mark");
            var archive=Mark("ArchiveMemoryMark",new Vector3(55,1.9f,-6.2f),-90,"07\n联络台 / 旧线","past_mark");
            vision.Bindings=new[]{new VisionBinding{Target=station,VisibleIn=PerspectiveId.StationMaster},new VisionBinding{Target=archive,VisibleIn=PerspectiveId.Archivist}};
            foreach(var binding in vision.Bindings)binding.Target.SetActive(false);
            RenderSettings.fogDensity=.012f;
        }
        static VisionProfile Profile(PerspectiveId id,string person,string description,float density,Color fog,Color sun)
        {
            string path=Art+"Data/Vision_"+id+".asset";var profile=AssetDatabase.LoadAssetAtPath<VisionProfile>(path);
            if(profile==null){profile=ScriptableObject.CreateInstance<VisionProfile>();AssetDatabase.CreateAsset(profile,path);}
            profile.Id=id;profile.Person=person;profile.Description=description;profile.FogDensity=density;profile.FogColor=fog;profile.SunColor=sun;EditorUtility.SetDirty(profile);return profile;
        }
        static GameObject Mark(string id,Vector3 p,float yaw,string words,string record)
        {
            var mark=Group(id,p,yaw);Box("EnamelPlate",mark,Vector3.zero,new Vector3(.75f,.48f,.025f),paper);
            Text(mark,new Vector3(0,0,-.02f),words,.045f,new Color(.16f,.21f,.22f));
            mark.gameObject.layer=9;mark.gameObject.AddComponent<BoxCollider>().size=new Vector3(.78f,.52f,.06f);
            Interact(mark.gameObject,SceneAction.MemoryMark,"查看旧印记",record);return mark.gameObject;
        }
        static Transform Rounded(string name,Transform parent,Vector3 p,Vector3 size,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=size;go.layer=2;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=mat;return go.transform;
        }
        static void NPC(string id,Vector3 feet,bool administrator,float yaw)
        {
            if(!administrator)
            {
                var identity=GameObject.Find(id);
                var timetable=Group("StationTimetableProp",Vector3.zero);
                Box("Clipboard",timetable,Vector3.zero,new Vector3(.32f,.23f,.025f),m.Wood);
                Box("TimetablePage",timetable,new Vector3(0,0,-.018f),new Vector3(.29f,.20f,.008f),paper);
                Text(timetable,new Vector3(0,0,-.025f),"07 / 末班\n22:40",.024f,new Color(.13f,.17f,.18f));
                StationMasterAssets.Place(identity,experience.Game,timetable,feet,yaw);
                return;
            }
            var npc=GameObject.Find(id);npc.transform.position=feet+Vector3.up*.85f;npc.GetComponent<MeshRenderer>().enabled=false;
            var figure=Group(administrator?"ArchivistPresence":"StationMasterPresence",feet,yaw);
            var garment=administrator?cloth:coat;
            foreach(float x in new[]{-.105f,.105f})
            {
                Rounded("Trouser",figure,new Vector3(x,.42f,0),new Vector3(.17f,.72f,.19f),ink);
                Rounded("Shoe",figure,new Vector3(x,.10f,.07f),new Vector3(.19f,.16f,.34f),ink);
            }
            Rounded("CoatBody",figure,new Vector3(0,1.08f,0),new Vector3(.53f,.75f,.35f),garment);
            Box("Shirt",figure,new Vector3(0,1.32f,.17f),new Vector3(.15f,.20f,.025f),paper);
            var head=Group("Head",new Vector3(0,1.59f,0),0,figure);
            Rounded("Face",head,Vector3.zero,new Vector3(.23f,.29f,.24f),skin);
            Rounded("Nose",head,new Vector3(0,-.015f,.118f),new Vector3(.03f,.055f,.045f),skin);
            foreach(float x in new[]{-.047f,.047f})
            {
                Rounded("Eye",head,new Vector3(x,.026f,.110f),new Vector3(.018f,.014f,.009f),ink);
                Box("Brow",head,new Vector3(x,.048f,.109f),new Vector3(.042f,.006f,.008f),ink);
                Rounded("Ear",head,new Vector3(Mathf.Sign(x)*.115f,-.008f,0),new Vector3(.035f,.075f,.045f),skin);
            }
            Box("Mouth",head,new Vector3(0,-.075f,.110f),new Vector3(.045f,.005f,.008f),cloth);
            Rounded("Hair",head,new Vector3(0,.115f,-.025f),new Vector3(.24f,.13f,.24f),ink);
            Rounded("HairBun",head,new Vector3(0,.03f,-.14f),new Vector3(.11f,.11f,.10f),ink);
            var left=Arm(figure,-1,garment,out var leftFore);var right=Arm(figure,1,garment,out var rightFore);
            var papers=Group("WorkPapers",new Vector3(0,1.10f,.42f),0,figure);
            Box("Clipboard",papers,Vector3.zero,new Vector3(.42f,.40f,.035f),m.Wood);
            Box("TimeSheet",papers,new Vector3(0,0,-.025f),new Vector3(.38f,.35f,.01f),paper);
            var presence=figure.gameObject.AddComponent<NPCPresence>();presence.Game=experience.Game;presence.Head=head;presence.LeftArm=left;presence.RightArm=right;
            presence.LeftForearm=leftFore;presence.RightForearm=rightFore;presence.WorkPaper=papers;presence.Archivist=administrator;presence.PersonId=administrator?"archivist":"station_master";
        }
        static Transform Arm(Transform figure,float side,Material garment,out Transform forearm)
        {
            var shoulder=Group(side<0?"LeftArm":"RightArm",new Vector3(side*.22f,1.38f,0),0,figure);
            Rounded("Sleeve",shoulder,new Vector3(0,-.16f,0),new Vector3(.17f,.39f,.18f),garment);
            forearm=Group("Forearm",new Vector3(0,-.32f,0),0,shoulder);
            Rounded("Cuff",forearm,new Vector3(0,-.13f,0),new Vector3(.15f,.32f,.16f),garment);
            Rounded("Hand",forearm,new Vector3(0,-.30f,0),new Vector3(.11f,.16f,.09f),skin);return shoulder;
        }
        static void Shelter(string id,Vector3 p,bool desk)
        {
            var model=new RainyModel(id,root,p,0,Art+"Meshes/");
            model.Box(m.Roof,new Vector3(0,2.65f,0),new Vector3(3.5f,.12f,3.5f),true);
            foreach(float x in new[]{-1.6f,1.6f})model.Box(m.Metal,new Vector3(x,1.3f,1.4f),new Vector3(.08f,2.6f,.08f),true);
            if(desk)
            {
                model.Box(m.Wood,new Vector3(0,.78f,.65f),new Vector3(2,.12f,.8f),true);
                foreach(float x in new[]{-.8f,.8f})model.Box(m.Metal,new Vector3(x,.38f,.65f),new Vector3(.09f,.76f,.5f),true);
                for(int i=0;i<7;i++)model.Box(paper,new Vector3(.5f,.87f+i*.024f,.65f),new Vector3(.32f,.02f,.42f));
            }
            model.Finish();
        }
        public static void BuildWindows()
        {
            Generate();Directory.CreateDirectory("Builds/Immersive");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath,TownMVDGenerator.WorldScene},locationPathName="Builds/Immersive/BorrowedVision.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("沉浸版构建失败："+report.summary.result);
            Directory.CreateDirectory("Documentation/Immersion");File.WriteAllText("Documentation/Immersion/BuildSummary.txt","Result="+report.summary.result+"\nErrors="+report.summary.totalErrors+"\nWarnings="+report.summary.totalWarnings+"\nBytes="+report.summary.totalSize+"\nUnity="+Application.unityVersion);
        }
    }
}
