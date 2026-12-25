using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class RepairmanResidenceBake
    {
        public const string ScenePath = "Assets/MVD/Scenes/Examples/RepairmanResidenceExperience.unity";
        const string Art = "Assets/Art/Environment/Residences/RepairmanResidence/";
        public const string PrefabPath = Art + "RepairmanResidence.prefab";
        const string Tex = Art + "Textures/";
        const string PhoneKit = "Assets/Art/Props/RotaryPhone/";
        const string Props = "Assets/Art/Props/PolyHaven/";
        const string PostFx = "Assets/MVD/Art/PostFX/BV_GlobalVolume.asset";
        const string Sky = Art + "Sky/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
        const string Geometry = Art + "RepairmanResidenceGeometry.asset";
        static readonly List<Mesh> Built = new List<Mesh>();

        /// <summary>Prefab 不能内嵌 Mesh 对象：手工网格必须先存进容器资产，否则存盘后引用全部变成空。</summary>
        static void PersistMeshes()
        {
            if (Built.Count == 0) return;
            if (AssetDatabase.LoadAssetAtPath<Mesh>(Geometry))
                foreach (var mesh in Built)
                    AssetDatabase.AddObjectToAsset(mesh, Geometry);
            else
            {
                AssetDatabase.CreateAsset(Built[0], Geometry);
                foreach (var mesh in Built.Skip(1))
                    AssetDatabase.AddObjectToAsset(mesh, Geometry);
            }
            AssetDatabase.SaveAssets();
            Built.Clear();
        }
        // 室内净空：x -3.95..3.95，z 0.115..7.385，墙高 3.06。北墙两扇窗，西墙一扇，南墙进门。
        const float Height = 3.06f, Dado = .92f, Rail = 2.56f, FloorTile = 2.048f;

        [MenuItem("Tools/Group 9/试玩/维修师住所")]
        public static void Open() => EditorSceneManager.OpenScene(ScenePath);

        [MenuItem("Tools/Group 9/P1/Build Repairman Residence Experience")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Geometry);
            RotaryPhoneBake.BuildPrefab();
            Weave(Require<Material>(PhoneKit + "DirectoryCloth.mat"));
            var root = new GameObject("Repairman Residence").AddComponent<RepairmanResidence>();
            var structure = Anchor(root.transform, "Building", Vector3.zero);
            var furniture = Anchor(root.transform, "Furniture and tools", Vector3.zero);
            var lights = Anchor(root.transform, "Lights and probes", Vector3.zero);
            var style = new Style();
            BuildEnvelope(root, structure, style);
            Dress(root, furniture, style);
            LightHouse(lights);
            PersistMeshes();
            if (!PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction))
                throw new IOException("住所 Prefab 保存失败。");
            BuildExterior(style);
            SpawnPlayer(root);
            PersistMeshes();
            if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath)) throw new IOException("住所试玩场景保存失败。");
            AssetDatabase.SaveAssets();
            Capture();
            Debug.Log("[RepairmanResidence] Prefab and experience saved.");
        }

        /// <summary>固定机位 1080p 出图（带全局后处理），供美术检查与交付。</summary>
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var house = UnityEngine.Object.FindAnyObjectByType<RepairmanResidence>();
            // 编辑模式下实时探针不会自己刷新，不手动渲染一次，反光面照到的是空探针。
            foreach (var probe in UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                probe.RenderProbe();
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.nearClipPlane = .032f;
            camera.fieldOfView = 66;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            string output = "Logs/VisualAudit/RepairmanResidence";
            Directory.CreateDirectory(output);
            var shots = new (string name, Transform view)[]
            {
                ("01_spawn", house.Spawn), ("02_workbench", house.WorkbenchView), ("03_communications", house.DeskView),
                ("04_bed", house.BedView), ("05_washstand", house.WashView), ("06_window", house.WindowView),
            };
            foreach (var shot in shots)
            {
                // 出生点锚点在脚底：出图抬到眼高，视线放平。
                bool spawn = shot.name == "01_spawn";
                camera.transform.SetPositionAndRotation(shot.view.position + (spawn ? Vector3.up * 1.62f : Vector3.zero),
                    spawn ? Quaternion.LookRotation(Vector3.ProjectOnPlane(shot.view.forward, Vector3.up)) : shot.view.rotation);
                Write(camera, Path.Combine(output, shot.name + ".png"));
            }
            var phone = house.Phone.transform;
            camera.fieldOfView = 42;
            camera.transform.SetPositionAndRotation(house.Phone.CloseView.position, house.Phone.CloseView.rotation);
            Write(camera, Path.Combine(output, "07_phone_inspection.png"));
            camera.transform.SetPositionAndRotation(new Vector3(0, 2.96f, 3.75f), Quaternion.Euler(90, 0, 0));
            camera.fieldOfView = 105;
            Write(camera, Path.Combine(output, "09_plan.png"));
            Vector3 dial = phone.TransformPoint(new Vector3(0, .081f, .046f));
            var aimed = new (string name, Vector3 from, Vector3 look, float fov)[]
            {
                ("08_phone_three_quarter", phone.position + phone.rotation * new Vector3(-.30f, .27f, .34f), dial, 36),
                ("10_room_to_southwest", new Vector3(2.0f, 1.58f, 6.0f), new Vector3(-3.2f, 1.0f, 2.4f), 70),
                ("11_room_to_northeast", new Vector3(-3.2f, 1.58f, 1.2f), new Vector3(2.6f, 1.0f, 6.9f), 70),
                ("12_doorway_in", new Vector3(1.9f, 1.58f, -3.2f), new Vector3(.4f, 1.25f, 4f), 66),
                ("13_facade", new Vector3(5.6f, 1.7f, -7.0f), new Vector3(-.6f, 1.7f, 1.4f), 60),
                ("14_back_yard", new Vector3(-1.6f, 1.5f, 12.2f), new Vector3(.6f, 1.9f, 7.2f), 62),
                ("16_back_yard_to_clock", new Vector3(-1.2f, 1.5f, 11.4f), new Vector3(-3.2f, 9f, 26.5f), 62),
                ("17_front_windows", new Vector3(-1.75f, 1.52f, 3.85f), new Vector3(1.55f, .35f, .55f), 62),
                ("18_tool_wall", new Vector3(1.41f, 1.27f, 6.20f), new Vector3(1.41f, 1.26f, 7.37f), 58),
                ("19_nightstand", new Vector3(-2.92f, 1.42f, 4.98f), new Vector3(-3.60f, .84f, 5.46f), 48),
                ("20_washstand", new Vector3(-2.78f, 1.22f, 1.62f), new Vector3(-3.33f, .87f, 1.38f), 48),
            };
            foreach (var shot in aimed)
            {
                camera.fieldOfView = shot.fov;
                camera.transform.position = shot.from;
                camera.transform.LookAt(shot.look);
                Write(camera, Path.Combine(output, shot.name + ".png"));
            }
            // 沿盘面法线俯拍拨盘：核对数字方向、号码盘与指孔的对位和中心卡。
            camera.fieldOfView = 44;
            camera.transform.position = dial + house.Phone.Wheel.up * .21f;
            camera.transform.rotation = Quaternion.LookRotation(-house.Phone.Wheel.up, -phone.forward);
            Write(camera, Path.Combine(output, "15_dial_from_normal.png"));
            Object.DestroyImmediate(camera.gameObject);
            Debug.Log("[RepairmanResidence] Capture done.");
        }

        static void Write(Camera camera, string path)
        {
            const int width = 1920, height = 1080;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(pixels);
            }
        }

        public static void ReviewCandidates()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Neutral asset comparison").transform;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.61f, .63f, .67f);
            var key = Anchor(root, "Neutral key", Vector3.zero).gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.05f;
            key.transform.rotation = Quaternion.Euler(46, -32, 0);
            var camera = Anchor(root, "Review camera", Vector3.zero).gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.20f, .21f, .22f);
            camera.fieldOfView = 39;
            string output = "Logs/VisualAudit/RepairmanResidence/Candidates";
            Directory.CreateDirectory(output);
            string[] ids =
            {
                "WoodenTable_03", "metal_stool_02", "painted_wooden_chair_02", "GreenChair_01", "drawer_cabinet",
                "painted_wooden_cabinet_02", "ClassicNightstand_01", "old_bed_frame", "industrial_pipe_lamp",
                "hanging_industrial_lamp", "vintage_oil_lamp", "vintage_pocket_watch", "mantel_clock_01",
                "magnifying_glass_01", "bench_vice_01", "vintage_wooden_drawer_01", "fancy_picture_frame_02",
                "ornate_mirror_01", "jug_01",
            };
            foreach (string id in ids)
            {
                var model = Prop(root, id, Vector3.zero, id == "WoodenTable_03" ? 180 : 0);
                var bounds = BoundsOf(model);
                float span = bounds.size.magnitude;
                camera.transform.position = bounds.center + new Vector3(-.49f, .29f, -.87f) * span * 1.45f;
                camera.transform.LookAt(bounds.center);
                Write(camera, Path.Combine(output, id + ".png"));
                Object.DestroyImmediate(model);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[RepairmanResidence] Candidate review rendered.");
        }

        sealed class Style
        {
            // 大面墙、地、顶一律哑光、不吃环境反射：探针立方图的面界在光滑面上会显成直线和亮带。
            public readonly Material Wallpaper = NoReflection(Surface("Original wallpaper", Tex + "WallpaperOriginal", "#FFFFFF", .16f, .22f));
            public readonly Material Plaster = NoReflection(Surface("Painted plaster", Tex + "painted_plaster_wall", "#E9E4D8", .14f, .45f));
            public readonly Material Ceiling = NoReflection(Surface("Ceiling plaster", Tex + "Plaster001", "#EFEAE0", .12f, .4f));
            public readonly Material Floor = NoReflection(Surface("Waxed floor planks", Tex + "Planks033B", "#C4B9AA", .34f, .8f));
            public readonly Material Wood = Surface("Oiled joinery", Tex + "Planks023A", "#B59472", .52f, .9f);
            public readonly Material Dark = Surface("Stained dark wood", Tex + "dark_wood", "#8A7362", .5f, .9f);
            public readonly Material Wainscot = Surface("Painted tongue and groove", Tex + "PaintedWood", "#7C9684", .32f, .5f);
            public readonly Material Trim = Surface("Varnished trim", Tex + "PaintedWood", "#6E4A30", .48f, .5f);
            public readonly Material Stone = Surface("Lintel stone", Tex + "Plaster001", "#A8A295", .35f, .35f);
            public readonly Material Curtain = NoReflection(Surface("Wool curtains", Tex + "velour_velvet", "#8A574D", .16f, 1.2f));
            public readonly Material Rug = Surface("Worn rug", Tex + "dirty_carpet", "#C9B49C", .1f, 1.2f);
            public readonly Material Oilcloth = Surface("Bench oilcloth", Tex + "fabric_pattern_05", "#A3AA8E", .42f, .8f);
            public readonly Material Brick = NoReflection(Surface("Brick wall", "Assets/Art/PBR/PolyHaven/brick_wall_07", "#D8CFC4", .14f, .9f));
            public readonly Material Iron = MaterialAt(Art + "Blackened iron.mat", "#2A2724", .42f, .75f);
            public readonly Material Brass = MaterialAt(Art + "Aged brass.mat", "#B08D57", .5f, .9f);
            public readonly Material Enamel = MaterialAt(Art + "Ivory enamel.mat", "#E4DCCB", .55f, 0f);
            public readonly Material Canvas = MaterialAt(Art + "Linen canvas.mat", "#C9BDA6", .1f, 0f);
            public readonly Material Linen = DoubleSided(Surface("Towelling", Tex + "LinenTowel", "#D9D0BE", .2f, .5f));
            public readonly Material Leather = MaterialAt(Art + "Dark leather.mat", "#5A4030", .3f, 0f);
            public readonly Material Slate = NoReflection(DoubleSided(MaterialAt(Art + "Slate roof.mat", "#4A4C50", .1f, .1f)));
            public readonly Material Window = Glass();
            public readonly Material Cobalt = MaterialAt(Art + "Cobalt enamel.mat", "#1F3C74", .55f, 0f);
            public readonly Material ToolBoard = NoReflection(Surface("Painted tool board", Tex + "PaintedWood", "#B3B8A7", .24f, .5f));
            public readonly Material Cobble = NoReflection(Surface("Cobbled street", "Assets/Art/PBR/PolyHaven/cobblestone_pavement", "#C9C4BC", .2f, 1f));
            public readonly Material NightGlass = MaterialAt(Art + "Distant window.mat", "#232A30", .6f, .3f);
            public readonly Material Paint = Require<Material>("Assets/Art/Environment/EnvKit/Materials/Env_Paint_DoorGreen.mat");
        }

        static Material DoubleSided(Material material)
        {
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_DOUBLE_SIDED_NORMALS");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material NoReflection(Material material)
        {
            SetKeyword(material, "_ENVIRONMENTREFLECTIONS_OFF", true);
            EditorUtility.SetDirty(material);
            return material;
        }

        // 住所自己的一份窗玻璃，比公共玻璃粗一些：窗上不再映出灯的白点。
        static Material Glass()
        {
            var glass = MaterialAt(Art + "Window glass.mat", "#26302F", .42f, 0f);
            Color tint = glass.color;
            tint.a = .30f;
            glass.color = tint;
            glass.SetFloat("_Surface", 1);
            glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0);
            glass.renderQueue = (int)RenderQueue.Transparent;
            SetKeyword(glass, "_SURFACE_TYPE_TRANSPARENT", true);
            // 玻璃上不留灯的镜面高光。站在吊灯下看北窗时，那盏灯在高光里的镜像正好落在下扇玻璃上，
            // 被粗玻璃摊成一团乳白，看上去像玻璃蒙了雾。环境反射照旧，玻璃不至于像开着的洞。
            SetKeyword(glass, "_SPECULARHIGHLIGHTS_OFF", true);
            return glass;
        }

        // 电话簿封皮原先是一块素色板：铺一层中性布纹，近看才像布。
        static void Weave(Material material)
        {
            material.SetTexture("_BaseMap", Require<Texture2D>(Tex + "LinenTowel/Color.jpg"));
            SetNormal(material, Tex + "LinenTowel/NormalGL.jpg", .45f);
            material.SetFloat("_Smoothness", .12f);
            EditorUtility.SetDirty(material);
        }

        static void BuildEnvelope(RepairmanResidence house, Transform root, Style s)
        {
            var zones = new (float, float, Material)[] { (0f, Dado, s.Wainscot), (Dado, Rail, s.Wallpaper), (Rail, Height, s.Plaster) };
            // 楼板和顶板的外缘收在四面的砖皮里，不然立面上会露出一圈木边。
            TiledBox(root, "Floor", new Vector3(8.40f, .165f, 7.756f), new Vector3(0, -.0835f, 3.75f), s.Floor, FloorTile);
            TiledBox(root, "Ceiling", new Vector3(8.40f, .18f, 7.756f), new Vector3(0, Height + .09f, 3.75f), s.Ceiling, 2f);
            // 外皮：墙盒内外同材质，室外这层薄砖皮让房子从街上、从窗外看都是砖砌立面；上面是双坡屋面。
            var skin = new (float, float, Material)[] { (0f, Height + .16f, s.Brick) };
            Wall(root, "Outside brick skin", true, 7.628f, .026f, -4.205f, 4.205f, skin, 1f,
                (-.22f, .72f, 1.03f, 2.43f), (2.06f, 3.48f, 1.24f, 2.23f));
            Wall(root, "Outside brick skin", true, -.128f, .026f, -4.205f, 4.205f, skin, 1f, (.15f, 1.25f, 0f, 2.22f),
                (-2.95f, -1.85f, 1f, 2.3f), (1.95f, 3.05f, 1f, 2.3f));
            Wall(root, "Outside brick skin", false, 4.205f, .026f, -.14f, 7.64f, skin, 1f);
            Wall(root, "Outside brick skin", false, -4.205f, .026f, -.14f, 7.64f, skin, 1f, (1.35f, 2.55f, 1f, 2.3f));
            Roof(root, s);

            Wall(root, "North wall", true, 7.5f, .23f, -4.19f, 4.19f, zones, 1f,
                (-.22f, .72f, 1.03f, 2.43f), (2.06f, 3.48f, 1.24f, 2.23f));
            Wall(root, "South wall", true, 0, .23f, -4.19f, 4.19f, zones, 1f, (.15f, 1.25f, 0, 2.22f),
                (-2.95f, -1.85f, 1f, 2.3f), (1.95f, 3.05f, 1f, 2.3f));
            Wall(root, "East wall", false, 4.07f, .24f, 0, 7.5f, zones, 1f);
            Wall(root, "West wall", false, -4.07f, .24f, 0, 7.5f, zones, 1f, (1.35f, 2.55f, 1f, 2.3f));
            Wall(root, "Sleeping alcove wall", false, -1.52f, .16f, 5.385f, 7.385f, zones, 1f);
            TiledBox(root, "Alcove newel post", new Vector3(.19f, Height, .12f), new Vector3(-1.52f, Height * .5f, 5.37f), s.Trim, .8f);
            TiledBox(root, "Alcove low partition", new Vector3(1.30f, .85f, .13f), new Vector3(-3.28f, .425f, 4.47f), s.Wainscot, 1f);
            TiledBox(root, "Alcove partition cap", new Vector3(1.33f, .05f, .18f), new Vector3(-3.28f, .875f, 4.47f), s.Dark, .8f, false);

            // 踢脚、护墙板压顶、挂镜线、檐口线：门洞、炉膛墙处断开。
            var runs = new (bool alongX, float face, float side, float from, float to)[]
            {
                (true, 7.385f, -1, -3.95f, 3.95f), (true, .115f, 1, -3.95f, .15f), (true, .115f, 1, 1.25f, 3.95f),
                (false, 3.95f, -1, .135f, 1.72f), (false, 3.95f, -1, 2.58f, 7.365f), (false, -3.95f, 1, .135f, 7.365f),
                (false, -1.44f, 1, 5.44f, 7.34f), (false, -1.60f, -1, 5.44f, 7.34f),
            };
            foreach (var run in runs)
            {
                float skirting = run.face + run.side * .01f, cap = run.face + run.side * .0225f, rail = run.face + run.side * .02f;
                Trim(root, "Skirting", run.alongX, skirting, run.from, run.to, .065f, .13f, .02f, s.Trim);
                Trim(root, "Dado cap", run.alongX, cap, run.from, run.to, Dado + .018f, .036f, .045f, s.Trim);
                Trim(root, "Picture rail", run.alongX, rail, run.from, run.to, Rail + .022f, .044f, .04f, s.Trim);
                Trim(root, "Cornice", run.alongX, run.face + run.side * .028f, run.from, run.to, Height - .05f, .10f, .056f, s.Ceiling);
            }

            SashWindow(root, "Communications window", new Vector3(.25f, 1.03f, 7.5f), 0, .94f, 1.40f, s, .24f, .05f);
            SashWindow(root, "Workbench window", new Vector3(2.77f, 1.24f, 7.5f), 0, 1.42f, .99f, s, 0, .05f);
            SashWindow(root, "Living corner window", new Vector3(-4.07f, 1f, 1.95f), -90, 1.20f, 1.30f, s, 0, .02f);
            SashWindow(root, "Front window west", new Vector3(-2.40f, 1f, 0), 180, 1.10f, 1.30f, s, 0, .05f);
            SashWindow(root, "Front window east", new Vector3(2.50f, 1f, 0), 180, 1.10f, 1.30f, s, 0, .05f);
            house.FrontDoor = Door(root, s);
            house.Entry = Anchor(house.transform, "Anchor_Entry", new Vector3(.70f, .018f, -.31f));
            house.Entry.rotation = Quaternion.Euler(0, 180, 0);
            TiledBox(root, "Threshold", new Vector3(1.10f, .03f, .34f), new Vector3(.70f, .015f, -.04f), s.Dark, .8f, false);
            TiledBox(root, "Door mat", new Vector3(.86f, .012f, .52f), new Vector3(.70f, .006f, .42f), s.Rug, .9f, false);
            TiledBox(root, "Doorstep", new Vector3(1.30f, .10f, .46f), new Vector3(.70f, -.08f, -.36f), s.Stone, .8f);
            TiledBox(root, "Door lintel", new Vector3(1.34f, .16f, .10f), new Vector3(.70f, 2.30f, -.165f), s.Stone, .8f, false);
            TiledBox(root, "Door canopy", new Vector3(1.62f, .07f, .46f), new Vector3(.70f, 2.52f, -.36f), s.Trim, .8f, false);
        }

        // 双坡屋面：屋脊沿 X 走向，两端是砖砌山墙；檐口和山墙顶都外挑，石板瓦材质双面。
        static void Roof(Transform root, Style s)
        {
            const float eave = Height + .18f, rise = 1.75f, overhang = .45f;
            float x0 = -4.19f - overhang, x1 = 4.19f + overhang, z0 = -.17f - overhang, z1 = 7.67f + overhang, ridge = 3.75f;
            Vector3 northRun = Vector3.Normalize(new Vector3(0, rise, ridge - z1)), southRun = Vector3.Normalize(new Vector3(0, rise, ridge - z0));
            Vector2 AlongNorth(Vector3 p) => new Vector2(p.x, Vector3.Dot(p - new Vector3(0, eave, z1), northRun)) / 1.4f;
            Vector2 AlongSouth(Vector3 p) => new Vector2(p.x, Vector3.Dot(p - new Vector3(0, eave, z0), southRun)) / 1.4f;
            void Skin(string name, Material mat, Func<Vector3, Vector2> project,
                params (Vector3 a, Vector3 b, Vector3 c, Vector3 d)[] quads)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root, false);
                part.GetComponent<MeshFilter>().sharedMesh = Quads(project, quads);
                part.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            Skin("Slate roof slopes", s.Slate, AlongNorth,
                (new Vector3(x0, eave, z1), new Vector3(x1, eave, z1), new Vector3(x1, eave + rise, ridge), new Vector3(x0, eave + rise, ridge)));
            Skin("Slate roof slopes", s.Slate, AlongSouth,
                (new Vector3(x1, eave, z0), new Vector3(x0, eave, z0), new Vector3(x0, eave + rise, ridge), new Vector3(x1, eave + rise, ridge)));
            Vector2 Upright(Vector3 p) => new Vector2(p.z, p.y);
            Skin("Brick gables", s.Brick, Upright,
                (new Vector3(-4.205f, Height, -.14f), new Vector3(-4.205f, Height, 7.63f), new Vector3(-4.205f, Height + rise, ridge), new Vector3(-4.205f, Height + rise, ridge)),
                (new Vector3(4.205f, Height, 7.63f), new Vector3(4.205f, Height, -.14f), new Vector3(4.205f, Height + rise, ridge), new Vector3(4.205f, Height + rise, ridge)));
            // 山墙封檐板：盖住山墙斜边与屋面底面之间那道缝。
            foreach (float x in new[] { -4.19f, 4.19f })
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 foot = new Vector3(x, Height, 3.75f + side * 3.90f), head = new Vector3(x, Height + rise, 3.75f);
                    Vector3 along = Vector3.Normalize(head - foot), outward = Vector3.Cross(side > 0 ? Vector3.right : Vector3.left, along);
                    var board = TiledBox(root, "Bargeboard", new Vector3(.07f, .24f, Vector3.Distance(foot, head)),
                        (foot + head) * .5f + outward * .09f, s.Trim, .8f, false);
                    board.transform.rotation = Quaternion.LookRotation(along, outward);
                }
            foreach (float z in new[] { z1, z0 })
                TiledBox(root, "Fascia", new Vector3(x1 - x0, .18f, .05f), new Vector3(0, eave - .02f, z), s.Trim, .8f, false);
            // 檐底封板：从墙皮铺到封檐板，盖住顶板的端面。
            foreach (float z in new[] { 7.67f + (overhang - .02f) * .5f, -.17f - (overhang - .02f) * .5f })
                TiledBox(root, "Eaves soffit", new Vector3(x1 - x0, .02f, overhang + .04f), new Vector3(0, eave - .03f, z), s.Trim, .8f, false);
            foreach (float x in new[] { 4.19f + (overhang - .02f) * .5f, -4.19f - (overhang - .02f) * .5f })
                TiledBox(root, "Eaves soffit", new Vector3(overhang + .04f, .02f, z1 - z0), new Vector3(x, eave - .03f, 3.75f), s.Trim, .8f, false);
        }

        // 任意朝向的四边形，顶点按 cross(b - a, c - a) 朝外的顺序给出；UV 由调用方的投影函数给出，按世界坐标量取。
        static Mesh Quads(Func<Vector3, Vector2> project, params (Vector3 a, Vector3 b, Vector3 c, Vector3 d)[] quads)
        {
            var vertices = new Vector3[quads.Length * 4];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[quads.Length * 6];
            for (int i = 0; i < quads.Length; i++)
            {
                Vector3[] corners = { quads[i].a, quads[i].b, quads[i].c, quads[i].d };
                for (int k = 0; k < 4; k++)
                {
                    vertices[i * 4 + k] = corners[k];
                    uv[i * 4 + k] = project(corners[k]);
                }
                for (int k = 0; k < 6; k++)
                    triangles[i * 6 + k] = i * 4 + Corners[k];
            }
            var mesh = new Mesh { name = "Quads " + Built.Count };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Built.Add(mesh);
            return mesh;
        }

        // 沿 X 或 Z 轴的一段墙：竖向分区各用一种材质，挖掉门窗洞口。
        // 先按洞口的上下沿把分区切成横条，每条里只做左右分段，洞口上下的墙才补得完整。
        static void Wall(Transform root, string name, bool alongX, float at, float thickness, float from, float to,
            (float y0, float y1, Material mat)[] zones, float tile, params (float a0, float a1, float y0, float y1)[] holes)
        {
            foreach (var zone in zones)
            {
                var cuts = holes.Where(h => h.y0 < zone.y1 && h.y1 > zone.y0).ToList();
                float[] levels = new[] { zone.y0, zone.y1 }.Concat(cuts.SelectMany(h => new[] { h.y0, h.y1 }))
                    .Where(y => y > zone.y0 && y < zone.y1).Distinct().OrderBy(y => y).ToArray();
                float bottom = zone.y0;
                foreach (float top in levels.Append(zone.y1))
                {
                    float start = from;
                    foreach (var cut in cuts.Where(h => h.y0 <= bottom && h.y1 >= top).OrderBy(h => h.a0))
                    {
                        if (cut.a0 > start) Segment(start, Mathf.Min(cut.a0, to), bottom, top);
                        start = Mathf.Max(start, cut.a1);
                    }
                    if (to > start) Segment(start, to, bottom, top);
                    bottom = top;
                }

                void Segment(float a, float b, float y0, float y1)
                {
                    Vector3 size = alongX ? new Vector3(b - a, y1 - y0, thickness) : new Vector3(thickness, y1 - y0, b - a);
                    Vector3 centre = alongX ? new Vector3((a + b) * .5f, (y0 + y1) * .5f, at)
                        : new Vector3(at, (y0 + y1) * .5f, (a + b) * .5f);
                    TiledBox(root, name, size, centre, zone.mat, tile);
                }
            }
        }

        static void Trim(Transform root, string name, bool alongX, float at, float from, float to, float y, float height, float depth, Material mat)
        {
            Vector3 size = alongX ? new Vector3(to - from, height, depth) : new Vector3(depth, height, to - from);
            Vector3 centre = alongX ? new Vector3((from + to) * .5f, y, at) : new Vector3(at, y, (from + to) * .5f);
            TiledBox(root, name, size, centre, mat, .6f, false);
        }

        // 推拉窗：原点在洞口中线与窗台高的交点，局部 +Z 朝室外。
        static void SashWindow(Transform root, string name, Vector3 centre, float yaw, float width, float height, Style s, float raised, float curtainBottom)
        {
            var w = Anchor(root, name, centre);
            w.rotation = Quaternion.Euler(0, yaw, 0);
            // 部件坐标都写在窗自己的局部坐标里（原点是洞口中线与窗台高的交点，+Z 朝室外）。
            GameObject Part(string part, Vector3 size, Vector3 local, Material mat, float tile = 1f, bool collision = true) =>
                TiledBox(w, part, size, w.TransformPoint(local), mat, tile, collision);
            float half = width * .5f, wall = .23f, inner = -wall * .5f - .011f, f = .038f;
            Part("Reveal lining", new Vector3(.018f, height, wall), new Vector3(-half + .009f, height * .5f, 0), s.Dark, .6f, false);
            Part("Reveal lining", new Vector3(.018f, height, wall), new Vector3(half - .009f, height * .5f, 0), s.Dark, .6f, false);
            Part("Reveal head", new Vector3(width, .018f, wall), new Vector3(0, height - .009f, 0), s.Dark, .6f, false);
            Part("Window stool", new Vector3(width + .20f, .035f, .27f), new Vector3(0, -.0175f, -.115f), s.Dark, .8f);
            Part("Window apron", new Vector3(width + .06f, .085f, .02f), new Vector3(0, -.078f, inner + .01f), s.Dark, .8f, false);
            foreach (float side in new[] { -1f, 1f })
                Part("Window casing", new Vector3(.085f, height + .085f, .022f), new Vector3(side * (half + .0425f), (height + .085f) * .5f, inner), s.Dark, .8f, false);
            Part("Window casing head", new Vector3(width + .17f, .085f, .022f), new Vector3(0, height + .0425f, inner), s.Dark, .8f, false);
            Part("Sill board", new Vector3(width, .04f, .13f), new Vector3(0, .02f, .02f), s.Dark, .8f, false);
            Part("Stone lintel", new Vector3(width + .26f, .15f, .09f), new Vector3(0, height + .075f, wall * .5f + .03f), s.Stone, .8f, false);
            Part("Stone sill", new Vector3(width + .18f, .08f, .16f), new Vector3(0, -.04f, wall * .5f + .055f), s.Stone, .8f, false);
            foreach (float side in new[] { -1f, 1f })
                Part("Jamb", new Vector3(.04f, height, .10f), new Vector3(side * (half - .02f), height * .5f, .02f), s.Dark, .6f, false);

            void Sash(string part, float y0, float y1, float z)
            {
                float span = width - .08f, sh = y1 - y0, cy = (y0 + y1) * .5f;
                foreach (float side in new[] { -1f, 1f })
                    Part(part + " stile", new Vector3(f, sh, .028f), new Vector3(side * (span * .5f - f * .5f), cy, z), s.Dark, .6f, false);
                foreach (float y in new[] { y0 + f * .5f, y1 - f * .5f })
                    Part(part + " rail", new Vector3(span - 2 * f, f, .028f), new Vector3(0, y, z), s.Dark, .6f, false);
                Part(part + " vertical muntin", new Vector3(.016f, sh - 2 * f, .018f), new Vector3(0, cy, z), s.Dark, .6f, false);
                Part(part + " horizontal muntin", new Vector3(span - 2 * f, .016f, .018f), new Vector3(0, cy, z), s.Dark, .6f, false);
                var glazing = Part(part + " glazing", new Vector3(span - 2 * f + .02f, sh - 2 * f + .02f, .004f), new Vector3(0, cy, z), s.Window, 1f, false);
                glazing.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Part(part + " sash lift", new Vector3(.06f, .012f, .02f), new Vector3(0, y0 + f * .5f, z - .022f), s.Brass, 1f, false);
            }
            Sash("Upper sash", height * .5f - .03f, height - .04f, .045f);
            Sash("Lower sash", .04f + raised, height * .5f + .03f + raised, -.005f);
            Anchor(w, "Window blocking", w.TransformPoint(new Vector3(0, height * .5f, 0))).gameObject.AddComponent<BoxCollider>().size = new Vector3(width, height, .06f);

            float bottom = curtainBottom, top = height + .30f, drop = top - bottom;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half + .15f);
                var panel = Part("Curtain", new Vector3(.24f, drop, .07f), new Vector3(x, bottom + drop * .5f, inner - .085f), s.Curtain, .5f, false);
                panel.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Part("Curtain fold", new Vector3(.11f, drop - .02f, .05f), new Vector3(x - side * .07f, bottom + drop * .5f, inner - .13f), s.Curtain, .5f, false)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Part("Curtain rod", new Vector3(width + .62f, .022f, .022f), new Vector3(0, top + .03f, inner - .10f), s.Brass, 1f, false);
        }

        static HouseDoor Door(Transform root, Style s)
        {
            var hinge = Anchor(root, "Entrance door hinge", new Vector3(.15f, .015f, .03f));
            Vector3 at = hinge.position;
            TiledBox(hinge, "Door solid leaf", new Vector3(1.066f, 2.18f, .074f), at + new Vector3(.54f, 1.09f, 0), s.Paint, 1f);
            foreach (float x in new[] { .075f, .99f })
                TiledBox(hinge, "Door stile", new Vector3(.133f, 2.15f, .025f), at + new Vector3(x, 1.085f, .045f), s.Dark, .8f, false);
            foreach (float y in new[] { .11f, .95f, 1.31f, 2.09f })
                TiledBox(hinge, "Door rail", new Vector3(.89f, .102f, .023f), at + new Vector3(.53f, y, .043f), s.Dark, .8f, false);
            TiledBox(hinge, "Door upper panel", new Vector3(.80f, .68f, .012f), at + new Vector3(.53f, 1.70f, .038f), s.Dark, .8f, false);
            TiledBox(hinge, "Door lower panel", new Vector3(.80f, .26f, .012f), at + new Vector3(.53f, .63f, .038f), s.Dark, .8f, false);
            foreach (float side in new[] { -1f, 1f })
            {
                TiledBox(hinge, "Lever handle", new Vector3(.105f, .025f, .042f), at + new Vector3(.94f, 1.03f, side * .065f), s.Brass, 1f, false);
                TiledBox(hinge, "Handle backplate", new Vector3(.03f, .11f, .012f), at + new Vector3(.965f, 1.03f, side * .042f), s.Brass, 1f, false);
            }
            foreach (float x in new[] { .104f, 1.296f })
                TiledBox(root, "Door casing", new Vector3(.092f, 2.27f, .026f), new Vector3(x, 1.135f, .102f), s.Dark, .8f, false);
            TiledBox(root, "Door head trim", new Vector3(1.284f, .092f, .026f), new Vector3(.70f, 2.266f, .102f), s.Dark, .8f, false);
            // 洞口比门扇大一圈：门樘的边梃和头压住门扇边缘，不然关着门也漏光。
            foreach (float x in new[] { .164f, 1.234f })
                TiledBox(root, "Door jamb", new Vector3(.028f, 2.22f, .21f), new Vector3(x, 1.11f, 0), s.Dark, .8f, false);
            TiledBox(root, "Door jamb head", new Vector3(1.10f, .03f, .21f), new Vector3(.70f, 2.205f, 0), s.Dark, .8f, false);
            foreach (float x in new[] { .104f, 1.296f })
                TiledBox(root, "Door casing", new Vector3(.092f, 2.27f, .026f), new Vector3(x, 1.135f, -.154f), s.Dark, .8f, false);
            var door = hinge.gameObject.AddComponent<HouseDoor>();
            door.Leaf = hinge;
            door.OpenAngle = -99;
            return door;
        }

        static void Dress(RepairmanResidence house, Transform t, Style s)
        {
            // —— 工作区（北墙右窗下）
            var bench = Model(t, "RepairBench", new Vector3(2.35f, 0, 6.91f), 180, s);
            TimberCollider(t, "Workbench blocking volume", new Vector3(2.35f, .47f, 6.91f), new Vector3(1.85f, .93f, .75f));
            TiledBox(t, "Bench oilcloth", new Vector3(.70f, .004f, .52f), new Vector3(1.98f, .935f, 6.80f), s.Oilcloth, .62f, false);
            TiledBox(t, "Tool leather mat", new Vector3(.36f, .005f, .28f), new Vector3(2.52f, .936f, 6.66f), s.Leather, 1f, false);
            AddCollider(Prop(t, "bench_vice_01", new Vector3(3.02f, .933f, 6.66f), 30));
            Model(t, "WatchParts", new Vector3(2.34f, .941f, 6.71f), 14, s);
            Prop(t, "vintage_pocket_watch", new Vector3(2.16f, .939f, 6.86f), 24, 1f, -90);
            Prop(t, "magnifying_glass_01", new Vector3(2.80f, .934f, 7.08f), 168);
            Prop(t, "wooden_hammer_01", new Vector3(1.83f, .939f, 7.14f), 63, 1f, 90);
            Prop(t, "vintage_hand_drill", new Vector3(2.94f, .933f, 7.10f), 68, 1f, 90);
            Prop(t, "combination_wrench", new Vector3(2.64f, .942f, 6.76f), 74);
            Prop(t, "oil_tin", new Vector3(3.18f, .934f, 7.16f), 200);
            ToolWall(t, bench, s);
            AddCollider(Prop(t, "metal_stool_02", new Vector3(2.02f, 0, 6.08f), 200));
            var drawers = AddCollider(Prop(t, "vintage_wooden_drawer_01", new Vector3(3.45f, 0, 4.84f), -90));
            AddCollider(Prop(t, "drawer_cabinet", new Vector3(3.70f, 0, 3.52f), -90, .78f));
            float drawersTop = BoundsOf(drawers).max.y;
            Prop(t, "medical_box", new Vector3(3.40f, drawersTop, 4.70f), -90);
            Prop(t, "mantel_clock_01", new Vector3(3.44f, drawersTop, 5.06f), -100);
            TiledBox(t, "Workbench reference shelf", new Vector3(.30f, .043f, 1.11f), new Vector3(3.81f, 1.25f, 5.23f), s.Dark, .8f);
            Prop(t, "book_encyclopedia_set_01", new Vector3(3.80f, 1.272f, 5.30f), 90, .43f);
            Prop(t, "industrial_wall_sconce", new Vector3(3.76f, 1.50f, 7.34f), 0, .9f);
            var crate = AddCollider(Prop(t, "wooden_crate_01", new Vector3(1.14f, 0, 6.99f), 92, .9f));
            Prop(t, "metal_toolbox", new Vector3(1.14f, BoundsOf(crate).max.y - .004f, 6.97f), 100);

            // —— 炉子与烟道（东墙南段）
            var stove = AddCollider(Prop(t, "barrel_stove", new Vector3(3.38f, 0, 2.15f), -90, .85f));
            TiledBox(t, "Hearth bricks", new Vector3(.97f, .041f, .73f), new Vector3(3.32f, .020f, 2.15f), s.Brick, .9f, false);
            TiledBox(t, "Chimney breast", new Vector3(.34f, Height, .86f), new Vector3(3.78f, Height * .5f, 2.15f), s.Brick, .9f);
            // 烟道：从炉顶竖起，到高处折成水平，伸进烟囱垛。
            Bounds firebox = BoundsOf(stove);
            float flueX = firebox.center.x, elbow = firebox.max.y + .60f;
            Pipe(t, "Stove flue riser", new Vector3(flueX, firebox.max.y - .06f, 2.15f), new Vector3(flueX, elbow + .07f, 2.15f), .07f, s.Iron);
            Pipe(t, "Stove flue elbow", new Vector3(flueX, elbow, 2.15f), new Vector3(3.64f, elbow, 2.15f), .07f, s.Iron);
            // 立管顶上收一个略粗的盖：不然看上去像一截管子停在半空。
            Pipe(t, "Stove flue cap", new Vector3(flueX, elbow + .07f, 2.15f), new Vector3(flueX, elbow + .098f, 2.15f), .086f, s.Iron);

            // —— 通信区（北墙左窗下）
            var desk = AddCollider(Prop(t, "WoodenTable_03", new Vector3(.25f, 0, 7.07f), 180));
            float top = BoundsOf(desk).max.y;
            Dull(desk, .12f);
            BuildCommunications(house, t, top, s);
            // 椅子推到桌子左端、朝向桌面：不挡拨号近景，也不闯进通信区的机位。
            AddCollider(Prop(t, "painted_wooden_chair_02", new Vector3(-1.10f, 0, 6.56f), 196));

            // —— 睡眠角（西北）
            P1HotelFurnishings.DressBed(t, new Vector3(-2.84f, 0, 6.28f), MaterialAt(Art + "Bed linen.mat", "#D9D2C2", .15f, 0f), s.Canvas, s.Leather);
            TiledBox(t, "Bedside rug", new Vector3(1.30f, .012f, 1.05f), new Vector3(-2.45f, .006f, 5.28f), s.Rug, 1.3f, false);
            var nightstand = AddCollider(Prop(t, "ClassicNightstand_01", new Vector3(-3.62f, 0, 5.42f), 90));
            float nightTop = BoundsOf(nightstand).max.y;
            // 旅馆那套摆放函数里的 scale 不是直接倍数：0.95 是一盏 76 cm 高、28 cm 宽的大油灯，42 cm 深的床头桌上放不下别的。
            var bedsideLamp = Prop(t, "vintage_oil_lamp", new Vector3(-3.66f, nightTop, 5.52f), 25, .62f);
            var clock = Prop(t, "alarm_clock_01", new Vector3(-3.48f, nightTop, 5.56f), 112);
            // 这件资产是并排的一本摊开、一本合上。床头桌上只放合上的那本：摊开的宽 36 cm，半个悬在桌角外，还压在灯座底下。
            var notebook = Prop(t, "binder_notebook", new Vector3(-3.60f, nightTop, 5.30f), 98, .72f);
            foreach (var open in notebook.GetComponentsInChildren<Transform>().Where(node => node != notebook.transform
                && node.name.StartsWith("binder_notebook", StringComparison.Ordinal) && !node.name.StartsWith("binder_notebook_closed", StringComparison.Ordinal)).ToArray())
                Object.DestroyImmediate(open.gameObject);
            Bounds lying = BoundsOf(notebook);
            notebook.transform.position += new Vector3(-3.60f, nightTop + .001f, 5.30f) - new Vector3(lying.center.x, lying.min.y, lying.center.z);
            KeepOnTop("床头桌", BoundsOf(nightstand), ("油灯", BoundsOf(bedsideLamp)), ("闹钟", BoundsOf(clock)), ("笔记本", BoundsOf(notebook)));
            Debug.Log($"[RepairmanResidence] bedside: table {BoundsOf(nightstand)} lamp {BoundsOf(bedsideLamp)} clock {BoundsOf(clock)} notebook {BoundsOf(notebook)}");
            var picture = Mount(t, "fancy_picture_frame_02", new Vector3(-2.55f, 1.62f, 7.3f), Quaternion.Euler(0, 180, 0), .62f);
            picture.transform.position += Vector3.back * (BoundsOf(picture).min.z - 7.325f);

            // —— 西墙：衣柜、围裙、洗漱架
            var wardrobe = AddCollider(Prop(t, "painted_wooden_cabinet_02", new Vector3(-3.66f, 0, 3.62f), 90, .80f));
            // 皮箱沿用旅馆那份偏暗的染色，在背光的地方会成一块黑方块：换成住所自己的浅色皮革。
            var suitcase = Prop(t, "vintage_suitcase", new Vector3(-3.72f, BoundsOf(wardrobe).max.y - .01f, 3.70f), 98, .62f);
            foreach (var render in suitcase.GetComponentsInChildren<MeshRenderer>())
                render.sharedMaterials = render.sharedMaterials.Select(source =>
                {
                    var leather = MaterialAt(Art + "Suitcase leather.mat", "#F4E9DA", .2f, 0f);
                    leather.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                    string bump = AssetDatabase.GetAssetPath(source.GetTexture("_BumpMap"));
                    if (!string.IsNullOrEmpty(bump)) SetNormal(leather, bump, .6f);
                    EditorUtility.SetDirty(leather);
                    return leather;
                }).ToArray();
            DressShelves(t, wardrobe, suitcase, s);
            var stand = Model(t, "Washstand", new Vector3(-3.34f, 0, 1.39f), 90, s);
            TimberCollider(t, "Washstand collision", new Vector3(-3.34f, .43f, 1.39f), new Vector3(.48f, .86f, .62f));
            // 手工模型里的盆是一块实心白圆饼，壶是没有把手的白圆筒。壶换成外采的彩绘水壶，盆在生成器里车削一只有盆膛的。
            Transform Part(string name) => stand.GetComponentsInChildren<Transform>().Single(node => node.name == name);
            Vector3 basinAt = BoundsOf(Part("Basin outside").gameObject).center;
            float standTop = BoundsOf(Part("Washed timber top").gameObject).max.y;
            foreach (string name in new[] { "Basin interior", "Basin outside", "Rolled blue basin rim", "Water jug", "Pitcher handle" })
                Object.DestroyImmediate(Part(name).gameObject);
            Basin(t, new Vector3(basinAt.x, standTop, basinAt.z), s);
            // 镜子原先挂在这扇窗和衣柜之间：从屋里看，一半被窗帘挡住、一半被衣柜挡住。改挂南墙西端的空墙。
            Mount(t, "ornate_mirror_01", new Vector3(-3.48f, 1.52f, .15f), Quaternion.identity, 1f);
            Prop(t, "jug_01", new Vector3(-3.44f, standTop + .0005f, 1.22f), 70);
            TiledBox(t, "Towel rail", new Vector3(.02f, .02f, .36f), new Vector3(-3.885f, 1.36f, .80f), s.Brass, 1f, false);
            foreach (float z in new[] { .63f, .97f })
                TiledBox(t, "Towel rail bracket", new Vector3(.065f, .018f, .018f), new Vector3(-3.9175f, 1.36f, z), s.Brass, 1f, false);
            DrapedCloth(t, "Hanging dry towel", new Vector2(-3.885f, 1.36f), .65f, .30f, .42f, .20f, s.Linen);
            AddCollider(Prop(t, "wicker_basket_01", new Vector3(-3.20f, 0, .70f), 24));
            AddCollider(Prop(t, "rubber_boots", new Vector3(1.58f, 0, .36f), 196, .9f));

            // —— 生活角（西南）
            // 扶手椅离开洗漱架前的位置，挪到炉边地毯上，面朝炉子；边桌跟着放到椅子手边。
            AddCollider(Prop(t, "GreenChair_01", new Vector3(-2.95f, 0, 2.38f), 36));
            var sideTable = AddCollider(Prop(t, "side_table_01", new Vector3(-2.02f, 0, 2.16f), 8));
            float teaTop = BoundsOf(sideTable).max.y;
            Prop(t, "brass_pot_01", new Vector3(-2.02f, teaTop, 2.18f), 0, .45f);
            TiledBox(t, "Hearth rug", new Vector3(1.50f, .012f, 1.05f), new Vector3(-2.30f, .006f, 2.25f), s.Curtain, 1.5f, false);

            // —— 吊灯
            var pendant = Prop(t, "hanging_industrial_lamp", new Vector3(.25f, 1.70f, 6.60f), 0, .86f);
            pendant.transform.position += Vector3.up * (Height - .14f - BoundsOf(pendant).max.y);

            house.Spawn = View(house.transform, "Anchor_Spawn", new Vector3(-.48f, .015f, 2.05f), new Vector3(1.25f, .015f, 6.2f));
            house.WorkbenchView = View(house.transform, "QA workbench", new Vector3(1.60f, 1.56f, 5.58f), new Vector3(2.39f, 1.17f, 6.90f));
            house.DeskView = View(house.transform, "QA communications", new Vector3(-.66f, 1.57f, 5.52f), new Vector3(.20f, .96f, 6.91f));
            house.BedView = View(house.transform, "QA sleeping alcove", new Vector3(-1.88f, 1.57f, 4.71f), new Vector3(-2.85f, .77f, 6.80f));
            house.WashView = View(house.transform, "QA washstand", new Vector3(-1.75f, 1.50f, 1.25f), new Vector3(-3.60f, 1.00f, 1.05f));
            house.WindowView = View(house.transform, "QA window", new Vector3(.27f, 1.61f, 6.63f), new Vector3(.42f, 1.83f, 9.85f));
        }

        // 搭在横杆上的毛巾：后襟、杆上的一段圆弧、前襟连成一张带竖褶的布。平铺的盒子看上去像一块白板。
        // rail 是横杆的截面圆心（父节点的 x、y），布从 from 起沿 z 铺开 width。
        static GameObject DrapedCloth(Transform parent, string name, Vector2 rail, float from, float width, float front, float back, Material mat)
        {
            const int along = 30, down = 24, tile = 3;
            const float radius = .017f, pitch = .062f;
            float arc = back + Mathf.PI * radius + front;
            var vertices = new Vector3[(along + 1) * (down + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[along * down * 6];
            for (int i = 0; i <= along; i++)
            {
                float z = (float)i / along * width;
                // 竖褶越到下摆越深。前襟只朝屋里鼓：褶出去的布走的路长，下摆就短一截。
                float fold = Mathf.Sin(z / pitch * Mathf.PI * 2f) * .5f + .5f;
                for (int j = 0; j <= down; j++)
                {
                    float u = (float)j / down * arc, x, y, drop;
                    if (u < back)
                    {
                        x = -radius; y = -back + u; drop = -1f;
                    }
                    else if (u < back + Mathf.PI * radius)
                    {
                        float angle = Mathf.PI - (u - back) / radius;
                        x = Mathf.Cos(angle) * radius; y = Mathf.Sin(angle) * radius; drop = 0f;
                    }
                    else
                    {
                        drop = u - back - Mathf.PI * radius;
                        x = radius; y = -drop;
                    }
                    if (drop > 0f)
                    {
                        float depth = fold * .036f * Mathf.Pow(drop / front, .7f);
                        x += depth; y -= depth * .5f;
                    }
                    else if (drop < 0f)
                        x -= fold * .010f * (back - u) / back;
                    int index = i * (down + 1) + j;
                    vertices[index] = new Vector3(x, y, z);
                    uv[index] = new Vector2(z * tile, u * tile);
                }
            }
            int n = 0;
            for (int i = 0; i < along; i++)
                for (int j = 0; j < down; j++)
                {
                    int a = i * (down + 1) + j, b = a + down + 1;
                    triangles[n++] = a; triangles[n++] = b; triangles[n++] = a + 1;
                    triangles[n++] = b; triangles[n++] = b + 1; triangles[n++] = a + 1;
                }
            var mesh = new Mesh { name = name + " " + Built.Count };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Built.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(rail.x, rail.y, from);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // 衣柜的几层架子原来空着，不像有人住：最下面放得下的一层平放皮箱，其余每层叠一摞布，最上层再立一排书。
        static void DressShelves(Transform t, GameObject wardrobe, GameObject suitcase, Style s)
        {
            var shelves = ShelfTops(wardrobe);
            Debug.Log("[RepairmanResidence] wardrobe shelves: " + string.Join("; ", shelves.Select(b =>
                $"y {b.min.y:F3}, x {b.min.x:F2}..{b.max.x:F2}, z {b.min.z:F2}..{b.max.z:F2}")));
            float Clear(int i) => (i + 1 < shelves.Count ? shelves[i + 1].min.y : BoundsOf(wardrobe).max.y) - shelves[i].min.y;

            // 这是替换掉原有朝向，不是在立姿上再转：先绕 X 轴放倒（盖朝上，本地 +Z 轴指天），再绕 Y 轴让长边顺着架子。
            suitcase.transform.rotation = Quaternion.Euler(-90, 90, 0);
            Bounds lying = BoundsOf(suitcase);
            int flat = -1;
            for (int i = 0; i < shelves.Count && flat < 0; i++)
                if (Clear(i) > lying.size.y + .03f && shelves[i].size.x > lying.size.x + .02f && shelves[i].size.z > lying.size.z + .02f)
                    flat = i;
            if (flat < 0) Object.DestroyImmediate(suitcase);
            else suitcase.transform.position += new Vector3(shelves[flat].center.x, shelves[flat].min.y, shelves[flat].center.z)
                - new Vector3(lying.center.x, lying.min.y, lying.center.z);

            int top = -1;
            for (int i = 0; i < shelves.Count; i++)
                if (i != flat && Clear(i) > .17f) top = i;
            for (int i = 0; i < shelves.Count; i++)
            {
                if (i == flat || Clear(i) <= .17f) continue;
                Bounds shelf = shelves[i];
                bool books = i == top;
                int variant = i % 3;
                float width = shelf.size.z * (books ? .32f : new[] { .7f, .5f, .62f }[variant]);
                Vector3 at = new Vector3(shelf.center.x + shelf.extents.x * .12f, shelf.min.y, shelf.min.z + .03f + width * .5f);
                FoldedStack(t, at, Mathf.Min(shelf.size.x * .72f, .30f), width, s, variant);
                if (books)
                    Prop(t, "book_encyclopedia_set_01", new Vector3(shelf.max.x - .07f, shelf.min.y, shelf.max.z - .03f - .551f * .55f * .5f), 90, .55f);
            }
        }

        // 层板的高度只有模型自己知道：从网格里找每块板的上表面（世界坐标）。板的上、下两面都会收进来，
        // 紧贴着上面还有一层的那个面就是板底，丢掉；不然东西会沉进板子里。
        // 只取柜子上部六成、面积够大的板：抽屉口和柜门里面不摆东西。半深架子（0.23 m）也算。
        static List<Bounds> ShelfTops(GameObject model)
        {
            Bounds body = BoundsOf(model);
            var faces = new List<(Vector3 min, Vector3 max, float area)>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var toWorld = filter.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(v[t[i]]), b = toWorld.MultiplyPoint3x4(v[t[i + 1]]), c = toWorld.MultiplyPoint3x4(v[t[i + 2]]);
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    if (Mathf.Abs(cross.y) < .97f * cross.magnitude || cross.magnitude < .006f) continue;
                    faces.Add((Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)), cross.magnitude * .5f));
                }
            }
            var levels = new List<(Bounds box, float area)>();
            foreach (var face in faces.OrderBy(f => f.min.y))
            {
                if (levels.Count == 0 || face.min.y - levels[levels.Count - 1].box.min.y > .004f) levels.Add((new Bounds(face.min, Vector3.zero), 0f));
                var top = levels[levels.Count - 1];
                top.box.Encapsulate(face.max);
                top.area += face.area;
                levels[levels.Count - 1] = top;
            }
            levels = levels.Where(l => l.box.min.y > body.min.y + body.size.y * .4f && l.box.max.y < body.max.y - .05f
                && l.box.size.x > .2f && l.box.size.z > .4f && l.area > .12f).ToList();
            var boards = levels.Select(l => l.box).ToList();
            for (int i = boards.Count - 2; i >= 0; i--)
            {
                Bounds under = boards[i], top = boards[i + 1];
                float overlapX = Mathf.Min(under.max.x, top.max.x) - Mathf.Max(under.min.x, top.min.x);
                float overlapZ = Mathf.Min(under.max.z, top.max.z) - Mathf.Max(under.min.z, top.min.z);
                if (top.min.y - under.max.y >= .05f || overlapX * overlapZ < .5f * Mathf.Min(under.size.x * under.size.z, top.size.x * top.size.z))
                    continue;
                // 板底的面并进上面那块板的轮廓：有的板只认出了前面一条，板底的轮廓才是整块板的大小。
                var merged = new Bounds(new Vector3(Mathf.Min(under.min.x, top.min.x), top.min.y, Mathf.Min(under.min.z, top.min.z)), Vector3.zero);
                merged.Encapsulate(new Vector3(Mathf.Max(under.max.x, top.max.x), top.min.y, Mathf.Max(under.max.z, top.max.z)));
                boards[i + 1] = merged;
                boards.RemoveAt(i);
            }
            return boards;
        }

        // 叠好的布料：两三层宽窄、颜色不同的布包，稍微错开一点；variant 换一套配色，几层架子不至于一模一样。
        static void FoldedStack(Transform parent, Vector3 at, float depth, float width, Style s, int variant)
        {
            float y = 0;
            var layers = new[]
            {
                new[] { (s.Rug, 1f, 0f), (s.Curtain, .93f, 3f), (s.Linen, .88f, -2f) },
                new[] { (s.Curtain, 1f, 2f), (s.Linen, .9f, -3f) },
                new[] { (s.Linen, 1f, -1f), (s.Rug, .93f, 2f), (s.Curtain, .86f, -2f) },
            };
            foreach (var (material, size, yaw) in layers[variant])
            {
                var piece = TiledBox(parent, "Folded cloth", new Vector3(depth * size, .042f, width * size), at + Vector3.up * (y + .021f), material, .3f, false);
                piece.transform.Rotate(0, yaw, 0);
                y += .042f;
            }
        }

        static void BuildCommunications(RepairmanResidence house, Transform t, float top, Style s)
        {
            var phone = Place(PhoneKit + "RotaryPhone.prefab", t, new Vector3(.38f, top, 6.97f), 180, top);
            house.Phone = phone.GetComponent<RotaryPhone>();
            var aries = Place(PhoneKit + "AriesNote.prefab", t, new Vector3(-.16f, top, 6.98f), -6, top).GetComponent<RotaryPhoneClue>();
            var directory = Place(PhoneKit + "AquariusDirectory.prefab", t, new Vector3(.62f, top, 7.11f), 8, top).GetComponent<RotaryPhoneClue>();
            var notice = Place(PhoneKit + "ScorpioNotice.prefab", t, new Vector3(1.44f, 1.66f, 7.37f), 0).GetComponent<RotaryPhoneClue>();
            Vector3 back = notice.transform.position;
            back.z += 7.383f - BoundsOf(notice.gameObject).max.z;
            notice.transform.position = back;
            var toolbox = Place(PhoneKit + "LibraToolbox.prefab", t, new Vector3(1.72f, .934f, 6.72f), 12, .934f).GetComponent<RotaryPhoneClue>();
            house.Clues = new[] { aries, notice, toolbox, directory };
            var sheet = TiledBox(t, "Maintenance record", new Vector3(.29f, .004f, .237f), new Vector3(2.06f, .938f, 6.9f), s.Enamel, 1f);
            house.RepairDrawing = sheet.AddComponent<RotaryPhoneClue>();
            house.RepairDrawing.Id = "residence.maintenance";
            house.RepairDrawing.Caption = "近看维修手稿";
            house.RepairDrawing.Chart = SpriteAt("MaintenanceSheet");
            house.RepairDrawing.Inscription = "擒纵轮检修：01 去毛刺  02 查枢轴  03 验自由行程";
            MakePrint(sheet.transform, house.RepairDrawing.Chart, sheet.transform.position + Vector3.up * .0028f, new Vector2(.288f, .235f), Quaternion.Euler(90, 0, 0));

            var lamp = Prop(t, "industrial_pipe_lamp", new Vector3(-.34f, top, 7.20f), 155);
            var work = Spot(t, "Desk lamp light", BoundsOf(lamp).center + new Vector3(.02f, -.05f, 0), "#FFD9A0", 3.2f, .42f, 82, new Vector3(.36f, top, 6.90f));
            var switcher = TiledBox(t, "Bakelite lamp switch", new Vector3(.054f, .03f, .05f), new Vector3(-.20f, top + .015f, 7.24f), s.Iron, 1f);
            var fixture = switcher.gameObject.AddComponent<ResidenceFixture>();
            fixture.Lamp = work;
            fixture.OpenPrompt = "打开台灯";
            fixture.ClosePrompt = "关掉台灯";
            TiledBox(t, "Wall junction box", new Vector3(.11f, .15f, .045f), new Vector3(.98f, 1.12f, 7.362f), s.Iron, 1f, false);
            RotaryPhoneBake.MountWallLine(t, phone, new Vector3(.98f, 1.046f, 7.34f),
                top, s.Brass, Require<Material>(PhoneKit + "Rubber.mat"));
        }

        // 工具板挂在两扇窗之间的墙墩上。台架模型自带的那块横在工作台窗前，挡掉窗的下沿；板上三把锻铁扳手和后来
        // 挂上去的四件外采工具挤在同一排挂销上，深色贴深色。现在窗前留空，工具板另做，四件外采工具各占一枚挂销。
        static void ToolWall(Transform t, GameObject bench, Style s)
        {
            foreach (var old in bench.GetComponentsInChildren<Transform>().Where(node => node.name == "Tool rack"
                || node.name.StartsWith("Forged peg") || node.name.StartsWith("Hanging spanner") || node.name.StartsWith("Open wrench end")).ToArray())
                Object.DestroyImmediate(old.gameObject);
            const float face = 7.385f, front = face - .020f, pegY = 1.40f;
            TiledBox(t, "Tool board", new Vector3(.74f, .48f, .018f), new Vector3(1.41f, 1.26f, front + .009f), s.ToolBoard, .5f, false);
            foreach (float y in new[] { 1.015f, 1.505f })
                TiledBox(t, "Tool board batten", new Vector3(.80f, .034f, .026f), new Vector3(1.41f, y, front + .013f), s.Dark, .5f, false);
            // 扳手用环口套在挂销上，环的背面贴住板面；其余三件挂在销前，销尖埋进工具背面。
            // rise 是工具顶端高出销心的量，standoff 是工具背面（按包围盒）离开板面的量。
            foreach (var (id, x, scale, turn, rise, standoff) in new[]
            {
                ("combination_wrench", 1.16f, 1f, Quaternion.Euler(-90, 0, 0), .020f, .0035f),
                ("cross_pein_hammer", 1.33f, 1f, Quaternion.identity, .004f, -.025f),
                ("adjustable_wrench", 1.50f, .8f, Quaternion.identity, .010f, -.025f),
                ("flathead_screwdriver", 1.67f, 1f, Quaternion.Euler(0, 0, 180), .008f, -.025f),
            })
            {
                Pipe(t, "Tool peg " + id, new Vector3(x, pegY, front + .002f), new Vector3(x, pegY, front - .035f), .006f, s.Iron);
                var tool = Mount(t, id, new Vector3(x, pegY, front - .05f), turn, scale);
                Bounds hung = BoundsOf(tool);
                tool.transform.position += new Vector3(x - hung.center.x, pegY + rise - hung.max.y, front + standoff - hung.max.z);
            }
        }

        // 桌面小件的自检：每件都落在桌面轮廓之内（留出边沿），彼此在水平面上不重叠。
        // 摆放是按包围盒推算的，推错了就是悬在桌角外或者压进邻件：床头桌上那本摊开的活页夹两样都占了。
        static void KeepOnTop(string table, Bounds top, params (string name, Bounds box)[] items)
        {
            const float edge = .012f;
            for (int i = 0; i < items.Length; i++)
            {
                Bounds item = items[i].box;
                bool inside = item.min.x > top.min.x + edge && item.max.x < top.max.x - edge
                    && item.min.z > top.min.z + edge && item.max.z < top.max.z - edge
                    && Mathf.Abs(item.min.y - top.max.y) < .01f;
                if (!inside)
                    throw new InvalidOperationException($"{table}上的「{items[i].name}」没有完整落在桌面内：{item}，桌面 {top}");
                for (int j = 0; j < i; j++)
                {
                    Bounds other = items[j].box;
                    if (Mathf.Abs(item.center.x - other.center.x) < item.extents.x + other.extents.x
                        && Mathf.Abs(item.center.z - other.center.z) < item.extents.z + other.extents.z)
                        throw new InvalidOperationException($"{table}上的「{items[j].name}」和「{items[i].name}」相互重叠：{other} / {item}");
                }
            }
        }

        // 搪瓷脸盆：圈足、外撇的盆壁、内卷的口沿、盆膛，口沿外侧一圈深蓝。
        static void Basin(Transform parent, Vector3 at, Style s)
        {
            var wall = new (float r, float y)[] { (.102f, .010f), (.110f, .020f), (.122f, .034f), (.136f, .052f), (.150f, .072f), (.160f, .090f), (.165f, .100f) };
            var rim = new (float r, float y)[] { (.170f, .105f), (.172f, .109f), (.170f, .113f), (.165f, .114f), (.1615f, .1105f) };
            var profile = new List<(float r, float y)> { (0f, 0f), (.070f, 0f), (.096f, 0f), (.100f, .004f) };
            profile.AddRange(wall);
            profile.AddRange(rim);
            // 盆膛跟着外壁走：内壁取外壁各点向里 4.5 mm、向上 6 mm。
            profile.AddRange(wall.Reverse().Select(point => (point.r - .0045f, point.y + .006f)));
            profile.AddRange(new (float r, float y)[] { (.080f, .0135f), (.050f, .0125f), (0f, .012f) });
            Lathe(parent, "Enamel basin", at, s.Enamel, profile.ToArray());
            var band = new (float r, float y)[] { (.1606f, .0905f), (.1656f, .1005f), (.1706f, .105f), (.1726f, .109f), (.1706f, .1133f), (.1656f, .1143f), (.1619f, .1108f) };
            Lathe(parent, "Basin rim band", at + Vector3.up * .0002f, s.Cobalt, band);
        }

        // 车削面：profile 是 (半径, 高) 的折线，沿表面从一侧走向另一侧；每个点绕竖轴转一圈，法线由 Unity 汇总。
        static GameObject Lathe(Transform parent, string name, Vector3 at, Material mat, (float r, float y)[] profile)
        {
            const int around = 64;
            var vertices = new Vector3[profile.Length * (around + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            float run = 0f;
            for (int i = 0; i < profile.Length; i++)
            {
                if (i > 0) run += Vector2.Distance(new Vector2(profile[i - 1].r, profile[i - 1].y), new Vector2(profile[i].r, profile[i].y));
                for (int j = 0; j <= around; j++)
                {
                    float angle = j * Mathf.PI * 2f / around;
                    int index = i * (around + 1) + j;
                    vertices[index] = new Vector3(Mathf.Cos(angle) * profile[i].r, profile[i].y, Mathf.Sin(angle) * profile[i].r);
                    uv[index] = new Vector2(j * .25f, run);
                }
                // 轴线上的相邻两点转不出面。
                if (i == 0 || profile[i].r == 0f && profile[i - 1].r == 0f) continue;
                for (int j = 0; j < around; j++)
                {
                    int a = (i - 1) * (around + 1) + j, b = a + around + 1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                    triangles.Add(b); triangles.Add(b + 1); triangles.Add(a + 1);
                }
            }
            var mesh = new Mesh { name = name + " " + Built.Count };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Built.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void LightHouse(Transform root)
        {
            var sky = MaterialAt(Art + "Skybox.mat", "#FFFFFF", 1f, 0f);
            sky.shader = Shader.Find("Skybox/Panoramic") ?? sky.shader;
            sky.SetTexture("_MainTex", Require<Texture2D>(Sky));
            sky.SetFloat("_Exposure", 1f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .70f, .76f);
            RenderSettings.ambientEquatorColor = new Color(.55f, .52f, .47f);
            RenderSettings.ambientGroundColor = new Color(.34f, .29f, .23f);
            RenderSettings.fog = false;

            var sun = Anchor(root, "Morning sun", Vector3.zero).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .93f, .82f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            RenderSettings.sun = sun;
            // 天光补光：三盏不投影的冷色平行光，分别从北窗、西窗、南窗的方向照进屋里。朝窗的面亮、背窗的面暗，
            // 没有贴窗点光的近距离过曝，也没有锥形边界。
            var skies = new (string name, Vector3 euler, float intensity)[]
            {
                ("North windows sky fill", new Vector3(34, 170, 0), .55f),
                ("West window sky fill", new Vector3(30, 76, 0), .30f),
                ("South windows sky fill", new Vector3(34, -14, 0), .40f),
            };
            foreach (var skyFill in skies)
            {
                var fill = Anchor(root, skyFill.name, Vector3.zero).gameObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.color = Html("#CFE0FF");
                fill.intensity = skyFill.intensity;
                fill.bounceIntensity = 0;
                fill.transform.rotation = Quaternion.Euler(skyFill.euler);
            }
            Spot(root, "Workbench sconce light", new Vector3(3.72f, 1.78f, 7.02f), "#FFDEB4", 4.1f, 2.6f, 96, new Vector3(2.28f, .95f, 6.70f));
            Point(root, "Nightstand lamp light", new Vector3(-3.66f, 1.04f, 5.52f), "#FFD9A8", 2.0f, 1.0f);
            // 点光放进灯罩里面：放在罩子外面，罩壁上会照出一团白斑。
            var lamp = root.parent.Find("Furniture and tools/hanging_industrial_lamp");
            Bounds shade = lamp ? BoundsOf(lamp.gameObject) : new Bounds(new Vector3(.25f, 1.76f, 6.60f), Vector3.zero);
            Point(root, "Pendant lamp light", new Vector3(shade.center.x, shade.min.y + .17f, shade.center.z), "#FFD8A6", 4.2f, 1.5f);
            // 弹回光压低到人眼高度以下：离天花太近会在天花上留下一个个亮斑。
            Point(root, "Room bounce", new Vector3(-.30f, 1.25f, 3.30f), "#E6DFD0", 11f, 1.0f);
            Point(root, "Workroom bounce", new Vector3(1.10f, 1.25f, 5.70f), "#E6DFD0", 8f, .55f);
            // 一只探针罩住整间屋，盒子越过地板和天花：可见面都要落在满权重区里，
            // 否则边界处反射权重退化，地板和墙上会出现黑线和直边明暗分区。
            var probe = Anchor(root, "Interior reflection probe", new Vector3(0, 1.5f, 3.75f)).gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.size = new Vector3(8.6f, 4.2f, 8.1f);
            probe.blendDistance = .4f;
            probe.importance = 1;
        }

        static void BuildExterior(Style s)
        {
            var root = new GameObject("Removable street setting").transform;
            TiledBox(root, "Ground", new Vector3(46, .2f, 44), new Vector3(0, -.16f, 6), s.Cobble, 1.6f);
            // 四个方向的对街联排（可拆卸的代理景观）：每排先按“临街面在本地 +Z 13.6 m”搭好，再整体转向。
            // 模块 4.2 m 宽，窗洞用深色凹板、浅色窗套和窗梃表达。
            foreach (var (name, yaw) in new[] { ("north", 0f), ("south", 180f), ("east", 90f), ("west", -90f) })
            {
                var row = Anchor(root, "Opposite terrace " + name, Vector3.zero);
                row.rotation = Quaternion.Euler(0, yaw, 0);
                Vector3 Local(float x, float y, float z) => row.TransformPoint(new Vector3(x, y, z));
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * 4.2f + (yaw == 180f ? 2.1f : 0f), height = new[] { 8.4f, 9.6f, 7.8f, 10.2f }[(i + 4) % 4];
                    const float front = 13.6f;
                    TiledBox(row, "Opposite house", new Vector3(4.24f, height, 3f), Local(x, height * .5f - .06f, front + 1.5f), s.Brick, 1.1f, false);
                    TiledBox(row, "Cornice", new Vector3(4.3f, .18f, .22f), Local(x, height - .10f, front - .06f), s.Slate, 1f, false);
                    foreach (float y in new[] { 1.5f, 4.0f, 6.5f })
                    {
                        if (y > height - 1.2f) continue;
                        foreach (float dx in new[] { -1.3f, 0f, 1.3f })
                        {
                            TiledBox(row, "Window surround", new Vector3(.98f, 1.52f, .05f), Local(x + dx, y, front - .02f), s.Enamel, 1f, false);
                            TiledBox(row, "Window recess", new Vector3(.84f, 1.38f, .05f), Local(x + dx, y, front - .045f), s.NightGlass, 1f, false)
                                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                            TiledBox(row, "Window sash bar", new Vector3(.86f, .05f, .02f), Local(x + dx, y + .10f, front - .062f), s.Enamel, 1f, false);
                            TiledBox(row, "Window sash bar", new Vector3(.05f, 1.40f, .02f), Local(x + dx, y, front - .062f), s.Enamel, 1f, false);
                            TiledBox(row, "Window sill", new Vector3(1.12f, .08f, .16f), Local(x + dx, y - .78f, front - .07f), s.Stone, 1f, false);
                        }
                        TiledBox(row, "String course", new Vector3(4.2f, .10f, .10f), Local(x, y + 1.05f, front - .03f), s.Enamel, 1f, false);
                    }
                    foreach (float slope in new[] { 1f, -1f })
                    {
                        // slope=1 是临街坡；slope=-1 是背街坡。
                        var roof = TiledBox(row, "Roof slope", new Vector3(4.2f, .12f, 2.15f),
                            Local(x, height + .47f, front + (slope > 0 ? .75f : 2.25f)), s.Slate, 1.5f, false);
                        roof.transform.rotation = row.rotation * Quaternion.Euler(-slope * 42, 0, 0);
                    }
                    TiledBox(row, "Chimney", new Vector3(.56f, 1.3f, .56f), Local(x + 1.4f, height + 1.5f, front + 1.2f), s.Brick, 1f, false);
                }
            }
            // 北窗外的后院只砌一道矮院墙，窗外能看到院子、对街屋顶和钟楼。
            TiledBox(root, "Garden wall", new Vector3(12.6f, 1.05f, .26f), new Vector3(0, .48f, 9.9f), s.Brick, 1f);
            TiledBox(root, "Garden wall coping", new Vector3(12.7f, .09f, .34f), new Vector3(0, 1.05f, 9.9f), s.Stone, 1f, false);
            Prop(root, "planter_box_01", new Vector3(-2.6f, -.06f, -12.4f), 12, .9f);
            Prop(root, "planter_box_01", new Vector3(6.4f, -.06f, -12.3f), -8, .9f);
            AddCollider(Prop(root, "wooden_crate_01", new Vector3(9.8f, -.06f, -12.6f), 20));
            var landmark = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>("Assets/Art/Environment/Architecture/TownClock/TownClockLandmark.prefab"), root);
            landmark.transform.SetPositionAndRotation(new Vector3(-3.2f, -.08f, 26.5f), Quaternion.Euler(0, 180, 0));
        }

        static void SpawnPlayer(RepairmanResidence house)
        {
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Require<VolumeProfile>(PostFx);
            var root = new GameObject("Residence first-person player");
            root.transform.SetPositionAndRotation(house.Spawn.position, house.Spawn.rotation);
            var player = root.AddComponent<FirstPersonController>();
            var body = root.GetComponent<CharacterController>();
            body.height = 1.72f;
            body.radius = .235f;
            body.center = Vector3.up * .86f;
            player.Speed = 2.05f;
            player.SprintSpeed = 3.1f;
            player.SmoothMovement = true;
            var game = root.AddComponent<PrototypeGameManager>();
            game.enabled = false;
            game.WorldOnly = true;
            game.Player = player;
            player.Game = game;
            var camera = Anchor(root.transform, "Residence camera", root.transform.position + Vector3.up * player.EyeHeight).gameObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.nearClipPlane = .032f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.gameObject.AddComponent<AudioListener>();
            player.View = camera;
            var scan = root.AddComponent<PlayerInteractor>();
            scan.Game = game;
            scan.View = camera;
            scan.Range = 2.10f;
            var input = root.AddComponent<AlphaInputCoordinator>();
            input.Game = game;
            input.Player = player;
            input.ManageBagShortcut = false;
            var controls = root.AddComponent<RepairmanResidenceExperience>();
            controls.Residence = house;
            controls.Game = game;
            controls.Input = input;
            controls.Interactor = scan;
        }

        static GameObject Place(string path, Transform parent, Vector3 at, float yaw, float? rest = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(path), parent);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
            go.transform.position = at;
            if (rest.HasValue) go.transform.position += Vector3.up * (rest.Value - BoundsOf(go).min.y);
            return go;
        }

        static GameObject Prop(Transform parent, string id, Vector3 foot, float yaw, float scale = 1f, float pitch = 0f)
        {
            GameObject go;
            if (id == "vintage_oil_lamp" || id == "vintage_suitcase")
                go = P1HotelFurnishings.Place(parent, id, id, foot, yaw, scale, "#FFFFFF");
            else
            {
                string folder = Props + id;
                string model = AssetDatabase.FindAssets("t:Model", new[] { folder })
                    .Select(AssetDatabase.GUIDToAssetPath).Single(path => path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));
                go = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(model), parent);
                go.name = id;
                go.transform.rotation = Quaternion.Euler(pitch, yaw, 0) * go.transform.rotation;
                go.transform.localScale *= scale;
                string[] maps = AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path).ToArray();
                foreach (var render in go.GetComponentsInChildren<MeshRenderer>())
                    render.sharedMaterials = render.sharedMaterials.Select(mat => PropMaterial(id, mat.name, maps)).ToArray();
            }
            var bounds = BoundsOf(go);
            go.transform.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return go;
        }

        // 不落地摆放：按包围盒中心放到指定点（挂墙工具、相框、镜子）。
        static GameObject Mount(Transform parent, string id, Vector3 centre, Quaternion rotation, float scale = 1f)
        {
            var go = Prop(parent, id, centre, 0, scale);
            go.transform.rotation = rotation * go.transform.rotation;
            go.transform.position += centre - BoundsOf(go).center;
            return go;
        }

        static Material PropMaterial(string id, string slot, string[] maps)
        {
            string materialName = new string(slot.Select(letter => char.IsLetterOrDigit(letter) ? letter : '_').ToArray());
            string path = Art + id + "_" + materialName + ".mat";
            var material = MaterialAt(path, "#FFFFFF", .3f, 0f);
            // 一件道具有几套贴图时（画框和画布、灯座和灯泡），先找「槽位名_通道」那一张。
            // 只按通道名取排在前面的，会把画布的油画贴到画框上，画框边就成了一圈映着墙纸的镜子。
            string Variant(string map)
            {
                string Stem(string candidate) => Path.GetFileNameWithoutExtension(candidate).ToLowerInvariant();
                string key = materialName.ToLowerInvariant() + "_" + map;
                string[] own = maps.Where(candidate => { string stem = Stem(candidate); return stem == key || stem.StartsWith(key + "_", StringComparison.Ordinal); }).ToArray();
                string[] preferred = maps.Where(candidate => Stem(candidate).Contains(materialName.ToLowerInvariant())).ToArray();
                foreach (var group in new[] { own, preferred, maps })
                    foreach (var candidate in group)
                        if (Stem(candidate).Split('_').Any(token => token == map))
                            return candidate;
                return null;
            }
            string diffuse = Variant("diff"), normal = Variant("nor"), packed = Variant("metallicgloss");
            material.color = Color.white;
            material.SetTexture("_BaseMap", diffuse == null ? null : Require<Texture2D>(diffuse));
            SetNormal(material, normal, .8f);
            // 画布那张遮罩的 R 通道是满的：照它设成金属，油画就成一面映着墙纸的灰镜子。画布只留颜色和法线。
            bool canvas = materialName.EndsWith("_canvas", StringComparison.Ordinal);
            if (packed != null && !canvas)
            {
                var mask = Require<Texture2D>(packed);
                Linear(mask);
                material.SetTexture("_MetallicGlossMap", mask);
                material.SetTexture("_OcclusionMap", mask);
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_Smoothness", 1f);
                material.SetFloat("_OcclusionStrength", .7f);
                SetKeyword(material, "_METALLICSPECGLOSSMAP", true);
                SetKeyword(material, "_OCCLUSIONMAP", true);
            }
            else
            {
                bool metal = !canvas && (id is "bench_vice_01" or "barrel_stove" or "industrial_wall_sconce" or "modular_industrial_pipes_01"
                    or "metal_stool_02" or "metal_toolbox" or "medical_box" or "oil_tin");
                material.SetFloat("_Metallic", metal ? .45f : 0f);
                material.SetFloat("_Smoothness", metal ? .42f : canvas ? .38f : .3f);
                SetKeyword(material, "_METALLICSPECGLOSSMAP", false);
                SetKeyword(material, "_OCCLUSIONMAP", false);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject Model(Transform parent, string name, Vector3 at, float yaw, Style s)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(Art + name + ".fbx"), parent);
            model.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            foreach (var render in model.GetComponentsInChildren<MeshRenderer>())
                render.sharedMaterials = render.sharedMaterials.Select(mat => mat.name switch
                {
                    "Timber" => s.Wood, "DarkTimber" => s.Dark, "Iron" => s.Iron, "Brass" => s.Brass,
                    "Enamel" => s.Enamel, "Linen" => s.Canvas, "Leather" => s.Leather,
                    _ => throw new InvalidOperationException($"模型材质未接线：{mat.name}")
                }).ToArray();
            return model;
        }

        // 两点之间的圆管（Unity 圆柱体：高 2、半径 0.5）。
        static GameObject Pipe(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material mat)
        {
            var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(pipe.GetComponent<Collider>());
            pipe.name = name;
            pipe.transform.SetParent(parent, false);
            pipe.transform.position = (from + to) * .5f;
            pipe.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            pipe.transform.localScale = new Vector3(radius * 2, Vector3.Distance(from, to) * .5f, radius * 2);
            pipe.GetComponent<Renderer>().sharedMaterial = mat;
            return pipe;
        }

        static Light Spot(Transform parent, string name, Vector3 at, string hex, float range, float intensity, float angle, Vector3 target)
        {
            var light = Point(parent, name, at, hex, range, intensity);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.transform.LookAt(target);
            return light;
        }

        static Light Point(Transform parent, string name, Vector3 at, string hex, float range, float intensity)
        {
            var light = Anchor(parent, name, at).gameObject.AddComponent<Light>();
            light.color = Html(hex);
            light.range = range;
            light.intensity = intensity;
            light.bounceIntensity = 0;
            return light;
        }

        // 盒子的 UV 按「世界坐标 / tile」生成：一面墙一种材质即可，贴图密度处处一致。
        static GameObject TiledBox(Transform parent, string name, Vector3 size, Vector3 at, Material mat, float tile = 1f, bool collision = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var half = size * .5f;
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var triangles = new int[36];
            for (int face = 0; face < 6; face++)
            {
                Vector3 n = Faces[face][0], u = Faces[face][1], v = Faces[face][2];
                Vector3 uWorld = go.transform.TransformDirection(u), vWorld = go.transform.TransformDirection(v);
                for (int corner = 0; corner < 4; corner++)
                {
                    float su = corner == 1 || corner == 2 ? 1 : -1, sv = corner >= 2 ? 1 : -1;
                    Vector3 point = Vector3.Scale(n + u * su + v * sv, half);
                    int i = face * 4 + corner;
                    vertices[i] = point;
                    normals[i] = n;
                    Vector3 world = go.transform.TransformPoint(point);
                    uvs[i] = new Vector2(Vector3.Dot(world, uWorld) / tile, Vector3.Dot(world, vWorld) / tile);
                }
                for (int k = 0; k < 6; k++)
                    triangles[face * 6 + k] = face * 4 + Corners[k];
            }
            var mesh = new Mesh { name = name + " " + Built.Count };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Built.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collision) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        static readonly Vector3[][] Faces =
        {
            new[] { Vector3.right, Vector3.back, Vector3.up }, new[] { Vector3.left, Vector3.forward, Vector3.up },
            new[] { Vector3.up, Vector3.right, Vector3.back }, new[] { Vector3.down, Vector3.right, Vector3.forward },
            new[] { Vector3.forward, Vector3.right, Vector3.up }, new[] { Vector3.back, Vector3.left, Vector3.up },
        };
        static readonly int[] Corners = { 0, 1, 2, 0, 2, 3 };

        static Material Surface(string name, string folder, string tint, float smoothness, float bump)
        {
            string[] files = Directory.GetFiles(folder).Where(file => !file.EndsWith(".meta", StringComparison.Ordinal))
                .Select(file => file.Replace('\\', '/')).ToArray();
            string Pick(params string[] tokens) => files.FirstOrDefault(file => tokens.Any(token =>
                Path.GetFileNameWithoutExtension(file).ToLowerInvariant().Split('_', '.').Any(part => part == token)));
            string color = files.FirstOrDefault(file => Path.GetFileName(file).StartsWith("Color.", StringComparison.Ordinal)) ?? Pick("diff");
            string normal = files.FirstOrDefault(file => Path.GetFileName(file).StartsWith("NormalGL.", StringComparison.Ordinal)) ?? Pick("nor");
            string mask = files.FirstOrDefault(file => Path.GetFileName(file).StartsWith("MetallicSmoothness.", StringComparison.Ordinal)) ?? Pick("metallicgloss");
            // 第五个参数是凹凸强度，不是金属度：没有打包遮罩的贴图（砖、街石）曾经因此变成金属。
            var material = MaterialAt(Art + name + ".mat", tint, smoothness, 0f);
            material.SetTexture("_BaseMap", color == null ? null : Require<Texture2D>(color));
            SetNormal(material, normal, bump);
            if (mask != null)
            {
                var data = Require<Texture2D>(mask);
                Linear(data);
                material.SetTexture("_MetallicGlossMap", data);
                material.SetTexture("_OcclusionMap", data);
                material.SetFloat("_OcclusionStrength", .75f);
                SetKeyword(material, "_METALLICSPECGLOSSMAP", true);
                SetKeyword(material, "_OCCLUSIONMAP", true);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material MaterialAt(string path, string tint, float smoothness, float metallic)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = Html(tint);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetNormal(Material material, string path, float bump)
        {
            if (path == null)
            {
                material.SetTexture("_BumpMap", null);
                SetKeyword(material, "_NORMALMAP", false);
                return;
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.NormalMap || importer.sRGBTexture)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
            material.SetTexture("_BumpMap", Require<Texture2D>(path));
            material.SetFloat("_BumpScale", bump);
            SetKeyword(material, "_NORMALMAP", true);
        }

        static void Linear(Texture texture)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
            if (importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                importer.SaveAndReimport();
            }
        }

        static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        static Color Html(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color color);
            return color;
        }

        // 漆面太亮时，近处的灯会在上面照出一片白斑。
        static void Dull(GameObject model, float smoothness)
        {
            foreach (var material in model.GetComponentsInChildren<MeshRenderer>().SelectMany(render => render.sharedMaterials).Distinct())
            {
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", 0f);
                SetKeyword(material, "_METALLICSPECGLOSSMAP", false);
                EditorUtility.SetDirty(material);
            }
        }

        static GameObject AddCollider(GameObject model)
        {
            var box = model.AddComponent<BoxCollider>();
            var bounds = BoundsOf(model);
            box.center = model.transform.InverseTransformPoint(bounds.center);
            Vector3 size = model.transform.InverseTransformVector(bounds.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            return model;
        }

        static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers.First().bounds;
            foreach (var item in renderers.Skip(1)) bounds.Encapsulate(item.bounds);
            return bounds;
        }

        static void TimberCollider(Transform parent, string name, Vector3 at, Vector3 size) =>
            Anchor(parent, name, at).gameObject.AddComponent<BoxCollider>().size = size;

        static Sprite SpriteAt(string name)
        {
            string path = Art + "Prints/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) throw new FileNotFoundException(path);
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return Require<Sprite>(path);
        }

        static GameObject MakePrint(Transform parent, Sprite sprite, Vector3 at, Vector2 size, Quaternion rotation)
        {
            var print = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(print.GetComponent<Collider>());
            print.name = sprite.name;
            print.transform.SetParent(parent, false);
            print.transform.SetPositionAndRotation(at, rotation);
            print.transform.localScale = new Vector3(size.x, size.y, 1f);
            var material = MaterialAt(Art + sprite.name + " print.mat", "#FFFFFF", .12f, 0f);
            material.SetTexture("_BaseMap", sprite.texture);
            material.SetFloat("_SpecularHighlights", 0);
            SetKeyword(material, "_SPECULARHIGHLIGHTS_OFF", true);
            print.GetComponent<Renderer>().sharedMaterial = material;
            return print;
        }

        static Transform Anchor(Transform parent, string name, Vector3 world)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.position = world;
            return child;
        }

        static Transform View(Transform parent, string name, Vector3 at, Vector3 target)
        {
            var camera = Anchor(parent, name, at);
            camera.LookAt(target);
            return camera;
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
    }
}
