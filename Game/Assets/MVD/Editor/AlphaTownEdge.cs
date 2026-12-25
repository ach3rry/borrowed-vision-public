using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #64 街区收口：为 LayoutB 装配连续街墙、街面设施、工业远景和环境光。
    /// 幂等：根对象 <see cref="RootName"/> 每次先删后建；由 P1AlphaUnified 在主线装配之后调用。
    /// </summary>
    public static class AlphaTownEdge
    {
        public const string RootName = "AlphaTownEdge";
        const string MatRoot = "Assets/MVD/Art/Materials/";
        const string EnvRoot = "Assets/Art/Environment/EnvKit/Materials/";

        [MenuItem("Tools/Group 9/Alpha/Town Edge (row houses)")]
        public static void Run()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) throw new InvalidOperationException("需要先打开 Town。");
            Apply(scene);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        public static void Apply(UnityEngine.SceneManagement.Scene scene)
        {
            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;

            var brick = Load(MatRoot + "P1_Night_FacadeBrick.mat", "#6E4A35", .36f);
            var plaster = Load(MatRoot + "P1_Night_FacadePlaster.mat", "#8C8578", .42f);
            var trim = Load(MatRoot + "P1_Coord_StreetQuoins.mat", "#6A6B64", .30f);
            var roof = Load(EnvRoot + "Env_Roof_Slate.mat", "#31363A", .22f);
            var glass = Load(EnvRoot + "Env_Glass_Window.mat", "#141A20", .82f);
            var glow = Load(MatRoot + "P1_Emi_SilWindow.mat", "#D9A441", .40f);
            var doorMat = Load(MatRoot + "P1_Coord_StreetJoinery.mat", "#4A3A2C", .30f);
            var iron = Load(MatRoot + "P1_Coord_StreetAgedIron.mat", "#3A3F42", .5f);

            // 下街南侧一排：旅馆与酒馆之间的空段、酒馆东侧到广场脚下。
            RowHouse(root, "Edge_S1", new Vector3(-32f, 0f, -14.45f), 10f, 7f, 10.4f, 0f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_S2", new Vector3(-22.1f, 0f, -14.6f), 9.8f, 7f, 9.5f, 0f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_S3", new Vector3(-1.75f, 0f, -12.90f), 10.9f, 7f, 9.6f, 0f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_S4", new Vector3(18.8f, 0f, -17.2f), 9.0f, 7f, 10.8f, 0f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_S5", new Vector3(27.6f, 0f, -17.2f), 8.6f, 7f, 9.4f, 0f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_S6", new Vector3(36.3f, 0f, -17.2f), 8.8f, 7f, 10.4f, 0f, brick, trim, glass, roof, glow, doorMat);

            // 上城东缘：广场与教堂东侧的后排，挡住「走到边上就是空场」。
            RowHouse(root, "Edge_E1", new Vector3(61.2f, 0f, -1.5f), 10.4f, 7.4f, 11.6f, -90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_E2", new Vector3(61.4f, 0f, 8.65f), 9.9f, 7.4f, 10.2f, -90f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_E3", new Vector3(61.2f, 0f, 18.55f), 9.9f, 7.4f, 11.0f, -90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_E4", new Vector3(61.4f, 0f, 28.6f), 10.2f, 7.4f, 10.6f, -90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_E5", new Vector3(61.2f, 0f, 38.6f), 9.8f, 7.4f, 11.4f, -90f, plaster, trim, glass, roof, glow, doorMat);

            // 下城西缘：把旅馆背后那条空走道收成一条窄巷。
            RowHouse(root, "Edge_W1", new Vector3(-27.5f, 0f, -9.2f), 8.8f, 7f, 10.0f, 90f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_W2", new Vector3(-27.4f, 0f, .2f), 9.2f, 7f, 11.0f, 90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_W3", new Vector3(-27.5f, 0f, 10.6f), 8.6f, 7f, 9.8f, 90f, brick, trim, glass, roof, glow, doorMat);

            // 转角处降低檐线，沿东巷到广场逐渐抬高，留出钟楼的轮廓。
            RowHouse(root, "Edge_Market1", new Vector3(37.6f, 0f, -7.2f), 8.2f, 7f, 8.4f, -90f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_Market2", new Vector3(37.1f, 0f, 1.1f), 8.1f, 7f, 9.2f, -90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_Market3", new Vector3(37.35f, 0f, 9.1f), 7.6f, 7f, 10.1f, -90f, plaster, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_WestLane1", new Vector3(10.4f, 0f, 17f), 8f, 7f, 8.6f, 90f, brick, trim, glass, roof, glow, doorMat);
            RowHouse(root, "Edge_WestLane2", new Vector3(10f, 0f, 25.4f), 8.5f, 7f, 9.7f, 90f, plaster, trim, glass, roof, glow, doorMat);
            DetailFrontages(root);
            TownClockSquareBuilder.StreetLantern(root, new Vector3(33.05f, .06f, -2.8f));
            TownClockSquareBuilder.StreetLantern(root, new Vector3(33.1f, .06f, 10.9f));

            // 巷口的低铁栅栏：区别「可走」和「只是背景」，不让玩家一头撞进后台。
            Rail(root, new Vector3(-20.6f, 0f, -12.2f), new Vector3(-20.6f, 0f, -7.4f));
            Rail(root, new Vector3(15.7f, 0f, -12.6f), new Vector3(15.7f, 0f, -8.2f));

            // 酒馆梯口与旅馆门口各补一盏街灯：入口原本只有黑地面和一根栏杆，夜里看不出这里能下去。
            TownClockSquareBuilder.StreetLantern(root, new Vector3(12.1f, 0f, -6.9f));
            TownClockSquareBuilder.StreetLantern(root, new Vector3(-8.2f, 0f, -6.2f));

            DressLowerTown(root, doorMat, iron, trim);
            AlphaStreetFixtures.Apply(root, scene);
            var square = GameObject.Find(BVBuilder.RootName + "/LayoutB/Clock square streets").transform;
            DressReturn(square.Find("Repairs street frontage"), Vector3.back);
            DressReturn(square.Find("Grocery street frontage"), Vector3.right);

            void DressReturn(Transform store, Vector3 normal)
            {
                var along = Vector3.Cross(normal, Vector3.up);
                float Span(Bounds b) => Mathf.Abs(Vector3.Dot(b.size, along));
                var wall = store.GetComponentsInChildren<MeshRenderer>()
                    .Select(r => r.bounds).Where(b => b.size.y > 3f && Span(b) > 3f)
                    .OrderByDescending(b => Span(b) * b.size.y).First();
                var bay = new GameObject(store.name + " side bays").transform;
                bay.SetParent(root, false);
                bay.position = wall.center - Vector3.up * wall.extents.y +
                    normal * Mathf.Abs(Vector3.Dot(wall.extents, normal));
                bay.rotation = Quaternion.LookRotation(normal);
                float span = Span(wall);
                int count = Mathf.Max(1, Mathf.FloorToInt(span / 2.35f));
                Box(bay, "Stone base", new Vector3(span, .48f, .12f), new Vector3(0, .26f, .025f), trim);
                Box(bay, "String course", new Vector3(span, .13f, .15f), new Vector3(0, 3f, .03f), trim);
                for (int i = 0; i < count; i++)
                for (float y = 1.79f; y + 1f < wall.size.y; y += 2.85f)
                {
                    float x = span * ((i + .5f) / count - .5f);
                    Box(bay, "Window recess", new Vector3(1.32f, 1.82f, .09f), new Vector3(x, y, .015f), doorMat);
                    Box(bay, "Pane", new Vector3(1.15f, 1.65f, .03f), new Vector3(x, y, .069f), glass);
                    Box(bay, "Mullion", new Vector3(.055f, 1.67f, .06f), new Vector3(x, y, .091f), iron);
                    Box(bay, "Transom", new Vector3(1.18f, .06f, .05f), new Vector3(x, y + .28f, .097f), iron);
                    Box(bay, "Sill", new Vector3(1.52f, .11f, .25f), new Vector3(x, y - .94f, .07f), trim);
                }
            }
            FarRidge(root);

            TuneStreetSurface();
            TuneAtmosphere();

            // 运行期阴影预算：存进场景的灯由 TuneAtmosphere 里的 CapShadowMaps 整理，
            // 但玩家进场后才被激活的灯（壳体、预制体）它看不到，所以再挂一个运行期组件兜底。
            var budget = new GameObject("AlphaShadowBudget");
            budget.transform.SetParent(root, false);
            budget.AddComponent<Group9.MVD.AlphaShadowBudget>();

            Debug.Log("[AlphaTownEdge] 已生成街屋、入口街灯、管架、路标及排水设施。");
        }

        static void RowHouse(Transform parent, string name, Vector3 at, float width, float depth, float height,
            float yaw, Material wall, Material trim, Material glass, Material roof, Material glow, Material door)
        {
            var house = new GameObject(name).transform;
            house.SetParent(parent, false);
            house.position = at;
            house.rotation = Quaternion.Euler(0f, yaw, 0f);

            // 厚墙止于窗洞侧边，窗扇向后缩入墙体。实体碰撞沿街墙收口，店屋保留外观用途。
            Box(house, "FacadeBacking", new Vector3(width, height, depth - .32f),
                new Vector3(0f, height * .5f, -.16f), wall, collision: true);
            Box(house, "Plinth", new Vector3(width + .14f, .55f, depth + .14f), new Vector3(0f, .275f, 0f), trim);
            Box(house, "Cornice", new Vector3(width + .34f, .24f, depth + .34f), new Vector3(0f, height - .12f, 0f), trim);

            int columns = Mathf.Max(2, Mathf.RoundToInt(width / 2.55f));
            int floors = height > 10.5f ? 3 : 2;
            float bay = width / columns;
            float facade = depth * .5f;
            float storey = (height - 3.1f) / floors;
            float openingWidth = Mathf.Min(1.38f, bay * .63f);
            Box(house, "FloorCourse", new Vector3(width + .13f, .19f, .24f),
                new Vector3(0f, 3.08f, facade - .08f), trim);
            for (int floor = 0; floor < floors; floor++)
            {
                float bottom = 3.16f + floor * storey;
                float sill = bottom + .51f;
                float head = bottom + storey - .51f;
                FacadeStrip(-width * .5f, width * .5f, bottom, sill, "SillCourse");
                FacadeStrip(-width * .5f, width * .5f, head, bottom + storey, "LintelCourse");
                float left = -width * .5f;
                for (int column = 0; column < columns; column++)
                {
                    float x = -width * .5f + bay * (column + .5f);
                    FacadeStrip(left, x - openingWidth * .5f, sill, head, "WindowPier");
                    Window(x, sill, head, openingWidth, (column + floor * 2 + name[6]) % 5 == 0);
                    left = x + openingWidth * .5f;
                }
                FacadeStrip(left, width * .5f, sill, head, "WindowPier");
            }

            float doorX = width * .27f;
            const float doorHalf = .57f;
            FacadeStrip(-width * .5f, doorX - doorHalf, .55f, .92f, "ShopSillCourse");
            FacadeStrip(-width * .5f, doorX - doorHalf, 2.38f, 3.16f, "ShopFascia");
            FacadeStrip(doorX + doorHalf, width * .5f, .55f, 3.16f, "ShopReturn");
            FacadeStrip(doorX - doorHalf, doorX + doorHalf, 2.32f, 3.16f, "DoorLintel");
            float shopLeft = -width * .5f;
            float shopRight = doorX - doorHalf;
            float shopBay = (shopRight - shopLeft) / (columns - 1);
            for (int i = 0; i < columns - 1; i++)
            {
                float x = shopLeft + (i + .5f) * shopBay;
                Window(x, .92f, 2.38f, shopBay - .27f, name == "Edge_S3" && i == 0);
                FacadeStrip(x - shopBay * .5f, x - (shopBay - .27f) * .5f, .92f, 2.38f, "StorefrontPier");
                FacadeStrip(x + (shopBay - .27f) * .5f, x + shopBay * .5f, .92f, 2.38f, "StorefrontPier");
            }
            Box(house, "DoorLeaf", new Vector3(1.10f, 2.31f, .07f), new Vector3(doorX, 1.16f, facade - .22f), door);
            Box(house, "DoorLintelStone", new Vector3(1.37f, .15f, .22f), new Vector3(doorX, 2.4f, facade - .03f), trim);
            Box(house, "DoorStep", new Vector3(1.35f, .12f, .42f), new Vector3(doorX, .06f, facade + .15f), trim);

            // 双坡屋面：两片斜板 + 山墙 + 烟囱。
            float rise = depth * .30f;
            float slope = Mathf.Sqrt((depth * .5f) * (depth * .5f) + rise * rise);
            float angle = Mathf.Atan2(rise, depth * .5f) * Mathf.Rad2Deg;
            Box(house, "RoofSouth", new Vector3(width + .55f, .16f, slope + .16f),
                new Vector3(0f, height + rise * .5f - .02f, -depth * .25f), roof, Quaternion.Euler(-angle, 0f, 0f));
            Box(house, "RoofNorth", new Vector3(width + .55f, .16f, slope + .16f),
                new Vector3(0f, height + rise * .5f - .02f, depth * .25f), roof, Quaternion.Euler(angle, 0f, 0f));
            foreach (float side in new[] { -1f, 1f })
            {
                var gable = Box(house, "BrickGable", new Vector3(.18f, 1f, 1f),
                    new Vector3(side * (width * .5f - .09f), height, 0f), wall);
                gable.GetComponent<MeshFilter>().sharedMesh = IndustrialStreet.GableMesh(depth, rise);
            }
            Box(house, "Ridge", new Vector3(width + .6f, .12f, .22f), new Vector3(0f, height + rise, 0f), trim);
            Box(house, "Chimney", new Vector3(.62f, 1.7f, .62f), new Vector3(-width * .28f, height + rise * .72f, depth * .18f), wall);

            void FacadeStrip(float start, float end, float bottom, float top, string part)
            {
                Box(house, part, new Vector3(end - start, top - bottom, .33f),
                    new Vector3((start + end) * .5f, (bottom + top) * .5f, facade - .165f), wall);
            }

            void Window(float x, float sill, float head, float opening, bool lit)
            {
                float y = (sill + head) * .5f;
                float openingHeight = head - sill;
                Box(house, lit ? "WarmWindow" : "DarkWindow",
                    new Vector3(opening, openingHeight, .032f), new Vector3(x, y, facade - .278f), lit ? glow : glass);
                Box(house, "StoneSill", new Vector3(opening + .17f, .09f, .38f),
                    new Vector3(x, sill - .025f, facade - .09f), trim);
                Box(house, "StoneLintel", new Vector3(opening + .17f, .12f, .22f),
                    new Vector3(x, head + .04f, facade - .095f), trim);
                foreach (float side in new[] { -1f, 1f })
                    Box(house, "WindowJamb", new Vector3(.061f, openingHeight, .085f),
                        new Vector3(x + side * (opening * .5f - .029f), y, facade - .233f), door);
                Box(house, "WindowMullion", new Vector3(.054f, openingHeight, .085f),
                    new Vector3(x, y, facade - .233f), door);
                Box(house, "WindowSash", new Vector3(opening, .05f, .085f),
                    new Vector3(x, y + openingHeight * .14f, facade - .233f), door);
            }

            // 墙皮沿用 P1FacadeCraft 的世界尺度 UV：原来每块墙条各自把 0–1 UV 铺满整块，
            // 同一面立面上的砖缝被拉成 1m 宽 × 3cm 高（窗下 ShopFascia 带最明显），比例还逐块不同。
            // 现在把所有 wall 材质件并成一张 1.8m 周期的墙皮，并逐栋错开相位，避免整排砖纹一模一样。
            var wallParts = new List<MeshFilter>();
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>())
            {
                var wallRenderer = filter.GetComponent<MeshRenderer>();
                if (wallRenderer == null || wallRenderer.sharedMaterial != wall) continue;
                wallParts.Add(filter);
            }
            P1FacadeCraft.BakeWalls(house, "WallSkin", wallParts, wall, 1.8f, "TownEdge_" + name, FacadeUvShift(name));
            foreach (var part in wallParts) part.GetComponent<MeshRenderer>().enabled = false;
        }

        /// <summary>逐栋的确定性 UV 相位（0–1 个纹理周期），把整排街屋的砖纹错开，不靠运行时随机。</summary>
        static Vector2 FacadeUvShift(string id)
        {
            int h = 17;
            foreach (char c in id) h = (h * 31 + c) & 0x7fffffff;
            return new Vector2((h % 89) / 89f, ((h / 89) % 61) / 61f);
        }

        internal static void DetailFrontages(Transform root)
        {
            var metal = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "P1_Coord_StreetAgedIron.mat");
            if (!metal) throw new InvalidOperationException("街屋缺少铸铁材质");
            foreach (Transform house in root)
            {
                if (!house.name.StartsWith("Edge_", StringComparison.Ordinal) || !house.Find("ShopFascia")) continue;
                if (house.Find("Shop joinery")) continue;
                var details = new GameObject("Shop joinery").transform;
                details.SetParent(house, false);
                var door = house.Find("DoorLeaf");
                var wood = door.GetComponent<Renderer>().sharedMaterial;
                var fascia = house.Find("ShopFascia");
                float front = door.localPosition.z + .22f;
                float height = house.Find("Cornice").localPosition.y;
                float width = fascia.localScale.x;
                float x = fascia.localPosition.x;
                float jamb = door.localPosition.x;
                var stone = house.Find("Cornice").GetComponent<Renderer>().sharedMaterial;
                if (house.name == "Edge_Market1" || house.name == "Edge_Market3" || house.name == "Edge_WestLane1")
                {
                    float panel = width / 11f;
                    for (int i = -5; i <= 5; i++)
                    {
                        var fabric = i % 2 == 0 ? wood : stone;
                        float bay = x + panel * i;
                        Box(details, "Shop canopy", new Vector3(panel, .035f, 1.05f),
                            new Vector3(bay, 2.41f, front + .55f), fabric, Quaternion.Euler(16f, 0f, 0f));
                        Box(details, "Canopy hem", new Vector3(panel, .115f, .025f),
                            new Vector3(bay, 2.21f, front + 1.055f), fabric);
                    }
                }
                Box(details, "Shop architrave", new Vector3(width, .48f, .072f), new Vector3(x, 2.74f, front + .026f), wood);
                Box(details, "Weather cap", new Vector3(width + .08f, .07f, .19f), new Vector3(x, 3.01f, front + .073f), metal);
                Box(details, "Shop apron", new Vector3(width, .13f, .14f), new Vector3(x, .70f, front + .06f), stone);
                foreach (int sign in new[] { -1, 1 })
                {
                    Box(details, "Door casing", new Vector3(.105f, 2.28f, .22f), new Vector3(jamb + sign * .511f, 1.16f, front - .085f), wood);
                    Box(details, "Raised panel", new Vector3(.76f, .82f, .045f), new Vector3(jamb, 1.2f + sign * .50f, front - .167f), wood);
                    Box(details, "Fascia bead", new Vector3(width - .08f, .032f, .043f), new Vector3(x, 2.74f + sign * .19f, front + .078f), metal);
                }
                Box(details, "Latch plate", new Vector3(.066f, .224f, .035f), new Vector3(jamb + .408f, 1.11f, front - .17f), metal);
                Box(details, "Lever", new Vector3(.143f, .032f, .09f), new Vector3(jamb + .37f, 1.15f, front - .12f), metal);
                float edge = x - width * .5f + .105f;
                void Pipe(string id, float radius, float y, float length)
                {
                    var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pipe.name = id;
                    pipe.transform.SetParent(details, false);
                    pipe.transform.localPosition = new Vector3(edge, y, front + .17f);
                    pipe.transform.localScale = new Vector3(radius * 2, length * .5f, radius * 2);
                    pipe.GetComponent<Renderer>().sharedMaterial = metal;
                    UnityEngine.Object.DestroyImmediate(pipe.GetComponent<Collider>());
                }
                Pipe("Rainwater pipe", .047f, (height + .12f) * .5f, height - .12f);
                for (float y = .27f; y < height; y += 2.64f)
                {
                    Pipe("Cast socket", .059f, y, .106f);
                    Box(details, "Pipe strap", new Vector3(.086f, .046f, .16f), new Vector3(edge, y, front + .068f), metal);
                }
            }
        }

        static void Rail(Transform parent, Vector3 from, Vector3 to)
        {
            var iron = Load(MatRoot + "P1_Coord_StreetAgedIron.mat", "#3A3F42", .5f);
            var mid = (from + to) * .5f;
            float length = Vector3.Distance(from, to);
            var rail = new GameObject("LaneRail").transform;
            rail.SetParent(parent, false);
            rail.position = mid;
            rail.rotation = Quaternion.LookRotation((to - from).normalized);
            Box(rail, "Top", new Vector3(.06f, .06f, length), new Vector3(0f, 1.02f, 0f), iron);
            Box(rail, "Mid", new Vector3(.045f, .045f, length), new Vector3(0f, .58f, 0f), iron);
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 1.4f));
            for (int i = 0; i <= posts; i++)
                Box(rail, "Post", new Vector3(.07f, 1.02f, .07f),
                    new Vector3(0f, .51f, -length * .5f + length * i / posts), iron);
        }

        /// <summary>路面：把镜面感压下去（法线贴图铺得太密 + 光滑度过高，夜里像一层水），
        /// 但不换成纯色——保留石面纹理，只把远处的高光收掉。</summary>
        static void TuneStreetSurface()
        {
            var verge = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "P1_Finish_LayoutBStreetVerge.mat");
            if (verge != null)
            {
                // 街面在灯光掠射角下会被菲涅尔推成「一层水膜」：smoothness 只要过 .15、法线再放大一点，
                // 灯一照就整片镜面反光。写死低光泽 + 弱法线，走过去看到的是干石板，不是积水。
                verge.SetFloat("_Smoothness", .06f);
                verge.SetFloat("_BumpScale", .18f);
                verge.SetTextureScale("_BaseMap", new Vector2(7f, 9f));
                verge.SetTextureScale("_BumpMap", new Vector2(7f, 9f));
                ColorUtility.TryParseHtmlString("#73766E", out var tint);
                verge.SetColor("_BaseColor", tint);
                EditorUtility.SetDirty(verge);
            }
            foreach (string name in new[] { "P1_Street_Tarmac", "P1_Street_SouthSetts", "P1_Street_DressedStone" })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + name + ".mat");
                if (material == null) continue;
                material.SetFloat("_Smoothness", .08f);
                material.SetFloat("_BumpScale", .2f);
                ColorUtility.TryParseHtmlString("#6C6F68", out var streetTint);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", streetTint);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>大气：从「黑天 + 全黑边界」拉回阴天暮色。数值写固定目标值，不在现值上乘。</summary>
        static void TuneAtmosphere()
        {
            const string skyPath = "Assets/MVD/Art/PostFX/BV_AlphaOvercast.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Art/PostFX/BV_NightOvercast.mat");
                if (source == null) throw new System.IO.FileNotFoundException("缺少低云天空材质。", skyPath);
                sky = new Material(source) { name = "BV_AlphaOvercast" };
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetFloat("_SkyExposure", 3.45f);
            sky.SetFloat("_SkyDesaturation", .26f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .0083f;
            RenderSettings.fogColor = new Color(.23f, .265f, .29f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.49f, .525f, .55f);
            RenderSettings.ambientEquatorColor = new Color(.38f, .415f, .44f);
            RenderSettings.ambientGroundColor = new Color(.21f, .22f, .23f);
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Spot && light.name == "Warm lamp")
                {
                    // 灯罩亮、地面没光池：把真实灯源的投射距离和强度调到位，而不是靠全局提亮。
                    light.intensity = 7.5f;
                    light.range = 11f;
                    light.shadowStrength = .5f;
                    EditorUtility.SetDirty(light);
                    continue;
                }
                if (light.name != "MoonLight" || light.type != LightType.Directional) continue;
                light.intensity = 1.03f;
                light.color = new Color(.88f, .915f, .98f);
                EditorUtility.SetDirty(light);
            }
            FillFromOppositeSide();
            var cam = Camera.main;
            if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor)
            {
                cam.backgroundColor = RenderSettings.fogColor;
                EditorUtility.SetDirty(cam);
            }
            CapShadowMaps();
        }

        // 月光从一个方位来，背光的那排立面在夜里会塌成一整块黑（实机录像里最刺眼的一处）。
        // 加一盏反方向、无阴影的低强度补光，使背光面在阴天里仍能看到砖缝与窗框。
        static void FillFromOppositeSide()
        {
            var old = GameObject.Find("P1_FillLight");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var go = new GameObject("P1_FillLight");
            go.transform.SetParent(GameObject.Find(RootName) != null ? GameObject.Find(RootName).transform : null, false);
            var fill = go.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(.76f, .80f, .92f);
            fill.intensity = .44f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(38f, 148f, 0f);
        }

        /// <summary>下城空场敷料：只用手上的木/铁/石三种材质堆长椅、酒桶、木箱。
        /// 位置全部贴着酒馆壳体西墙与街沿，不占动线；Root 每次销毁重建，幂等。</summary>
        static void DressLowerTown(Transform root, Material wood, Material iron, Material stone)
        {
            var yard = new GameObject("Edge_Dressing").transform;
            yard.SetParent(root, false);

            Bench(yard, new Vector3(4.7f, .06f, -6.9f), 90f, wood, iron);    // 街沿，面朝大街
            Bench(yard, new Vector3(16.2f, .06f, -6.9f), -90f, wood, iron);
            Bench(yard, new Vector3(-4.2f, .06f, -6.9f), 90f, wood, iron);

            Crate(yard, new Vector3(3.0f, 0f, -14.3f), wood);
            Crate(yard, new Vector3(3.55f, 0f, -14.75f), wood);
            Crate(yard, new Vector3(3.3f, .62f, -14.5f), wood);

            Box(yard, "Sill", new Vector3(1.6f, .18f, .42f), new Vector3(12.4f, .09f, -8.9f), stone, null, true);
        }

        /// <summary>远景山脊：复用 V03 的 `HighlandTerrain`（x±260、z 29…294）。北侧原来只有天空，
        /// 放到教堂台地之后（z≥85）只吃轮廓与雾，不参与碰撞、不投影。
        /// 做法来自 #70 `codex/layoutb-alpha` 的 Skyline，只取网格与摆法，不带它那套旧布局。</summary>
        static void FarRidge(Transform root)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/MVD/EnvironmentV03/Meshes/HighlandTerrain.asset");
            if (mesh == null)
            {
                Debug.LogWarning("[TownEdge] 缺少远景网格 HighlandTerrain，跳过山脊。");
                return;
            }
            var ridge = new GameObject("Far ridge");
            ridge.transform.SetParent(root, false);
            // 网格自身 z 29…294、高 -2…24。放到 z=41 让近边落在 70（教堂台地止于 62），
            // 顶到 20 m——从街上抬头能看到轮廓，又不至于从台地后面冒出来。
            ridge.transform.position = new Vector3(4f, -4f, 41f);
            ridge.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ridge.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = BVBuilder.PbrMat("#4C5A66", .05f);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static void Bench(Transform parent, Vector3 at, float yaw, Material wood, Material iron)
        {
            var bench = new GameObject("Bench").transform;
            bench.SetParent(parent, false);
            bench.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i < 3; i++)
                Box(bench, "SeatSlat", new Vector3(1.9f, .07f, .13f), new Vector3(0f, .47f, -.16f + i * .15f), wood, null, true);
            for (int i = 0; i < 2; i++)
                Box(bench, "BackSlat", new Vector3(1.9f, .09f, .06f), new Vector3(0f, .72f + i * .17f, .26f), wood, null, true);
            foreach (float x in new[] { -.72f, .72f })
                Box(bench, "Leg", new Vector3(.08f, .47f, .5f), new Vector3(x, .235f, 0f), iron, null, true);
        }

        static void Crate(Transform parent, Vector3 at, Material wood)
        {
            var crate = new GameObject("Crate").transform;
            crate.SetParent(parent, false);
            crate.position = at;
            Box(crate, "Body", new Vector3(.62f, .6f, .62f), new Vector3(0f, .3f, 0f), wood, null, true);
            Box(crate, "Lid", new Vector3(.66f, .05f, .66f), new Vector3(0f, .62f, 0f), wood);
        }

        // URP 的附加光实时阴影共用一张 2048² 图集，超过就溢出并报
        // 「Reduced additional punctual light shadows resolution…」，测试框架把 Error 级日志判为失败。
        // 两个关键点：①点数灯一盏占 6 张图（立方体六面），不是 1 张；②URP 17 的附加光阴影分辨率
        // 由 UniversalAdditionalLightData 的档位字段决定，Light.shadowResolution 对附加光已不生效，
        // 只能写序列化字段。所以这里按「室内优先、强度×范围次之」排预算，超出的关实时阴影，
        // 留下的统一降到 256 一档（2048² 图集正好 64 格）。
        const int ShadowMapBudget = 56;

        static void CapShadowMaps()
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var shadowed = Array.FindAll(lights, l => l.type != LightType.Directional && l.shadows != LightShadows.None);
            Array.Sort(shadowed, (a, b) =>
            {
                bool indoorA = a.transform.position.y < .2f, indoorB = b.transform.position.y < .2f;
                if (indoorA != indoorB) return indoorA ? -1 : 1;   // 地下酒馆/室内的灯先占额度，街上装饰灯让步
                return (b.intensity * b.range).CompareTo(a.intensity * a.range);
            });
            int used = 0, kept = 0;
            foreach (var light in shadowed)
            {
                int cost = light.type == LightType.Point ? 6 : 1;
                var data = light.GetComponent<UniversalAdditionalLightData>();
                if (used + cost <= ShadowMapBudget && data != null)
                {
                    used += cost;
                    kept++;
                    LowShadowTier(data);
                }
                else light.shadows = LightShadows.None;
                EditorUtility.SetDirty(light);
            }
            Debug.Log($"[AlphaTownEdge] 附加光阴影 {shadowed.Length} 盏：保留 {kept} 盏占 {used}/{ShadowMapBudget} 张图，"
                + $"降 256 档；其余 {shadowed.Length - kept} 盏关实时阴影（2048² 共享图集）。");
        }

        static void LowShadowTier(UniversalAdditionalLightData data)
        {
            var so = new SerializedObject(data);
            var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (tier == null) return;
            tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Load(string path, string fallbackHex, float smoothness)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            return material != null ? material : BVBuilder.PbrMat(fallbackHex, smoothness);
        }

        static GameObject Box(Transform parent, string name, Vector3 size, Vector3 local, Material material, Quaternion? rotation = null, bool collision = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
