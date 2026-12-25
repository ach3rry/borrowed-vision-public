using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static class SceneCorrectionGenerator
    {
        public const string CorrectedScene = TownMVDGenerator.Root + "Scenes/Town_MVD_V03.unity";
        const string DataPath = TownMVDGenerator.Root + "Data/town_layout_v03.json";
        static BlockGeometry geo;
        static BlockLayout layout;
        static PrototypeGameManager game;

        [MenuItem("Tools/Group 9/V03/Generate Geometry Gate B")]
        public static void GateB() => Generate(2);
        [MenuItem("Tools/Group 9/V03/Generate Details Gate C")]
        public static void GateC() => Generate(3);
        [MenuItem("Tools/Group 9/V03/Generate Lit Environment Gate D")]
        public static void GateD() => Generate(4);

        public static void Generate(int stage)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请停止 Play 后再生成场景，运行中不改写玩法状态。");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(CorrectedScene) && !AssetDatabase.CopyAsset(TownMVDGenerator.MvdScene, CorrectedScene))
                throw new IOException("无法复制原场景，原场景保持不变。");
            var scene = EditorSceneManager.OpenScene(CorrectedScene);
            GenerateInOpenScene(stage);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("旧场景保存失败（文件只读或被占用）：" + scene.path);
            AssetDatabase.SaveAssets();
            TitleSceneBuilder.ConfigureBuildScenes();
            Directory.CreateDirectory(SceneCorrectionAudit.Output);
            File.Copy(DataPath, SceneCorrectionAudit.Output + "town_layout.json", true);
        }

        public static void GenerateInOpenScene(int stage)
        {
            layout = BlockLayout.Load();
            game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null || game.Player == null || game.Perspectives == null) throw new InvalidDataException("场景缺少玩法引用。");
            var stageRoot = new GameObject("GeneratedEnvironment_Staging").transform;
            bool committed = false;
            try
            {
                geo = new BlockGeometry(stageRoot, stage, layout.windowModule);
                geo.Group("Stage_" + stage, Vector3.zero);
                Station();
                Street();
                Square();
                EastBank();
                Skyline();
                foreach (var marker in layout.cameraMarkers)
                {
                    var t = geo.Group("CameraMarker_" + marker.id, new Vector3(marker.x, marker.y, marker.z));
                    t.LookAt(new Vector3(marker.lookX, marker.lookY, marker.lookZ));
                }
                geo.SaveModules();
                foreach (var renderer in stageRoot.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.GetComponent<TextMesh>() == null) GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
                var old = GameObject.Find("GeneratedEnvironment");
                if (old != null) Undo.DestroyObjectImmediate(old);
                stageRoot.name = "GeneratedEnvironment";
                Undo.RegisterCreatedObjectUndo(stageRoot.gameObject, "V03 场景几何更新");
                RetireGeneratedScenery();
                BridgeStructure(stage);
                SealStructure(stage);
                if (stage >= 4) Lighting();
                game.Player.View.transform.localPosition = new Vector3(0, 1.65f, 0);
                EditorSceneManager.MarkSceneDirty(game.gameObject.scene);
                committed = true;
                Debug.Log($"V03_GATE_{stage}_GENERATION_PASS: {stageRoot.GetComponentsInChildren<Transform>(true).Length} objects; gameplay references preserved; seed={layout.randomSeed}");
            }
            finally
            {
                if (!committed && stageRoot != null) UnityEngine.Object.DestroyImmediate(stageRoot.gameObject);
            }
        }

        static void RetireGeneratedScenery()
        {
            var oldRoot = GameObject.Find("GeneratedTown").transform;
            string[] owned = { "StationBuilding_Root", "Shop_0", "Shop_1", "Shop_2", "Observatory_Root", "station_canopy", "canopy_column", "StreetLamp", "LampHousing", "BenchSeat", "BenchBack", "BenchLeg", "PhoneBooth", "LitterBin", "square_monument" };
            foreach (var t in oldRoot.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (t == null) continue;
                if (owned.Contains(t.name) || t.GetComponent<TextMesh>() != null) Undo.DestroyObjectImmediate(t.gameObject);
            }
            foreach (var t in oldRoot.GetComponentsInChildren<Transform>(true))
            {
                var renderer = t.GetComponent<Renderer>();
                if (renderer == null) continue;
                if (t.name == "perimeter_wall" || t.name == "west_bound" || t.name == "east_bound") renderer.enabled = false;
                if (t.name.StartsWith("ground_") || t.name == "street_link") renderer.sharedMaterial = geo.Pavement;
                if (t.name is "archive_rear" or "archive_side" or "front_wall_segment" or "door_lintel" or "alcove_lintel" or "alcove_partition" or "alcove_back") renderer.sharedMaterial = geo.Plaster;
                if (t.name == "archive_roof") renderer.sharedMaterial = geo.WarmConcrete;
            }
            game.Perspectives.Seal.GetComponent<Renderer>().sharedMaterial = geo.WarmConcrete;
            game.Door.GetComponent<Renderer>().sharedMaterial = geo.Paint;
            game.Perspectives.Bridge.GetComponentsInChildren<Renderer>(true).First(r => r.name == "bridge_A").sharedMaterial = geo.Timber;
        }

        static void Station()
        {
            var station = geo.Building(layout.station, true);
            for (int i = 0; i < 6; i++)
            {
                float x = new[] { -7.5f, -5f, -2.5f, 2.5f, 5f, 7.5f }[i];
                geo.Window(station, new Vector3(x, 1.9f, -5.17f), 1.5f, 2.2f, i == 4);
            }
            geo.Box("StationCanopy", new Vector3(-74, 3.25f, -5.1f), new Vector3(19.5f, .22f, 4.2f), geo.Metal);
            foreach (float x in new[] { -82f, -66f }) geo.Box("CanopyColumn", new Vector3(x, 1.6f, -4), new Vector3(.16f, 3.2f, .16f), geo.Metal);
            geo.Box("StationPavement", new Vector3(-74, .025f, -4), new Vector3(24, .05f, 5), geo.Pavement, layer: 8);
            geo.Box("StationKerb", new Vector3(-74, .06f, -1.5f), new Vector3(24, .12f, .18f), geo.WarmConcrete);
            geo.Bench(new Vector3(-82, 0, -4.5f), 180);
            geo.Bench(new Vector3(-67, 0, -4.5f), 180);
            geo.StreetLamp(new Vector3(-88, 0, -1), 0, true);
            geo.StreetLamp(new Vector3(-59, 0, -6), 180, true);
            geo.Planter(new Vector3(-88, 0, 8), true);
            geo.Planter(new Vector3(-61, 0, 13));
            var timetable = geo.Group("StationTimetable", new Vector3(-65, 0, 3), 90);
            geo.Box("TimetablePost", new Vector3(0, 1.2f, 0), new Vector3(.08f, 2.4f, .08f), geo.Metal, timetable);
            geo.Box("TimetableCase", new Vector3(0, 1.9f, 0), new Vector3(.7f, .8f, .14f), geo.Paint, timetable);
            geo.Plaque(timetable, new Vector3(0, 1.9f, -.1f), "时刻表", .7f, .045f);
            var notice = GameObject.Find("NoticeBoard");
            if (notice != null) notice.GetComponent<Renderer>().sharedMaterial = geo.Timber;
            if (!geo.Details) return;
            geo.Box("StationInteriorCounter", new Vector3(-79, .6f, -14), new Vector3(3, 1.2f, 1), geo.Timber);
            geo.Bench(new Vector3(-69, .08f, -15));
            foreach (float z in new[] { -23f, -24.4f })
                geo.Box("RailTrack", new Vector3(-76, .13f, z), new Vector3(37, .12f, .10f), geo.Metal, collision: false);
            for (int x = -94; x <= -57; x += 2)
                geo.Box("RailSleeper", new Vector3(x, .05f, -23.7f), new Vector3(.2f, .1f, 2.1f), geo.Timber, collision: false);
            geo.Box("PlatformRoof", new Vector3(-75, 3.4f, -20.5f), new Vector3(32, .2f, 3), geo.Roof, collision: false);
            foreach (float x in new[] { -89f, -76f, -61f })
                geo.Box("PlatformSupport", new Vector3(x, 1.7f, -20.5f), new Vector3(.15f, 3.4f, .15f), geo.Metal);
        }

        static void Street()
        {
            geo.Box("MainStreetAsphalt", new Vector3(-37.5f, -.015f, 0), new Vector3(31, .03f, layout.street.roadHalfWidth * 2), geo.CoolConcrete, layer: 8);
            foreach (float z in new[] { 7.8f, -8.8f })
                geo.Box("ContinuousSidewalk", new Vector3(-37.5f, .035f, z), new Vector3(31, .07f, z > 0 ? 5.6f : 7.6f), geo.Pavement, layer: 8);
            foreach (float z in new[] { -5f, 5f })
            {
                geo.Box("StreetKerb", new Vector3(-37.5f, .06f, z), new Vector3(31, .12f, .18f), geo.WarmConcrete);
                geo.Box("DrainChannel", new Vector3(-37.5f, .005f, z > 0 ? z - .17f : z + .17f), new Vector3(31, .01f, .16f), geo.Metal, collision: false);
            }
            if (geo.IndustrialNight)
            {
                var street = new IndustrialStreet(geo);
                foreach (var shop in layout.shops) street.Build(shop);
            }
            else
                foreach (var shop in layout.shops) geo.Building(shop);
            foreach (var b in layout.neighbours) geo.Building(b);
            if (!geo.Details) return;
            foreach (float x in new[] { -50f, -30f }) geo.StreetLamp(new Vector3(x, 0, 7));
            geo.StreetLamp(new Vector3(-41, 0, -10.5f), 180);
            geo.Box("RubbishBin", new Vector3(-46, .47f, 9), new Vector3(.55f, .94f, .55f), geo.Paint);
            geo.Box("NewspaperCrate", new Vector3(-50.5f, .25f, 10.4f), new Vector3(.9f, .5f, .65f), geo.Timber);
            var bicycle = geo.Group("ParkedBicycle", new Vector3(-34, 0, 9.3f), 90);
            foreach (float z in new[] { -.65f, .65f })
            {
                var wheel = geo.Round("BicycleWheel", PrimitiveType.Cylinder, new Vector3(0, .38f, z), new Vector3(.67f, .035f, .67f), geo.Metal, bicycle);
                wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            geo.Box("BicycleFrame", new Vector3(0, .55f, 0), new Vector3(.08f, .1f, 1.3f), geo.Paint, bicycle, false);
            geo.Box("BicycleSeat", new Vector3(0, .95f, -.2f), new Vector3(.2f, .08f, .35f), geo.Timber, bicycle, false);
            foreach (float x in new[] { -52f, -23f })
            {
                geo.Box("UtilityPole", new Vector3(x, 4, -11.8f), new Vector3(.2f, 8, .2f), geo.Timber);
                geo.Box("UtilityCrossarm", new Vector3(x, 7.3f, -11.8f), new Vector3(.15f, .15f, 1.8f), geo.Metal, collision: false);
            }
            for (int i = 0; i < 8; i++)
            {
                float x = -52 + i * 29f / 8;
                var a = new Vector3(x, 7.1f - Mathf.Sin(i * Mathf.PI / 8) * .55f, -11.5f);
                var b = new Vector3(x + 29f / 8, 7.1f - Mathf.Sin((i + 1) * Mathf.PI / 8) * .55f, -11.5f);
                var cable = geo.Box("OverheadCable", (a + b) / 2, new Vector3(.025f, .025f, Vector3.Distance(a, b)), geo.Metal, collision: false);
                cable.transform.rotation = Quaternion.LookRotation(b - a);
            }
            if (!geo.IndustrialNight)
                for (int x = -52; x < -22; x += 2)
                    foreach (float z in new[] { 7.7f, -9f }) geo.Box("PavementJoint", new Vector3(x, .076f, z), new Vector3(.025f, .008f, z > 0 ? 5.2f : 7.2f), geo.CoolConcrete, collision: false);
        }

        static void Square()
        {
            var hall = geo.Group("SquareNorthPublicBuilding", new Vector3(1, 0, 26));
            geo.Box("HallCore", new Vector3(0, 3.3f, 2), new Vector3(37, 6.6f, 6), geo.Plaster, hall);
            geo.Box("ColonnadeRoof", new Vector3(0, 4.1f, -3), new Vector3(39, .45f, 6.5f), geo.WarmConcrete, hall);
            geo.Box("HallCornice", new Vector3(0, 6.75f, 2), new Vector3(38, .35f, 7), geo.WarmConcrete, hall);
            for (int i = 0; i < 8; i++)
            {
                float x = -17.5f + i * 5;
                geo.Box("ColonnadePier", new Vector3(x, 2, -5.1f), new Vector3(.38f, 4, .55f), geo.WarmConcrete, hall);
                if (i < 7) geo.Window(hall, new Vector3(x + 2.4f, 2.2f, -1.17f), 2.2f, 2.7f, i == 4);
            }
            geo.Box("PlazaLowMonument", new Vector3(0, .7f, 4), new Vector3(.7f, 1.4f, .7f), geo.Metal);
            geo.Box("PlazaInsetRing", new Vector3(0, .012f, 4), new Vector3(5, .024f, 5), geo.WarmConcrete, collision: false);
            geo.Planter(new Vector3(-15, 0, 17), true);
            geo.Planter(new Vector3(17, 0, -18), true);
            geo.Bench(new Vector3(-8, 0, 18), 180);
            geo.Bench(new Vector3(13, 0, 18), 180);
            foreach (float x in new[] { -19f, 20f }) geo.StreetLamp(new Vector3(x, 0, -19), 0, true);
            foreach (float x in new[] { 23.8f, 42.2f })
            {
                geo.Box("CanalRetainingWall", new Vector3(x, -3.5f, 0), new Vector3(.45f, 7, 56), geo.CoolConcrete);
                foreach (float z in new[] { -15.7f, 15.7f })
                    geo.Rail(new Vector3(x, 0, z - 12.2f), new Vector3(x, 0, z + 12.2f));
            }
            geo.Box("CanalWater", new Vector3(33, -5, 0), new Vector3(17.5f, .03f, 56), geo.Glass, collision: false);
            if (!geo.Details) return;
            for (int x = -20; x < 24; x += 4)
                geo.Box("PlazaPavingJointX", new Vector3(x, .006f, -1), new Vector3(.035f, .012f, 38), geo.CoolConcrete, collision: false);
            for (int z = -18; z <= 18; z += 4)
                geo.Box("PlazaPavingJointZ", new Vector3(0, .006f, z), new Vector3(43, .012f, .035f), geo.CoolConcrete, collision: false);
            foreach (float x in new[] { 25f, 41f })
            {
                var pipe = geo.Round("CanalServicePipe", PrimitiveType.Cylinder, new Vector3(x, -2.8f, 0), new Vector3(.25f, 27, .25f), geo.Metal);
                pipe.transform.rotation = Quaternion.Euler(90, 0, 0);
            }
        }

        static void EastBank()
        {
            geo.Box("ArchiveApproachPaving", new Vector3(53, .012f, 0), new Vector3(22, .024f, 6), geo.Pavement, collision: false);
            geo.Box("ApproachBorderNorth", new Vector3(53, .018f, 3), new Vector3(22, .035f, .2f), geo.WarmConcrete, collision: false);
            geo.Box("ApproachBorderSouth", new Vector3(53, .018f, -3), new Vector3(22, .035f, .2f), geo.WarmConcrete, collision: false);
            geo.StreetLamp(new Vector3(48, 0, -8), 0, true);
            geo.StreetLamp(new Vector3(61, 0, 16), 180);
            geo.Planter(new Vector3(59, 0, -12));
            var facade = geo.Group("ArchiveArticulatedFacade", new Vector3(64, 0, 0), 90);
            foreach (float z in new[] { -15.2f, -11.2f, -7.2f, -3.2f, 3.2f, 5.8f, 11.2f, 15.2f })
                geo.Box("ArchivePilaster", new Vector3(-z, 3.4f, -.3f), new Vector3(.28f, 6.8f, .45f), geo.WarmConcrete, facade);
            foreach (float z in new[] { -13f, -9f, -5f, 0, 4f, 8.5f, 13f })
                geo.Window(facade, new Vector3(-z, 4.8f, -.23f), 1.55f, 1.5f, z == -5);
            foreach (float z in new[] { -13f, -9f, -5f, 4f, 13f })
                geo.Window(facade, new Vector3(-z, 1.6f, -.23f), 1.55f, 1.6f);
            geo.Box("ArchiveStoreyBand", new Vector3(0, 3.35f, -.3f), new Vector3(30.5f, .2f, .5f), geo.CoolConcrete, facade, false);
            geo.Box("ArchiveDeepCornice", new Vector3(0, 6.8f, -.4f), new Vector3(31, .25f, .9f), geo.WarmConcrete, facade, false);
            geo.Box("ArchiveParapet", new Vector3(0, 7.3f, -.05f), new Vector3(30.6f, .55f, .35f), geo.Plaster, facade, false);
            foreach (float x in new[] { -1.5f, 1.5f })
                geo.Box("ArchiveDoorJamb", new Vector3(x, 1.3f, -.25f), new Vector3(.2f, 2.6f, .45f), geo.Metal, facade);
            geo.Box("ArchiveEntryCanopy", new Vector3(0, 2.9f, -1), new Vector3(5.7f, .2f, 2.5f), geo.WarmConcrete, facade);
            geo.Box("ArchiveEntryStep", new Vector3(0, .04f, -1), new Vector3(5.4f, .08f, 2.4f), geo.WarmConcrete, facade, true, 8);
            if (!geo.Details) return;
            geo.Plaque(facade, new Vector3(0, 3.85f, -.47f), "旧档案馆", 2.8f, .07f);
            geo.Plaque(facade, new Vector3(2.15f, 1.6f, -.6f), "07", .5f, .06f);
            geo.Box("ArchiveCanopyLight", new Vector3(0, 2.77f, -.9f), new Vector3(2, .05f, .25f), geo.Lamp, facade, false);
            geo.Box("AlcoveRecordCabinet", new Vector3(67.4f, .5f, 8.5f), new Vector3(.65f, 1, 2.4f), geo.Timber);
            geo.Box("AlcoveLamp", new Vector3(67, 2.5f, 8.5f), new Vector3(.4f, .05f, .4f), geo.Lamp, collision: false);
            for (int i = 0; i < 4; i++)
            {
                geo.Box("InteriorPaperStack", new Vector3(79.7f, 1.25f + i * .04f, -.6f + i * .35f), new Vector3(.65f, .035f, .42f), geo.Plaster, collision: false);
                geo.Box("ShelfLedger", new Vector3(73 + i * 3, 1.8f, -4.7f), new Vector3(1.5f, .35f, .4f), geo.Paint, collision: false);
            }
            foreach (float x in new[] { 68f, 75f, 82f })
                geo.Box("InteriorCeilingBeam", new Vector3(x, 6.7f, 0), new Vector3(.25f, .35f, 29), geo.CoolConcrete, collision: false);
            geo.Box("InteriorFloorBorder", new Vector3(75, .012f, 0), new Vector3(20, .024f, 10), geo.WarmConcrete, collision: false);
        }

        static void BridgeStructure(int stage)
        {
            var bridge = game.Perspectives.Bridge.transform;
            var old = bridge.Find("EnvironmentV03_BridgeStructure");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var g = new BlockGeometry(bridge, stage, layout.windowModule);
            var root = g.Group("EnvironmentV03_BridgeStructure", Vector3.zero);
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                g.Box("BridgeEdgeGirder", new Vector3(33, -.5f, z), new Vector3(18, .65f, .3f), g.Metal, root);
                foreach (float x in new[] { 25f, 41f }) g.Box("BridgePier", new Vector3(x, -2.5f, z), new Vector3(.6f, 5, .6f), g.CoolConcrete, root);
            }
            if (stage >= 3)
            {
                for (int x = 25; x < 42; x++) g.Box("BridgeDeckJoint", new Vector3(x, .007f, 0), new Vector3(.035f, .014f, 4.6f), g.Metal, root, false);
                g.Plaque(root, new Vector3(32, 1.25f, 1.22f), "07", .45f, .06f);
            }
        }

        static void SealStructure(int stage)
        {
            var seal = game.Perspectives.Seal.transform;
            var old = seal.Find("EnvironmentV03_SealFrame");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            if (stage < 3) return;
            var g = new BlockGeometry(seal, stage, layout.windowModule);
            var root = g.Group("EnvironmentV03_SealFrame", Vector3.zero);
            root.localScale = new Vector3(1 / seal.localScale.x, 1 / seal.localScale.y, 1 / seal.localScale.z);
            // 装饰随封闭立面一起切换，不会封住管理员视角入口。
            foreach (float z in new[] { -1.5f, 1.5f })
                g.Box("SealFrame", new Vector3(-.23f, 0, z), new Vector3(.1f, 2.2f, .06f), g.Metal, root, false);
        }

        static void Skyline()
        {
            var g = geo.Group("ContinuousHighlandTerrain", Vector3.zero);
            const int columns = 30, rows = 20;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BlockGeometry.ArtPath + "Meshes/HighlandTerrain.asset");
            if (mesh == null)
            {
                mesh = new Mesh { name = "ContinuousHighland" };
                AssetDatabase.CreateAsset(mesh, BlockGeometry.ArtPath + "Meshes/HighlandTerrain.asset");
            }
            {
                var vertices = new Vector3[(columns + 1) * (rows + 1)];
                for (int z = 0; z <= rows; z++)
                    for (int x = 0; x <= columns; x++)
                    {
                        float px = -260 + x * 520f / columns, pz = 29 + z * 265f / rows;
                        float hill = 22 * Mathf.Exp(-((px - 18) * (px - 18) + (pz - 95) * (pz - 95)) / 3600f);
                        float rise = Mathf.Clamp01((pz - 29) / 50);
                        vertices[z * (columns + 1) + x] = new Vector3(px, -.2f + rise * (1 + hill + Mathf.Sin(px * .035f) * Mathf.Sin(pz * .025f) * 3), pz);
                    }
                var triangles = new int[columns * rows * 6];
                int n = 0;
                for (int z = 0; z < rows; z++)
                    for (int x = 0; x < columns; x++)
                    {
                        int a = z * (columns + 1) + x;
                        triangles[n++] = a; triangles[n++] = a + columns + 1; triangles[n++] = a + 1;
                        triangles[n++] = a + 1; triangles[n++] = a + columns + 1; triangles[n++] = a + columns + 2;
                    }
                mesh.vertices = vertices;
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
            }
            g.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.gameObject.AddComponent<MeshRenderer>().sharedMaterial = geo.Leaves;
            var landmark = geo.Group("HighlandObservatory", new Vector3(18, 20, 85));
            geo.Box("ObservatoryHorizontalHall", new Vector3(0, 14, 0), new Vector3(46, 8, 17), geo.Plaster, landmark, false);
            geo.Box("ObservatoryRoofOverhang", new Vector3(0, 18.3f, 0), new Vector3(48, .6f, 19), geo.CoolConcrete, landmark, false);
            foreach (float x in new[] { -18f, 18f }) geo.Box("ObservatoryPylon", new Vector3(x, 4, 0), new Vector3(4, 20, 12), geo.WarmConcrete, landmark, false);
            geo.Box("ObservationSlit", new Vector3(0, 14, -8.6f), new Vector3(32, 1.6f, .2f), geo.Glass, landmark, false);
            geo.Box("ObservatoryTower", new Vector3(25, 20, 3), new Vector3(6, 40, 7), geo.WarmConcrete, landmark, false);
            geo.Round("RadarDome", PrimitiveType.Sphere, new Vector3(25, 42, 3), new Vector3(11, 11, 11), geo.Plaster, landmark);
            geo.Box("RadarDrum", new Vector3(25, 39, 3), new Vector3(10, 2, 10), geo.Metal, landmark, false);
            for (int i = 0; i < 13; i++)
            {
                float x = -155 + i * 22;
                if (Mathf.Abs(x - 18) < 42) continue;
                var b = new BlockBuilding { id = "DistantResidence_" + i, x = x, z = 48 + (i % 3) * 9, width = 12, depth = 11, height = 8 + (i % 3) * 3, style = i % 3 };
                geo.Building(b, collision: false);
                var tree = geo.Group("DistantTree", new Vector3(x - 8, 0, 40 + i % 3 * 6));
                geo.Round("TreeTrunk", PrimitiveType.Cylinder, new Vector3(0, 3, 0), new Vector3(.35f, 3, .35f), geo.Timber, tree);
                geo.Round("TreeCrown", PrimitiveType.Sphere, new Vector3(0, 7, 0), new Vector3(5, 6, 5), geo.Leaves, tree);
            }
            geo.Box("SouthDistantGround", new Vector3(0, -.4f, -70), new Vector3(350, .3f, 80), geo.Leaves, collision: false);
            for (int i = 0; i < 9; i++)
                geo.Building(new BlockBuilding { id = "SouthSkyline_" + i, x = -125 + i * 29, z = -48 - i % 2 * 12, width = 18, depth = 12, height = 8 + i % 3 * 3, style = i % 3, yaw = 180 }, collision: false);
        }

        static void Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.68f, .74f, .77f);
            RenderSettings.ambientEquatorColor = new Color(.49f, .52f, .52f);
            RenderSettings.ambientGroundColor = new Color(.27f, .30f, .30f);
            RenderSettings.fogDensity = .0016f;
            RenderSettings.fogColor = new Color(.64f, .70f, .71f);
            var sun = game.Perspectives.Sun;
            sun.transform.rotation = Quaternion.Euler(34, -38, 0);
            sun.intensity = 1.7f;
            sun.color = new Color(.94f, .97f, 1);
            sun.shadowStrength = .65f;
            sun.shadowBias = .035f;
            game.Player.View.clearFlags = CameraClearFlags.Skybox;
            game.Player.View.backgroundColor = RenderSettings.fogColor;
            string path = BlockGeometry.ArtPath + "Materials/OvercastSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Group9/OvercastSky"));
                AssetDatabase.CreateAsset(sky, path);
            }
            RenderSettings.skybox = sky;
        }

        public static void BuildWindows()
        {
            Directory.CreateDirectory("Builds/WindowsV03");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TitleSceneBuilder.TitleScenePath, CorrectedScene, TownMVDGenerator.WorldScene },
                locationPathName = "Builds/WindowsV03/BorrowedVision.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("V03 Windows 构建失败：" + report.summary.result);
            File.WriteAllText(SceneCorrectionAudit.Output + "BuildSummary.txt", "Succeeded\nUnity=" + Application.unityVersion + "\nBytes=" + report.summary.totalSize);
            Debug.Log("V03_WINDOWS_BUILD_PASS");
        }
    }
}
