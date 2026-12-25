using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class TownClockSquareBuilder
    {
        const string Folder = "Assets/Art/Environment/Architecture/TownClock/";
        const string PrefabPath = Folder + "TownClockLandmark.prefab";
        const string ModelPath = Folder + "TownClockLandmark.fbx";
        const string ScenePath = "Assets/MVD/Scenes/Examples/TownClockSquare.unity";
        const string Street = "Assets/MVD/Art/Materials/";
        const string Lamp = "Assets/Art/Props/PolyHaven/street_lamp_01/street_lamp_01_1k.fbx";
        const string Paving = "Assets/Art/PBR/ambientCG/Generated/PavingStones006_Auto.mat";
        const string OriginalTown = "Assets/MVD/Scenes/Town_MVD_V03.unity";
        const string Industry = "Assets/Art/Environment/Industrial/";

        [MenuItem("Tools/Group 9/Assets/Build Town Clock and Square")]
        public static void Run() => Build(false);

        // #96 与 #93 同时存在的集成副本使用这一个入口，缺任一工业件时明确失败。
        public static void RunWithIndustry() => Build(true);

        [MenuItem("Tools/Group 9/Assets/Rebuild Town Clock Landmark")]
        public static void RebuildLandmark()
        {
            BuildPrefab(ClockSurfaces());
            AssetDatabase.SaveAssets();
            Debug.Log("[TownClockSquare] Landmark prefab saved.");
        }

        static void Build(bool useIndustry)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var surfaces = ClockSurfaces();
            BuildPrefab(surfaces);
            BuildSquare(surfaces["Stone"], surfaces["Brick"], Require<Material>(Folder + "ClockCastIron.mat"), useIndustry);
            AssetDatabase.SaveAssets();
            Debug.Log("[TownClockSquare] Prefab and scene saved.");
        }

        static Dictionary<string, Material> ClockSurfaces() => TownClockSurfaces.Ensure();

        /// <summary>
        /// 原地升级正式巨钟 Prefab：保留根对象、文件 ID、锚点、碰撞体和 LayoutB 场景实例，
        /// 只刷新 FBX 模型引用、材质与新增运动件。不要用全新 Prefab 覆盖。
        /// </summary>
        [MenuItem("Tools/Group 9/Assets/Update Town Clock V2 In Place")]
        public static void UpdateLandmarkV2()
        {
            var surfaces = ClockSurfaces();
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var clock = contents.GetComponent<TownClockLandmark>();
                if (!clock) throw new InvalidOperationException("巨钟 Prefab 缺少 TownClockLandmark 组件。");
                foreach (var renderer in contents.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string key = renderer.name;
                    int cut = key.LastIndexOf('_');
                    if (cut >= 0) key = key.Substring(cut + 1);
                    if (!surfaces.ContainsKey(key) && renderer.sharedMaterial)
                        key = renderer.sharedMaterial.name.Replace(" (Instance)", "");
                    if (surfaces.TryGetValue(key, out var surface)) renderer.sharedMaterial = surface;
                }
                var all = contents.GetComponentsInChildren<Transform>(true);
                Transform Part(string name)
                {
                    foreach (var node in all)
                        if (node.name == name) return node;
                    throw new InvalidOperationException("巨钟 FBX 缺少节点：" + name);
                }
                clock.HourHand = Part("HourPivot");
                clock.MinuteHand = Part("MinutePivot");
                clock.AuxiliaryHourHands = new[] { Part("HourPivotEast"), Part("HourPivotNorth"), Part("HourPivotWest") };
                clock.AuxiliaryMinuteHands = new[] { Part("MinutePivotEast"), Part("MinutePivotNorth"), Part("MinutePivotWest") };
                clock.DriveWheel = Part("DrivePivot");
                clock.Pinion = Part("PinionPivot");
                clock.Pendulum = Part("PendulumPivot");
                clock.Hammer = Part("HammerPivot");
                clock.ServiceHatch = Part("HatchPivot");
                clock.EscapementWheel = Part("EscapementPivot");
                clock.EscapementFork = Part("ForkPivot");
                clock.WindingDrum = Part("DrumPivot");
                clock.DistributionShaft = Part("DistributionPivot");
                clock.StrikeFly = Part("FlyPivot");
                if (!clock.PanelAnchor) clock.PanelAnchor = Part("PanelAnchor");
                if (!clock.PlayerStand) clock.PlayerStand = Part("PlayerStand");
                if (!clock.PanelView) clock.PanelView = Part("PanelView");
                EnsureLocalLights(contents.transform);
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                Debug.Log("[TownClockSquare] V2 prefab updated in place (root and scene instance preserved).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            AssetDatabase.SaveAssets();
        }

        static void EnsureLocalLights(Transform root)
        {
            void Warm(string name, Vector3 at, float range, float intensity)
            {
                var existing = root.Find(name);
                var holder = existing ? existing.gameObject : new GameObject(name);
                if (!existing) holder.transform.SetParent(root, false);
                holder.transform.localPosition = at;
                var light = holder.GetComponent<Light>();
                if (!light) light = holder.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, .72f, .46f);
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
            }
            Warm("Movement glow", new Vector3(-.15f, 2.55f, .10f), 2.4f, 1.9f);
            Warm("Mechanism key", new Vector3(-.55f, 2.55f, -.75f), 1.7f, 1.1f);
            Warm("Cage glow", new Vector3(.05f, 4.72f, 0f), 1.9f, .9f);
            Warm("Crown glow", new Vector3(0f, 7.35f, 0f), 3.1f, 1.0f);
            var rimHolder = root.Find("Crown rim");
            var rimGo = rimHolder ? rimHolder.gameObject : new GameObject("Crown rim");
            if (!rimHolder) rimGo.transform.SetParent(root, false);
            rimGo.transform.localPosition = new Vector3(0f, 8.9f, -3.4f);
            rimGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 7.2f, 0f) - rimGo.transform.position, Vector3.up);
            var rim = rimGo.GetComponent<Light>();
            if (!rim) rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.spotAngle = 64f;
            rim.innerSpotAngle = 38f;
            rim.range = 7f;
            rim.intensity = 1.9f;
            rim.color = new Color(.86f, .92f, 1f);
            rim.shadows = LightShadows.None;
            rim.renderMode = LightRenderMode.ForcePixel;
            var service = root.Find("Service work light");
            var spot = service ? service.GetComponent<Light>() : null;
            if (spot)
            {
                spot.intensity = .6f;
                spot.range = 2.4f;
                spot.color = new Color(1f, .78f, .55f);
            }
            void DialLamp(string name, Vector3 at, Vector3 aim)
            {
                var existing = root.Find(name);
                var holder = existing ? existing.gameObject : new GameObject(name);
                if (!existing) holder.transform.SetParent(root, false);
                holder.transform.localPosition = at;
                holder.transform.rotation = Quaternion.LookRotation(aim, Vector3.up);
                var light = holder.GetComponent<Light>();
                if (!light) light = holder.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = 96f;
                light.innerSpotAngle = 62f;
                light.range = 2.6f;
                light.intensity = .9f;
                light.color = new Color(1f, .93f, .82f);
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
            }
            DialLamp("Dial lamp S", new Vector3(0f, 5.35f, -1.58f), new Vector3(0f, 5.55f, -1.05f));
            DialLamp("Dial lamp N", new Vector3(0f, 5.35f, 1.58f), new Vector3(0f, 5.55f, 1.05f));
            DialLamp("Dial lamp E", new Vector3(1.58f, 5.35f, 0f), new Vector3(1.05f, 5.55f, 0f));
            DialLamp("Dial lamp W", new Vector3(-1.58f, 5.35f, 0f), new Vector3(-1.05f, 5.55f, 0f));
        }

        static void BuildPrefab(IReadOnlyDictionary<string, Material> surfaces)
        {
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            var root = new GameObject("TownClockLandmark");
            try
            {
                var model = Instance(ModelPath, root.transform);
                // Unity 将 FBX 的空物体层级按厘米读取。在 Prefab 根内统一换回场景使用的米。
                model.transform.localScale *= .01f;
                model.transform.localRotation = Quaternion.Euler(0, 180, 0) * model.transform.localRotation;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = surfaces[renderer.sharedMaterial.name];
                Transform Part(string name) =>
                    model.GetComponentsInChildren<Transform>().Single(node => node.name == name);
                var clock = root.AddComponent<TownClockLandmark>();
                clock.HourHand = Part("HourPivot");
                clock.MinuteHand = Part("MinutePivot");
                var sides = new[] { "East", "North", "West" };
                clock.AuxiliaryHourHands = sides.Select(side => Part("HourPivot" + side)).ToArray();
                clock.AuxiliaryMinuteHands = sides.Select(side => Part("MinutePivot" + side)).ToArray();
                clock.DriveWheel = Part("DrivePivot");
                clock.Pinion = Part("PinionPivot");
                clock.Pendulum = Part("PendulumPivot");
                clock.Hammer = Part("HammerPivot");
                clock.ServiceHatch = Part("HatchPivot");
                clock.EscapementWheel = Part("EscapementPivot");
                clock.EscapementFork = Part("ForkPivot");
                clock.WindingDrum = Part("DrumPivot");
                clock.DistributionShaft = Part("DistributionPivot");
                clock.StrikeFly = Part("FlyPivot");
                if ((clock.HourHand.position - new Vector3(0, 5.50f, -1.229f)).magnitude > .04f ||
                    (clock.DriveWheel.position - new Vector3(-.37f, 2.64f, -.41f)).magnitude > .04f)
                    throw new InvalidOperationException($"巨钟导入方向异常：指针 {clock.HourHand.position}，齿轮 {clock.DriveWheel.position}");
                clock.PanelAnchor = Anchor(root.transform, "PanelAnchor", new Vector3(1.03f, 1.37f, -.963f));
                clock.PanelAnchor.localRotation = Quaternion.Euler(0, 180, 0);
                clock.PlayerStand = Anchor(root.transform, "PlayerStand", new Vector3(.96f, 0f, -2.05f));
                clock.PanelView = Anchor(root.transform, "PanelView", new Vector3(.88f, 1.55f, -1.83f));
                clock.PanelView.rotation = Quaternion.LookRotation(clock.PanelAnchor.position - clock.PanelView.position, Vector3.up);
                clock.Mechanism = Sound(root.transform, "MechanismAudio", new Vector3(0, 2.35f, -.32f), "Clock", true, .27f, 17f);
                clock.Bell = Sound(root.transform, "BellAudio", new Vector3(0, 6.46f, .11f), "Bell", false, .78f, 52f);

                var pedestal = root.AddComponent<BoxCollider>();
                pedestal.center = new Vector3(0, .515f, 0);
                pedestal.size = new Vector3(3.08f, 1.03f, 3.08f);
                var movement = root.AddComponent<BoxCollider>();
                movement.center = new Vector3(0, 2.79f, .103f);
                movement.size = new Vector3(2.32f, 3.58f, 2.076f);
                var workLight = BVBuilder.PointLight("Service work light", new Vector3(-.38f, 3.51f, -.58f),
                    "#F2BF93", 2.85f, 1.65f, true, root.transform);
                workLight.type = LightType.Spot;
                workLight.spotAngle = 73;
                workLight.innerSpotAngle = 42;
                workLight.transform.rotation = Quaternion.LookRotation(new Vector3(.1f, -1.25f, .40f));
                EnsureLocalLights(root.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                    throw new IOException("巨钟 Prefab 保存失败。");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void BuildSquare(Material stone, Material brick, Material iron, bool useIndustry)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Town clock square").transform;
            var setts = Surface("SquareSetts", "#8E8A7C", .24f, Paving, tiling: new Vector2(12, 10));
            var sidewalk = Surface("SquareFootway", "#A4A094", .22f, Paving, tiling: new Vector2(12, 1.5f));
            var lane = Surface("SquareLaneSetts", "#8F8B80", .23f, Paving, tiling: new Vector2(2.6f, 10));
            var approach = Surface("SquareSouthSetts", "#8E8A7C", .24f, Paving, tiling: new Vector2(12, 5));
            var earth = Surface("SquareFarGround", "#626861", .21f);
            BVBuilder.Box("Central stone square", new Vector3(24, .31f, 20), new Vector3(0, -.155f, -2), setts, root);
            BVBuilder.Box("South approach setts", new Vector3(24, .30f, 10), new Vector3(0, -.15f, -17), approach, root);
            BVBuilder.Box("West street setts", new Vector3(5.2f, .30f, 20), new Vector3(-14.6f, -.15f, -2), lane, root);
            BVBuilder.Box("East street setts", new Vector3(5.2f, .30f, 20), new Vector3(14.6f, -.15f, -2), lane, root);
            BVBuilder.Box("Market frontage footway", new Vector3(24, .11f, 3), new Vector3(0, .018f, 9.35f), sidewalk, root);
            BVBuilder.Box("North lane away from square", new Vector3(3.3f, .31f, 19), new Vector3(.67f, -.155f, 20.35f), lane, root);
            BVBuilder.Box("Church approach setts", new Vector3(5.2f, .30f, 15), new Vector3(14.6f, -.15f, 15.5f), lane, root);
            BVBuilder.Box("Railhouse approach setts", new Vector3(5.2f, .30f, 14), new Vector3(-14.6f, -.15f, 15), lane, root);
            BVBuilder.Box("Beyond the square", new Vector3(152, .3f, 124), new Vector3(0, -.32f, 19), earth, root);
            for (int index = 0; index < 15; index++)
            {
                float z = -9.7f + index * 1.2f;
                foreach (float x in new[] { -11.68f, 11.68f })
                    BVBuilder.Box("Side curb", new Vector3(.25f, .09f, 1.17f),
                        new Vector3(x, .023f, z), stone, root, collision: false);
            }
            for (int index = 0; index < 20; index++)
            {
                var at = new Vector3(-11.4f + index * 1.2f, .033f, 7.91f);
                BVBuilder.Box("Hammered stone curb", new Vector3(1.17f, .11f, .24f), at, stone, root, collision: false);
            }
            BVBuilder.Box("Iron surface gutter", new Vector3(24, .01f, .19f), new Vector3(0, .007f, 7.68f), iron, root, collision: false);
            InstallLamp(root, new Vector3(-6.7f, 0, 5.25f), iron);
            InstallLamp(root, new Vector3(10.1f, 0, -2.8f), iron);
            Instance(PrefabPath, root);
            EncloseWithOriginalFronts(root);
            PlaceAtGround("Assets/Art/Environment/Architecture/Railhouse/RailInspectionHouse.prefab",
                root, new Vector3(-9.4f, .07f, 22f), 191f, .96f);
            PlaceAtGround("Assets/Art/Environment/Architecture/Church/Church.prefab",
                root, new Vector3(15.2f, .01f, 28f), 180f, .85f);
            DistantWorks(root, stone, brick, iron, useIndustry);
            Lighting(root);
            AddPlayer(root);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("广场样板保存失败。");
        }

        static void DistantWorks(Transform root, Material stone, Material brick, Material iron, bool useIndustry)
        {
            if (useIndustry)
            {
                for (int index = 0; index < 3; index++)
                    PlaceAtGround(Industry + "FactoryBay.prefab", root, new Vector3(-9.6f + index * 6.4f, 0, 37), 0, 1);
                BVBuilder.Box("Factory body behind bays", new Vector3(19, 4.3f, 5.2f),
                    new Vector3(-3.2f, 2.15f, 39.8f), brick, root, collision: false);
                PlaceAtGround(Industry + "ChimneyStack.prefab", root, new Vector3(-5, 0, 49), 0, .78f);
                PlaceAtGround(Industry + "ChimneyStack.prefab", root, new Vector3(7, 0, 62), 0, .95f);
                PlaceAtGround(Industry + "PipeRack.prefab", root, new Vector3(-14, 0, 33), 90, 1);
                return;
            }
            for (int index = 0; index < 3; index++)
            {
                float x = -16 + index * 7.3f, z = 31 + (index % 2) * 3.4f;
                BVBuilder.Box("Distant works wall", new Vector3(7.7f, 4.6f + index, 4.8f),
                    new Vector3(x, (4.6f + index) * .5f, z), brick, root, collision: false);
                BVBuilder.Box("Distant works cornice", new Vector3(7.8f, .24f, 4.9f),
                    new Vector3(x, 4.6f + index, z), stone, root, collision: false);
                var stack = PlaceAtGround("Assets/Art/Props/StreetKit/kit_chimney.fbx",
                    root, new Vector3(x + 1.2f, 4.6f + index, z + .46f), 0f, 2.7f + .57f * index);
                foreach (var part in stack.GetComponentsInChildren<MeshRenderer>())
                    part.sharedMaterial = part.name.EndsWith("@iron", StringComparison.Ordinal) ? iron : brick;
            }
        }

        internal static void PlaceLayoutB(Transform layout)
        {
            var square = Anchor(layout, "Clock square streets", Vector3.zero);
            var setts = Require<Material>(Folder + "SquareSetts.mat");
            var approach = Require<Material>(Folder + "SquareSouthSetts.mat");
            var stone = Require<Material>(Folder + "ClockStone.mat");
            var iron = Require<Material>(Folder + "ClockCastIron.mat");
            var brick = Require<Material>(Folder + "ClockBrick.mat");
            void SurfaceAt(string name, float x, float z, float width, float length, float y, Material material)
                => BVBuilder.Box(name, new Vector3(width, .06f, length), new Vector3(x, y - .03f, z), material, square);

            SurfaceAt("Clock square paving", 34, 22.5f, 22, 15, 0.06f, setts);
            SurfaceAt("Stair approach paving", 26.25f, 14.25f, 6.5f, 1.5f, 0.06f, approach);
            SurfaceAt("Upper east street", 51.5f, 18, 13, 5, 0.05f, approach);

            for (int i = 0; i < 15; i++)
            {
                float z = 15.5f + i * .95f;
                foreach (float x in new[] { 23.2f, 44.75f })
                    BVBuilder.Box("Granite curb", new Vector3(.24f, .10f, .92f), new Vector3(x, 0.08f, z), stone, square, collision: false);
            }
            BVBuilder.Box("Rainwater channel", new Vector3(.18f, .01f, 13.8f), new Vector3(44.4f, 0.069f, 22.3f), iron, square, collision: false);
            for (int i = 0; i < 3; i++)
                PlaceAtGround(Industry + "FactoryBay.prefab", square, new Vector3(48.3f + i * 6.4f, 0f, 46), 0f, 1f);
            BVBuilder.Box("Factory back wall", new Vector3(19f, 4.3f, 5.2f), new Vector3(54.7f, 2.15f, 49), brick, square);
            PlaceAtGround(Industry + "ChimneyStack.prefab", square, new Vector3(55, 0f, 52), 0f, .82f);
            PlaceAtGround(Industry + "ChimneyStack.prefab", square, new Vector3(63, 0f, 57), 0f, .94f);
            PlaceAtGround(Industry + "PipeRack.prefab", square, new Vector3(49, 0f, 40), 90f, 1f);
            InstallLamp(square, new Vector3(28.4f, 0.06f, 25.4f), iron);
            InstallLamp(square, new Vector3(42.5f, 0.06f, 27.2f), iron);
            EncloseWithOriginalFronts(square, true);
        }

        static void EncloseWithOriginalFronts(Transform root, bool layoutB = false)
        {
            var square = root.gameObject.scene;
            var sharedSource = SceneManager.GetSceneByPath(OriginalTown);
            bool openedHere = !sharedSource.isLoaded;
            if (openedHere) sharedSource = EditorSceneManager.OpenScene(OriginalTown, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(square);
            try
            {
                var roots = sharedSource.GetRootGameObjects();
                var environment = roots.Single(item => item.name == "GeneratedEnvironment").transform;
                var hierarchy = roots.SelectMany(item => item.GetComponentsInChildren<Transform>(true)).ToArray();
                var architecture = hierarchy.Single(item => item.name == P1StreetArchitecture.RootName);
                var masonry = hierarchy.Single(item => item.name == P1FacadeCraft.RootName);
                if (layoutB)
                {
                    Place("Bookshop", new Vector3(1.6f, 0f, 7.3f), 0, .84f);
                    Place("Grocery", new Vector3(12.4f, 0f, 9.5f), 0, .82f);
                    Place("Repairs", new Vector3(21f, 0f, 21f), -90, .90f);
                    Place("Photo", new Vector3(21f, 0f, 32.5f), -90, .86f);
                    Place("Cafe", new Vector3(51f, 0f, 26f), 90, .91f);
                    Place("Tailor", new Vector3(51f, 0f, 35f), 90, .86f);
                }
                else
                {
                    Place("Bookshop", new Vector3(-5.8f, .05f, 14.4f), 0, .89f);
                    Place("Grocery", new Vector3(5.6f, .05f, 14.9f), 0, .87f);
                    Place("Repairs", new Vector3(-17.8f, .025f, 3.8f), -90, .93f);
                    Place("Cafe", new Vector3(18.8f, .025f, 2.7f), 90, .94f);
                    Place("Tailor", new Vector3(20.4f, .025f, -6.4f), 90, .89f);
                    Place("Photo", new Vector3(-19f, .025f, -5.7f), -90, .84f);
                }

                void Place(string name, Vector3 at, float yaw, float size)
                {
                    var original = environment.Find(name);
                    var trims = architecture.Find("Street_" + name);
                    var wallSkin = masonry.Find("Facade_" + name);
                    if (!original || !trims || !wallSkin || !wallSkin.Find("WallSkin"))
                        throw new InvalidOperationException("V03 缺少临街侧资产：" + name);
                    var facade = Anchor(root, name + " street frontage", Vector3.zero);
                    CopyStreetMeshes(original, original, facade);
                    CopyStreetMeshes(trims, original, facade);
                    CopyStreetMeshes(wallSkin, original, facade);
                    var bounds = P1RoomAssets.Bounds(facade.gameObject);
                    var obstruction = facade.gameObject.AddComponent<BoxCollider>();
                    obstruction.center = bounds.center;
                    obstruction.size = bounds.size;
                    facade.localScale = Vector3.one * size;
                    facade.rotation = Quaternion.Euler(0, yaw, 0);
                    facade.position = at - facade.TransformVector(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
                    if (name == "Tailor") AlignTailorSignToWall(facade);
                }
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(sharedSource, true);
            }
        }

        /// <summary>BV-09：Tailor 的吊牌挂臂从 V03 复制过来后离墙约 0.146m，按最终世界的实际包围盒把整套 Sign 贴回墙面。</summary>
        static void AlignTailorSignToWall(Transform facade)
        {
            var wall = facade.Find("WallSkin");
            var arm = facade.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "GEO-SignArm@iron");
            if (wall == null || wall.GetComponent<Renderer>() == null || arm == null)
            {
                Debug.LogWarning("[TownClockSquare] Tailor 吊牌/墙面引用缺失，跳过贴墙校正。");
                return;
            }
            float gap = wall.GetComponent<Renderer>().bounds.min.x - arm.bounds.min.x;
            if (Mathf.Abs(gap) <= .02f) return;
            if (Mathf.Abs(gap) > .4f)
            {
                Debug.LogWarning($"[TownClockSquare] Tailor 吊牌离墙 {gap:F3}m 超出预期范围，仅报告不改动。");
                return;
            }
            var shift = new Vector3(gap - .008f, 0f, 0f);   // 内端嵌入墙面 8mm，保证接触又不穿出另一面
            foreach (var part in facade.GetComponentsInChildren<Transform>(true))
                if (part.parent == facade && part.name.StartsWith("GEO-Sign", StringComparison.Ordinal))
                    part.position += shift;
            Debug.Log($"[TownClockSquare] Tailor 吊牌贴墙：gap {gap:F3}m → {gap - shift.x:F3}m（整组 Sign 平移 {shift.x:F3}m）");
        }

        static void CopyStreetMeshes(Transform subtree, Transform sourceOrigin, Transform destination)
        {
            foreach (var source in subtree.GetComponentsInChildren<MeshRenderer>())
            {
                if (!source.enabled) continue;
                var mesh = source.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh || source.sharedMaterials.Any(material => !material)) continue;
                var part = Anchor(destination, source.name, sourceOrigin.InverseTransformPoint(source.transform.position));
                part.localRotation = Quaternion.Inverse(sourceOrigin.rotation) * source.transform.rotation;
                part.localScale = source.transform.lossyScale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;
            }
        }

        static void Lighting(Transform root)
        {
            RenderSettings.skybox = Require<Material>("Assets/MVD/Art/PostFX/BV_NightOvercast.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(154, 163, 175, 255);
            RenderSettings.ambientEquatorColor = new Color32(126, 132, 142, 255);
            RenderSettings.ambientGroundColor = new Color32(87, 83, 77, 255);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = .74f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color32(77, 88, 101, 255);
            RenderSettings.fogDensity = .017f;
            var sun = Anchor(root, "Overcast key", Vector3.zero).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color32(207, 221, 239, 255);
            sun.intensity = .83f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .46f;
            sun.transform.rotation = Quaternion.Euler(45, -35, 0);
            RenderSettings.sun = sun;
            var skyBounce = Anchor(root, "Overcast storefront fill", Vector3.zero).gameObject.AddComponent<Light>();
            skyBounce.type = LightType.Directional;
            skyBounce.color = new Color32(208, 221, 233, 255);
            skyBounce.intensity = .28f;
            skyBounce.transform.rotation = Quaternion.Euler(21, 25, 0);
            var volume = Anchor(root, "Town square grade", Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = SquareGrade();

            var probe = Anchor(root, "Square reflection", new Vector3(.8f, 2.9f, -3.2f)).gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            probe.resolution = 128;
            probe.farClipPlane = 65;
            probe.size = new Vector3(24, 12, 22);
            probe.boxProjection = true;
            probe.intensity = .85f;
        }

        static VolumeProfile SquareGrade()
        {
            const string path = Folder + "SquareGrade.asset";
            var grade = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!grade)
            {
                grade = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(grade, path);
                var source = Require<VolumeProfile>("Assets/MVD/Art/PostFX/BV_GlobalVolume.asset");
                foreach (var setting in source.components.Where(item => item is Tonemapping or ColorAdjustments or Bloom))
                {
                    var copy = Object.Instantiate(setting);
                    copy.name = setting.name;
                    AssetDatabase.AddObjectToAsset(copy, grade);
                    grade.components.Add(copy);
                }
            }
            if (!grade.TryGet<Bloom>(out var bloom) || !grade.TryGet<ColorAdjustments>(out var color))
                throw new InvalidOperationException("广场 Volume 缺少灯光与颜色设置。");
            bloom.intensity.Override(.14f);
            color.postExposure.Override(.24f);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(color);
            EditorUtility.SetDirty(grade);
            return grade;
        }

        static void AddPlayer(Transform root)
        {
            var game = new GameObject("Preview game").AddComponent<PrototypeGameManager>();
            game.WorldOnly = true;
            game.RespawnPoint = new Vector3(3.5f, .06f, -10.1f);
            game.FallSafePoint = game.RespawnPoint;
            game.RespawnYaw = -19f;
            game.Perspectives = game.gameObject.AddComponent<PerspectiveManager>();
            game.Perspectives.Game = game;
            game.Perspectives.Sun = RenderSettings.sun;
            var player = new GameObject("Preview walker").AddComponent<FirstPersonController>();
            player.transform.SetPositionAndRotation(game.RespawnPoint, Quaternion.Euler(0, game.RespawnYaw, 0));
            var body = player.GetComponent<CharacterController>();
            body.height = 1.76f;
            body.radius = .30f;
            body.center = Vector3.up * .88f;
            body.stepOffset = .26f;
            player.Game = game;
            game.Player = player;
            player.View = Anchor(player.transform, "Player view", Vector3.up * 1.61f).gameObject.AddComponent<Camera>();
            player.View.clearFlags = CameraClearFlags.Skybox;
            player.View.fieldOfView = 64f;
            player.View.nearClipPlane = .045f;
            player.View.allowHDR = true;
            player.View.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            player.View.gameObject.AddComponent<AudioListener>();
            var preview = game.gameObject.AddComponent<TownClockSquarePreview>();
            preview.Clock = root.GetComponentInChildren<TownClockLandmark>();
            preview.Game = game;
        }

        internal static void StreetLantern(Transform root, Vector3 position) =>
            InstallLamp(root, position, Require<Material>(Folder + "ClockCastIron.mat"));

        /// <summary>在已布置好的世界里找灯脚正下方最近的有效可见地面高度（忽略导航用的 GuidanceYard 隐形碰撞盒）。</summary>
        internal static float VisibleGroundY(Vector3 foot, Transform ignore)
        {
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(new Vector3(foot.x, foot.y + .35f, foot.z), Vector3.down, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float ground = float.NaN;
            foreach (var hit in hits)
            {
                if (ignore != null && hit.collider.transform.IsChildOf(ignore)) continue;
                if (hit.normal.y < .85f || hit.collider.name.StartsWith("Guidance", StringComparison.Ordinal)) continue;
                if (Mathf.Abs(hit.point.y - foot.y) > .12f) continue;   // 不把墙顶、桌面等非路面当承托面
                if (float.IsNaN(ground) || hit.point.y > ground) ground = hit.point.y;
            }
            return ground;
        }

        static void InstallLamp(Transform root, Vector3 foot, Material iron)
        {
            var model = Instance(Lamp, root);
            model.transform.localScale *= 3.5f / P1RoomAssets.Bounds(model).size.y;
            var bounds = P1RoomAssets.Bounds(model);
            model.transform.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            // foot 来自旧布局硬编码，不代表最终铺装面。按真实世界的地面射线校正底座，避免浮空或埋进铺装。
            float ground = VisibleGroundY(foot, model.transform);
            if (!float.IsNaN(ground))
                model.transform.position += Vector3.up * (ground - P1RoomAssets.Bounds(model).min.y);
            var lantern = Surface("SquareLanternGlass", "#BBA287", .61f, Street + "P1_SwapLampGlass.mat");
            lantern.SetColor("_EmissionColor", new Color(1.5f, .81f, .39f));
            P1Fenestration.SetSwapLampMaterials(model.transform, lantern, iron);
            if (!P1Fenestration.TryGetSwapLampBulb(model.transform, out var bulb))
                throw new InvalidOperationException("广场路灯缺灯泡网格。");
            var lamp = BVBuilder.PointLight("Warm lamp", bulb + Vector3.down * .25f, "#F6CA9D", 7.0f, 3.2f, true, root);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 86;
            lamp.innerSpotAngle = 53;
            lamp.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = .46f;
        }

        static GameObject PlaceAtGround(string path, Transform root, Vector3 position, float yaw, float scale)
        {
            var model = Instance(path, root);
            model.transform.rotation = Quaternion.Euler(0, yaw, 0) * model.transform.rotation;
            model.transform.localScale *= scale;
            var bounds = P1RoomAssets.Bounds(model);
            model.transform.position += position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return model;
        }

        static AudioSource Sound(Transform parent, string name, Vector3 at, string clip, bool loop, float volume, float distance)
        {
            var source = Anchor(parent, name, at).gameObject.AddComponent<AudioSource>();
            source.clip = Require<AudioClip>($"Assets/MVD/Audio/Immersive/{clip}.wav");
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = volume;
            source.spatialBlend = 1;
            source.minDistance = 1.8f;
            source.maxDistance = distance;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        static GameObject Instance(string path, Transform parent) =>
            (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(path), parent);

        static Transform Anchor(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        static Material Surface(string name, string tint, float smoothness, string source = null, float metal = 0, Vector2? tiling = null)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = source == null ? new Material(Shader.Find("Universal Render Pipeline/Lit")) : new Material(Require<Material>(source));
                material.name = name;
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = BVUi.Hex(tint);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metal);
            if (tiling.HasValue) material.SetTextureScale("_BaseMap", tiling.Value);
            EditorUtility.SetDirty(material);
            return material;
        }

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
    }
}
