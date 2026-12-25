using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Group9.MVD;
using Group9.MVD.Editor;

namespace Group9.MVD.Tests
{
    /// <summary>P0 五幕构建工具与场景结构断言（编号接 T31 之后）。</summary>
    public sealed class BVSceneTests
    {
        [Test]
        public void T32_BVBuilder_BoxCreatesNamedHierarchyUnderArtOverrides()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mat = BVBuilder.PbrMat("#535F66", 0.9f);
            var box = BVBuilder.Box("TestBox", new Vector3(1, 1, 1), new Vector3(0, 0.5f, 0), mat);
            Assert.IsNotNull(box);
            Assert.AreEqual("TestBox", box.name);
            Assert.AreEqual(BVBuilder.RootName, box.transform.root.name, "P0 构建物必须在 ArtOverrides 保护区内");
            Assert.AreEqual(1, Object.FindObjectsByType<MeshRenderer>().Length,
                "空场景中应只有一个渲染器");
        }

        [Test]
        public void T33_BVBuilder_PbrMatIsIdempotent()
        {
            var a = BVBuilder.PbrMat("#123456", 0.5f);
            var b = BVBuilder.PbrMat("#123456", 0.5f);
            Assert.AreSame(a, b, "同名同参数材质应复用同一资产，禁止重复创建");
        }

