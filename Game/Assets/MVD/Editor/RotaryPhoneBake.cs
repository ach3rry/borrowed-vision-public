using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class RotaryPhoneBake
    {
        public static void RebuildCommunications()
        {
            Run();
            PuzzleContentBake.RefreshToolboxDocument();
            using(var scope=new PrefabUtility.EditPrefabContentsScope("Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab"))
                CommunicationsFinish.Lighting(scope.prefabContentsRoot.transform);
            RefreshLayoutB();
            Debug.Log("COMMS_SAVED");
        }
        const string Folder = "Assets/Art/Props/RotaryPhone/";
        const string Sound = "Assets/MVD/Audio/Immersive/";
        const string Foley = TownMVDGenerator.Root + "Audio/AlphaFoley/";
        const string Env = "Assets/Art/Environment/EnvKit/Materials/";
        const string Mixer = Sound + "TownSoundscape.mixer";
        public const string ScenePath = "Assets/MVD/Scenes/Examples/RotaryPhoneWorkshop.unity";

        [MenuItem("Tools/Group 9/Assets/Build Rotary Phone Workshop")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = BuildPrefab();
            BuildWorkshop(prefab);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("电话样板场景未能保存。");
            AssetDatabase.SaveAssets();
            Debug.Log("[RotaryPhone] Prefab and workshop saved.");
        }

        [MenuItem("Tools/Group 9/Assets/Refresh Rotary Phone in LayoutB")]
        public static void RefreshLayoutB()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            if (!flow || !flow.Phone || flow.PhoneClues.Length != 4 || flow.PhoneClues.Any(clue => !clue))
                throw new InvalidOperationException("LayoutB 缺少已接线的电话或四个线索 Prefab。");
            P1AlphaMainline.PlaceExchangeClues(flow.Phone.transform.parent, flow.Phone, flow.PhoneClues);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB 电话接线。");
            Debug.Log("[RotaryPhone] LayoutB exchange refreshed.");
        }

        internal static GameObject BuildPrefab()
        {
            CommunicationsFinish.BuildSurfaces();
            const string height = Folder + "Bakelite_Wear.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(height);
            if (importer.textureType != TextureImporterType.NormalMap || !importer.convertToNormalmap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.convertToNormalmap = true;
                importer.heightmapScale = .10f;
                importer.SaveAndReimport();
            }
            // 视觉模型：CC BY 的 Western Electric 302（audriusm），经 Tools/Blender/external_rotary_phone.py
            // 拆成机身 / 指孔轮 / 数字盘 / 听筒 / 挡杆，并测出十个孔心与挡杆方位；线绳用下方的样条网格。
            const string external = Folder + "External/";
            var bakelite = MaterialAt("Bakelite", "#211D1A", .44f, normal: Require<Texture2D>(height));
            var rubber = MaterialAt("Rubber", "#2A2A2C", .28f);
            var nickel = MaterialAt("NickelTrim", "#B3AFA0", .62f, 1f);
            var dialPlate = MaterialAt("DialPlate", "#D8D2C6", .32f);
            dialPlate.SetTexture("_BaseMap", Require<Texture2D>(external + "Phone_DialPlate.png"));
            var finish = new Dictionary<string, Material>
            {
                ["GEO-Body"] = bakelite, ["GEO-Handset"] = bakelite, ["GEO-FingerWheel"] = bakelite,
                ["GEO-Feet"] = rubber, ["StopContact"] = nickel, ["GEO-NumberPlate"] = dialPlate
            };
            var root = new GameObject("Workshop Rotary Phone");
            var model = Object.Instantiate(Require<GameObject>(external + "RotaryPhoneExternal.fbx"), root.transform);
            model.name = "Bakelite case and mechanism";
            foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
            {
                var target = mesh.GetComponent<MeshRenderer>();
                target.sharedMaterials = Enumerable.Repeat(finish[mesh.name], target.sharedMaterials.Length).ToArray();
            }

            var center = Find(model, "DialCenter");
            var normal = (Find(model, "DialNormal").position - center.position).normalized;
            var front = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            float holeRadius = Vector3.Distance(center.position, Find(model, "FingerHole_1").position);
            if (Vector3.Dot(normal, Vector3.up) < .6f || Vector3.Dot(front, Vector3.forward) < .3f ||
                Mathf.Abs(holeRadius - .031f) > .006f || Mathf.Abs(center.position.y) < .04f)
                throw new InvalidOperationException($"外部电话导入轴或米制尺寸异常：法线 {normal}，孔心距 {holeRadius:F4}。");
            var wheel = Anchor(root.transform, "Dial spindle", center.position);
            wheel.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, normal), normal);
            Find(model, "GEO-FingerWheel").SetParent(wheel, true);
            // 原模型盘心是一圈开口的压环：一片印刷圆卡盖在环口上，随指孔轮转动，字头朝远离使用者的一侧。
            var mouth = Find(model, "DialBossMouth");
            var card = new GameObject("Printed centre card", typeof(MeshFilter), typeof(MeshRenderer));
            var cardStock = Nazar();
            string cardPath = external + "Phone_DialCard.asset";
            var rebuiltCard = CentreCard(Vector3.Distance(mouth.position, Find(model, "DialBossOuter").position) + .0004f);
            var cardMesh = AssetDatabase.LoadAssetAtPath<Mesh>(cardPath);
            if (cardMesh)
            {
                EditorUtility.CopySerialized(rebuiltCard, cardMesh);
                EditorUtility.SetDirty(cardMesh);
                Object.DestroyImmediate(rebuiltCard);
            }
            else
            {
                cardMesh = rebuiltCard;
                AssetDatabase.CreateAsset(cardMesh, cardPath);
            }
            card.GetComponent<MeshFilter>().sharedMesh = cardMesh;
            card.GetComponent<MeshRenderer>().sharedMaterial = cardStock;
            card.transform.SetPositionAndRotation(mouth.position + normal * .0004f,
                Quaternion.LookRotation(normal, Vector3.ProjectOnPlane(-front, normal)));
            card.transform.SetParent(wheel, true);
            // 号码盘贴近指孔轮：原模型两者相隔约 4.5 mm，斜着看时孔里只露出字母、数字被孔沿挡住。
            var plate = Find(model, "GEO-NumberPlate");
            var wheelFilter = wheel.GetComponentInChildren<MeshFilter>();
            var plateFilter = plate.GetComponent<MeshFilter>();
            float wheelUnder = wheelFilter.sharedMesh.vertices.Min(v => Vector3.Dot(wheelFilter.transform.TransformPoint(v), normal));
            float plateTop = plateFilter.sharedMesh.vertices.Max(v => Vector3.Dot(plateFilter.transform.TransformPoint(v), normal));
            plate.position += normal * (wheelUnder - .0015f - plateTop);
            Vector3 side = Vector3.Cross(Vector3.up, front);
            // 机位：距盘心 0.32 m，偏离盘面法线 28°，水平偏航 14°，都在任务书 8.1 的区间内，可在 Inspector 微调。
            // 任务书的 0.5–0.8 m 是按旧的大号模型给的起调值，同一条要求「与实际模型尺寸共同确定，缩短距离而不是改 FOV」：
            // 实机尺寸的拨盘只有 Ø7 cm，0.5 m 处数字在 1080p 里只有六七个像素高。
            // 三个系数沿法线、正前方、侧面取，法线和正前方夹角约 40°，所以它们不能直接当距离的分量看。
            var view = Anchor(root.transform, "Seated inspection view",
                center.position + normal * .239f + front * .116f + side * .026f);
            view.LookAt(center.position + side * .016f - Vector3.up * .004f);
            var bounds = model.GetComponentsInChildren<Renderer>().Select(mesh => mesh.bounds)
                .Aggregate((whole, part) => { whole.Encapsulate(part); return whole; });
            var collision = root.AddComponent<BoxCollider>();
            collision.size = bounds.size;
            collision.center = bounds.center - root.transform.position;
            var audio = root.AddComponent<AudioSource>();
            var receiver = Anchor(root.transform, "Receiver audio", center.position).gameObject.AddComponent<AudioSource>();
            receiver.playOnAwake = false;
            receiver.outputAudioMixerGroup = InteractionGroup();
            audio.playOnAwake = false;
            audio.spatialBlend = .85f;
            audio.minDistance = .33f;
            audio.maxDistance = 2.6f;
            audio.outputAudioMixerGroup = InteractionGroup();
            var phone = root.AddComponent<RotaryPhone>();
            phone.Wheel = wheel;
            phone.Holes = Enumerable.Range(0, 10).Select(i => Find(model, $"FingerHole_{i}")).ToArray();
            phone.FingerStop = Find(model, "StopContact");
            phone.FingerStopContact = Anchor(root.transform, "Finger stop contact",
                StopContactPoint(wheel, phone.Holes, phone.FingerStop));
            CommunicationsFinish.Wheel(phone,plate);
            phone.CloseView = view;
            phone.ViewFov = 38f;
            phone.Speaker = audio;
            phone.Receiver = receiver;
            phone.Data = BuildData();
            phone.MechanicalTick = Clip("DialPulse");
            phone.Ratchet = Clip("DialRatchet");
            phone.StopClick = Clip("DialStop");
            phone.HomeClick = Clip("DialHome");
            phone.Lift = Clip("ReceiverLift");
            phone.Seat = Clip("ReceiverSeat");
            phone.ReadyTone = Clip("LineReady");
            phone.BusyTone = Clip("LineBusy");
            phone.Ring = Clip("LineRing");
            var handset = root.AddComponent<RotaryHandset>();
            handset.Handset = Find(model, "GEO-Handset");
            handset.BasePort = Find(model, "BaseCordExit");
            handset.ReceiverPort = Find(model, "HandsetCordExit");
            // 导入的两个出线点都在模型根下，数值照抄了旧模型的局部偏移：听筒一拿起，出线点还留在叉簧上，
            // 线绳只连到空叉簧。按实机尺寸重定：进线在机身左侧壁，出线在听筒一端的端面下沿，并挂到听筒下面随它移动。
            Bounds shell = Find(model, "GEO-Body").GetComponent<Renderer>().bounds;
            Bounds grip = handset.Handset.GetComponent<Renderer>().bounds;
            handset.BasePort.position = new Vector3(shell.max.x - .004f, .030f, .020f);
            handset.ReceiverPort.position = new Vector3(grip.max.x + .0015f, grip.min.y + .010f, grip.center.z);
            handset.ReceiverPort.SetParent(handset.Handset, true);
            // 源文件带进来的一串空节点（Sketchfab_model / 哈希文件名 / RootNode），没有网格，只会在层级里添乱。
            Object.DestroyImmediate(Find(model, "Sketchfab_model").gameObject);
            handset.Cradle = Anchor(root.transform, "Handset cradle pose", handset.Handset.position);
            handset.Cradle.rotation = handset.Handset.rotation;
            float cordSide = Mathf.Sign(handset.BasePort.position.x);
            // 听筒沿桌面纵深平放。
            handset.DeskRest = Anchor(root.transform, "Handset desk rest", Vector3.zero);
            handset.DeskRest.rotation = Quaternion.AngleAxis(cordSide * 90, Vector3.up) * handset.Cradle.rotation;
            Quaternion seated = handset.Handset.rotation;
            handset.Handset.rotation = handset.DeskRest.rotation;
            float lowest = handset.Handset.GetComponent<Renderer>().bounds.min.y - handset.Handset.position.y;
            handset.Handset.rotation = seated;
            handset.DeskRest.position = new Vector3(cordSide * .133f, .001f - lowest, .006f);
            // 固定线路的出线点：机身背后，和听筒线绳分居两侧（样板场景从这里把线引到墙上接线盒）。
            Anchor(root.transform, "WallLineEnd", new Vector3(-cordSide * .05f, .022f, bounds.min.z + .005f));
            var cord = Anchor(root.transform, "Woven receiver cord", root.transform.position).gameObject;
            handset.Cord = cord.AddComponent<MeshFilter>();
            // 听筒线是织物包皮的：比脚垫的橡胶更哑、更暖。
            cord.AddComponent<MeshRenderer>().sharedMaterial = MaterialAt("Woven cord", "#241E1A", .16f);
            phone.Handset = handset;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "RotaryPhone.prefab");
            if (!prefab) throw new IOException("电话 Prefab 未能保存。");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static AudioMixerGroup InteractionGroup() => Require<AudioMixer>(Mixer).FindMatchingGroups("Interaction").Single();

        static AudioClip Clip(string name) => Require<AudioClip>(Folder + name + ".wav");

        static RotaryPhoneData BuildData()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../SourceAssets/Props/RotaryPhone/Exchange.json"));
            const string path = Folder + "Exchange.asset";
            var data = AssetDatabase.LoadAssetAtPath<RotaryPhoneData>(path);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<RotaryPhoneData>();
                AssetDatabase.CreateAsset(data, path);
            }
            JsonUtility.FromJsonOverwrite(File.ReadAllText(source), data);
            if (data.PuzzleId != AlphaPuzzleState.PhonePuzzleId || data.PuzzleId != "phone." + data.DialNumber())
                throw new InvalidDataException("电话目录与主线谜题标识不一致：" + source);
            EditorUtility.SetDirty(data);
            return data;
        }

        static void BuildWorkshop(GameObject prefab)
        {
            var room = new GameObject("Mechanic workshop").transform;
            var ambience = room.gameObject.AddComponent<AudioSource>();
            ambience.clip = Require<AudioClip>(Foley + "WorkshopAir.wav");
            ambience.outputAudioMixerGroup = Require<AudioMixer>(Sound + "TownSoundscape.mixer")
                .FindMatchingGroups("Environment").Single();
            ambience.loop = true;
            ambience.volume = .55f;
            ambience.playOnAwake = true;
            var pine = Require<Material>(Env + "Env_Wood_Warm.mat");
            var darkWood = Require<Material>(Env + "Env_Wood_Dark.mat");
            var plaster = WorkshopPlaster();
            var paper = MaterialAt("WorkshopPaper", "#CBB593", .28f);
            var bookCloth = MaterialAt("DirectoryCloth", "#50564D", .25f);
            var chestWood = Require<Material>("Assets/Art/Environment/EnvKit/Materials/Env_Wood_Warm.mat");
            var chestTrim = MaterialAt("ToolboxTrim", "#503321", .24f);
            var agedPaper = MaterialAt("DirectoryPageEdges", "#938164", .15f);
            Box(room, "Window wall left", new Vector3(.64f, 2.65f, .14f), new Vector3(-1.68f, 1.325f, .69f), plaster);
            Box(room, "Window wall right", new Vector3(2.57f, 2.65f, .14f), new Vector3(.715f, 1.325f, .69f), plaster);
            Box(room, "Window sill wall", new Vector3(.81f, 1.10f, .14f), new Vector3(-.965f, .55f, .69f), plaster);
            Box(room, "Window lintel wall", new Vector3(.81f, .56f, .14f), new Vector3(-.965f, 2.37f, .69f), plaster);
            foreach (float x in new[] { -1.94f, 1.94f })
                Box(room, "Workshop return wall", new Vector3(.14f, 2.65f, 4.48f), new Vector3(x, 1.325f, -1.62f), plaster);
            Box(room, "Workshop rear wall", new Vector3(4f, 2.65f, .14f), new Vector3(0, 1.325f, -3.82f), plaster);
            Box(room, "Workshop floor", new Vector3(4, .14f, 4.6f), new Vector3(0, -.075f, -1.53f),
                Require<Material>(Env + "Env_Wood_Floor.mat"));
            Box(room, "Wall dado", new Vector3(4, .88f, .042f), new Vector3(0, .44f, .60f), darkWood);
            Box(room, "Dado cap", new Vector3(4, .036f, .055f), new Vector3(0, .884f, .585f), pine);
            var deskAssembly = new GameObject("Communications desk").transform;
            deskAssembly.SetParent(room, false);
            var brass = Require<Material>(Folder + "OldBrass.mat");
            Furniture(deskAssembly, "Writing desk", -.43f, .205f, 1.35f, .62f, .775f, pine, darkWood, brass);
            Furniture(deskAssembly, "Repair bench", 1.04f, .250f, .90f, .51f, .83f, darkWood, pine, brass);
            DressRoom(deskAssembly, pine, darkWood, brass, paper);

            var handset = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room);
            handset.transform.position = new Vector3(-.02f, .775f, .009f);
            var phone = handset.GetComponent<RotaryPhone>();
            MountWallLine(deskAssembly, handset, new Vector3(.067f, 1.069f, .584f),
                .775f, brass, Require<Material>(Folder + "Rubber.mat"));
            var desk = Box(room, "Desk card", new Vector3(.22f, .006f, .15f), new Vector3(-.71f, .778f, .02f), paper);
            var wall = Box(room, "Wall timetable", new Vector3(.29f, .21f, .008f), new Vector3(.94f, 1.36f, .595f), paper);
            var palette = new Dictionary<string, Material>
            {
                ["ToolboxWood"] = chestWood, ["ToolboxTrim"] = chestTrim,
                ["WorkshopSteel"] = Require<Material>(Folder + "BlackSteel.mat"),
                ["OldBrass"] = Require<Material>(Folder + "OldBrass.mat"), ["WorkshopPaper"] = paper,
                ["DirectoryCloth"] = bookCloth, ["PageEdges"] = agedPaper
            };
            var tools = WorkshopProp("Toolbox", room, new Vector3(1.10f, .83f, .17f), "WorkshopToolbox", palette, "GEO-ToggleCatch");
            var book = WorkshopProp("Telephone directory", room, new Vector3(-.47f, .775f, -.011f), "WorkshopDirectory", palette);
            book.transform.rotation = Quaternion.Euler(0f, -9f, 0f);
            var toolboxLabel = Find(tools, "GEO-Paper label").GetComponent<Renderer>().bounds;
            var bookLabel = Find(book, "GEO-DirectoryCoverLabel").GetComponent<Renderer>().bounds;
            var wallFastener = Box(wall.transform, "Notice pin", new Vector3(.009f, .009f, .006f),
                wall.transform.position + new Vector3(0, .089f, -.008f), brass);
            wallFastener.GetComponent<Collider>().enabled = false;

            var aries = PrintChart(desk.transform, "AriesChart", desk.transform.position + Vector3.up * .0034f,
                new Vector2(.216f, .144f), Quaternion.Euler(90, 0, 0));
            var scorpio = PrintChart(wall.transform, "ScorpiusChart", wall.transform.position + Vector3.back * .0044f,
                new Vector2(.286f, .1907f), Quaternion.identity);
            var libra = PrintChart(tools.transform, "LibraChart",
                new Vector3(toolboxLabel.center.x, toolboxLabel.max.y + .0005f, toolboxLabel.center.z),
                new Vector2(.0765f, .051f), Quaternion.Euler(90, tools.transform.eulerAngles.y, 0));
            var cover = Find(book, "RegisterCoverSpine");
            var coverClosed = Anchor(cover.parent, "Register closed cover", cover.position);
            coverClosed.rotation = cover.rotation;
            var aquarius = PrintChart(cover, "AquariusChart",
                new Vector3(bookLabel.center.x, bookLabel.max.y + .0005f, bookLabel.center.z),
                new Vector2(.129f, .086f), Quaternion.Euler(90, -9, 0));
            var clues = new[]
            {
                Clue(desk, "AriesNote", "workshop.aries", "通信检修记录", aries, "桌面通信检修记录"),
                Clue(wall, "ScorpioNotice", "workshop.scorpio", "墙面观测档案", scorpio, "墙面观测档案"),
                Clue(tools, "LibraToolbox", "workshop.libra", "打开维修工具箱", libra, "工具箱内的检修标片",
                    hinge: Find(tools, "ChestLidHinge"), closed: Find(tools, "ChestClosed")),
                Clue(book, "AquariusDirectory", "workshop.directory", "电话簿", aquarius,
                    "镇中心 · 按目录中的符号顺序查找编号", true, cover, coverClosed)
            };

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.47f, .49f, .55f);
            RenderSettings.ambientEquatorColor = new Color(.32f, .30f, .27f);
            RenderSettings.ambientGroundColor = new Color(.19f, .16f, .14f);
            var key = BVBuilder.PointLight("Task lamp", new Vector3(-.91f, 1.17f, .25f), "#FFD4A7", 1.8f, 1.05f, true, room);
            key.shadows = LightShadows.None;
            var sun = new GameObject("Cool window light").AddComponent<Light>();
            sun.transform.SetParent(room, false);
            sun.transform.rotation = Quaternion.Euler(41, -36, 0);
            sun.type = LightType.Directional;
            sun.color = new Color(.74f, .83f, .96f);
            sun.intensity = .80f;
            sun.shadows = LightShadows.Soft;
            var probe = Anchor(room, "Communication desk reflections", new Vector3(-.22f, 1.27f, -.52f))
                .gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.size = new Vector3(3.6f, 2.55f, 3.25f);

            var playerRoot = new GameObject("Workshop player");
            playerRoot.transform.position = new Vector3(-.26f, 0, -1.23f);
            var player = playerRoot.AddComponent<FirstPersonController>();
            var body = player.GetComponent<CharacterController>();
            body.radius = .22f;
            body.height = 1.70f;
            body.center = Vector3.up * .85f;
            player.Speed = 1.65f;
            player.SprintSpeed = 2.5f;
            player.EyeHeight = 1.53f;
            player.AllowJump = false;
            var game = playerRoot.AddComponent<PrototypeGameManager>();
            game.enabled = false;
            game.WorldOnly = true;
            game.Player = player;
            player.Game = game;
            var camera = Anchor(playerRoot.transform, "Workshop view", playerRoot.transform.position + Vector3.up * 1.53f)
                .gameObject.AddComponent<Camera>();
            player.View = camera;
            camera.tag = "MainCamera";
            camera.transform.LookAt(new Vector3(-.12f, 1.05f, .10f));
            camera.fieldOfView = 56;
            camera.nearClipPlane = .025f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.073f, .084f, .088f);
            camera.gameObject.AddComponent<AudioListener>();
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var controls = camera.gameObject.AddComponent<RotaryPhoneExample>();
            controls.View = camera;
            controls.Game = game;
            controls.Phone = phone;
            controls.Clues = clues;
            foreach (var part in new[] { handset.transform, desk.transform, tools.transform, book.transform })
                part.SetParent(deskAssembly, true);
            SaveDesk(deskAssembly.gameObject);
        }

        static void SaveDesk(GameObject assembly)
        {
            if (!PrefabUtility.SaveAsPrefabAssetAndConnect(assembly, Folder + "CommunicationsDesk.prefab",
                    InteractionMode.AutomatedAction))
                throw new IOException("通信桌 Prefab 未能保存。");
        }

        static Material WorkshopPlaster()
        {
            const string path = Folder + "WorkshopPlaster.mat";
            var source = Require<Material>(Env + "Env_Plaster_Interior.mat");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(source) { name = "WorkshopPlaster" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(source);
            material.SetFloat("_BumpScale", .36f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Furniture(Transform room, string name, float x, float z, float width, float depth,
            float height, Material top, Material trim, Material hardware)
        {
            var furniture = Anchor(room, name, new Vector3(x, 0, z));
            GameObject Board(string board, Vector3 size, Vector3 offset, Material material, bool collider = true) =>
                BVBuilder.Box(board, size, furniture.position + offset, material, furniture, collision: collider);
            Board("Solid top", new Vector3(width, .044f, depth), new Vector3(0, height - .022f, 0), top);
            Board("Top edge", new Vector3(width - .02f, .014f, depth - .01f),
                new Vector3(0, height - .050f, 0), trim);
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Board("Mortised leg", new Vector3(.066f, height - .05f, .066f),
                    new Vector3(sx * (width / 2 - .065f), (height - .05f) / 2, sz * (depth / 2 - .062f)), trim);
            Board("Front rail", new Vector3(width - .1f, .127f, .052f),
                new Vector3(0, height - .106f, -depth / 2 + .068f), trim);
            Board("Back stretcher", new Vector3(width - .1f, .065f, .046f),
                new Vector3(0, .23f, depth / 2 - .066f), trim);
            Board("Drawer front", new Vector3(width * .44f, .091f, .026f),
                new Vector3(-width * .21f, height - .110f, -depth / 2 + .032f), top, false);
            Board("Drawer pull", new Vector3(.088f, .011f, .027f),
                new Vector3(-width * .21f, height - .110f, -depth / 2 + .011f), hardware, false);
        }

        static void DressRoom(Transform room, Material wood, Material darkWood, Material brass, Material paper)
        {
            P1HotelFurnishings.Place(room, "Vintage oil task lamp", "vintage_oil_lamp",
                new Vector3(-.91f, .775f, .254f), -18, .65f, "#77604A");
            var chair = P1RoomAssets.Place(room, "pub_chair", new Vector3(-.77f, 0, -.66f), 168, darkWood);
            chair.transform.localScale *= .83f;
            var hardware = Require<Material>(Folder + "BlackSteel.mat");
            foreach (float x in new[] { -1.34f, -.97f, -.57f })
                Box(room, "Window vertical", new Vector3(.031f, 1.01f, .059f), new Vector3(x, 1.595f, .613f), wood);
            foreach (float y in new[] { 1.10f, 1.58f, 2.08f })
                Box(room, "Window rail", new Vector3(.82f, .036f, .064f), new Vector3(-.96f, y, .610f), wood);
            var glass = Require<Material>("Assets/Art/RainyTown/Materials/Glass_SmokyWindow.mat");
            Box(room, "Glazing", new Vector3(.79f, .98f, .017f), new Vector3(-.96f, 1.595f, .640f), glass);
            Box(room, "Window sill", new Vector3(.91f, .047f, .18f), new Vector3(-.96f, 1.081f, .568f), darkWood);

            Box(room, "Service drawers", new Vector3(.32f, .186f, .155f), new Vector3(1.30f, .927f, .427f), darkWood);
            for (int i = 0; i < 3; i++)
            {
                Box(room, "Parts drawer", new Vector3(.305f, .044f, .010f),
                    new Vector3(1.30f, .876f + i * .051f, .343f), wood);
                Box(room, "Card pull", new Vector3(.065f, .018f, .011f),
                    new Vector3(1.30f, .876f + i * .051f, .334f), brass);
            }
            Box(room, "Stacked work orders", new Vector3(.170f, .012f, .122f), new Vector3(-.679f, .781f, .225f), paper);
            Box(room, "Parts ruler", new Vector3(.146f, .003f, .018f), new Vector3(-.55f, .785f, .131f), brass);
            Box(room, "Wall junction", new Vector3(.086f, .111f, .043f), new Vector3(.067f, 1.116f, .590f), darkWood);
            Box(room, "Wall junction face", new Vector3(.073f, .094f, .011f), new Vector3(.067f, 1.116f, .564f), hardware);
        }

        static RotaryPhoneClue Clue(GameObject prop, string asset, string id,
            string title, Sprite chart, string inscription, bool collect = false, Transform hinge = null, Transform closed = null)
        {
            var clue = prop.AddComponent<RotaryPhoneClue>();
            clue.Id = id;
            clue.Caption = title;
            clue.Chart = chart;
            clue.Inscription = inscription;
            clue.CanCollect = collect;
            clue.Hinge = hinge;
            clue.ClosedPose = closed;
            if (collect)
            {
                var original = prop.transform.rotation;
                Vector3 spineDirection = prop.transform.forward;
                Vector3 coverSide = Find(prop, "GEO-DirectoryCover").position - hinge.position;
                var binding = Object.Instantiate(Require<GameObject>("Assets/MVD/Resources/Communications/Aquarius.prefab"),
                    prop.transform.position + Vector3.up*.035f, original * Quaternion.Euler(90,0,0)).transform;
                binding.name = "Pressed cover";
                binding.SetParent(hinge,true);
                Find(prop,"GEO-DirectoryCover").GetComponent<Renderer>().enabled=false;
                Find(prop,"GEO-DirectoryCoverLabel").GetComponent<Renderer>().enabled=false;
                Find(prop,"AquariusChart").gameObject.SetActive(false);
                float openingSign = Mathf.Sign(Vector3.Dot(Vector3.Cross(spineDirection, coverSide), Vector3.up));
                hinge.rotation = Quaternion.AngleAxis(openingSign * 150, spineDirection) * hinge.rotation;
                Vector3 pageCenter = prop.transform.position + Vector3.up * .032f;
                var facing = Quaternion.Euler(90, original.eulerAngles.y, 0);
                var rules = PrintChart(prop.transform, "RegisterRules", pageCenter - prop.transform.right * .107f,
                    new Vector2(.191f, .137f), facing);
                var directory = PrintChart(prop.transform, "RegisterDirectory", pageCenter + prop.transform.right * .008f,
                    new Vector2(.191f, .137f), facing);
                clue.Pages = new[] { rules, directory };
                clue.WorldPages = Enumerable.Range(prop.transform.childCount - 2, 2)
                    .Select(i => prop.transform.GetChild(i).gameObject).ToArray();
                clue.PageSound = prop.AddComponent<AudioSource>();
                clue.PageSound.playOnAwake = false;
                clue.PageSound.spatialBlend = .66f;
                clue.PageSound.outputAudioMixerGroup = InteractionGroup();
                clue.PageSound.clip = Require<AudioClip>(Sound + "Page.wav");
            }
            var path = Folder + asset + ".prefab";
            if (!PrefabUtility.SaveAsPrefabAssetAndConnect(prop, path, InteractionMode.AutomatedAction))
                throw new IOException("无法保存线索 Prefab " + path);
            return clue;
        }

        static GameObject WorkshopProp(string name, Transform room, Vector3 feet, string asset,
            Dictionary<string, Material> palette, string frontPart = null)
        {
            var root = Anchor(room, name, feet).gameObject;
            var shape = Object.Instantiate(Require<GameObject>(Folder + asset + ".fbx"), root.transform);
            if (frontPart != null && Find(shape, frontPart).position.z > feet.z)
                shape.transform.Rotate(0f, 180f, 0f, Space.World);
            var renderers = shape.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(mat => palette[mat.name]).ToArray();
                bounds.Encapsulate(renderer.bounds);
            }
            var collider = root.AddComponent<BoxCollider>();
            collider.center = root.transform.InverseTransformPoint(bounds.center);
            collider.size = bounds.size;
            return root;
        }

        static Sprite PrintChart(Transform root, string name, Vector3 at, Vector2 size, Quaternion rotation)
        {
            string path = Folder + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) throw new FileNotFoundException(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.wrapMode != TextureWrapMode.Clamp || importer.anisoLevel != 4)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            var chart = Require<Sprite>(path);
            var stock = MaterialAt(name, "#FFFFFF", .18f);
            stock.SetTexture("_BaseMap", chart.texture);
            var print = GameObject.CreatePrimitive(PrimitiveType.Quad);
            print.name = name;
            Object.DestroyImmediate(print.GetComponent<Collider>());
            print.transform.SetPositionAndRotation(at, rotation);
            print.transform.localScale = new Vector3(size.x, size.y, 1f);
            print.transform.SetParent(root, true);
            print.GetComponent<MeshRenderer>().sharedMaterial = stock;
            return chart;
        }

        static GameObject Box(Transform root, string name, Vector3 size, Vector3 at, Material mat) =>
            BVBuilder.Box(name, size, at, mat, root);

        internal static void MountWallLine(Transform root, GameObject phone, Vector3 terminal, float deskHeight,
            Material brass, Material insulation)
        {
            Vector3 plug = Find(phone, "WallLineEnd").position;
            float surface = deskHeight + .002f;
            Vector3 laydown = new Vector3(plug.x, surface, Mathf.MoveTowards(plug.z, terminal.z, .045f));
            Vector3 foot = new Vector3(terminal.x, surface, terminal.z);
            Vector3 elbow = new Vector3(terminal.x, surface, Mathf.Lerp(laydown.z, terminal.z, .72f));
            Segment(plug, laydown);
            Segment(laydown, elbow);
            Segment(elbow, foot);
            Segment(foot, terminal);
            for (int i = 1; i <= 3; i++)
            {
                Vector3 clip = Vector3.Lerp(foot, terminal, i * .22f);
                BVBuilder.Box("Wall conduit clip", new Vector3(.016f, .006f, .006f), clip, brass, root, collision: false);
            }

            void Segment(Vector3 a, Vector3 b)
            {
                var cable = BVBuilder.Box("Fixed line", new Vector3(.0032f, .0032f, Vector3.Distance(a, b) + .001f),
                    (a + b) * .5f, insulation, root, collision: false);
                cable.transform.rotation = Quaternion.LookRotation(b - a, Vector3.right);
            }
        }

        static Transform Anchor(Transform root, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(root, false);
            child.position = at;
            return child;
        }

        static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).Single(p => p.name == name);

        /// <summary>朝 +Z 的印刷圆盘；UV 把整张贴图铺在圆内。</summary>
        static Material Nazar()
        {
            var material=Require<Material>(Folder+"DialCard.mat");
            var enamel=new Material(Require<Shader>(Folder+"Engravings/Nazar.shader")) { name="DialCard" };
            EditorUtility.CopySerialized(enamel,material);
            Object.DestroyImmediate(enamel);
            EditorUtility.SetDirty(material);
            return material;
        }

        public static void BakeNazar()
        {
            var enamel=Nazar();
            if(UnityEditor.ShaderUtil.ShaderHasError(enamel.shader)) throw new InvalidOperationException("拨盘珐琅着色器错误");
            AssetDatabase.SaveAssets();
            Debug.Log("NAZAR_SAVED");
        }

        static Mesh CentreCard(float radius)
        {
            const int Segments = 64;
            var vertices = new Vector3[Segments + 1];
            var uv = new Vector2[Segments + 1];
            var triangles = new int[Segments * 3];
            vertices[0] = Vector3.zero;
            uv[0] = new Vector2(.5f, .5f);
            for (int k = 0; k < Segments; k++)
            {
                float angle = k * Mathf.PI * 2 / Segments;
                vertices[k + 1] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
                // 从正面（+Z 一侧）看局部 +X 在左边：u 取反字才是正的；绕序按 cross(v1 - v0, v2 - v0) 朝外取。
                uv[k + 1] = new Vector2(.5f - Mathf.Cos(angle) * .5f, .5f + Mathf.Sin(angle) * .5f);
                triangles[k * 3] = 0;
                triangles[k * 3 + 1] = k + 1;
                triangles[k * 3 + 2] = (k + 1) % Segments + 1;
            }
            var mesh = new Mesh { name = "Dial centre card" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material MaterialAt(string name, string color, float smoothness, float metallic = 0f, Texture2D normal = null)
        {
            var path = Folder + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString(color, out var tint);
            mat.color = tint;
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", .12f);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);

        /// <summary>
        /// 把挡片接触点量出来写进 Prefab（新建或已有的 Prefab 都走这一步）。`StopContact` 的原点在盘面后方
        /// 91 毫米，直接拿它当挡片会让十个孔的行程全乱；网格在运行时不可读，所以接触点在编辑器量好存成锚点。
        /// </summary>
        [MenuItem("Tools/Group 9/Assets/Measure Rotary Phone Stop")]
        public static void MeasureStop()
        {
            string asset = Folder + "RotaryPhone.prefab";
            var root = PrefabUtility.LoadPrefabContents(asset);
            try
            {
                var phone = root.GetComponent<RotaryPhone>();
                if (!phone || !phone.Wheel || !phone.FingerStop || phone.Holes?.Length != 10)
                    throw new InvalidOperationException("电话 Prefab 缺少拨盘、挡片或指孔。");
                var contact = phone.FingerStopContact
                    ? phone.FingerStopContact : Anchor(root.transform, "Finger stop contact", Vector3.zero);
                contact.position = StopContactPoint(phone.Wheel, phone.Holes, phone.FingerStop);
                phone.FingerStopContact = contact;
                PrefabUtility.SaveAsPrefabAsset(root, asset);
                Debug.Log($"[RotaryPhone] STOP_CONTACT {contact.localPosition:F5} (world {contact.position:F5})");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// 挡片接触点：指孔拨到限位时孔心所在的位置。外采模型的挡片是一段悬在指孔轮上方的弯臂，
        /// 取落在指孔圈里（半径与孔心相差不到 4 毫米）的那一截的角向中点；孔转到这儿，挡片整段含在孔里。
        /// 角度按从玩家一侧看顺时针为正（拨盘局部坐标里 X 在右、Z 朝上），不依赖世界轴。
        /// </summary>
        internal static Vector3 StopContactPoint(Transform wheel, Transform[] holes, Transform stop)
        {
            var filter = stop.GetComponentInChildren<MeshFilter>(true);
            if (!filter || !filter.sharedMesh) throw new InvalidOperationException("挡片没有网格，量不出接触点。");
            float ring = holes.Average(hole => Vector3.ProjectOnPlane(hole.position - wheel.position, wheel.up).magnitude);
            var local = Quaternion.Inverse(wheel.rotation);
            var angles = filter.sharedMesh.vertices
                .Select(vertex => local * (filter.transform.TransformPoint(vertex) - wheel.position))
                .Where(point => Mathf.Abs(new Vector2(point.x, point.z).magnitude - ring) < .004f)
                .Select(point => Mathf.Repeat(Mathf.Atan2(point.x, point.z) * Mathf.Rad2Deg, 360f))
                .ToList();
            if (angles.Count < 8) throw new InvalidOperationException($"挡片没有落在指孔圈里的部分（只有 {angles.Count} 个顶点）。");
            float low = angles.Min(), high = angles.Max();
            if (high - low > 45f) throw new InvalidOperationException("挡片在指孔圈里跨过了 0°，量不出接触点。");
            float theta = (low + high) * .5f * Mathf.Deg2Rad;
            return wheel.TransformPoint(new Vector3(Mathf.Sin(theta) * ring, 0f, Mathf.Cos(theta) * ring));
        }
    }
}
