using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Editor
{
    public static class TownMVDGenerator
    {
        public const string Root = "Assets/MVD/";
        public const string MvdScene = Root + "Scenes/Town_MVD.unity";
        public const string WorldScene = Root + "Scenes/Town_World_Blockout.unity";
        static Transform parent;
        static Material stone, wall, asphalt, metal, green, wood, glass, warm, worldText;
        static PrototypeGameManager game;

        [MenuItem("Tools/Group 9/Generate MVD Scene")]
        public static void GenerateMvd() => Generate(false);
        [MenuItem("Tools/Group 9/Generate Town World")]
        public static void GenerateWorld() => Generate(true);

        public static void BatchGenerate()
        {
            GenerateMvd();
            GenerateWorld();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MvdScene, true), new EditorBuildSettingsScene(WorldScene, true) };
            PlayerSettings.companyName = "第9组";
            PlayerSettings.productName = "目之所及";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MvdScene);
            Debug.Log("GROUP9_GENERATION_PASS");
        }

        public static void BuildWindows()
        {
            Directory.CreateDirectory("Builds/Windows");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MvdScene, WorldScene },
                locationPathName = "Builds/Windows/BorrowedVision.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Windows 构建失败：" + report.summary.result);
            Debug.Log("GROUP9_BUILD_PASS " + report.summary.totalSize + " bytes");
        }

        static void Generate(bool world)
        {
            TownLayout layout = world ? TownLayout.Load() : null;
            string path = world ? WorldScene : MvdScene;
            Directory.CreateDirectory(Root + "Scenes");
            Directory.CreateDirectory(Root + "Materials");
            // 用户当前场景先保存或取消；只替换指定生成层。
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = File.Exists(path) ? EditorSceneManager.OpenScene(path) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var old = GameObject.Find("GeneratedTown");
            if (old != null) Undo.DestroyObjectImmediate(old);
            parent = new GameObject("GeneratedTown").transform;
            Undo.RegisterCreatedObjectUndo(parent.gameObject, "生成小镇");
            if (GameObject.Find("ArtOverrides") == null) new GameObject("ArtOverrides");
            Materials();
            game = new GameObject("RuntimeManagers").AddComponent<PrototypeGameManager>();
            game.transform.SetParent(parent);
            game.WorldOnly = world;
            game.gameObject.AddComponent<MemoryAmbience>().Game = game;
            var perspectives = game.gameObject.AddComponent<PerspectiveManager>();
            perspectives.Game = game;
            game.Perspectives = perspectives;
            Lighting(perspectives);
            if (world) BuildWorld(layout); else BuildMvd(perspectives);
            Player(world ? new Vector3(-230, .05f, -160) : new Vector3(-80, .05f, 0));
            CameraMarker("Station", new Vector3(-79, 1.6f, 0), new Vector3(-25, 2, 5));
            CameraMarker("Square", new Vector3(15, 1.6f, -10), new Vector3(-66, 3, 5));
            CameraMarker("EastBank", new Vector3(48, 1.6f, -3), new Vector3(65, 2, 5));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"Generated {path}: {parent.GetComponentsInChildren<Transform>(true).Length} objects; ArtOverrides preserved; seed=9016");
        }

        static void Materials()
        {
            worldText = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/WorldText.mat");
            if (worldText == null)
            {
                worldText = new Material(Shader.Find("Group9/WorldText"));
                AssetDatabase.CreateAsset(worldText, Root + "Materials/WorldText.mat");
            }
            stone = Mat("Concrete", "8E9598", .08f);
            wall = Mat("Plaster", "B6B3A9", .05f);
            asphalt = Mat("Asphalt", "727C83", .12f);
            metal = Mat("OxidizedMetal", "3D4A51", .32f, .65f);
            green = Mat("FadedPaint", "748C83", .18f);
            wood = Mat("OldWood", "71675D", .12f);
            glass = Mat("FrostedGlass", "53676D", .65f);
            warm = Mat("WarmLamp", "B99B79", .35f);
            warm.EnableKeyword("_EMISSION");
            warm.SetColor("_EmissionColor", new Color(.35f, .25f, .12f));
        }
        static Material Mat(string name, string hex, float smoothness, float metallic = 0)
        {
            string path = Root + "Materials/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }
        public static GameObject Cube(string id, Vector3 center, Vector3 size, Material material, int layer = 9, Transform owner = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = id;
            go.layer = layer;
            go.transform.SetParent(owner ?? parent);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
        static Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent);
            return t;
        }
        static void Floor(string id, float x0, float x1, float z0, float z1, Material mat)
            => Cube(id, new Vector3((x0 + x1) / 2, -.5f, (z0 + z1) / 2), new Vector3(x1 - x0, 1, z1 - z0), mat, 8);
        static void Lighting(PerspectiveManager perspectives)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.49f, .57f, .63f);
            RenderSettings.ambientEquatorColor = new Color(.38f, .43f, .45f);
            RenderSettings.ambientGroundColor = new Color(.23f, .26f, .28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.54f, .62f, .65f);
            RenderSettings.fogDensity = .0018f;
            RenderSettings.skybox = null;
            var light = new GameObject("OvercastSun").AddComponent<Light>();
            light.transform.SetParent(parent);
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(29, -32, 0);
            light.intensity = 1.4f;
            light.color = new Color(.91f, .94f, 1);
            light.shadows = LightShadows.Soft;
            perspectives.Sun = light;
            RenderSettings.sun = light;
        }
        static void Player(Vector3 spawn)
        {
            var go = new GameObject("Player");
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0, 90, 0));
            go.layer = 2;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = .3f;
            cc.center = new Vector3(0, .875f, 0);
            cc.stepOffset = .25f;
            cc.skinWidth = .03f;
            var player = go.AddComponent<FirstPersonController>();
            player.Game = game;
            game.Player = player;
            var cam = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(go.transform, false);
            cam.transform.localPosition = new Vector3(0, 1.6f, 0);
            cam.fieldOfView = 70;
            cam.nearClipPlane = .06f;
            cam.farClipPlane = 1100;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.gameObject.AddComponent<AudioListener>();
            player.View = cam;
            var interactor = go.AddComponent<PlayerInteractor>();
            interactor.Game = game;
            interactor.View = cam;
            var hud = game.gameObject.AddComponent<MVDHUD>();
            hud.Game = game;
            hud.Interactor = interactor;
        }
        static void BuildMvd(PerspectiveManager perspective)
        {
            Floor("ground_station", -95, -53, -28, 28, stone);
            Floor("street_link", -53, -22, -28, 28, asphalt);
            Floor("ground_square", -22, 24, -28, 28, stone);
            Floor("ground_east", 42, 95, -28, 28, stone);
            Cube("gap_bottom", new Vector3(33, -9, 0), new Vector3(18, 1, 56), metal);
            foreach (float z in new[] { -28f, 28f })
                Cube("perimeter_wall", new Vector3(0, 1, z), new Vector3(192, 2, .45f), wall);
            Cube("west_bound", new Vector3(-95, 2, 0), new Vector3(.5f, 4, 56), wall);
            Cube("east_bound", new Vector3(95, 2, 0), new Vector3(.5f, 4, 56), wall);
            foreach (float x in new[] { 23.8f, 42.2f })
                foreach (float z in new[] { -15.5f, 15.5f })
                    Cube("river_parapet", new Vector3(x, .6f, z), new Vector3(.4f, 1.2f, 25), stone);
            var bridge = Group("A_Bridge");
            Cube("bridge_A", new Vector3(33, -.25f, 0), new Vector3(18, .5f, 5), wood, 8, bridge);
            foreach (float z in new[] { -2.4f, 2.4f })
            {
                Cube("bridge_rail", new Vector3(33, 1, z), new Vector3(18, .12f, .12f), metal, 9, bridge);
                for (int x = 24; x <= 42; x += 3)
                    Cube("bridge_post", new Vector3(x, .5f, z), new Vector3(.1f, 1, .1f), metal, 9, bridge);
            }
            var clue = Cube("clue_a", new Vector3(32, 1.05f, 1.35f), new Vector3(1.1f, 1.4f, .16f), green, 9, bridge);
            Interact(clue, InteractionKind.ClueA, "调查旧站台编号 07");
            Sign("07\n末班车", new Vector3(32, 1.4f, 1.24f), Quaternion.Euler(0, 0, 0), .1f, bridge);
            perspective.Bridge = bridge.gameObject;
            Shell("StationBuilding_Root", new Vector3(-74, 0, -15), 18, 10, 5, wall);
            Sign("旧 车 站", new Vector3(-74, 4, -9.85f), Quaternion.Euler(0, 180, 0), .19f);
            Cube("station_canopy", new Vector3(-74, 3.3f, -7), new Vector3(20, .24f, 4), metal);
            foreach (float x in new[] { -82f, -66f }) Cube("canopy_column", new Vector3(x, 1.6f, -5.5f), new Vector3(.2f, 3.2f, .2f), metal);
            for (int i = 0; i < 3; i++)
            {
                Shell("Shop_" + i, new Vector3(-47 + i * 9, 0, 18), 8, 12, 6 + i * 1.2f, i == 1 ? green : wall);
                Sign(new[] { "旧书 / 收购", "东街旅馆", "照 相 馆" }[i], new Vector3(-47 + i * 9, 3, 11.85f), Quaternion.identity, .13f);
            }
            Cube("square_central_marker", new Vector3(0, .5f, 4), new Vector3(3, 1, 3), stone);
            Cube("square_monument", new Vector3(0, 2.4f, 4), new Vector3(.65f, 3, .65f), metal);
            NPC("npc_station_master", new Vector3(-64, 0, 8), InteractionKind.StationMaster, green, "老站长");
            NPC("npc_archivist", new Vector3(1, 0, -15), InteractionKind.Archivist, wall, "档案管理员");
            Archive(perspective);
            Landmark(new Vector3(18, 20, 85));
            for (int i = 0; i < 9; i++) Lamp(new Vector3(-85 + i * 18, 0, -22));
            foreach (float x in new[] { -82f, -60f, -12f, 10f, 51f }) Bench(new Vector3(x, 0, 21));
            var notice = Cube("NoticeBoard", new Vector3(-77, 1.3f, 5), new Vector3(2, 1.6f, .2f), wood);
            Interact(notice, InteractionKind.Notice, "查看站前告示", "车站 → 商业街 → 中心广场 → 旧档案楼。末班车时刻：空白。 ");
            Sign("广场 →   档案楼 →", new Vector3(-58, 2.2f, -4), Quaternion.Euler(0, 90, 0), .12f);
            Cube("PhoneBooth", new Vector3(-88, 1.25f, 14), new Vector3(1.2f, 2.5f, 1.2f), green);
            Cube("LitterBin", new Vector3(-59, .5f, 20), new Vector3(.6f, 1, .6f), metal);
            perspective.Apply(PerspectiveId.Reality);
        }
        static void Archive(PerspectiveManager perspective)
        {
            var building = Group("ArchiveBuilding_Root");
            Cube("archive_rear", new Vector3(86, 3.5f, 0), new Vector3(.4f, 7, 30), wall, 9, building);
            foreach (float z in new[] { -15f, 15f }) Cube("archive_side", new Vector3(75, 3.5f, z), new Vector3(22, 7, .4f), wall, 9, building);
            Cube("archive_roof", new Vector3(75, 7, 0), new Vector3(22.5f, .4f, 30.5f), stone, 9, building);
            foreach (Vector2 range in new[] { new Vector2(-15, -1.5f), new Vector2(1.5f, 6), new Vector2(11, 15) })
                Cube("front_wall_segment", new Vector3(64, 3.5f, (range.x + range.y) / 2), new Vector3(.4f, 7, range.y - range.x), wall, 9, building);
            Cube("door_lintel", new Vector3(64, 4.8f, 0), new Vector3(.4f, 4.4f, 3), wall, 9, building);
            Cube("alcove_lintel", new Vector3(64, 4.8f, 8.5f), new Vector3(.4f, 4.4f, 5), wall, 9, building);
            game.Door = Cube("archive_front_door", new Vector3(64, 1.3f, 0), new Vector3(.3f, 2.6f, 3), green, 9, building);
            Interact(game.Door, InteractionKind.Door, "对照记录 · 档案室封存门");
            Sign("旧 档 案 楼", new Vector3(63.74f, 4.2f, 0), Quaternion.Euler(0, 90, 0), .19f, building);
            // 非 B 视角用完整填充墙封闭入口，凹室深处仍由安全区域规则保护。
            perspective.Seal = Cube("NonB_AlcoveSeal", new Vector3(64, 1.3f, 8.5f), new Vector3(.4f, 2.6f, 5), wall, 9, building);
            foreach (float z in new[] { 5.8f, 11.2f }) Cube("alcove_partition", new Vector3(66.5f, 1.5f, z), new Vector3(5, 3, .3f), wall, 9, building);
            Cube("alcove_back", new Vector3(69, 1.5f, 8.5f), new Vector3(.3f, 3, 5.4f), wall, 9, building);
            var alcove = Group("B_Alcove");
            var record = Cube("clue_b", new Vector3(66.8f, 1.2f, 8), new Vector3(.18f, 1.4f, 1.5f), green, 9, alcove);
            Interact(record, InteractionKind.ClueB, "调查封存的维护登记");
            Sign("维护登记\n钟体档案缺失", new Vector3(66.68f, 1.5f, 8), Quaternion.Euler(0, 90, 0), .08f, alcove);
            perspective.Alcove = alcove.gameObject;
            var trigger = new GameObject("final_trigger");
            trigger.transform.SetParent(building);
            trigger.transform.position = new Vector3(75, 1, 0);
            var box = trigger.AddComponent<BoxCollider>();
            box.size = new Vector3(6, 2, 8);
            box.isTrigger = true;
            trigger.AddComponent<FinalTrigger>().Game = game;
            Cube("ArchiveDesk", new Vector3(80, .6f, 0), new Vector3(2, 1.2f, 3.5f), wood, 9, building);
            Sign("钟楼安装记录\n\n无", new Vector3(79.1f, 1.7f, 0), Quaternion.Euler(0, 90, 0), .1f, building);
            for (int i = 0; i < 4; i++) Cube("ArchiveShelf", new Vector3(73 + i * 3, 1.3f, -5), new Vector3(1.8f, 2.6f, .5f), wood, 9, building);
            var light = new GameObject("ArchiveInteriorLight").AddComponent<Light>();
            light.transform.SetParent(building);
            light.transform.position = new Vector3(74, 4, 0);
            light.type = LightType.Point;
            light.range = 17;
            light.intensity = 5;
            light.color = new Color(1, .84f, .64f);
        }
        static void Interact(GameObject go, InteractionKind kind, string caption, string content = "")
        {
            var obj = go.AddComponent<WorldInteractable>();
            obj.Game = game;
            obj.Kind = kind;
            obj.Caption = caption;
            obj.Content = content;
        }
        static void NPC(string id, Vector3 feet, InteractionKind kind, Material mat, string label)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = id;
            go.layer = 9;
            go.transform.SetParent(parent);
            go.transform.position = feet + Vector3.up * .85f;
            go.transform.localScale = new Vector3(.65f, .85f, .65f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Interact(go, kind, "与" + label + "交谈");
            Sign(label, feet + new Vector3(0, 2.2f, 0), Quaternion.Euler(0, 90, 0), .1f);
            Bench(feet + new Vector3(0, 0, 2));
        }
        static void Shell(string id, Vector3 center, float width, float depth, float height, Material mat)
        {
            var root = Group(id);
            Cube("BuildingShell", center + Vector3.up * height / 2, new Vector3(width, height, depth), mat, 9, root);
            Cube("Cornice", center + Vector3.up * (height + .15f), new Vector3(width + .5f, .3f, depth + .5f), stone, 9, root);
            for (int row = 0; row < Mathf.FloorToInt(height / 2.8f); row++)
                for (float x = -width / 2 + 1.5f; x < width / 2; x += 2.8f)
                    foreach (float side in new[] { -1f, 1f })
                        Cube("Window", center + new Vector3(x, 1.8f + row * 2.8f, side * (depth / 2 + .03f)), new Vector3(1.3f, 1.45f, .08f), glass, 9, root);
        }
        static void Landmark(Vector3 p)
        {
            var root = Group("Observatory_Root");
            Cube("HighlandMass", p + new Vector3(0, -10, 0), new Vector3(75, 20, 45), stone, 9, root);
            Cube("SuspendedHall", p + new Vector3(0, 18, 0), new Vector3(48, 9, 15), wall, 9, root);
            foreach (float x in new[] { -18f, 18f }) Cube("MonumentalPylon", p + new Vector3(x, 12, 0), new Vector3(4, 38, 10), stone, 9, root);
            Cube("ObservationSlit", p + new Vector3(0, 18, -7.6f), new Vector3(30, 1.2f, .1f), metal, 9, root);
            Cube("Tower", p + new Vector3(25, 24, 4), new Vector3(6, 48, 6), wall, 9, root);
        }
        static void Bench(Vector3 p)
        {
            Cube("BenchSeat", p + new Vector3(0, .48f, 0), new Vector3(2, .15f, .55f), wood);
            Cube("BenchBack", p + new Vector3(0, .82f, .24f), new Vector3(2, .5f, .12f), wood);
            foreach (float x in new[] { -.75f, .75f }) Cube("BenchLeg", p + new Vector3(x, .2f, 0), new Vector3(.12f, .4f, .45f), metal);
        }
        static void Lamp(Vector3 p)
        {
            Cube("StreetLamp", p + new Vector3(0, 2.1f, 0), new Vector3(.1f, 4.2f, .1f), metal);
            Cube("LampHousing", p + new Vector3(.3f, 4.2f, 0), new Vector3(.8f, .18f, .4f), warm);
        }
        static void Sign(string text, Vector3 position, Quaternion rotation, float scale, Transform owner = null)
        {
            var go = new GameObject("Sign_" + text.Split('\n')[0]);
            go.transform.SetParent(owner ?? parent);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = MVDHUD.GetFont();
            mesh.fontSize = 48;
            mesh.characterSize = scale;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = new Color(.85f, .83f, .7f);
            go.GetComponent<MeshRenderer>().sharedMaterial = worldText;
            // 操作系统字体不序列化到场景，由运行时组件绑定。
            go.AddComponent<RuntimeSign>();
        }
        static void CameraMarker(string id, Vector3 pos, Vector3 target)
        {
            var t = new GameObject("CameraMarker_" + id).transform;
            t.SetParent(parent);
            t.position = pos;
            t.LookAt(target);
        }
        static void BuildWorld(TownLayout layout)
        {
            var plots = new System.Collections.Generic.List<Vector3>();
            Floor("TownTerrain_600m", -300, 300, -300, 300, green);
            foreach (var road in layout.roadNetwork)
            {
                Vector3 a = layout.Node(road.from), b = layout.Node(road.to);
                var go = Cube("Road_" + road.from + "_" + road.to, (a + b) / 2 + Vector3.up * .025f, new Vector3(road.width, .05f, Vector3.Distance(a, b) + road.width), asphalt, 8);
                go.transform.rotation = Quaternion.LookRotation(b - a);
            }
            foreach (var r in layout.regions)
            {
                var g = Group("Region_" + r.id + "_" + r.name);
                Sign(r.id + " / " + r.name, new Vector3(r.x, 5, r.z), Quaternion.identity, .28f, g);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 plot = FindPlot(layout, r, plots);
                    plots.Add(plot);
                    Shell("Building_" + r.id + "_" + i, plot, 16, 14, r.height + (i % 2) * 3, i == 1 ? wall : stone);
                    var entry = new GameObject("InteriorSlot_" + r.id + "_" + i).transform;
                    entry.SetParent(g);
                    entry.position = plot + new Vector3(0, 0, -8);
                }
                var anchor = new GameObject("NPCAnchor_" + r.id).transform;
                anchor.SetParent(g);
                anchor.position = new Vector3(r.x + 12, 0, r.z);
                var slot = new GameObject("PerspectiveSlot_" + r.id).transform;
                slot.SetParent(g);
                slot.position = new Vector3(r.x - 12, 0, r.z);
                var below = new GameObject("ReservedUnderground_" + r.id).transform;
                below.SetParent(g);
                below.position = new Vector3(r.x + 12, -4, r.z + 22);
                Bench(new Vector3(r.x + 12, 0, r.z - 12));
                Lamp(new Vector3(r.x - 12, 0, r.z - 12));
            }
            Landmark(new Vector3(0, 20, 210));
            Cube("BroadcastTower", new Vector3(220, 24, -60), new Vector3(2, 48, 2), metal);
            Cube("Waterfront", new Vector3(0, .03f, -230), new Vector3(240, .06f, 16), glass, 8);
            Cube("RemoteObservatory", new Vector3(260, 20, 140), new Vector3(10, 40, 10), wall);
            foreach (float z in new[] { -300f, 300f }) Cube("TownBoundary", new Vector3(0, 1.5f, z), new Vector3(600, 3, .5f), stone);
            foreach (float x in new[] { -300f, 300f }) Cube("TownBoundary", new Vector3(x, 1.5f, 0), new Vector3(.5f, 3, 600), stone);
            var townAnchor = new GameObject("TownAnchor_MVD_Reserved").transform;
            townAnchor.SetParent(parent);
            townAnchor.position = layout.Node("01");
        }
        static Vector3 FindPlot(TownLayout layout, TownRegion region, System.Collections.Generic.List<Vector3> plots)
        {
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 24; i++)
                {
                    float angle = (i * 15 + 30) * Mathf.Deg2Rad;
                    var candidate = new Vector3(region.x + Mathf.Cos(angle) * (30 + ring * 16), 0, region.z + Mathf.Sin(angle) * (30 + ring * 16));
                    if (Mathf.Abs(candidate.x) > 280 || Mathf.Abs(candidate.z) > 280) continue;
                    bool clear = true;
                    foreach (var existing in plots)
                        if (Vector3.Distance(existing, candidate) < 23) clear = false;
                    foreach (var edge in layout.roadNetwork)
                    {
                        Vector3 a = layout.Node(edge.from), b = layout.Node(edge.to);
                        float t = Mathf.Clamp01(Vector3.Dot(candidate - a, b - a) / (b - a).sqrMagnitude);
                        if (Vector3.Distance(candidate, a + (b - a) * t) < 13 + edge.width / 2) clear = false;
                    }
                    if (clear) return candidate;
                }
            throw new InvalidDataException("区域没有安全建筑地块：" + region.id);
        }
    }

    [Serializable] public sealed class TownRegion
    {
        public string id, name;
        public float x, z, height;
        public float[] boundary;
        public string[] interiorSlots;
    }
    [Serializable] public sealed class TownRoad { public string from, to; public float width; }
    [Serializable] public sealed class TownLayout
    {
        public string coordinateSystem;
        public int randomSeed, worldSize;
        public TownRegion[] regions;
        public TownRoad[] roadNetwork;
        public string[] reservedPaths, landmarks;
        public Vector3 Node(string id)
        {
            var region = Array.Find(regions, r => r.id == id);
            if (region == null) throw new InvalidDataException("道路节点不存在：" + id);
            return new Vector3(region.x, 0, region.z);
        }
        public static TownLayout Load()
        {
            var layout = JsonUtility.FromJson<TownLayout>(File.ReadAllText(TownMVDGenerator.Root + "Data/TownLayout.json"));
            if (layout == null || layout.regions == null || layout.regions.Length != 12 || layout.worldSize != 600)
                throw new InvalidDataException("TownLayout 必须包含12区及600米世界尺度。");
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var r in layout.regions)
                if (!ids.Add(r.id) || Mathf.Abs(r.x) > 270 || Mathf.Abs(r.z) > 270 || r.height < 2)
                    throw new InvalidDataException("重复或非法区域：" + r.id);
            foreach (var road in layout.roadNetwork)
                if (road.width < 3 || Vector3.Distance(layout.Node(road.from), layout.Node(road.to)) < 1)
                    throw new InvalidDataException("非法道路。");
            return layout;
        }
    }
}