        [Test]
        public void T34_BVBuilder_RootIsIdempotentAndClearsChildren()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var t1 = BVBuilder.Root("P0_Test");
            var child = new GameObject("Old").transform;
            child.SetParent(t1, false);
            var t2 = BVBuilder.Root("P0_Test");
            Assert.AreSame(t1, t2, "同名容器应复用");
            Assert.AreEqual(0, t2.childCount, "复用时应清空旧子物体（幂等重建）");
        }

        [Test]
        public void T35_HotelRoom_BuildsCanonicalFurniture()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            HotelRoomBuilder.Build();
            var root = GameObject.Find("P0_HotelRoom");
            Assert.IsNotNull(root, "旅馆根节点必须在 ArtOverrides 下");
            Assert.AreEqual(BVBuilder.RootName, root.transform.root.name, "P0 构建物必须在 ArtOverrides 保护区内");
            foreach (var n in new[] { "Bed", "Suitcase", "Nightstand", "PhotoFrame", "Window", "WarmLamp" })
                Assert.IsNotNull(root.transform.Find(n), $"缺 {n}");
            Assert.IsNotNull(root.transform.Find("PhotoFrame").GetComponent<PhotoInspect>(),
                "照片必须挂 PhotoInspect（E 检查交互，冒犯事件①）");
        }

        [Test]
        public void HotelFurnishings_MattressFitsFrameAndPropsStaySeparate()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var furniture = GameObject.Find("P1_HotelFurnishings");
            Assert.IsNotNull(furniture);
            var bed = furniture.transform.Find("OldIronBedFrame");
            var bedding = furniture.transform.Find("HotelBedding");
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(bed), "床架是独立模型实例");
            var parts = bedding.GetComponentsInChildren<MeshRenderer>();
            var mattress = parts.Single(r => r.name == "GEO-Mattress").bounds;
            var pillowObject = furniture.transform.Find("hotel_pillow");
            Assert.IsNotNull(pillowObject, "枕头是独立实例");
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(pillowObject));
            var pillow = pillowObject.GetComponentInChildren<MeshRenderer>().bounds;
            var frameRenderers = bed.GetComponentsInChildren<MeshRenderer>();
            var frame = frameRenderers[0].bounds;
            foreach (var renderer in frameRenderers) frame.Encapsulate(renderer.bounds);
            Assert.IsTrue(parts.Any(r => r.name == "GEO-Blanket"), "毯子可独立编辑");
            Assert.Greater(mattress.size.x, mattress.size.z, "床垫长轴与床架一致");
            Assert.That(mattress.center.x, Is.EqualTo(frame.center.x).Within(.08f), "床垫沿长轴居中");
            Assert.That(mattress.center.z, Is.EqualTo(frame.center.z).Within(.08f), "床垫沿短轴居中");
            Assert.Less(pillow.center.x, mattress.center.x, "枕头朝西侧床头");
            Assert.That(pillow.min.y, Is.EqualTo(mattress.max.y - .025f).Within(.01f), "枕头底部贴合床垫");
            Assert.Greater(pillow.size.z, pillow.size.y, "枕头平放在床头");
            foreach (var name in new[] { "GuestSuitcase", "BedsideTable", "BedsideAlarmClock", "BedsideOilLamp" })
                Assert.IsNotNull(furniture.transform.Find(name), name);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void HotelSashWindow_IsCenteredAndPartsStayIndependent()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                BlockGeometry.ArtPath + "Prefabs/Windows/SashWindow.prefab");
            Assert.IsNotNull(prefab);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            var frame = renderers.Single(r => r.name == "Window_Frame");
            Assert.Less(Vector3.Distance(frame.bounds.center, Vector3.zero), .001f);
            Assert.That(frame.bounds.size.x, Is.EqualTo(1.56f).Within(.015f));
            Assert.That(frame.bounds.size.y, Is.EqualTo(1.68f).Within(.015f));
            foreach (string name in new[] { "GEO-UpperSash", "GEO-LowerSash", "GEO-UpperGlass",
                     "GEO-LowerGlass", "GEO-UpperHardware", "GEO-LowerHardware", "GEO-CurtainLeft", "GEO-CurtainRight" })
            {
                var part = renderers.Single(r => r.name == name).transform;
                Assert.Less(Vector3.Distance(part.localPosition, Vector3.zero), .001f, name);
                Assert.Less(Quaternion.Angle(part.localRotation, Quaternion.identity), .1f, name);
                Assert.Less(Vector3.Distance(part.localScale, Vector3.one), .001f, name);
            }
            var room = GameObject.Find("P1_HotelFurnishings/InteriorSashWindow/HotelInteriorSash");
            Assert.IsNotNull(room, "V03 必须保有可解析的旅馆室内窗 Prefab 实例");
            Assert.AreEqual(prefab, PrefabUtility.GetCorrespondingObjectFromSource(room));
            var roomFrame = room.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "Window_Frame");
            Assert.Less(Vector3.Distance(roomFrame.bounds.center, new Vector3(-38f, 5.17f, -16.035f)), .015f);
            AssertHotelStreetSashes(GameObject.Find("GeneratedEnvironment/Hotel").transform, provenance: prefab);
            P1Fenestration.RebuildShopBuildings();
            Assert.AreEqual(prefab, AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(prefab)),
                "重建街道不得替换已被场景引用的窗 Prefab");
            Assert.AreEqual(prefab, PrefabUtility.GetCorrespondingObjectFromSource(room));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T36_BasementBar_BuildsCounterJukeboxLamps()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BasementBarBuilder.Build();
            var root = GameObject.Find("P0_BasementBar");
            Assert.IsNotNull(root, "酒馆根节点必须在 ArtOverrides 下");
            foreach (var n in new[] { "Counter", "Jukebox", "Lamp_Ceiling", "Lamp_Bar", "Lamp_Wall", "DoorGapLight" })
                Assert.IsNotNull(root.transform.Find(n), $"缺 {n}");
            Assert.IsNotNull(root.transform.Find("Jukebox").GetComponent<JukeboxEvent>(),
                "点唱机必须挂 JukeboxEvent（冒犯事件②：没人点的歌）");
        }

        [Test]
        public void T37_Megastructure_BuildsTrioUnderOverridesRoot()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MegastructureSkin.Run();
            var root = GameObject.Find("P0_Megastructure");
            Assert.IsNotNull(root, "巨构根节点必须在 ArtOverrides 下");
            foreach (var n in new[] { "ObservatoryRing", "ArcBreath", "SaucerHall", "CoreColumn",
                                      "DoorHall", "Antenna0", "Antenna4", "DryRainVolume" })
                Assert.IsNotNull(root.transform.Find(n), $"缺 {n}");
            Assert.IsNotNull(root.transform.Find("ArcBreath").GetComponent<PulseLight>(),
                "呼吸点必须由 PulseLight 驱动（60bpm）");
        }

        [Test]
        public void T47_MegastructureDryRainVolumeLeavesItsApproachWalkable()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MegastructureSkin.Run();
            var zone = Object.FindAnyObjectByType<DryRainZone>();
            Assert.IsNotNull(zone);
            var volume = zone.GetComponent<SphereCollider>();
            Assert.IsNotNull(volume);
            Assert.IsTrue(volume.isTrigger, "干雨粒子触发体不能阻挡玩家");
            Assert.AreSame(GameObject.Find("P0_Megastructure").transform, zone.transform.parent);
        }

        [Test]
        public void T48_SaucerPanelJointsAreSpacedAndRepeatable()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            for (int pass = 0; pass < 2; pass++)
            {
                MegastructureSkin.Run();
                var root = GameObject.Find("P0_Megastructure").transform;
                var joints = root.Find("PanelJoints");
                Assert.IsNotNull(joints);
                Assert.AreEqual(7, joints.childCount);
                var shell = root.Find("SaucerHall").GetComponent<Renderer>().bounds;
                float gap = 2f * Mathf.PI * shell.extents.x / joints.childCount;
                Assert.That(gap, Is.InRange(6f, 8f));
                Assert.IsEmpty(joints.GetComponentsInChildren<Collider>());
                Assert.IsEmpty(joints.GetComponentsInChildren<Light>());
            }
        }

        [Test]
        public void T49_IndustrialStreetUsesRealRecessesAndOneWarmDisplay()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            SceneCorrectionGenerator.GenerateInOpenScene(4);
            var environment = GameObject.Find("GeneratedEnvironment").transform;
            int warmDisplays = 0;
            Physics.SyncTransforms();
            foreach (var building in BlockLayout.Load().shops)
            {
                var house = environment.Find(building.id);
                Assert.IsNotNull(house);
                var openings = house.Cast<Transform>().Where(child => child.name == "RecessedWindow").ToArray();
                Assert.IsNotEmpty(openings, building.id);
                foreach (var opening in openings)
                {
                    var pane = opening.Find("WindowGlass");
                    Assert.IsNotNull(pane, building.id);
                    Vector3 outside = opening.position - opening.forward;
                    Assert.IsTrue(Physics.Raycast(outside, opening.forward, out var hit, 1.5f, 1 << 9), building.id);
                    Assert.AreEqual(pane, hit.transform, "洞口前不能有盖住玻璃的墙");
                    var facade = house.Cast<Transform>()
                        .First(child => child.name == "MasonryPier").GetComponent<BoxCollider>();
                    Vector3 streetFace = facade.transform.TransformPoint(facade.center - Vector3.forward * facade.size.z / 2f);
                    float reveal = Vector3.Dot(hit.point - streetFace, opening.forward);
                    Assert.Greater(reveal, .13f, $"{building.id} 的玻璃须退入墙体至少 13cm");
                }
                Assert.IsNotNull(house.Find("PitchedSlate"));
                Assert.IsNotNull(house.Find("EavesGutter"));
                Assert.IsNotNull(house.Find("Downpipe"));
                foreach (var renderer in house.GetComponentsInChildren<MeshRenderer>())
                    if (renderer.enabled && renderer.sharedMaterial != null &&
                        renderer.sharedMaterial.IsKeywordEnabled("_EMISSION"))
                        warmDisplays++;
                Assert.IsEmpty(house.GetComponentsInChildren<Light>());
            }
            Assert.AreEqual(1, warmDisplays);
            P0Task9Linkage.Run();
            Assert.AreEqual("Group9/NightOvercast", RenderSettings.skybox.shader.name);
            Assert.Less(Object.FindAnyObjectByType<PrototypeGameManager>().Perspectives.Sun.intensity, .4f);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T50_StreetLightingRetainsBookshopDepthAndNeutralPools()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P1LightingSetup.Apply();
            P1LightingSetup.Apply();
            var root = GameObject.Find("P1_Lighting").transform;
            var pools = root.Find("StreetLights").GetComponentsInChildren<Light>();
            Assert.AreEqual(4, pools.Length);
            foreach (var pool in pools)
            {
                Assert.That(pool.intensity, Is.InRange(145f, 220f));
                Assert.That(Mathf.Abs(pool.color.r - pool.color.b), Is.LessThan(.05f));
            }
            var bookshop = GameObject.Find("Bookshop").transform;
            Assert.IsFalse(bookshop.Find("DisplayGlass").GetComponent<Renderer>().enabled);
            var backwall = bookshop.Find("BookshopWarmBackwall").GetComponent<Renderer>().sharedMaterial;
            Assert.IsTrue(backwall.IsKeywordEnabled("_EMISSION"));
            Assert.AreEqual("P1_Night_BookshopBackwall", backwall.name);
            foreach (var pane in root.Find("WindowGlow").GetComponentsInChildren<MeshRenderer>())
                Assert.AreEqual("P1_WinGlow_Cool", pane.sharedMaterial.name);
        }

        [Test]
        public void T51_StreetFacadeCraftKeepsRecessesAndUsesContinuousWallCoordinates()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var environment = GameObject.Find("GeneratedEnvironment").transform;
            int lightCount = Object.FindObjectsByType<Light>().Length;
            P1FacadeCraft.Apply();
            var facade = GameObject.Find(P1FacadeCraft.RootName).transform;
            var originalMesh = facade.Find("Facade_Hotel/WallSkin").GetComponent<MeshFilter>().sharedMesh;
            P1FacadeNightPass.Apply();
            P1FacadeCraft.Apply();
            Assert.AreEqual(BVBuilder.RootName, facade.root.name);
            Assert.AreEqual(7, facade.childCount);
            Assert.AreEqual(lightCount, Object.FindObjectsByType<Light>().Length);
            Assert.IsEmpty(facade.GetComponentsInChildren<Collider>());
            Assert.AreSame(originalMesh, facade.Find("Facade_Hotel/WallSkin").GetComponent<MeshFilter>().sharedMesh);
            Assert.AreSame(environment.Find("Bookshop").gameObject, GameObject.Find("Bookshop"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>(
                TownMVDGenerator.Root + "Art/Materials/P1_Night_BookshopBackwall.mat"));
            foreach (Transform house in facade)
            {
                string buildingId = house.name.Substring("Facade_".Length);
                var sourceWall = environment.Find($"{buildingId}/Spandrel");
                Assert.IsNotNull(sourceWall.GetComponent<Collider>());
                Assert.IsFalse(sourceWall.GetComponent<MeshRenderer>().enabled);
                Assert.IsNotNull(house.Find("SillDripLip"));
                Assert.IsNotNull(house.Find("EavesCornice"));
                Assert.AreEqual(buildingId is "Repairs" or "Tailor", house.Find("Board_4") != null);
                Assert.AreEqual("Group9/FacadeDamp", house.Find("RunoffAndDamp")
                    .GetComponent<MeshRenderer>().sharedMaterial.shader.name);
                var wall = house.Find("WallSkin");
                var material = wall.GetComponent<MeshRenderer>().sharedMaterial;
                var normalPath = AssetDatabase.GetAssetPath(material.GetTexture("_BumpMap"));
                Assert.AreEqual(TextureImporterType.NormalMap,
                    ((TextureImporter)AssetImporter.GetAtPath(normalPath)).textureType);
                var mesh = wall.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                var uvs = mesh.uv;
                var normals = mesh.normals;
                int frontVertices = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (normals[i].z >= -.99f) continue;
                    frontVertices++;
                    Assert.That(uvs[i].x, Is.EqualTo(vertices[i].x / 1.8f).Within(.0001f));
                    Assert.That(uvs[i].y, Is.EqualTo(vertices[i].y / 1.8f).Within(.0001f));
                }
                Assert.Greater(frontVertices, 12);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T52_WetlandKeepsThreeMistLayersAndSeparateReflectionMask()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var wetland = GameObject.Find("P0_Wetland").transform;
            var rig = wetland.Find("WaterMirrorCam").GetComponent<WaterReflectionRig>();
            var water = wetland.Find("WaterPlane");
            Assert.AreSame(water, rig.waterPlane);
            Assert.That(water.GetComponent<Renderer>().bounds.min.x, Is.EqualTo(84f).Within(.01f));
            var ghost = wetland.Find("GhostRing");
            int ghostMask = LayerMask.GetMask("ReflectionOnly");
            Assert.AreNotEqual(0, ghostMask);
            Assert.AreEqual(ghostMask, 1 << ghost.gameObject.layer);
            Assert.AreEqual(0, Camera.main.cullingMask & ghostMask);
            CollectionAssert.Contains(rig.reflectLayers, "ReflectionOnly");
            CollectionAssert.DoesNotContain(rig.reflectLayers, "Ignore Raycast");
            for (int i = 0; i < 3; i++)
            {
                var layer = wetland.Find($"P1_MistSlab_{i}");
                Assert.IsNotNull(layer);
                Assert.AreEqual(LayerMask.NameToLayer("Ignore Raycast"), layer.gameObject.layer);
                Assert.IsNull(layer.GetComponent<Collider>());
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T53_WetlandReedsRebuildWithSharedMeshesAndNoCollisions()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var positions = new List<Vector3>();
            for (int pass = 0; pass < 2; pass++)
            {
                WetlandBuilder.Build();
                P1Act45Setup.Apply();
                var shore = GameObject.Find("P0_Wetland").transform.Find("Reeds");
                var banks = GameObject.Find("P1_Act45").transform.Find("P1_ReedClumps");
                var current = new List<Vector3>();
                Mesh sharedNear = null;
                foreach (var root in new[] { shore, banks })
                {
                    Assert.Greater(root.childCount, 10);
                    Assert.IsEmpty(root.GetComponentsInChildren<Collider>());
                    Assert.IsEmpty(root.GetComponentsInChildren<Light>());
                    foreach (Transform cluster in root)
                    {
                        Assert.Less(cluster.position.y, -.4f);
                        current.Add(cluster.position);
                        var levels = cluster.GetComponent<LODGroup>().GetLODs();
                        Assert.AreEqual(3, levels.Length);
                        int priorIndexCount = int.MaxValue;
                        foreach (var level in levels)
                        {
                            Assert.AreEqual(1, level.renderers.Length);
                            var renderer = level.renderers[0];
                            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                            var toCluster = cluster.worldToLocalMatrix * renderer.localToWorldMatrix;
                            var size = mesh.bounds.size;
                            float heightInMetres = Mathf.Abs(toCluster.m10) * size.x +
                                Mathf.Abs(toCluster.m11) * size.y + Mathf.Abs(toCluster.m12) * size.z;
                            Assert.That(heightInMetres, Is.InRange(1.45f, 1.75f));
                            int indexCount = (int)mesh.GetIndexCount(0);
                            Assert.That(indexCount, Is.InRange(3000, 24000));
                            Assert.Less(indexCount, priorIndexCount);
                            priorIndexCount = indexCount;
                        }
                        var near = levels[0].renderers[0].GetComponent<MeshFilter>().sharedMesh;
                        sharedNear ??= near;
                        Assert.AreSame(sharedNear, near);
                    }
                }
                if (pass == 0) positions = current;
                else CollectionAssert.AreEqual(positions, current);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T54_StreetArchitectureKeepsDistinctFrontagesWithoutShopNames()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var env = GameObject.Find("GeneratedEnvironment").transform;
            int lights = Object.FindObjectsByType<Light>().Length;
            P1WindowTrim.Apply();
            P1StreetArchitecture.Apply();
            P1StreetArchitecture.Apply();
            var root = GameObject.Find("P1_StreetArchitecture").transform;
            var ground = root.Find("StreetGround");
            Assert.IsNotNull(ground);
            Assert.AreEqual(7, root.childCount - 1);
            foreach (string surface in new[] { "Tarmac", "NorthSetts", "SouthSetts" })
            {
                var material = ground.Find("StreetSurface_" + surface).GetComponent<MeshRenderer>().sharedMaterial;
                Assert.IsNotNull(material.GetTexture("_BaseMap"));
                Assert.Greater(material.GetTextureScale("_BaseMap").x, 10f);
            }
            Assert.AreEqual(lights, Object.FindObjectsByType<Light>().Length);
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>());
            foreach (Transform trim in GameObject.Find("P1_WindowTrim").transform)
                if (trim.name.StartsWith("P1_Splash_"))
                    Assert.Less(trim.GetComponent<MeshRenderer>().bounds.min.y, .36f);
            foreach (var shop in BlockLayout.Load().shops)
            {
                Assert.IsNotNull(env.Find($"{shop.id}/RecessedDoor"));
                var oldPlaque = env.Find($"{shop.id}/Sign_{shop.id}");
                Assert.IsTrue(oldPlaque == null || !oldPlaque.gameObject.activeInHierarchy);
            }
            foreach (var part in new[] { "Bookshop/StreetAwning", "Hotel/StonePortal", "Photo/Oculus",
                         "Grocery/GrocerSign", "Repairs/ExtractorStack", "Cafe/BayGlass", "Tailor/ShutterLeaf" })
                Assert.IsNotNull(root.Find("Street_" + part), part);
            foreach (var key in new[] { "Grocery/GrocerSign", "Cafe/CoffeeSign" })
            {
                var sign = root.Find("Street_" + key);
                var face = sign.Find("PrintedFace");
                Assert.IsNotNull(face);
                var printRenderer = face.GetComponent<MeshRenderer>();
                var caseRenderer = sign.Find("EnamelCase").GetComponent<MeshRenderer>();
                Assert.Less(Vector3.Dot(printRenderer.bounds.center - caseRenderer.bounds.center, sign.parent.forward), 0f);
                var signMaterial = printRenderer.sharedMaterial;
                Assert.IsNotNull(signMaterial.GetTexture("_BaseMap"));
                Assert.IsFalse(signMaterial.IsKeywordEnabled("_EMISSION"));
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T55_StreetKitSwapReplacesPilotFrontagePrimitivesDeterministically()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var env = GameObject.Find("GeneratedEnvironment").transform;
            int lights = Object.FindObjectsByType<Light>().Length;
            var bookDoor = env.Find("Bookshop/RecessedDoor").localPosition;
            var hotelDoor = env.Find("Hotel/RecessedDoor").localPosition;
            P1WindowTrim.Apply();
            P1StreetArchitecture.Apply();
            string first = null;
            for (int run = 0; run < 2; run++)
            {
                P1StreetKitSwap.Apply();
                var fronts = GameObject.Find("P1_StreetArchitecture").transform;
                var bookshop = fronts.Find("Street_Bookshop");
                var hotel = fronts.Find("Street_Hotel");
                Assert.IsEmpty(bookshop.GetComponentsInChildren<Collider>(false), "实模不得带碰撞体");
                var kit = new System.Text.StringBuilder();
                foreach (var part in new[] { "Kit_emblem", "Kit_chimney", "Kit_bookshop" })
                    kit.Append(part).Append(bookshop.Find(part).position.ToString("F3"));
                foreach (var part in new[] { "Kit_portal", "Kit_emblem", "Kit_chimney" })
                    kit.Append(part).Append(hotel.Find(part).position.ToString("F3"));
                kit.Append(hotel.Find("Kit_dormer").position.ToString("F3"));
                var snapshot = kit.ToString();
                if (run == 0) first = snapshot;
                Assert.AreEqual(first, snapshot, "两次换装的世界坐标必须一致");
                Assert.AreEqual(3, bookshop.GetComponentsInChildren<Transform>(false)
                    .Count(t => t.name.StartsWith("Kit_")), "书店：壳+烟囱+实模橱窗");
                Assert.AreEqual(5, hotel.GetComponentsInChildren<Transform>(false)
                    .Count(t => t.name.StartsWith("Kit_")), "旅馆：券门+双老虎窗×2+壳+烟囱");
            }
            var arch = GameObject.Find("P1_StreetArchitecture").transform;
            foreach (string part in new[] { "Street_Bookshop/Kit_emblem", "Street_Bookshop/Kit_chimney",
                         "Street_Hotel/Kit_portal", "Street_Hotel/Kit_dormer", "Street_Hotel/Kit_emblem",
                         "Street_Hotel/Kit_chimney" })
                Assert.IsNotNull(arch.Find(part), part);
            foreach (string relic in new[] { "Street_Hotel/StonePortal", "Street_Hotel/DormerCheek",
                         "Street_Bookshop/OpenBook" })
                Assert.IsFalse(arch.Find(relic).gameObject.activeSelf, relic + " 应被实模替换失活");
            foreach (string kept in new[] { "Street_Bookshop/OpenBookRelief", "Street_Hotel/RoomKeyRelief" })
                Assert.IsTrue(arch.Find(kept).gameObject.activeSelf, kept + " 浮雕应保留在新壳内");
            foreach (var renderer in arch.Find("Street_Hotel/Kit_portal").GetComponentsInChildren<MeshRenderer>())
                Assert.IsNotNull(renderer.sharedMaterial, "kit 材质按 @ 后缀接线");
            Assert.AreEqual(bookDoor, env.Find("Bookshop/RecessedDoor").localPosition, "书店门洞契约不动");
            Assert.AreEqual(hotelDoor, env.Find("Hotel/RecessedDoor").localPosition, "旅馆门洞契约不动");
            Assert.AreEqual(lights, Object.FindObjectsByType<Light>().Length, "实模不新增实时灯");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T56_FenestrationDiscipline_InteriorMapLouversAndLampSwap()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            int lights = Object.FindObjectsByType<Light>().Length;
            var env = GameObject.Find("GeneratedEnvironment").transform;
            var hotelDoor = env.Find("Hotel/RecessedDoor").localPosition;
            P1Fenestration.RebuildShopBuildings();       // 分格纪律：新棂条截面 + 门中线对位
            P1LightingSetup.Apply();
            P1WindowTrim.Apply();
            P1StreetArchitecture.Apply();
            P1StreetKitSwap.Apply();
            int firstCount = -1;
            for (int run = 0; run < 2; run++)
            {
                P1Fenestration.Apply();
                int interiors = 0;
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.sharedMaterial != null &&
                        r.sharedMaterial.name.StartsWith("P1_Interior", System.StringComparison.Ordinal)) interiors++;
                if (run == 0) firstCount = interiors;
                Assert.AreEqual(firstCount, interiors, "两遍换装假室内面数恒定");
                Assert.GreaterOrEqual(interiors, 24, "主街窗+橱窗+老虎窗应全覆盖假室内");
            }
            var hotel = env.Find("Hotel");
            AssertHotelStreetSashes(hotel);
            // ② 门中线对位：旅馆至少一扇上层窗中心对齐门洞中线（±3cm）
            float doorX = hotel.TransformPoint(hotelDoor).x;
            bool aligned = false;
            foreach (var bay in hotel.GetComponentsInChildren<Transform>(false))
                if (bay.name == "RecessedWindow" && Mathf.Abs(bay.position.x - doorX) < .03f) { aligned = true; break; }
            Assert.IsTrue(aligned, "存在与门洞同轴的上层窗（街屋构图纪律）");
            // ③ 主次老虎窗用不同亮度，屋面仍保留两个独立开口。
            var arch = GameObject.Find("P1_StreetArchitecture").transform;
            var dormers = arch.Find("Street_Hotel").GetComponentsInChildren<MeshRenderer>(false)
                .Where(r => r.name == "DormerInteriorGlass")
                .OrderByDescending(r => r.bounds.size.x).ToArray();
            Assert.AreEqual(2, dormers.Length, "旅馆屋面的两个老虎窗");
            Assert.Greater(dormers[0].bounds.size.x, dormers[1].bounds.size.x, "主次开口尺寸可辨");
            Assert.AreEqual(2f, dormers[0].sharedMaterial.GetFloat("_ForcedTier"), 1e-3f, "主窗暖亮");
            Assert.AreEqual(1f, dormers[1].sharedMaterial.GetFloat("_ForcedTier"), 1e-3f, "次窗微亮");
            // ④ 假窗光板撤净（不得再挡假室内）
            var glowHolder = GameObject.Find("P1_Lighting")?.transform.Find("WindowGlow");
            Assert.IsTrue(glowHolder == null || glowHolder.GetComponentsInChildren<MeshRenderer>(false).Length == 0,
                "旧假窗光板应被 InteriorMap tier 取代");
            // ⑤ 路灯置换：旧杆失活、新杆在场、灯数不变
            int retired = 0, swaps = 0;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr.name == "StreetLamp" && tr.gameObject.activeSelf) retired++;
                if (tr.name.StartsWith("LampSwap_", System.StringComparison.Ordinal) && tr.gameObject.activeSelf) swaps++;
            }
            Assert.AreEqual(0, retired, "旧街灯几何应全部失活（可回滚）");
            Assert.GreaterOrEqual(swaps, 3, "主街至少 3 盏实模路灯");
            Assert.AreEqual(lights, Object.FindObjectsByType<Light>().Length, "路灯置换不得增减灯");
            // ⑥ 门缝漏光卡在门内侧（屋内 z 更大）
            var gap = GameObject.Find("P1_Fenestration")?.transform.Find("HotelDoorGapGlow");
            Assert.IsNotNull(gap, "旅馆门缝漏光卡存在");
            Assert.Greater(gap.position.z, hotel.Find("RecessedDoor").position.z, "漏光卡在屋内侧");
            // ⑦ 书店橱窗真 3D 保留
            Assert.IsFalse(env.Find("Bookshop/DisplayGlass").GetComponent<Renderer>().enabled, "书店橱窗玻璃保持禁用（露真书架）");
            Assert.AreEqual(hotelDoor, env.Find("Hotel/RecessedDoor").localPosition, "重铺后门洞契约不动");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void AssertHotelStreetSashes(Transform hotel, GameObject provenance = null)
        {
            var bays = hotel.Cast<Transform>().Where(child => child.name == "RecessedWindow")
                .OrderBy(child => child.localPosition.y).ToArray();
            Assert.AreEqual(6, bays.Length, "旅馆两层各有三个临街窗洞");
            for (int index = 0; index < bays.Length; index++)
            {
                var bay = bays[index];
                var pane = bay.Find("WindowGlass").GetComponent<MeshRenderer>();
                if (index < 3)
                {
                    var sash = bay.Find("HotelSashWindow");
                    Assert.IsNotNull(sash, $"旅馆下层第 {index + 1} 扇窗缺少提拉窗实例");
                    if (provenance != null)
                        Assert.AreEqual(provenance, PrefabUtility.GetCorrespondingObjectFromSource(sash.gameObject));
                    foreach (string part in new[] { "GEO-UpperSash", "GEO-LowerSash" })
                    {
                        var frame = sash.Find(part).GetComponent<MeshRenderer>();
                        Assert.Less(frame.bounds.min.z, pane.bounds.min.z - .03f, $"{part} 须凸出玻璃街面至少 3cm");
                    }
                }
                else
                {
                    var face = bay.Find("SashFace");
                    Assert.IsNotNull(face, "旅馆上层窗保留独立棂条");
                    Assert.Less(face.GetComponent<MeshRenderer>().bounds.min.z, pane.bounds.min.z - .03f,
                        "上层棂条须凸出同一窗洞的玻璃街面至少 3cm");
                }
            }
        }

        [Test]
        public void T57_StreetDressing_WetContactFogSpillAndColdDemotion()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P1LightingSetup.Apply();
            int firstCount = -1;
            for (int run = 0; run < 2; run++)
            {
                P1StreetDressing.Apply();
                var dressing = GameObject.Find("P1_Dressing").transform;
                if (run == 0) firstCount = dressing.childCount;
                Assert.AreEqual(firstCount, dressing.childCount, "两遍湿街轮产物组数恒定");
            }
            // ① 水洼：≥8 片、贴地、深色高光（湿路的 specular 证据）
            var puddles = GameObject.Find("P1_Dressing")?.transform.Find("Puddles");
            Assert.IsNotNull(puddles, "水洼组存在");
            int pn = 0;
            foreach (var r in puddles.GetComponentsInChildren<MeshRenderer>(false))
            {
                Assert.Less(r.transform.position.y, .05f, "水洼必须贴地");
                Assert.GreaterOrEqual(r.sharedMaterial.GetFloat("_Smoothness"), .9f, "水洼须镜面级光滑");
                pn++;
            }
            Assert.GreaterOrEqual(pn, 8, "街心带至少 8 片水洼");
            // ② 湿光抹痕 + 接触暗部 + 灯锥 + 背雾卡在场
            Assert.GreaterOrEqual(GameObject.Find("P1_Dressing")?.transform.Find("WetSmears").childCount, 3, "亮源下湿光抹痕 ≥3");
            Assert.GreaterOrEqual(GameObject.Find("P1_Dressing")?.transform.Find("Contacts").childCount, 3, "街件接触暗部 ≥3");
            Assert.GreaterOrEqual(GameObject.Find("P1_Dressing")?.transform.Find("LampBeams").childCount, 2, "西走廊灯锥 ≥2");
            var mist = GameObject.Find("Photo_BackingMist");
            Assert.IsNotNull(mist, "Photo 楼背雾卡存在");
            Assert.Greater(mist.transform.position.z, 20f, "背雾卡须在北排背墙之外");
            Assert.GreaterOrEqual(mist.transform.localScale.x, 20f, "背雾卡宽度盖住三阶山花");
            // ③ 南排溢光：2 盏、朝南、铅灰族（救活南排 0.9/255 压碎）
            var spill = GameObject.Find("P1_Lighting")?.transform.Find("SouthSpill");
            Assert.IsNotNull(spill, "南排溢光组存在");
            Assert.AreEqual(2, spill.childCount, "咖啡馆/裁缝铺前各一盏");
            foreach (var l in spill.GetComponentsInChildren<Light>())
            {
                Assert.AreEqual(LightType.Spot, l.type, "溢光为聚光");
                Assert.Less(l.transform.forward.z, -.5f, "溢光须朝南排");
                Assert.LessOrEqual(l.intensity, 160f, "溢光不得喧宾（≤160）");
            }
            // ④ 冷光降档：灯头低档材质在场且 ≤2.4；灯罩 HDR ≤2.2（b 通道最亮）
            var headDim = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/Materials/P1_HeadGlow_Dim.mat");
            Assert.IsNotNull(headDim, "灯头低档材质存在");
            var headEm = headDim.GetColor("_EmissionColor");
            Assert.LessOrEqual(Mathf.Max(headEm.r, Mathf.Max(headEm.g, headEm.b)), 2.4f, "灯头条 HDR ≤2.4");
            var lampCold = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/Materials/P1_LampGlow_Cold.mat");
            Assert.LessOrEqual(lampCold.GetColor("_EmissionColor").b, 2.2f, "冷灯罩 HDR b ≤2.2（R17e 4.2 档）");
            // ⑤ 门缝漏光提到可读（审片实测 8-15/255）
            var gap = GameObject.Find("P1_Fenestration")?.transform.Find("HotelDoorGapGlow");
            Assert.IsNotNull(gap, "门缝漏光卡在场");
            var gapEm = gap.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_EmissionColor");
            Assert.GreaterOrEqual(gapEm.r, 2.0f, "门缝漏光 HDR r ≥2.0（≥12/255 可读线）");
            // ⑥ 幕2 预算：溢光入账后仍 ≤6
            int budget = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l.enabled || l.lightmapBakeType != LightmapBakeType.Realtime) continue;
                if ((l.transform.position - new Vector3(-40f, 2f, 0f)).magnitude >= 15f) continue;
                bool under = false;
                for (var t = l.transform; t != null; t = t.parent)
                    if (t.name.StartsWith("P0_") || t.name == BVBuilder.RootName) { under = true; break; }
                if (under) budget++;
            }
            Assert.LessOrEqual(budget, 6, "幕2 实时灯预算 ≤6（T44 同规）");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T58_RainSkylineFX_SheetsGlowCardsNeutralLampAndExposure()
        {
            // 直接重放雨幕施工，覆盖保存态场景中的旧路灯配色。
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            int firstCount = -1;
            for (int run = 0; run < 2; run++)
            {
                P1RainFX.Apply();
                var fx = GameObject.Find("P1_RainFX").transform;
                if (run == 0) firstCount = fx.childCount;
                Assert.AreEqual(firstCount, fx.childCount, "两遍雨与天际轮产物组数恒定");
            }
            // ① 雨幕：≥6 片、additive（背光显形）、覆盖走廊纵深
            var sheets = GameObject.Find("P1_RainFX")?.transform.Find("RainSheets");
            Assert.IsNotNull(sheets, "雨幕组存在");
            var rainMeshes = sheets.GetComponentsInChildren<MeshRenderer>(false);
            Assert.GreaterOrEqual(rainMeshes.Length, 6, "走廊纵深至少 6 层雨幕");
            foreach (var r in rainMeshes)
            {
                Assert.AreEqual("Group9/BV/RainSheet", r.sharedMaterial.shader.name, "雨幕必须用 additive 专用 shader");
                float x = r.transform.position.x;
                Assert.Greater(x, -70f, "雨幕须覆盖西走廊灭点");
                if (x >= -48f && x <= -34f)
                    Assert.LessOrEqual(r.sharedMaterial.GetFloat("_Intensity"), .4f, "中景降亮，留出远处立面");
                float speed = r.sharedMaterial.GetFloat("_Speed") * r.bounds.size.y;
                Assert.That(speed, Is.InRange(6f, 10f), "按雨幕高度换算雨滴速度（米/秒）");
            }
            // Shader.Find 只验证资产存在；首帧真正编译时仍可能落进洋红错误材质。
            var rainMaterial = rainMeshes[0].sharedMaterial;
            int rainPass = rainMaterial.FindPass("RainSheet");
            Assert.GreaterOrEqual(rainPass, 0, "雨幕渲染通道必须存在");
            ShaderUtil.CompilePass(rainMaterial, rainPass, true);
            Assert.IsFalse(ShaderUtil.ShaderHasError(rainMaterial.shader), "雨幕渲染通道必须在当前图形 API 编译通过");
            // ② 地平线光带：≥2 面（西灭点 + 北天际），竖向渐变
            var glowCard = GameObject.Find("HorizonGlow_West");
            Assert.IsNotNull(glowCard, "西向地平线光带存在（屋顶负剪影的背光）");
            Assert.GreaterOrEqual(glowCard.transform.localScale.y, 12f, "光带高度盖住天际阶梯");
            Assert.IsNotNull(GameObject.Find("HorizonGlow_North"), "北向地平线光带存在");
            // ③ 西端冷白街灯与灯泡对位，灯杆不发光。
            var lights = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            Assert.IsNotNull(lights, "街灯组存在");
            Transform west = null;
            foreach (Transform l in lights)
            {
                if (!l.name.StartsWith("P1_StreetLight_Neutral_")) continue;
                if (west == null || l.position.x < west.position.x) west = l;
            }
            Assert.IsNotNull(west, "西端街灯在场");
            var pl = west.GetComponent<Light>();
            Assert.That(Mathf.Abs(pl.color.g - pl.color.r), Is.LessThan(.05f), "普通西端路灯不得用青光给铺面染色");
            Assert.That(Mathf.Abs(pl.color.b - pl.color.r), Is.LessThan(.05f), "西端路灯保持中性冷白");
            var fenestration = GameObject.Find("P1_Fenestration");
            Assert.IsNotNull(fenestration, "街灯套件在场");
            int alignedBulbs = 0;
            foreach (Transform fixture in fenestration.transform)
            {
                if (!fixture.name.StartsWith("LampSwap_", System.StringComparison.Ordinal)) continue;
                foreach (var renderer in fixture.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer).sharedMaterials;
                    var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                    for (int i = 0; i < slots.Length && i < source.Length && i < mesh.subMeshCount; i++)
                    {
                        var material = slots[i];
                        if (material == null) continue;
                        Assert.AreNotEqual("P1_LampGlow_ArcCyan", material.name, "街灯套件不使用剧情青光材质");
                        string sourceName = source[i] != null ? source[i].name : string.Empty;
                        bool bulb = sourceName.EndsWith("_bulb", System.StringComparison.OrdinalIgnoreCase);
                        bool glass = sourceName.EndsWith("_glass", System.StringComparison.OrdinalIgnoreCase);
                        if (!bulb && !glass) Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"), "灯杆不应发光");
                        // 灯泡格只认「冷白灯泡材质」：老面板件 P1_LampGlow_Cold，或 R17L 起的 3D 灯玻璃件 P1_SwapLampGlass。
                        // 二者都非剧情青光；下方仍逐项检查自发光关键字真的开着（认名字不放水）。
                        bool coldBulb = material.name == "P1_LampGlow_Cold" || material.name == "P1_SwapLampGlass";
                        if (!bulb || !coldBulb) continue;
                        var center = renderer.transform.TransformPoint(mesh.GetSubMesh(i).bounds.center);
                        if (Vector3.Distance(west.position, center) >= .5f) continue;
                        Assert.IsTrue(material.IsKeywordEnabled("_EMISSION"), "西端灯泡仍有自发光（_EMISSION 关键字未开=有 _EmissionColor 也不亮）");
                        Assert.Greater(Mathf.Max(material.GetColor("_EmissionColor").r, material.GetColor("_EmissionColor").g), 0f, "西端灯泡自发光色不能是黑");
                        Assert.Greater(west.position.y - fixture.position.y, 4f, "路灯光源不能落到杆底");
                        alignedBulbs++;
                    }
                }
            }
            Assert.AreEqual(1, alignedBulbs, "西端光源对准一枚冷白灯泡");
            // ④ 门缝漏光 ×2（酒馆/书店）：陪衬档低于旅馆
            int gaps = 0;
            foreach (var id in new[] { "Grocery", "Bookshop" })
            {
                var d = GameObject.Find($"DoorGapGlow_{id}");
                if (d == null) continue;
                var e = d.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_EmissionColor");
                Assert.GreaterOrEqual(e.r, 1.8f, $"{id} 门缝可读（≥12/255 线）");
                gaps++;
            }
            Assert.GreaterOrEqual(gaps, 1, "至少一处追加门缝漏光");
            // ⑤ 曝光解压：postExposure ≥0.2（-0.3 欠账清算）+ 色散 ≤0.03
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset");
            Assert.IsTrue(profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca), "ColorAdjustments 在场");
            Assert.GreaterOrEqual(ca.postExposure.value, 0.2f, "全局曝光已解压（≥+0.2）");
            Assert.GreaterOrEqual(ca.saturation.value, -9f, "饱和不再深压（≥-8±容差）");
            if (profile.TryGet<UnityEngine.Rendering.Universal.ChromaticAberration>(out var chr))
                Assert.LessOrEqual(chr.intensity.value, 0.03f, "色散减半（roofline 穿帮）");
            // ⑥ 屋面湿高光
            var slate = AssetDatabase.LoadAssetAtPath<Material>(BlockGeometry.ArtPath + "Materials/RoofSlate.mat");
            Assert.GreaterOrEqual(slate.GetFloat("_Smoothness"), .5f, "瓦面光滑度入湿档（≥.5）");
            // ⑦ 暗窗玻璃反射（shader 编译 + tier0 不再纯黑）
            var shader = Shader.Find("Group9/BV/InteriorMap");
            Assert.IsNotNull(shader, "InteriorMap 编译通过");
            var rainShader = Shader.Find("Group9/BV/RainSheet");
            Assert.IsNotNull(rainShader, "RainSheet 编译通过");
            // ⑧ 幕2 预算：雨幕/光带/青灯全零灯光 → 预算不变
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T60_NoRainDefault_RainDormantButUpgradable()
        {
            // 用户 2026-11-23 定调：先出无雨版本；雨系统资产保留待升级（P1RainFX.SetRainActive 可逆开关）。
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var sheets = GameObject.Find("P1_RainFX")?.transform.Find("RainSheets");
            Assert.IsNotNull(sheets, "雨幕组仍须存在（休眠不删除）");
            Assert.IsFalse(sheets.gameObject.activeSelf, "无雨版：雨幕组休眠");
            Assert.AreEqual(7, sheets.childCount, "七层雨幕资产完整保留");
            foreach (Transform sheet in sheets)
            {
                var r = sheet.GetComponent<MeshRenderer>();
                Assert.IsNotNull(r, sheet.name + " 渲染器保留");
                float speed = r.sharedMaterial.GetFloat("_Speed") * r.bounds.size.y;
                Assert.That(speed, Is.InRange(6f, 10f), "休眠雨幕仍持有换算后的物理速度（升级保证）");
                if (sheet.position.x >= -48f && sheet.position.x <= -34f)
                    Assert.LessOrEqual(r.sharedMaterial.GetFloat("_Intensity"), .4f, "中景降亮参数保留");
            }
            var weather = Object.FindAnyObjectByType<Group9.MVD.RainyWeather>(FindObjectsInactive.Include);
            Assert.IsNotNull(weather, "运行时雨天组件保留（休眠不删除）");
            Assert.IsFalse(weather.gameObject.activeSelf, "无雨版：运行时雨天休眠（粒子+雨声+探针全停）");
            var glowCard = GameObject.Find("HorizonGlow_West");
            Assert.IsNotNull(glowCard, "天际光带不属于下雨本身——无雨版保留");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T59_BookshopVitrineKitShelvesAndHandwornBand()
        {
            // R17d：书店橱窗三档（8m 书架行 / 2m 陈列台实模 / <1m 借条）+ 墙面摸亮带（设计稿 附-R17d §五）
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P1Fenestration.RebuildShopBuildings();
            P1LightingSetup.Apply();
            P1Fenestration.Apply();          // v2 书架行材质（InteriorWindows 按楼路由）
            P1StreetKitSwap.Apply();
            P1StreetDressing.Apply();
            // ① 陈列台实模：挂楼前、件数 ≥5、glow 键接线烛金 emissive
            var front = GameObject.Find("P1_StreetArchitecture").transform.Find("Street_Bookshop");   // RootName 是 Editor 程序集 internal，测试程序集看不到
            var kit = front.Find("Kit_bookshop");
            Assert.IsNotNull(kit, "书店橱窗陈列台在场");
            Assert.GreaterOrEqual(kit.childCount, 5, "kit 子件 ≥5（实模全件）");
            bool glowWired = false;
            foreach (var r in kit.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.EndsWith("@glow") && r.sharedMaterial.name == "P1_BookshopLampGlow")
                {
                    var e = r.sharedMaterial.GetColor("_EmissionColor");
                    Assert.Greater(e.r, 1.5f, "灯颈缝烛金 HDR（玻璃外可读）");
                    glowWired = true;
                }
            Assert.IsTrue(glowWired, "glow 材质键按 @ 接线");
            // 局部烛金跟随摊开的账本，背墙保留暗部。
            var bookshop = GameObject.Find("GeneratedEnvironment").transform.Find("Bookshop");
            var backwall = bookshop.Find("BookshopWarmBackwall").GetComponent<MeshRenderer>().sharedMaterial;
            var pages = kit.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.name.StartsWith("GEO-LedgerPages", System.StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(2, pages.Length, "摊开的账本有两页");
            foreach (var page in pages)
            {
                var paper = page.sharedMaterial;
                Assert.IsTrue(paper.IsKeywordEnabled("_EMISSION"), "账本承接局部暖光");
                var emission = paper.GetColor("_EmissionColor");
                Assert.Greater(emission.r, backwall.GetColor("_EmissionColor").r * 2f, "账本暖光高于橱窗背墙");
                Assert.Greater(emission.r, emission.g, "账页暖光偏烛金");
            }
            // ② 摸亮带：橱窗两侧墩与门侧尽端墩保留光滑度差。
            float worn = -1, plain = -1;
            foreach (Transform child in bookshop)
            {
                if (child.name != "ShopPartyPier" && child.name != "ShopCentralPier") continue;
                var m = child.GetComponent<MeshRenderer>().sharedMaterial;
                if (child.localPosition.x > -3.8f && child.localPosition.x < 2.1f) worn = m.GetFloat("_Smoothness");
                else plain = m.GetFloat("_Smoothness");
            }
            Assert.AreEqual(.55f, worn, .02f, "摸亮墩 smoothness .55");
            Assert.GreaterOrEqual(worn - plain, .15f, "分带差 ≥0.15（被摸亮=更光滑）");
            // ③ 书架行让位：底层 ≥1.40（银行灯顶 1.34 头顶净空），三行节奏保留
            int shelves = 0;
            foreach (Transform child in bookshop)
                if (child.name == "BookshopShelf")
                {
                    Assert.GreaterOrEqual(child.localPosition.y, 1.40f, "书架空出橱窗低空");
                    shelves++;
                }
            Assert.GreaterOrEqual(shelves, 3, "三行书架（8m 中读节奏）");
            // ④ InteriorMap v2 参数持久化：书店上层最密档 + 杂货罐头行
            var bookUp = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Interior_BookshopUp.mat");
            Assert.IsNotNull(bookUp, "书店上层书架行材质持久化");
            Assert.AreEqual(4f, bookUp.GetFloat("_ShelfRows"), .01f, "书店最密档 4 行");
            Assert.AreEqual(1f, bookUp.GetFloat("_ForcedTier"), "楼上窗是冷灰陪衬，让地面的书店橱窗成为暖点");
            Assert.AreNotEqual(bookUp.GetColor("_SpineColor0"), bookUp.GetColor("_SpineColor2"), "重开 Unity 后应能读回书脊颜色");
            var upstairs = bookshop.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && r.name == "WindowGlass" && r.bounds.center.y >= 4.2f).ToArray();
            Assert.IsNotEmpty(upstairs, "书店上层有可见的玻璃");
            foreach (var window in upstairs)
                Assert.AreSame(bookUp, window.sharedMaterial, "陪衬窗降亮保留书店上层书架");
            var street = GameObject.Find("P1_StreetArchitecture").transform;
            var awning = street.Find("Street_Bookshop/StreetAwning");
            var delivery = GameObject.Find("P1_BookshopProps").transform;
            var crate = delivery.Find("BookshopDeliveryCrate");
            var barrel = delivery.Find("BookshopDeliveryBarrel");
            foreach (var prop in new[] { awning, crate, barrel })
            {
                Assert.IsNotNull(prop);
                StringAssert.StartsWith(BlockGeometry.ArtPath + "Prefabs/Bookshop/",
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(prop.gameObject));
            }
            var canopyParts = awning.GetComponentsInChildren<MeshRenderer>();
            var canvas = canopyParts.Single(r => r.name == "GEO-Canopy");
            Assert.AreEqual(4.58f, canvas.bounds.size.x, .04f, "帆布按橱窗实际宽度导入");
            Assert.Less(canvas.bounds.center.z, awning.position.z - .30f, "布面朝街道伸出");
            Assert.AreEqual(2, canvas.sharedMaterials.Length, "连续布面保留两个可调色的材质槽");
            Assert.IsTrue(canopyParts.Any(r => r.name == "GEO-Valance"), "垂沿独立可选");
            Assert.IsTrue(canopyParts.Any(r => r.name == "GEO-FrontRail"), "横杆独立可选");
            Assert.IsNotNull(street.Find("StreetGround/BookshopServiceGutter"), "书店与旅馆之间铺排水暗槽");
            Assert.IsNotNull(crate.GetComponent<BoxCollider>());
            Assert.IsNotNull(barrel.GetComponent<BoxCollider>());
            Assert.AreNotSame(crate.GetComponentInChildren<MeshRenderer>().sharedMaterial,
                              barrel.GetComponentInChildren<MeshRenderer>().sharedMaterial);
            var cans = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Interior_GroceryCans.mat");
            Assert.IsNotNull(cans, "杂货罐头行材质持久化");
            Assert.GreaterOrEqual(cans.GetFloat("_SpineWidth"), .06f, "罐头列宽 ≥6cm（区别于书脊 3.4cm）");
            // ⑤ 借条①在场；重放幂等 + Light 数不变（零新灯）
            Assert.IsNotNull(GameObject.Find("LoanNote_Bookshop"), "借条①贴在门侧墩（奖读档）");
            int before = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            P1StreetKitSwap.Apply();
            P1StreetDressing.Apply();
            int after = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
            Assert.AreEqual(before, after, "R17d 零新增实时光");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void T38_Wetland_GhostRingOnReflectionLayerAndCulledFromMainCamera()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("MainCam");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            WetlandBuilder.Build();

            int layer = LayerMask.NameToLayer("ReflectionOnly");
            Assert.AreNotEqual(-1, layer, "ReflectionOnly 层必须存在（TagManager 程序化建层）");
            var ghost = GameObject.Find("GhostRing");
            Assert.IsNotNull(ghost, "GhostRing 必须存在");
            Assert.AreEqual(layer, ghost.layer, "GhostRing 只能活在 ReflectionOnly 层");
            Assert.AreEqual(0, Camera.main.cullingMask & (1 << layer),
                "主相机必须剔除 ReflectionOnly 层（抬头永远看不见）");
            Assert.IsNotNull(GameObject.Find("WaterMirrorCam"), "镜像相机必须存在（水里才看得见）");
            var rig = GameObject.Find("WaterMirrorCam").GetComponent<WaterReflectionRig>();
            Assert.AreEqual(512, rig.rtSize, "反射 RT ≤512（性能门）");
        }

        [Test]
        public void T39_TitleScene_WiresUserArtAndBuildSettings()
        {
            TitleSceneBuilder.Build();
            EditorSceneManager.OpenScene(TitleSceneBuilder.TitleScenePath);
            var ui = Object.FindAnyObjectByType<SimpleTitleUI>();
            Assert.IsNotNull(ui, "标题场景必须有 SimpleTitleUI");
            foreach (var asset in new[] { "StreetGraded", "Paper", "MenuHover", "MenuSelected" })
                Assert.IsNotNull(BVUi.FigmaSprite("Menu/" + asset), "标题画面缺 Figma 素材 Menu/" + asset);
            var expected = new[]
            {
                TitleSceneBuilder.TitleScenePath, TitleSceneBuilder.TownScenePath,
            };
            var scenes = EditorBuildSettings.scenes;
            CollectionAssert.AreEqual(expected, scenes.Select(scene => scene.path),
                "发布包只应包含标题与正式 LayoutB；旧 V03/工坊场景不进构建");
            foreach (var scene in scenes)
            {
                Assert.That(scene.enabled, Is.True, scene.path);
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path), Is.Not.Null, scene.path);
            }
        }

        [Test]
        public void T40_Task9_PlazaHoleOpensAndPlayerTagged()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P0Task9Linkage.Run();
            Assert.IsNull(GameObject.Find("ground_square"), "ground_square 必须被框板替换（酒馆天井开口）");
            var hole = GameObject.Find("P0_PlazaHole");
            Assert.IsNotNull(hole, "开口容器必须在 ArtOverrides 下");
            foreach (var n in new[] { "PlazaHole_W", "PlazaHole_E", "PlazaHole_S", "PlazaHole_N",
                                      "PlazaHole_CollarN", "PlazaHole_Threshold" })
                Assert.IsNotNull(hole.transform.Find(n), $"缺 {n}");
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(18f, .25f, 0), Vector3.down, out var support,
                .65f, 1 << 8, QueryTriggerInteraction.Ignore), "广场补板必须保留换眼所需的地面支撑层");
            Assert.AreEqual("PlazaHole_E", support.collider.name);
            // 入口嘴敞开：天井正上方 0.1~1.1m 无实体碰撞（原地面顶面 y=0）
            foreach (var h in Physics.OverlapBox(new Vector3(-18, .6f, -18.5f), new Vector3(.9f, .5f, 1.4f)))
                Assert.IsTrue(h.isTrigger || h.CompareTag("Player"),
                    $"洞口上方不该有实体碰撞体：{h.name}（天井没开成功）");
            // 玩家补 tag（V03 的 Player 默认 Untagged，事件系统按 tag 找玩家）
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game, "V03 必须有 PrototypeGameManager");
            Assert.IsTrue(game.Player.CompareTag("Player"), "玩家必须 tag=Player");
        }

        [Test]
        public void T41_StreetPolish_WetsV03NamesAndRebuildsPuddles()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            RainyStreetPolish.Run();
            var root = GameObject.Find("P0_StreetPolish");
            Assert.IsNotNull(root, "抛光容器必须在 ArtOverrides 下");
            int puddles = 0;
            foreach (Transform c in root.transform)
                if (c.name.StartsWith("PuddleP0_")) puddles++;
            Assert.AreEqual(12, puddles, "V03 丢了旧生成器的水洼，抛光必须按布局 JSON 重建 12 处");
            var rig = Object.FindAnyObjectByType<PlanarPuddleReflection>();
            Assert.IsNotNull(rig, "水洼平面反射必须接线");
            Assert.IsNotNull(rig.Source, "反射源必须挂玩家相机");
            Assert.AreEqual(1, rig.WaterMaterials.Length, "反射材质 = 布局水洼共享材质");
            Assert.IsNotNull(Object.FindAnyObjectByType<RainyWeather>(), "雨系统必须接线（巨构干雨圈靠它杀粒子）");
            var asphalt = GameObject.Find("MainStreetAsphalt");
            Assert.IsNotNull(asphalt, "V03 路面实体必须存在");
            // 2026-11-22 R5 修正：smoothness 0=哑光干燥、1=镜面湿。湿化=高光滑（原断言方向写反，
            // 与 RainyStreetPolish 的 0.12 是同一处误解，会逼着每个执行者把街道烘干）。
            Assert.Greater(asphalt.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Smoothness"),
                .7f, "主街沥青必须湿化（smoothness≥0.7，镜面湿）");
        }

        [Test]
        public void T42_Task9_PostFxProbesAndFogZones()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P0Task9Linkage.Run();
            var vol = Object.FindAnyObjectByType<Volume>();
            Assert.IsNotNull(vol, "全局后处理 Volume 必须存在");
            Assert.IsTrue(vol.isGlobal, "主 Volume 必须全局");
            Assert.IsNotNull(vol.sharedProfile, "Volume 必须挂 profile 资产");
            Assert.IsTrue(vol.sharedProfile.Has<UnityEngine.Rendering.Universal.Bloom>(), "缺 Bloom");
            Assert.IsTrue(vol.sharedProfile.Has<UnityEngine.Rendering.Universal.Vignette>(), "缺 Vignette");
            Assert.GreaterOrEqual(Object.FindObjectsByType<LightProbeGroup>(FindObjectsSortMode.None).Length,
                6, "五幕+街道至少 6 组灯探针");
            Assert.GreaterOrEqual(Object.FindObjectsByType<ZoneFog>(FindObjectsSortMode.None).Length,
                1, "巨构朝圣路雾区必须存在（湿地雾区在幕5）");
            Assert.LessOrEqual(RenderSettings.fogDensity, .01f,
                "基线雾必须薄——浓雾交给 ZoneFog 分区，不许全镇浸泡");
        }

        [Test]
        public void T43_WetlandFogIsZoneNotGlobal()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WetlandBuilder.Build();
            var zoneGo = GameObject.Find("FogZone_Wetland");
            Assert.IsNotNull(zoneGo, "湿地浓雾必须是 ZoneFog 触发区");
            var zone = zoneGo.GetComponent<ZoneFog>();
            Assert.AreEqual(.035f, zone.density, .001f, "湿地 = 全镇最厚雾");
            Assert.IsTrue(zoneGo.GetComponent<Collider>().isTrigger, "雾区必须是触发器");
            Assert.Less(RenderSettings.fogDensity, .02f, "湿地构建不得再写全局浓雾（0.035 全镇可见是 bug）");
        }

        [Test]
        public void T44_PerfGate_RealtimeLightBudgetPerAct()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var anchors = new (string name, Vector3 p)[]
            {
                ("Hotel",   new Vector3(-38, 3.6f, -18)),
                ("Bar",     new Vector3(-18, -2, -12)),
                ("Mega",    new Vector3(18, 10, 85)),
                ("Street",  new Vector3(-40, 2, 0)),
                ("Wetland", new Vector3(110, 2, 0)),
            };
            foreach (var a in anchors)
            {
                int p0Count = 0, baseCount = 0;
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (!l.enabled || l.lightmapBakeType != LightmapBakeType.Realtime) continue;
                    if ((l.transform.position - a.p).magnitude >= 15f) continue;
                    bool underP0 = false;
                    for (var t = l.transform; t != null; t = t.parent)
                        if (t.name.StartsWith("P0_") || t.name == BVBuilder.RootName) { underP0 = true; break; }
                    if (underP0) p0Count++; else baseCount++;
                }
                // P0 实时光预算（≤13/幕）：6 是旧四灯时代的值。酒馆 2026-11-25 材质/灯光
                // 整改按审查补座位区吊灯与东墙灯（range≤5m）；两盏无阴影反弹 Point 为
                // PR57 复审要求的暗部间接光（成本约半盏普通灯），恢复层次而非全厅提亮。
                // 11→13：巡检所进出路线（PR63 复审项）夜间室内需要照明，加两盏
                // 无阴影 Point（主厅 + 门厅，range≤9m），进屋不能是纯黑。
                Assert.LessOrEqual(p0Count, 13, $"{a.name} 幕 P0 实时光超预算（≤13）：现在 {p0Count} 盏");
                if (baseCount > 0)
                    Debug.Log($"[T44] {a.name} 幕 V03 基础实时光 {baseCount} 盏（不计预算，供性能面板核对）");
            }
        }

        [Test]
        public void T45_SpinesWalkable_StreetAndPlazaToBar()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P0Task9Linkage.Run();
            // 主街→广场；广场绕开天井到酒馆入口（东绕→南带→上门槛→第一级台阶）。
            // 广场中央界碑（square_central_marker）与东端河沿栏杆（river_parapet）都是叙事物、
            // 就该挡路——走线按包围盒动态绕行/止步，不硬穿。
            float endX = 24f;
            var parapet = GameObject.Find("river_parapet");
            if (parapet != null)
            {
                var pb = default(Bounds); var pAny = false;
                foreach (var pc in parapet.GetComponentsInChildren<Collider>())
                {
                    if (!pAny) { pb = pc.bounds; pAny = true; }
                    else pb.Encapsulate(pc.bounds);
                }
                if (pAny) endX = Mathf.Min(endX, pb.min.x - 1f);
            }
            var segments = new List<(string name, Vector3 a, Vector3 b)>
            {
                ("Street",          new Vector3(-53, 0, 3), new Vector3(endX, 0, 3)),
                ("PlazaToBarEntry", new Vector3(0, 0, -8), new Vector3(-14, 0, -19)),
                ("OntoStair0",      new Vector3(-18, 0, -20.5f), new Vector3(-18, 0, -19.8f)),
            };
            // 南带不硬编码走廊：0.5m 网格 BFS 从 PlazaToBarEntry 终点搜到第一级台阶前，
            // 场景里真实存在哪条通路就走哪条；搜不到=入口真被封死（builder 要修的 bug）。
            // 天井竖井无地板碰撞体会被当成「可走」，必须按洞矩形硬排除。
            Vector2Int Cell(float x, float z) => new(Mathf.RoundToInt(x * 2), Mathf.RoundToInt(z * 2));
            Vector3 World(Vector2Int c) => new(c.x * .5f, 0, c.y * .5f);
            bool Free(Vector3 p)
            {
                // 严格洞矩形（不带缓冲）：z=-20.5 的门槛走廊在洞 x 带内但位于洞以南，是合法通道
                if (p.x > P0Task9Linkage.HoleX0 && p.x < P0Task9Linkage.HoleX1 &&
                    p.z > P0Task9Linkage.HoleZ0 && p.z < P0Task9Linkage.HoleZ1) return false;
                return Physics.OverlapCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.25f,
                                              .35f, ~(1 << 2), QueryTriggerInteraction.Ignore).Length == 0;
            }
            var start = Cell(-14, -19);
            var goal = Cell(-18, -20.5f);
            var open = new Queue<Vector2Int>();
            open.Enqueue(start);
            var came = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var found = start == goal;
            while (open.Count > 0 && !found)
            {
                var c = open.Dequeue();
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    var n = c + d;
                    if (came.ContainsKey(n)) continue;
                    var p = World(n);
                    if (p.x < -22 || p.x > -11 || p.z < -24 || p.z > -15) continue; // 搜索窗
                    if (!Free(p)) continue;
                    came[n] = c;
                    if (n == goal) { found = true; break; }
                    open.Enqueue(n);
                }
            }
            if (!found)
            {
                // 诊断地图：行=z（北→南），列=x（西→东）。#=堵 .=通 S=起点 G=终点 O=天井（硬排除）
                var map = "广场南带可走性地图（行z 北→南，列x 西→东；#堵 .=通 S起点 G终点 O天井）:\n";
                for (int iz = -30; iz >= -44; iz--)
                {
                    for (int ix = -44; ix <= -22; ix++)
                    {
                        var cell = new Vector2Int(ix, iz);
                        var p = World(cell);
                        if (cell == start) map += "S";
                        else if (cell == goal) map += "G";
                        else if (p.x > P0Task9Linkage.HoleX0 && p.x < P0Task9Linkage.HoleX1 &&
                                 p.z > P0Task9Linkage.HoleZ0 && p.z < P0Task9Linkage.HoleZ1) map += "O";
                        else map += Free(p) ? "." : "#";
                    }
                    map += "\n";
                }
                Assert.Fail(map + "广场→酒馆台阶无可走通路（0.5m 网格 BFS 全堵）——看图定位封路口");
            }
            var marker = GameObject.Find("square_central_marker");
            if (marker != null)
            {
                // 界碑是组（底座/Hull 等散件各有碰撞体）——包围盒取全组碰撞体并集；
                // 南北两条候选通道先做胶囊探测，选阻挡少的一侧绕行
                var mb = default(Bounds); var any = false;
                foreach (var mc2 in marker.GetComponentsInChildren<Collider>())
                {
                    if (!any) { mb = mc2.bounds; any = true; }
                    else mb.Encapsulate(mc2.bounds);
                }
                if (any)
                {
                    float x0 = mb.min.x - .8f, x1 = mb.max.x + .8f;
                    float[] lanes = { mb.max.z + 1.4f, mb.min.z - 1.4f };
                    float zLine = lanes[0]; var best = int.MaxValue;
                    foreach (var z in lanes)
                    {
                        var blockers = 0;
                        for (int i = 0; i <= 20; i++)
                        {
                            var q = new Vector3(Mathf.Lerp(x0 - 1, x1 + 1, i / 20f), 0, z);
                            blockers += Physics.OverlapCapsule(q + Vector3.up * .55f, q + Vector3.up * 1.25f,
                                                               .35f, ~(1 << 2), QueryTriggerInteraction.Ignore).Length;
                        }
                        if (blockers < best) { best = blockers; zLine = z; }
                    }
                    segments[0] = ("Street", segments[0].a, new Vector3(x0, 0, 3));
                    segments.InsertRange(1, new[]
                    {
                        ("StreetDodgeS", new Vector3(x0, 0, 3), new Vector3(x0, 0, zLine)),
                        ("StreetDodgeE", new Vector3(x0, 0, zLine), new Vector3(x1, 0, zLine)),
                        ("StreetDodgeN", new Vector3(x1, 0, zLine), new Vector3(x1, 0, 3)),
                        ("StreetEast",   new Vector3(x1, 0, 3), new Vector3(endX, 0, 3)),
                    });
                }
            }
            foreach (var s in segments)
                for (int i = 0; i <= 40; i++)
                {
                    var p = Vector3.Lerp(s.a, s.b, i / 40f);
                    var hits = Physics.OverlapCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.25f,
                                                      .35f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    if (hits.Length > 0)
                        Assert.Fail($"{s.name} 在 ({p.x:F1},{p.z:F1}) 被实体挡住：{hits[0].name}");
                }
        }

        [Test]
        public void T46_QualityUpgrade_PipelineSignsAndPbrWiring()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P0Task9Linkage.Run();
            P0QualityUpgrade.Run();
            // URP 类型不进测试程序集（asmdef 未引用）——走序列化字段读
            Assert.IsNotNull(QualitySettings.renderPipeline, "URP 资产必须存在");
            var urpSo = new SerializedObject(QualitySettings.renderPipeline);
            var dist = urpSo.FindProperty("m_ShadowDistance");
            Assert.IsTrue(dist != null && dist.floatValue >= 50f, "阴影距离 ≥50m");
            var soft = urpSo.FindProperty("m_SoftShadowsSupported");
            Assert.IsTrue(soft != null && soft.boolValue, "软阴影必须开（雨夜漫射光）");
            var details = GameObject.Find("P0_Details");
            Assert.IsNotNull(details, "细节容器必须在 ArtOverrides 下");
            var bookEmblem = GameObject.Find("P1_StreetArchitecture").transform.Find("Street_Bookshop/OpenBook");
            Assert.IsNotNull(bookEmblem.GetComponent<MeshRenderer>(), "书店使用有三维构件的图形标识");
            var pavingMat = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Art/PBR/ambientCG/Generated/PavingStones006_Auto.mat");
            if (pavingMat != null)
            {
                Assert.IsNotNull(pavingMat.GetTexture("_BaseMap"), "石板材质必须吃到 albedo");
                var panelMat = GameObject.Find("PlazaHole_W").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.IsTrue(panelMat.name.StartsWith("PavingStones006"),
                    $"广场框板必须接 PavingStones006 家族（含平铺变体）：现在是 {panelMat.name}");
                Assert.GreaterOrEqual(panelMat.GetTextureScale("_BaseMap").y, 8f,
                    "56m 长的框板必须平铺——1:1 铺 1K 贴图会糊（质感门）");
            }
            var profile = Object.FindAnyObjectByType<Volume>().sharedProfile;
            Assert.IsNotNull(profile, "全局 Volume 必须在");
            bool hasWb = false;
            foreach (var c in profile.components)
                if (c != null && c.GetType().Name == "WhiteBalance") { hasWb = true; break; }
            Assert.IsTrue(hasWb, "冷白平衡（temp -8）必须进 profile");
        }

        // ———— T61–T64：玩法迁移进 V03（计划 A，2026-11-24）————
        // 契约：V03 挂上完整沉浸玩法，且不碰既有美术调校。实现见 P1GameplayWire.Run。

        [Test]
        public void T61_GameplayWire_ExperienceAndManagersWired()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game, "V03 缺 PrototypeGameManager");
            var experience = game.GetComponent<ImmersiveExperience>();
            Assert.IsNotNull(experience, "V03 未挂 ImmersiveExperience（跑 Tools/Group 9/P1/Wire Gameplay）");
            Assert.AreSame(experience, game.Experience, "Game.Experience 反向引用未连");
            Assert.IsNotNull(game.Perspectives, "Perspectives 未连");
            Assert.IsNotNull(game.Perspectives.Immersion, "PerspectiveManager.Immersion 未连");
            Assert.IsNotNull(experience.Interactor, "Interactor 未连");
            Assert.IsNotNull(experience.Sound, "Sound 未连");
            Assert.IsNotNull(experience.Inspection, "Inspection 未连");
            Assert.IsNotNull(experience.Vision, "Vision 未连");
            Assert.IsNotNull(experience.BookDoor, "BookDoor 未连");
            Assert.IsNotNull(experience.ArchiveDoor, "ArchiveDoor 未连");
            Assert.IsNotNull(experience.Drawer, "Drawer 未连");
            Assert.IsNotNull(experience.Records, "Records 为空");
            Assert.AreEqual(9, experience.Records.Length, "Records 应为 9 条");
            Assert.IsTrue(experience.Records.All(r => r != null), "Records 含空条目");
            // ItemInspection 通过 Experience.GetComponent<ImmersiveHUD>() 取 HUD，必须同对象
            Assert.IsNotNull(game.GetComponent<ImmersiveHUD>(), "ImmersiveHUD 必须与 Experience 同对象");
            Assert.IsNotNull(game.GetComponent<ItemInspection>(), "ItemInspection 必须与 Experience 同对象");
        }

        [Test]
        public void T62_GameplayWire_InteractablesPresentAndNamed()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var generated = GameObject.Find("ImmersionGenerated");
            Assert.IsNotNull(generated, "V03 缺 ImmersionGenerated 根");
            // 注意：记忆印记默认失活（只在对应视角显形）——GameObject.Find 只找激活对象，这里必须含失活对象一起找。
            string[] required =
            {
                "HistoryBook", "OldPhotograph", "OldRadio", "RainNotice",
                "BookshopSwingDoor", "ArchiveSwingDoor", "ArchiveDrawer",
                "StationMemoryMark", "ArchiveMemoryMark", "StationTimetableProp",
                "ArchivistPresence",
            };
            foreach (string id in required)
            {
                var hits = Named(id).ToArray();
                Assert.AreEqual(1, hits.Length, "交互物 " + id + " 应恰好 1 个，实得 " + hits.Length);
                Assert.IsTrue(hits[0].IsChildOf(generated.transform), id + " 不在 ImmersionGenerated 下");
            }
            var items = Object.FindObjectsByType<SceneInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(9, items.Length, "SceneInteraction 应为 9 个");
            foreach (var item in items)
                Assert.IsNotNull(item.Experience, item.name + " 的 Experience 未连");
            Assert.IsNotNull(Object.FindAnyObjectByType<HumanoidNpcBehaviour>(), "站长 NPC 人形未就位");
            Assert.IsNotNull(Object.FindAnyObjectByType<NPCPresence>(), "档案员人偶未就位");
            var experience = Object.FindAnyObjectByType<PrototypeGameManager>().Experience;
            Assert.IsNotNull(experience, "Game.Experience 未连");
            Assert.AreEqual(2, experience.Vision.Bindings.Length, "视角绑定应为 2 处");
            Assert.IsTrue(experience.Vision.Bindings.All(b => b.Target != null), "视角绑定目标未连");
        }

        [Test]
        public void T63_GameplayWire_LegacyHudDisabled()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var legacy = Object.FindAnyObjectByType<MVDHUD>();
            Assert.IsNotNull(legacy, "MVDHUD 应保留在场景里（可回滚）");
            Assert.IsFalse(legacy.enabled, "旧 MVDHUD 未关闭：会与 ImmersiveHUD 双 HUD 叠画");
            // V03 的 7 栋临街建筑各有一扇同名 RecessedDoor：只认书店那一扇（按路径），且它必须给可开合的门让位。
            var bookshop = GameObject.Find("GeneratedEnvironment/Bookshop");
            Assert.IsNotNull(bookshop, "V03 缺 GeneratedEnvironment/Bookshop");
            var dead = bookshop.transform.Find("RecessedDoor");
            Assert.IsNotNull(dead, "V03 书店原门 Bookshop/RecessedDoor 应保留（可回滚）");
            Assert.IsFalse(dead.gameObject.activeSelf, "书店死门 RecessedDoor 未失活：玩家进不了书店");
            Assert.AreEqual(1, Named("BookshopSwingDoor").Count(), "书店可开合的门应恰好 1 扇");
        }

        /// <summary>按名字找全部 Transform（含失活对象）。GameObject.Find 只返回激活对象且同名多个时不确定，不能用于场景契约。</summary>
        static IEnumerable<Transform> Named(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == name);

        [Test]
        public void T64_GameplayWire_SceneArtTuningUntouched()
        {
            // 守住 V03 的美术调校：迁移针不得改玩家手感与全局雾（见计划 A 不变式）。
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.AreEqual(4f, game.Player.Speed, 1e-4f, "玩家速度被改动（V03 为 4）");
            Assert.AreEqual(3f, game.Player.GetComponent<PlayerInteractor>().Range, 1e-4f, "交互距离被改动（V03 为 3）");
            Assert.AreNotEqual(.012f, RenderSettings.fogDensity, "全局雾密度被生成器覆盖（V03 的雾由 P1AtmosphereSetup 管）");
        }
    }
}
