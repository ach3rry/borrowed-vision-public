using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class P1StreetArchitecture
    {
        const string Models = "Assets/Art/Props/Grab3D/StreetParts/";
        const string Materials = TownMVDGenerator.Root + "Art/Materials/";
        const string Meshes = BlockGeometry.ArtPath + "Meshes/";
        internal const string RootName = "P1_StreetArchitecture";

        [MenuItem("Tools/Group 9/P1/Rebuild Street Architecture")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P1WindowTrim.Apply();
            Apply();
            P1StreetKitSwap.Apply();
            P1LightingSetup.ShapeStreetLightPools();
            P1AtmosphereSetup.Apply();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("主街未能保存。");
        }

        public static void Apply()
        {
            var env = GameObject.Find("GeneratedEnvironment");
            if (env == null) throw new InvalidOperationException("缺少生成街区。");
            var root = BVBuilder.Root(RootName);
            var stone = Surface("DressedStone", "P1_Night_FacadeDrip", "#858478", .29f);
            var metal = Surface("RoofIron", "P1_Night_FacadeDrip", "#4B5054", .49f);
            var wood = Surface("Joinery", "P1_Night_FacadeTimber", "#493F37", .31f);
            var brick = Surface("GableBrick", "P1_Night_FacadeBrick", "#806C5F", .32f);
            var dark = BVBuilder.PbrMat("#14161A", .3f);
            var glass = BVBuilder.PbrMat("#3D434B", .34f);
            foreach (var building in BlockLayout.Load().shops)
            {
                var existing = env.transform.Find(building.id);
                if (existing == null || existing.Find("RecessedDoor") == null)
                    throw new InvalidOperationException($"缺少 {building.id} 的工业街店面。");
                var oldPlaque = existing.Find("Sign_" + building.id);
                if (oldPlaque != null) oldPlaque.gameObject.SetActive(false);
                var front = new GameObject("Street_" + building.id).transform;
                front.SetParent(root, false);
                front.SetPositionAndRotation(existing.position, existing.rotation);
                float z = -building.depth / 2f;
                float door = existing.Find("RecessedDoor").localPosition.x;
                float display = existing.Find("DisplayGlass").localPosition.x;
                float height = building.height;
                switch (building.id)
                {
                    case "Bookshop":
                        P1BookshopAssets.PlaceAwning(front, new Vector3(display, 2.85f, z - .19f));
                        Emblem(front, "OpenBook", door - 1.08f, 3.7f, z, metal, stone, "book");
                        break;
                    case "Hotel":
                        Arc(front, "StonePortal", new Vector3(door, 2.40f, z - .24f), .77f, .46f, .195f, .18f, 0, Mathf.PI, stone);
                        foreach (float side in new[] { -1f, 1f })
                        {
                            float x = door + side * .86f;
                            Box(front, "PortalPier", new Vector3(x, 1.26f, z - .23f), new Vector3(.23f, 2.30f, .23f), stone);
                            Box(front, "PortalBase", new Vector3(x, .17f, z - .29f), new Vector3(.33f, .30f, .29f), stone);
                        }
                        Box(front, "Keystone", new Vector3(door, 2.97f, z - .38f), new Vector3(.22f, .26f, .13f), stone);
                        for (int i = -1; i <= 1; i += 2)
                            Dormer(front, i * 1.75f, height + 1.31f, z + 2.10f, brick, metal, dark);
                        Emblem(front, "RoomKey", door - 1.35f, 3.70f, z, metal, stone, "key");
                        break;
                    case "Photo":
                        SteppedGable(front, height, z, brick, stone, dark);
                        Emblem(front, "Lens", door + 1.22f, 3.65f, z, metal, stone, "lens");
                        break;
                    case "Grocery":
                        Canopy(front, "GrocerCanopy", display, 3.18f, z, 4.5f, metal, false);
                        Sign(front, "Grocer", new Vector3(display + .35f, 3.66f, z - .26f), 1.22f, metal);
                        Box(front, "DeliveryRail", new Vector3(display, .66f, z - .28f), new Vector3(3.92f, .065f, .09f), wood);
                        break;
                    case "Repairs":
                        Canopy(front, "RepairCanopy", display, 3.29f, z, 5.7f, metal, true);
                        var stack = new Vector3(building.width * .32f, height * .62f, z - .35f);
                        Box(front, "ExtractorStack", stack, new Vector3(.36f, height * .80f, .31f), metal);
                        for (int i = 0; i < 4; i++)
                            Box(front, "DuctCollar", stack + Vector3.up * (i * 1.10f - 1.60f), new Vector3(.43f, .09f, .36f), dark);
                        Emblem(front, "Tools", door + 1.41f, 3.70f, z, metal, stone, "tools");
                        break;
                    case "Cafe":
                        Bay(front, z, stone, metal, glass);
                        Sign(front, "Coffee", new Vector3(display, 3.01f, z - .34f), 1.66f, metal);
                        break;
                    case "Tailor":
                        foreach (Transform b in existing)
                        {
                            if (b.name != "RecessedWindow") continue;
                            float x = b.localPosition.x;
                            if (x < -.6f) continue;
                            foreach (float side in new[] { -1f, 1f })
                                Shutter(front, x + side * .98f, b.localPosition.y, z, wood, metal);
                        }
                        Emblem(front, "Shears", door - 1.48f, 3.70f, z, metal, stone, "shears");
                        break;
                }
            }
            var ground = new GameObject("StreetGround").transform;
            ground.SetParent(root, false);
            SurfaceStreet(env.transform, ground);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        static void SurfaceStreet(Transform environment, Transform root)
        {
            const string pbr = "Assets/Art/PBR/ambientCG/Generated/";
            float northSurfaceY = 0;
            foreach (Transform part in environment)
            {
                if (part.name != "ContinuousSidewalk" && part.name != "MainStreetAsphalt") continue;
                var bounds = part.GetComponent<MeshRenderer>().bounds;
                bool road = part.name == "MainStreetAsphalt";
                string name = road ? "Tarmac" : bounds.center.z > 0 ? "NorthSetts" : "SouthSetts";
                string surface = pbr + (road ? "Asphalt007_Auto.mat" : "PavingStones006_Auto.mat");
                var material = FinishFromPath(name, surface, road ? "#666C70" : "#83847F", road ? .63f : .36f);
                material.SetTextureScale("_BaseMap", new Vector2(bounds.size.x / 2f, bounds.size.z / 2f));
                material.SetFloat("_BumpScale", road ? .78f : .84f);
                material.EnableKeyword("_NORMALMAP");
                // 薄铺面跨过旧街底和道路的重叠层，碰撞仍留在原地面。
                float y = bounds.max.y + .008f;
                Box(root, "StreetSurface_" + name, new Vector3(bounds.center.x, y, bounds.center.z),
                    new Vector3(bounds.size.x, .009f, bounds.size.z), material);
                if (name == "NorthSetts") northSurfaceY = y + .0045f;
            }
            if (northSurfaceY <= 0) throw new InvalidOperationException("未找到书店一侧人行道。");

            var course = Surface("ThresholdSetts", "P1_Night_FacadeDrip", "#605E57", .24f);
            PlaceThreshold(root, "BookshopThreshold", -49f, northSurfaceY, course);
            PlaceThreshold(root, "HotelThreshold", -41f, northSurfaceY, course);
            // 两栋的间距留作排水暗槽。槽底与门槛错层，街面不再露出无材质的浅色底面。
            var channel = Surface("ServiceGutter", "P1_Night_FacadeDrip", "#373A39", .42f);
            Box(root, "BookshopServiceGutter", new Vector3(-45f, northSurfaceY - .053f, 12.12f),
                new Vector3(.54f, .036f, 3.12f), channel);
            environment.Find("NewspaperCrate")?.gameObject.SetActive(false);
            environment.Find("RubbishBin")?.gameObject.SetActive(false);
            var delivery = BVBuilder.Root("P1_BookshopProps");
            P1BookshopAssets.PlaceDeliveryProp(delivery, "BookshopDeliveryCrate", "wooden_crate_01", "#705B47", .54f,
                new Vector3(-51.10f, northSurfaceY, 10.16f), -8f);
            P1BookshopAssets.PlaceDeliveryProp(delivery, "BookshopDeliveryBarrel", "wine_barrel_01", "#624F40", .62f,
                new Vector3(-50.15f, northSurfaceY, 10.24f), 17f);
        }

        internal static Material LayoutBStreetMaterial(string name)
        {
            string path = TownMVDGenerator.Root + "Art/Materials/P1_Street_" + name + ".mat";
            return AssetDatabase.LoadAssetAtPath<Material>(path)
                ?? throw new System.IO.FileNotFoundException("主街原有材质缺失。", path);
        }

        internal static void FinishLayoutBStreet(Transform root)
        {
            var street = new GameObject("P1 LayoutB street paving").transform;
            street.SetParent(root, false);
            var asphalt = LayoutBStreetMaterial("Tarmac");
            var south = LayoutBStreetMaterial("SouthSetts");
            var gutter = LayoutBStreetMaterial("ServiceGutter");
            var stone = LayoutBStreetMaterial("DressedStone");
            var versions = new[] { asphalt, south };
            var vertices = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var faces = new[] { new System.Collections.Generic.List<int>(), new System.Collections.Generic.List<int>() };

            void Pave(int surface, float x0, float x1, float z0, float z1, float y)
            {
                int offset = vertices.Count;
                var tiling = versions[surface].GetTextureScale("_BaseMap");
                foreach (var point in new[]
                {
                    new Vector3(x0, y, z0), new Vector3(x0, y, z1),
                    new Vector3(x1, y, z1), new Vector3(x1, y, z0)
                })
                {
                    vertices.Add(street.InverseTransformPoint(point));
                    uv.Add(new Vector2(point.x / (2f * tiling.x), point.z / (2f * tiling.y)));
                }
                faces[surface].AddRange(new[] { offset, offset + 1, offset + 2, offset, offset + 2, offset + 3 });
            }

            // 只替换表面。梯井两边的铺装在踏步净空外收边，原始碰撞仍由地图提供。
            Pave(0, -20f, 9.1f, -5.5f, -.5f, .066f);
            Pave(0, 10.9f, 24f, -5.5f, -.5f, .066f);
            Pave(0, 9.1f, 10.9f, -3.4f, -.5f, .066f);
            BVBuilder.Box("Lower street crossing", new Vector3(1.8f, .06f, 2.9f),
                new Vector3(10, .03f, -1.95f), asphalt, street).GetComponent<Renderer>().enabled = false;

            Pave(1, -20f, -3.5f, -3.43f, -2.66f, .072f);
            Pave(1, -3.5f, 24f, -.88f, -.5f, .072f);
            Pave(1, -3.5f, 24f, -.5f, .55f, .016f);
            Pave(1, -20f, 9.1f, -6.55f, -5.5f, .017f);
            Pave(1, 10.9f, 26.8f, -6.55f, -5.5f, .017f);
            Pave(1, -16.5f, -9.5f, -7.85f, -6.55f, .017f);
            Pave(1, 6.7f, 9.1f, -9.3f, -6.55f, .017f);
            Pave(1, 10.9f, 13.2f, -9.3f, -6.55f, .017f);
            Pave(1, 9.1f, 10.9f, -9.3f, -7.64f, .017f);
            Pave(1, 17.5f, 26.8f, -9.35f, -6.55f, .017f);

            const string meshPath = "Assets/MVD/Art/Dressing/LayoutB_StreetPaving.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "LayoutB Street Paving" };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = versions.Length;
            for (int i = 0; i < versions.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            street.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            street.gameObject.AddComponent<MeshRenderer>().sharedMaterials = versions;

            foreach (var (from, to) in new[] { (-20f, 9.02f), (10.98f, 24f) })
            {
                BVBuilder.Box("South road gutter", new Vector3(to - from, .015f, .23f),
                    new Vector3((from + to) * .5f, .069f, -5.34f), gutter, street, collision: false);
                for (float x = from + .35f; x + .34f < to; x += .72f)
                    BVBuilder.Box("Stone kerb", new Vector3(.70f, .105f, .18f),
                        new Vector3(x, .026f, -5.53f), stone, street, collision: false);
            }

            // 已取消上下街台阶，不再生成台阶铁扶手。
        }

        static void PlaceThreshold(Transform ground, string name, float x, float surfaceY, Material stone)
        {
            var course = new GameObject(name).transform;
            course.SetParent(ground, false);
            course.localPosition = new Vector3(x, surfaceY - .021f, 10.79f);
            for (int i = 0; i < 8; i++)
                Box(course, $"SillStone_{i + 1:00}", new Vector3((i - 3.5f) * .938f, 0, 0),
                    new Vector3(.928f, .036f, .37f), stone);
        }

        static void SteppedGable(Transform root, float y, float z, Material brick, Material stone, Material dark)
        {
            for (int i = 0; i < 4; i++)
            {
                float width = 4.04f - .82f * i;
                Box(root, "GableMasonry", new Vector3(0, y + .28f + .52f * i, z - .14f), new Vector3(width, .60f, .52f), brick);
                Box(root, "SteppedCoping", new Vector3(0, y + .58f + .52f * i, z - .17f), new Vector3(width + .14f, .12f, .63f), stone);
            }
            var center = new Vector3(0, y + .77f, z - .47f);
            Arc(root, "Oculus", center, .40f, .40f, .12f, .11f, 0, Mathf.PI * 2, stone);
            Arc(root, "OculusRecess", center + Vector3.forward * .015f, .01f, .01f, .39f, .025f, 0, Mathf.PI * 2, dark);
        }

        static void Dormer(Transform root, float x, float y, float z, Material brick, Material roof, Material dark)
        {
            Box(root, "DormerCheek", new Vector3(x, y + .55f, z + .45f), new Vector3(1.02f, 1.10f, 1.10f), brick);
            Box(root, "DormerWindow", new Vector3(x, y + .53f, z - .115f), new Vector3(.64f, .73f, .045f), dark);
            Box(root, "DormerSill", new Vector3(x, y + .15f, z - .15f), new Vector3(.80f, .075f, .27f), roof);
            Box(root, "DormerMullion", new Vector3(x, y + .53f, z - .15f), new Vector3(.045f, .72f, .045f), roof);
            for (int side = -1; side <= 1; side += 2)
                Box(root, "DormerSlate", new Vector3(x + side * .29f, y + 1.22f, z + .44f),
                    new Vector3(.77f, .096f, 1.35f), roof).localRotation = Quaternion.Euler(0, 0, -side * 33f);
        }

        static void Bay(Transform root, float z, Material stone, Material metal, Material glass)
        {
            Box(root, "BaySill", new Vector3(0, 3.81f, z - .43f), new Vector3(2.64f, .20f, .91f), stone);
            Box(root, "BayGlass", new Vector3(0, 4.65f, z - .88f), new Vector3(1.82f, 1.58f, .09f), glass);
            foreach (float x in new[] { -.91f, -.30f, .30f, .91f })
                Box(root, "BayMullion", new Vector3(x, 4.65f, z - .94f), new Vector3(.092f, 1.57f, .12f), metal);
            foreach (float side in new[] { -1f, 1f })
                Box(root, "BayReveal", new Vector3(side * 1.08f, 4.65f, z - .55f), new Vector3(.14f, 1.57f, .80f), stone);
            Box(root, "BayRoof", new Vector3(0, 5.52f, z - .51f), new Vector3(2.45f, .18f, 1.02f), metal)
                .localRotation = Quaternion.Euler(-12f, 0, 0);
        }

        static void Shutter(Transform root, float x, float y, float z, Material wood, Material iron)
        {
            Box(root, "ShutterLeaf", new Vector3(x, y, z - .23f), new Vector3(.36f, 1.87f, .09f), wood);
            for (int i = 0; i < 8; i++)
                Box(root, "ShutterLouvre", new Vector3(x, y + (i - 3.5f) * .212f, z - .29f),
                    new Vector3(.32f, .13f, .055f), wood).localRotation = Quaternion.Euler(22, 0, 0);
            foreach (float t in new[] { -.72f, .72f })
                Box(root, "ShutterHinge", new Vector3(x, y + t, z - .326f), new Vector3(.37f, .047f, .05f), iron);
        }

        static void Canopy(Transform root, string name, float x, float y, float z, float w, Material metal, bool ribs)
        {
            Box(root, name, new Vector3(x, y, z - .64f), new Vector3(w, .078f, 1.01f), metal)
                .localRotation = Quaternion.Euler(-13, 0, 0);
            Box(root, "CanopyDrip", new Vector3(x, y - .126f, z - 1.13f), new Vector3(w, .135f, .073f), metal);
            foreach (float side in new[] { -1f, 1f })
                Beam(root, "CanopyBrace", new Vector3(x + side * w * .44f, y - .43f, z - .24f),
                    new Vector3(x + side * w * .44f, y - .12f, z - 1.06f), .062f, metal);
            if (!ribs) return;
            for (int i = 0; i < 11; i++)
                Box(root, "FoldedRoofRib", new Vector3(x + (i - 5) * w / 12f, y + .051f, z - .64f),
                    new Vector3(.045f, .058f, .99f), metal).localRotation = Quaternion.Euler(-13, 0, 0);
        }

        static void Emblem(Transform root, string label, float x, float y, float z, Material iron, Material mark, string glyph)
        {
            // R17g：基准从 z-0.65 移到 z-0.415 与实模壳体同面；浮雕（p.z-0.05）落在壳体凹面板前。
            var p = new Vector3(x, y, z - .415f);
            Beam(root, "HangingArm", p + new Vector3(0, .39f, .46f), p + new Vector3(0, .39f, -.18f), .06f, iron);
            Box(root, label, p, new Vector3(.66f, .52f, .085f), iron);
            p.z -= .05f;
            if (glyph is "lens" or "key")
                Arc(root, label + "Relief", p, .118f, .118f, .045f, .035f, 0, Mathf.PI * 2, mark);
            if (glyph == "lens") return;
            if (glyph == "key")
            {
                Box(root, "KeyStem", p + new Vector3(.196f, 0, 0), new Vector3(.20f, .04f, .04f), mark);
                return;
            }
            float rise = glyph == "book" ? .077f : .12f;
            foreach (float side in new[] { -1f, 1f })
                Beam(root, label + "Relief", p + new Vector3(side * .215f, rise, 0),
                    p + new Vector3(glyph == "book" ? 0 : -side * .16f, -.115f, 0), glyph == "book" ? .064f : .040f, mark);
            if (glyph == "shears")
                foreach (float side in new[] { -1f, 1f })
                    Arc(root, "ShearHandle", p + new Vector3(side * .18f, -.126f, 0), .043f, .043f, .023f, .035f, 0, Mathf.PI * 2, mark);
        }

        static void Sign(Transform root, string id, Vector3 p, float scale, Material metal)
        {
            var sign = Imported(root, id + "Sign", p, Vector3.one * scale);
            var face = sign.transform.Find("PrintedFace").GetComponent<MeshRenderer>();
            var body = sign.transform.Find("EnamelCase").GetComponent<MeshRenderer>();
            if (Vector3.Dot(face.bounds.center - body.bounds.center, root.forward) > 0)
                sign.transform.localRotation = Quaternion.Euler(0, 180, 0) * sign.transform.localRotation;
            body.sharedMaterial = metal;
            string texturePath = Models + id + "_Illustration.png";
            var print = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (print == null) throw new FileNotFoundException(texturePath);
            face.sharedMaterial = Surface(id + "Print", "P1_Night_FacadeDrip", "#80A8B9", .38f, print);
        }

        static GameObject Imported(Transform root, string id, Vector3 position, Vector3 scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + id + ".fbx");
            if (prefab == null) throw new FileNotFoundException(Models + id + ".fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            model.name = id;
            model.transform.localPosition = position;
            model.transform.localScale = Vector3.Scale(model.transform.localScale, scale);
            return model;
        }

        static Material Surface(string name, string sourceName, string tint, float smoothness, Texture2D print = null)
            => FinishFromPath(name, $"{Materials}{sourceName}.mat", tint, smoothness, print);

        static Material FinishFromPath(string name, string sourcePath, string tint, float smoothness, Texture2D print = null)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (source == null) throw new FileNotFoundException(sourcePath);
            string path = $"{Materials}P1_Street_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(source) { name = "P1_Street_" + name };
                AssetDatabase.CreateAsset(m, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (print != null)
            {
                m.SetTexture("_BaseMap", print);
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
                m.SetFloat("_Cull", 0);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Transform Box(Transform root, string name, Vector3 p, Vector3 size, Material m) =>
            BVBuilder.Box(name, size, root.TransformPoint(p), m, root, root.eulerAngles.y, collision: false).transform;

        static void Beam(Transform root, string name, Vector3 start, Vector3 end, float size, Material mat)
        {
            var beam = Box(root, name, (start + end) * .5f, new Vector3(size, size, Vector3.Distance(start, end)), mat);
            beam.localRotation = Quaternion.LookRotation(end - start);
        }

        static void Arc(Transform root, string name, Vector3 p, float rx, float ry, float band,
                        float depth, float start, float end, Material mat)
        {
            const int segments = 24;
            string path = $"{Meshes}R16_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int offset = v.Count;
                    v.AddRange(new[] { a, b, c, d });
                    foreach (var point in new[] { a, b, c, d })
                        uv.Add(new Vector2(point.x + point.z * 1.7f, point.y + point.z) / 1.8f);
                    triangles.AddRange(new[] { offset, offset + 2, offset + 1, offset, offset + 3, offset + 2 });
                }
                Vector3 Point(float angle, float w) => new((rx + w) * Mathf.Cos(angle), (ry + w) * Mathf.Sin(angle), 0);
                for (int i = 0; i < segments; i++)
                {
                    float a = Mathf.Lerp(start, end, i / (float)segments);
                    float b = Mathf.Lerp(start, end, (i + 1f) / segments);
                    Vector3 innerA = Point(a, 0), innerB = Point(b, 0);
                    Vector3 outerA = Point(a, band), outerB = Point(b, band);
                    Vector3 back = new(0, 0, depth);
                    Quad(innerA, outerA, outerB, innerB);
                    Quad(outerA, outerA + back, outerB + back, outerB);
                    Quad(innerA, innerB, innerB + back, innerA + back);
                }
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var part = new GameObject(name);
            part.transform.SetParent(root, false);
            part.transform.localPosition = p;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
