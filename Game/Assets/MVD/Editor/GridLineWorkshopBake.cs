using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class GridLineWorkshopBake
    {
        const string Folder = "Assets/Art/Props/GridLinePanels/";
        const string Audio = "Assets/MVD/Audio/Immersive/";
        const string Foley = TownMVDGenerator.Root + "Audio/AlphaFoley/";
        public const string ScenePath = "Assets/MVD/Scenes/Examples/GridLineWorkshop.unity";
        static readonly string[] RouteColors = { "#D9B573", "#86C4C4" };

        [MenuItem("Tools/Group 9/Assets/Build Grid Line Workshop")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefabs = BakePrefabs();
            BuildWorkshop(scene, prefabs);
            AssetDatabase.SaveAssets();
            Debug.Log("[GridLineWorkshop] Three verified panels saved.");
        }

        public static void BuildPrefabs()
        {
            BakePrefabs();
            AssetDatabase.SaveAssets();
            Debug.Log("[GridLineWorkshop] Panel prefabs saved.");
        }

        static GameObject[] BakePrefabs()
        {
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Art/Props", "GridLinePanels");
            var repair = Points(0, 0, 1, 0, 1, 1, 1, 2, 2, 2, 3, 2);
            // 安东尼住宅（Figma「谜题页面ui」的连线锁）：起点左下、终点右上，九个标记格分成黑白两区。
            var residence = Points(0, 0, 1, 0, 1, 1, 1, 2, 0, 2, 0, 3, 1, 3, 2, 3, 2, 2, 3, 2, 3, 3);
            // 酒馆（同一份 Figma）：原稿画了两个起点，但上方起点在数据上无解；正式图只保留左下起点，
            // 避免玩家选了上方起点卡死（审阅 D-002）。
            var tavernLeft = Points(0, 0, 0, 1, 1, 1, 1, 2, 1, 3, 2, 3, 2, 4, 3, 4, 3, 3, 3, 2, 2, 2, 2, 1, 3, 1, 3, 0);
            var repairLayout = new GridLineLayout
            {
                Rule = GridLineRule.RequiredPath,
                Width = 3, Height = 2, Cells = new[] { -1, -1, -1, -1, -1, -1 },
                Routes = new[] { Route(repair, new Vector2Int(1, 2)) },
                AllowedEdges = Edges(repair).Concat(Edges(Points(1, 1, 2, 1, 3, 1, 3, 2))).ToArray()
            };
            var residenceLayout = new GridLineLayout
            {
                // 按 Figma「安东尼家门口」的六块标记换算（Unity 的 y 从下往上）：黑 (1,1)(2,2)(3,3)，白 (3,1)(1,2)(1,3)。
                Width = 3, Height = 3,
                Cells = new[] { 0, -1, 1, 0, 1, -1, 1, -1, 0 },
                Routes = new[] { Route(residence) }
            };
            var tavernLayout = new GridLineLayout
            {
                Width = 4, Height = 4,
                Cells = new[] { 0, 0, 0, 1, 1, 0, 1, -1, 1, -1, -1, 1, -1, 1, 0, 1 },
                Routes = new[] { Route(tavernLeft) }
            };
            Validate(repairLayout, repair);
            Validate(residenceLayout, residence);
            Validate(tavernLayout, tavernLeft);
            return new[]
            {
                Panel("ClockRepairPanel", "巨钟 · 维修面板", repairLayout, enamel: true),
                Panel("ResidenceLineLock", "住宅 · 单路分界", residenceLayout),
                Panel("TavernLineLock", "酒馆 · 黑自分界", tavernLayout)
            };
        }

        static void BuildWorkshop(UnityEngine.SceneManagement.Scene scene, GameObject[] prefabs)
        {
            var panels = new GridLinePanel[prefabs.Length];
            var plaster = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Art/Materials/P1_Night_FacadePlaster.mat");
            for (int i = 0; i < prefabs.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);
                var at = new Vector3(4.2f * i, 1.32f, 0);
                instance.transform.position = at;
                panels[i] = instance.GetComponent<GridLinePanel>();
                BVBuilder.Box("Workshop partition", new Vector3(3.8f, 3.0f, .18f), at + new Vector3(0, -.45f, .22f), plaster);
                var light = BVBuilder.PointLight("Panel warm work light", at + new Vector3(-.55f, .75f, -.95f),
                    "#F3CF9D", 3.2f, 1.4f, true);
                light.shadows = LightShadows.Soft;
                BVBuilder.PointLight("Workshop cold fill", at + new Vector3(.72f, .32f, -1.10f), "#ABC9D7", 2.6f, .63f, true);
            }
            var camera = new GameObject("Workshop view").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 40;
            camera.nearClipPlane = .035f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.06f, .07f, .08f);
            camera.gameObject.AddComponent<AudioListener>();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.35f, .39f, .43f);
            RenderSettings.ambientEquatorColor = new Color(.23f, .24f, .25f);
            RenderSettings.ambientGroundColor = new Color(.17f, .15f, .12f);
            var workshop = camera.gameObject.AddComponent<GridLineWorkshop>();
            workshop.View = camera;
            workshop.Panels = panels;
            var clock = new GameObject("Clock test sound").AddComponent<AudioSource>();
            clock.transform.SetParent(panels[0].transform, false);
            clock.transform.localPosition = new Vector3(0, -.48f, .09f);
            clock.outputAudioMixerGroup = AssetDatabase.LoadAssetAtPath<AudioMixer>(Audio + "TownSoundscape.mixer")
                .FindMatchingGroups("Environment").Single();
            clock.clip = LoadFoley("ClockMechanism");
            clock.loop = true;
            clock.playOnAwake = false;
            clock.spatialBlend = .65f;
            clock.minDistance = 2f;
            clock.maxDistance = 4f;
            clock.volume = .29f;
            workshop.ClockMechanism = clock;
            workshop.ClockChimes = LoadFoley("ClockThreeChimes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("无法保存连线试玩场景。");
        }

        internal static GameObject Panel(string file, string label, GridLineLayout layout, bool enamel = false)
        {
            var root = new GameObject(file);
            var surface = new GameObject("Grid plane").transform;
            surface.SetParent(root.transform, false);
            surface.localPosition = new Vector3(0, 0, -.034f);
            var camera = new GameObject("Reading view").transform;
            camera.SetParent(root.transform, false);
            camera.localPosition = new Vector3(0, .02f, -2.0f);
            camera.LookAt(surface.position);
            var panel = root.AddComponent<GridLinePanel>();
            panel.ShowTerminalGlyphs = true;
            panel.Label = label;
            panel.Layout = layout;
            panel.Face = surface;
            panel.ViewAnchor = camera;
            panel.Traces = new LineRenderer[layout.Routes.Length];

            var frame = Finish("Casting", "#343C3E", .34f, .65f);
            var brass = Finish("TarnishedBrass", "#9D7D4F", .47f, .86f);
            var shell = Finish("Liner", "#272D2D", .26f);
            var chalk = Finish("BoundaryWhite", "#F2EFE4", .18f, unlit: true);
            var ink = Finish("BoundaryBlack", "#171916", .18f, unlit: true);
            var dark = Finish("Slate", "#32393B", .37f);
            var rim = Finish("Groove", "#526061", .31f, .48f);
            var conductor = enamel ? Finish("ClockRecessTrack", "#142B23", .36f, .38f) : rim;
            float width = layout.Width * panel.Spacing, height = layout.Height * panel.Spacing;
            float trackWidth = panel.Spacing * .11f;    // 审阅建议 0.10–0.12×格距，取 0.11
            var connected = Finish("ConnectedGlass", "#91BD91", 0f, unlit: true);
            BVBuilder.Box("Cast metal body", new Vector3(width + .38f, height + .33f, .114f),
                new Vector3(0, 0, .052f), frame, root.transform);
            var liner = enamel ? Finish("ClockGasket", "#101815", .18f) : shell;
            BVBuilder.Box("Recessed liner", new Vector3(width + .17f, height + (enamel ? .20f : .16f), .019f),
                new Vector3(0, 0, -.011f), liner, root.transform, collision: false);
            if (enamel)
                PlaceClockEnamel(root.transform, width + .142f, height + .142f,
                    Finish("ClockGreenVitreousEnamel", "#078B43", .42f, emission: "#084820"));
            var lens = new Vector3(0, height * .5f + .117f, -.022f);
            Disk(root.transform, "Status lamp bezel", lens, .067f, brass);
            Disk(root.transform, "Unlit status lamp", lens + Vector3.back * .004f, .041f, shell);
            panel.ConnectedIndicator = Disk(root.transform, "Connected status lamp",
                lens + Vector3.back * .008f, .041f, connected);
            panel.ConnectedIndicator.SetActive(false);

            panel.LatchedPlate = BVBuilder.Box("Latched service shutter",
                new Vector3(width + .15f, height + .13f, .023f), new Vector3(0, 0, -.069f),
                frame, root.transform, collision: false);
            var shutter = panel.LatchedPlate.transform;
            foreach (float x in new[] { -.31f, .31f })
            {
                BVBuilder.Box("Shutter hinge", new Vector3(.069f, .041f, .024f),
                    new Vector3(x * width, height * .5f + .06f, -.091f), brass, shutter, collision: false);
                Disk(shutter, "Shutter hinge pin", new Vector3(x * width, height * .5f + .065f, -.105f), .018f, shell);
            }
            BVBuilder.Box("Latch catch", new Vector3(.089f, .032f, .029f),
                new Vector3(0, -height * .5f - .039f, -.09f), brass, shutter, collision: false);
            BVBuilder.Box("Inset maker plate", new Vector3(.214f, .057f, .007f),
                new Vector3(0, .025f, -.084f), shell, shutter, collision: false);
            var inscription = new GameObject("接通铭牌").AddComponent<TextMesh>();
            inscription.transform.position = new Vector3(0, .025f, -.089f);
            inscription.transform.SetParent(shutter, true);
            inscription.font = BVUi.Font();
            inscription.GetComponent<MeshRenderer>().sharedMaterial = inscription.font.material;
            inscription.text = "线路接通";
            inscription.fontSize = 84;
            inscription.characterSize = .0047f;
            inscription.anchor = TextAnchor.MiddleCenter;
            inscription.color = new Color(.82f, .79f, .66f);
            inscription.gameObject.AddComponent<SignFace>();
            panel.LatchedPlate.SetActive(false);
            foreach (float x in new[] { -width / 2 - .176f, width / 2 + .176f })
                BVBuilder.Box("Casting rim", new Vector3(.018f, height + .30f, .012f),
                    new Vector3(x, 0, -.009f), rim, root.transform, collision: false);
            foreach (float y in new[] { -height / 2 - .150f, height / 2 + .150f })
                BVBuilder.Box("Casting rim", new Vector3(width + .37f, .017f, .012f),
                    new Vector3(0, y, -.009f), rim, root.transform, collision: false);
            foreach (float x in new[] { -width / 2 - .123f, width / 2 + .123f })
            foreach (float y in new[] { -height / 2 - .113f, height / 2 + .113f })
            {
                Disk(root.transform, "Corner fastener", new Vector3(x, y, -.012f), .030f, brass);
                var slot = BVBuilder.Box("Fastener slot", new Vector3(.020f, .003f, .0015f),
                    new Vector3(x, y, -.0155f), shell, root.transform, collision: false);
                slot.transform.Rotate(0f, 0f, x * y > 0 ? 31f : -54f);
            }
            for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int mark = layout.Cells[x + layout.Width * y];
                if (mark < 0) continue;
                var from = panel.WorldNode(new Vector2Int(x, y));
                // Figma 的边界方块约是格距的 0.27（3×3 是 42.56/156，4×4 是 31.92/114），四面留出底板。
                float tile = panel.Spacing * .27f;
                var markAt = from + new Vector3(panel.Spacing * .5f, panel.Spacing * .5f, .023f);
                if (mark == 1)
                    // 同心放置，黑瓷片比描边厚 2 mm，正面高出 1 mm。
                    BVBuilder.Box("Boundary outline", new Vector3(tile * 1.16f, tile * 1.16f, .006f),
                        markAt, chalk, root.transform, collision: false);
                BVBuilder.Box("Boundary marker", new Vector3(tile, tile, .008f),
                    markAt, mark == 0 ? chalk : ink, root.transform, collision: false);
            }
            var allowed = layout.AllowedEdges?.Length > 0
                ? layout.AllowedEdges : AllEdges(layout.Width, layout.Height).ToArray();
            // 轨道由「缩短到节点方块边界的边矩形 + 节点方块」拼成：转角处共边不重叠，
            // 缺口只来自 AllowedEdges，不会为了填补接缝把缺失的导槽画出来。
            float trackDepth = enamel ? .011f : .007f;
            float trackZ = enamel ? .020f : .021f;
            float edgeLength = Mathf.Max(trackWidth, panel.Spacing - trackWidth);
            var touched = new HashSet<Vector2Int>();
            foreach (var edge in allowed)
            {
                var start = panel.WorldNode(edge.A);
                var end = panel.WorldNode(edge.B);
                var middle = (start + end) * .5f + Vector3.forward * trackZ;
                var size = edge.A.x == edge.B.x
                    ? new Vector3(trackWidth, edgeLength, trackDepth)
                    : new Vector3(edgeLength, trackWidth, trackDepth);
                BVBuilder.Box("Conductor track", size, middle, conductor, root.transform, collision: false);
                touched.Add(edge.A);
                touched.Add(edge.B);
            }
            foreach (var node in touched)
                BVBuilder.Box("Track node pad", new Vector3(trackWidth, trackWidth, trackDepth),
                    panel.WorldNode(node) + Vector3.forward * trackZ, conductor, root.transform, collision: false);
            var markerPending = Finish("ClockRequiredPending", "#A87E3E", .42f, .85f);
            var markerPassed = Finish("ClockRequiredPassed", "#F0CE7A", .62f, .55f, emission: "#7A5518");
            var requiredRenderers = new List<Renderer>();
            for (int i = 0; i < layout.Routes.Length; i++)
            {
                var route = layout.Routes[i];
                var traceMat = enamel ? Finish("ClockLiveConductor", "#D8FF50", 0f, unlit: true) :
                    Finish("Trace" + i, RouteColors[i], 0f, unlit: true);
                if (enamel)
                {
                    var ceramic = Finish("ClockContactCeramic", "#E7EED6", .27f, emission: "#2D3828");
                    var start = panel.WorldNode(route.Start);
                    Disk(root.transform, "Start collar", start + Vector3.forward * .007f, .089f, conductor);
                    Disk(root.transform, "Start terminal", start + Vector3.back * .003f, .049f, traceMat);
                    ClockSocket(root.transform, panel.WorldNode(route.End), "End socket", conductor, ceramic);
                }
                else
                {
                    Terminal(root.transform, panel, route.Start, true, brass, traceMat, shell);
                    if (layout.AlternateStarts != null)
                        foreach (var start in layout.AlternateStarts)
                            Terminal(root.transform, panel, start, true, brass, traceMat, shell);
                    Terminal(root.transform, panel, route.End, false, brass, traceMat, shell);
                }
                // 巨钟的必经点是金色六边形；其他面板沿用原先的黑六边形标记。
                Material requiredMaterial = layout.Rule == GridLineRule.RequiredPath ? markerPending : ink;
                foreach (var required in route.Required)
                    requiredRenderers.Add(RequiredNode(root.transform, panel, required, requiredMaterial));
                var line = new GameObject("Active conductor").AddComponent<LineRenderer>();
                line.positionCount = 0;   // 新局不应在面板上留下默认两点直线
                line.transform.SetParent(surface, false);
                line.useWorldSpace = false;
                line.widthMultiplier = enamel ? .033f : .021f;
                line.numCornerVertices = 4;
                line.numCapVertices = 4;
                line.alignment = LineAlignment.TransformZ;
                line.sharedMaterial = traceMat;
                panel.Traces[i] = line;
            }
            panel.RequiredMarkers = requiredRenderers.ToArray();
            panel.RequiredPending = markerPending;
            panel.RequiredPassed = markerPassed;
            panel.Speaker = root.AddComponent<AudioSource>();
            panel.Speaker.playOnAwake = false;
            panel.Speaker.spatialBlend = .55f;
            panel.Speaker.outputAudioMixerGroup = AssetDatabase.LoadAssetAtPath<AudioMixer>(Audio + "TownSoundscape.mixer")
                .FindMatchingGroups("Interaction").Single();
            panel.StepSound = LoadFoley("TerminalContact");
            panel.SolvedSound = LoadFoley("TerminalLatch");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + file + ".prefab");
            if (!prefab) throw new IOException("无法保存连线面板 " + file);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// 起点的铜环朝格内引线，出口短线从终点向外延伸。判定仍落在边界节点。
        /// 线宽与格距同比例，和白/黑标记方块一起读起来是一套。
        /// </summary>
        static void Terminal(Transform root, GridLinePanel panel, Vector2Int node, bool start,
            Material brass, Material contact, Material recess)
        {
            var at = panel.WorldNode(node);
            float spacing = panel.Spacing;
            // 不再画带方向的短棒：起点是实心铜端子，终点是同色空心插槽。
            Disk(root, "Terminal collar", at + Vector3.forward * .007f,
                spacing * (start ? .205f : .19f), brass);
            Disk(root, start ? "Start terminal" : "End socket",
                at + Vector3.back * .003f, spacing * (start ? .128f : .118f),
                start ? contact : recess);
            if (!start)
                Disk(root, "End socket rim", at + Vector3.back * .004f, spacing * .074f, brass);
        }

        /// <summary>必经点：Figma 的实心六边形，横 18 / 竖 16.2 的比例（0.18×格距）。
        /// 几何是工程里的共享 Mesh 资产，Prefab 只引用；绕序让法线朝向面板相机（-Z）。</summary>
        static Renderer RequiredNode(Transform root, GridLinePanel panel, Vector2Int node, Material material)
        {
            var go = new GameObject("Required node");
            go.transform.SetParent(root, false);
            go.transform.position = panel.WorldNode(node) + Vector3.back * .004f;
            float size = panel.Spacing * .18f;
            go.transform.localScale = new Vector3(size, size, size);
            go.AddComponent<MeshFilter>().sharedMesh = RequiredHexagonMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>单位六边形（宽 1、高 0.9），所有面板共用。存成资产后重启 Unity 引用仍然有效。</summary>
        static Mesh RequiredHexagonMesh()
        {
            const string path = Folder + "RequiredHexagon.asset";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = asset == null;
            var mesh = created ? new Mesh { name = "Required hexagon" } : asset;
            var vertices = new Vector3[7];
            for (int i = 0; i < 6; i++)
            {
                float angle = Mathf.Deg2Rad * (60f * i + 30f);
                vertices[i] = new Vector3(Mathf.Cos(angle) * .5f, Mathf.Sin(angle) * .45f, 0f);
            }
            vertices[6] = Vector3.zero;
            var triangles = new int[18];
            for (int i = 0; i < 6; i++)
            {
                // 顺时针（从面板相机 -Z 看）：顶点中心、下一个、当前，法线指向 -Z。
                triangles[i * 3] = 6;
                triangles[i * 3 + 1] = (i + 1) % 6;
                triangles[i * 3 + 2] = i;
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void ClockSocket(Transform root, Vector3 at, string name, Material rim, Material ceramic)
        {
            Disk(root, name + " collar", at + Vector3.forward * .007f, .086f, rim);
            Disk(root, name + " porcelain washer", at + Vector3.forward * .002f, .047f, ceramic);
            Disk(root, name + " center", at + Vector3.back * .004f, .031f, rim);
        }

        static void PlaceClockEnamel(Transform root, float width, float height, Material material)
        {
            const string path = Folder + "ClockEnamelInset.asset";
            const int cornerSamples = 7;
            const int count = cornerSamples * 4;
            var vertices = new List<Vector3>(count * 3 + 1);
            // 下沿压入黑色垫圈，外沿和面板之间保留一圈平滑倒角，高光与面板正面分开。
            AddPerimeter(width, height, .056f, -.019f);
            AddPerimeter(width - .012f, height - .012f, .050f, -.024f);
            vertices.AddRange(vertices.GetRange(count, count));
            vertices.Add(new Vector3(0f, 0f, -.024f));
            var triangles = new List<int>(count * 9);
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                triangles.AddRange(new[] { i, i + count, next + count, i, next + count, next });
                triangles.AddRange(new[] { count * 3, next + count * 2, i + count * 2 });
            }
            var mesh = new Mesh { name = "Vitreous enamel insert" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.Select(v => new Vector2(v.x / width + .5f, v.y / height + .5f)).ToList());
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset)
            {
                EditorUtility.CopySerialized(mesh, asset);
                EditorUtility.SetDirty(asset);
                Object.DestroyImmediate(mesh);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, path);
                asset = mesh;
            }
            var insert = new GameObject("Chamfered enamel board");
            insert.transform.SetParent(root, false);
            insert.AddComponent<MeshFilter>().sharedMesh = asset;
            insert.AddComponent<MeshRenderer>().sharedMaterial = material;

            void AddPerimeter(float sizeX, float sizeY, float radius, float z)
            {
                for (int corner = 0; corner < 4; corner++)
                {
                    float x = (sizeX * .5f - radius) * (corner is 0 or 3 ? 1 : -1);
                    float y = (sizeY * .5f - radius) * (corner < 2 ? 1 : -1);
                    for (int sample = 0; sample < cornerSamples; sample++)
                    {
                        float angle = (corner + sample / (float)(cornerSamples - 1)) * Mathf.PI * .5f;
                        vertices.Add(new Vector3(x + radius * Mathf.Cos(angle), y + radius * Mathf.Sin(angle), z));
                    }
                }
            }
        }

        static AudioClip LoadFoley(string name)
        {
            string path = Foley + name + ".wav";
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException(path);
        }

        static GameObject Disk(Transform root, string name, Vector3 at, float diameter, Material material)
        {
            var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disk.name = name;
            disk.transform.SetParent(root, false);
            disk.transform.SetPositionAndRotation(at, Quaternion.Euler(90f, 0f, 0f));
            disk.transform.localScale = new Vector3(diameter, .003f, diameter);
            disk.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(disk.GetComponent<Collider>());
            return disk;
        }

        static Material Finish(string name, string hex, float smoothness, float metallic = 0f, bool unlit = false,
            string emission = null)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            if (!ColorUtility.TryParseHtmlString(hex, out var color)) throw new ArgumentException(hex);
            material.color = color;
            if (!unlit)
            {
                material.SetFloat("_Metallic", metallic);
                material.SetFloat("_Smoothness", smoothness);
            }
            if (emission != null)
            {
                if (!ColorUtility.TryParseHtmlString(emission, out var glow)) throw new ArgumentException(emission);
                material.SetColor("_EmissionColor", glow);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static GridLineRoute Route(Vector2Int[] solution, params Vector2Int[] required) =>
            new GridLineRoute { Start = solution[0], End = solution[^1], Required = required };

        static IEnumerable<GridLineEdge> Edges(Vector2Int[] path)
        {
            for (int i = 1; i < path.Length; i++) yield return new GridLineEdge(path[i - 1], path[i]);
        }

        internal static IEnumerable<GridLineEdge> AllEdges(int width, int height)
        {
            for (int y = 0; y <= height; y++)
            for (int x = 0; x <= width; x++)
            {
                var node = new Vector2Int(x, y);
                if (x < width) yield return new GridLineEdge(node, node + Vector2Int.right);
                if (y < height) yield return new GridLineEdge(node, node + Vector2Int.up);
            }
        }

        static Vector2Int[] Points(params int[] xy)
        {
            var points = new Vector2Int[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2Int(xy[i * 2], xy[i * 2 + 1]);
            return points;
        }

        internal static void Validate(GridLineLayout layout, params Vector2Int[][] witnesses)
        {
            foreach (var witness in witnesses)
            {
                var rules = new GridLineRules(layout);
                if (rules.Tip(0) != witness[0] && !rules.SelectStart(witness[0]))
                    throw new InvalidOperationException("连线面板的参考解使用了未配置的起点。");
                for (int node = 1; node < witness.Length; node++)
                    if (!rules.TryStep(0, witness[node]))
                        throw new InvalidOperationException("连线面板的参考解经过了不允许的节点。");
                if (!rules.IsSolved())
                    throw new InvalidOperationException("连线面板的参考解未满足分区或必经点。");
            }
        }
    }
}
