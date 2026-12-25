using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #76B 安东尼住宅：6.2×4.2×2.75 的两间屋（小客厅 + 卧室），入口在局部原点附近，
    /// 门可开合，家具按真实尺寸摆放，积木盒/日记/巨钟草图有实际可达的位置。
    /// 屋里只有内容件与家具，不带玩家与管理者——正式地图由 #64 摆放，玩家装置由那一侧决定。
    /// 幂等重建：每次从空场景重建并重导 Prefab。
    /// </summary>
    public static class P1AnthonyHouse
    {
        public const string ScenePath = "Assets/MVD/Scenes/AnthonyHouse.unity";
        const string PrefabDir = "Assets/MVD/Prefabs/AlphaHouses";
        public const string PrefabPath = PrefabDir + "/AnthonyHouse.prefab";

        // 房间轮廓（局部坐标，入口门槛为原点）
        const float WestX = -3.0f, EastX = 3.2f, SouthZ = 0f, NorthZ = 4.2f, Height = 2.75f;
        const float DoorX0 = -2.4f, DoorX1 = -1.4f, DoorTop = 2.1f;
        const float PartitionX = 0.6f, PartitionZ0 = 0f, DoorwayZ0 = 2.3f, DoorwayZ1 = 3.4f;

        public static readonly Vector3 Spawn = new Vector3(-1.9f, .06f, .6f);
        public const float SpawnYaw = 0f;

        [MenuItem("Tools/Group 9/P1/Anthony House (Build Scene + Prefab)")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildHouse();
                Rig();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("住宅场景保存失败：" + ScenePath);
                AssetDatabase.SaveAssets();
                AddToBuildSettings();
                Debug.Log("[AnthonyHouse] 完成：" + ScenePath);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>只建房子本身（不含玩家），返回根物体并导出 Prefab。测试也走这里。</summary>
        public static GameObject BuildHouse()
        {
            var root = new GameObject("Alpha_AnthonyHouse");
            root.transform.position = Vector3.zero;

            var plaster = PbrTexMat("#CFC9BC", .22f, "grey_plaster/grey_plaster_diff_1k.jpg", "grey_plaster/grey_plaster_nor_gl_1k.jpg", new Vector2(3f, 2f));
            var plasterWarm = PbrTexMat("#C4B7A3", .20f, "grey_plaster/grey_plaster_diff_1k.jpg", "grey_plaster/grey_plaster_nor_gl_1k.jpg", new Vector2(3f, 2f));
            var wood = PbrTexMat("#7A5C44", .34f, "weathered_plank_siding/weathered_plank_siding_diff_1k.jpg", "weathered_plank_siding/weathered_plank_siding_nor_gl_1k.jpg", new Vector2(1.5f, 1.5f));
            var woodDark = PbrTexMat("#4F3B2D", .32f, "weathered_plank_siding/weathered_plank_siding_diff_1k.jpg", "weathered_plank_siding/weathered_plank_siding_nor_gl_1k.jpg", new Vector2(1.5f, 1.5f));
            var floor = PbrTexMat("#6E5641", .28f, "wood_planks_grey/wood_planks_grey_diff_1k.jpg", "wood_planks_grey/wood_planks_grey_nor_gl_1k.jpg", new Vector2(4f, 3f));
            var fabric = PbrTexMat("#6F5B4A", .26f, "fabric_leather_02/fabric_leather_02_diff_1k.jpg", "fabric_leather_02/fabric_leather_02_nor_gl_1k.jpg", new Vector2(2f, 2f));
            var linen = BVBuilder.PbrMat("#D6CFC0", .10f);        // 床单
            var stripe = BVBuilder.PbrMat("#8B6A52", .12f);       // 条纹床品
            var rug = BVBuilder.PbrMat("#5B4336", .08f);
            var paper = BVBuilder.PbrMat("#CFC4AE", .12f);
            var metal = OwnMat("Proc_Anthony_Metal", "#6E6A62", .55f, .8f);

            Shell(root.transform, floor, plaster, plasterWarm);
            Porch(root.transform, floor, plaster);

            // —— 小客厅 ——
            Rug(root.transform, new Vector3(-1.5f, .012f, 2.35f), new Vector2(2.4f, 1.8f), rug);
            Sofa(root.transform, new Vector3(-1.5f, 0f, 3.62f), fabric, woodDark);
            LowTable(root.transform, new Vector3(-1.5f, 0f, 2.65f), wood);
            Shelf(root.transform, new Vector3(-2.84f, .9f, 1.35f), wood, paper);
            ClockSketch(root.transform, new Vector3(-2.35f, 1.62f, 4.17f), paper, woodDark);

            // —— 卧室 ——
            Bed(root.transform, new Vector3(2.55f, 0f, 1.6f), woodDark, linen, stripe);
            SideTable(root.transform, new Vector3(1.55f, 0f, .7f), wood);
            Wardrobe(root.transform, new Vector3(3.0f, 0f, 3.35f), woodDark);
            Desk(root.transform, new Vector3(1.9f, 0f, 3.86f), wood, paper);

            // —— 内容件（#92：积木用 puzzles-content 的 BoxProjectionPuzzle，日记用 ItemDocumentData）——
            var box = HouseProps.ProjectionBox(root.transform, new Vector3(1.95f, .79f, 3.86f));
            var diary = HouseProps.Diary(root.transform, new Vector3(-2.35f, .80f, 2.65f), 24f);
            diary.SetActive(false);   // 盒解开后才出现，不给「先读日记」留捷径

            // —— 门 ——
            var door = Door(root.transform, new Vector3(DoorX0, 0f, -.02f), wood, metal);

            // —— 锚点（给 #64 与后续玩法用）——
            Anchor(root.transform, "Entry", new Vector3(-1.9f, .02f, .25f));
            Anchor(root.transform, "LivingRoom", new Vector3(-1.5f, .02f, 2.3f));
            Anchor(root.transform, "Bedroom", new Vector3(2.0f, .02f, 2.0f));
            Anchor(root.transform, "Doorway", new Vector3(PartitionX, .02f, (DoorwayZ0 + DoorwayZ1) * .5f));
            Anchor(root.transform, "Desk", new Vector3(1.9f, .02f, 3.6f));
            Anchor(root.transform, "ClockSketch", new Vector3(-2.35f, .02f, 3.85f));
            var projection = Anchor(root.transform, "ProjectionBox", box.transform.position);
            projection.transform.position = box.transform.position + Vector3.up * .18f;

            // 玩家开门后能直接进的落脚点，供测试与装配参考
            Anchor(root.transform, "Diary", diary.transform.position);

            RenderSettings.ambientLight = new Color(.24f, .25f, .27f);
            RenderSettings.fog = false;

            ExportPrefab(root);
            return root;
        }

        // ————————————————————————————— 壳体 —————————————————————————————

        static void Shell(Transform parent, Material floor, Material plaster, Material plasterWarm)
        {
            const float t = .16f;
            float w = EastX - WestX, d = NorthZ - SouthZ;
            float cx = (WestX + EastX) * .5f, cz = (SouthZ + NorthZ) * .5f;

            BVBuilder.Box("Floor", new Vector3(w, .1f, d), new Vector3(cx, -.05f, cz), floor, parent);
            BVBuilder.Box("Ceiling", new Vector3(w, .1f, d), new Vector3(cx, Height + .05f, cz), plaster, parent, 0f, false);

            // 南墙：入口门洞
            SegmentX(parent, "Wall_S_West", WestX, DoorX0, SouthZ - t * .5f, t, plaster);
            SegmentX(parent, "Wall_S_East", DoorX1, EastX, SouthZ - t * .5f, t, plaster);
            BoxAbove(parent, "Wall_S_Header", DoorX0, DoorX1, DoorTop, SouthZ - t * .5f, t, plaster);

            // 北墙：两扇窄高窗
            WallWithWindows(parent, "Wall_N", NorthZ + t * .5f, WestX, EastX, -1.6f, 1.9f, .7f, 1.0f, 2.2f, t, plaster);

            // 东墙：整面
            SegmentZ(parent, "Wall_E", EastX + t * .5f, SouthZ, NorthZ, t, plaster, true);

            // 西墙：一扇窗
            WallWithWindowZ(parent, "Wall_W", WestX - t * .5f, SouthZ, NorthZ, 2.4f, .7f, 1.0f, 2.1f, t, plaster);

            // 隔墙：中间门洞通向卧室
            SegmentZ(parent, "Wall_P_South", PartitionX, PartitionZ0, DoorwayZ0, .12f, plasterWarm, false, true);
            SegmentZ(parent, "Wall_P_North", PartitionX, DoorwayZ1, NorthZ, .12f, plasterWarm, false, true);
            BVBuilder.Box("Wall_P_Header", new Vector3(.12f, Height - 2.05f, DoorwayZ1 - DoorwayZ0),
                new Vector3(PartitionX, (2.05f + Height) * .5f, (DoorwayZ0 + DoorwayZ1) * .5f), plasterWarm, parent);

            // 踢脚线（一条薄边，让墙脚不 floating）
            BVBuilder.Box("Skirting_S", new Vector3(w - .1f, .09f, .03f), new Vector3(cx, .045f, SouthZ + .02f), plaster, parent, 0f, false);
            BVBuilder.Box("Skirting_N", new Vector3(w - .1f, .09f, .03f), new Vector3(cx, .045f, NorthZ - .02f), plaster, parent, 0f, false);

            BVBuilder.PointLight("Lamp_Living", new Vector3(-1.5f, 2.52f, 2.5f), "#D9A441", 6.5f, 1.55f, realtime: true, parent: parent);
            BVBuilder.PointLight("Lamp_Bedroom", new Vector3(2.2f, 2.52f, 2.4f), "#C98E4A", 5.2f, 1.15f, realtime: true, parent: parent);
            BVBuilder.PointLight("Window_Daylight", new Vector3(1.9f, 1.95f, 3.9f), "#BFD4E6", 4.2f, 1.0f, realtime: true, parent: parent);
        }

        /// <summary>门外的一小段门厅：门一开不要直接对着空世界的黑。</summary>
        static void Porch(Transform p, Material floor, Material plaster)
        {
            const float x0 = -2.62f, x1 = -1.18f, zBack = -1.35f;
            float cx = (x0 + x1) * .5f, cz = zBack * .5f, w = x1 - x0;
            const float h = 2.45f;
            BVBuilder.Box("Porch_Floor", new Vector3(w, .1f, -zBack), new Vector3(cx, -.05f, cz), floor, p);
            BVBuilder.Box("Porch_Ceiling", new Vector3(w, .1f, -zBack), new Vector3(cx, h + .05f, cz), plaster, p, 0f, false);
            BVBuilder.Box("Porch_WallW", new Vector3(.12f, h, -zBack), new Vector3(x0, h * .5f, cz), plaster, p);
            BVBuilder.Box("Porch_WallE", new Vector3(.12f, h, -zBack), new Vector3(x1, h * .5f, cz), plaster, p);
            BVBuilder.Box("Porch_WallBack", new Vector3(w, h, .12f), new Vector3(cx, h * .5f, zBack), plaster, p);
            BVBuilder.PointLight("Porch_Lamp", new Vector3(cx, 2.2f, cz), "#C9A26A", 3.2f, .8f, realtime: true, parent: p);
        }

        static void SegmentX(Transform p, string name, float x0, float x1, float z, float t, Material m)
        {
            BVBuilder.Box(name, new Vector3(x1 - x0, Height, t), new Vector3((x0 + x1) * .5f, Height * .5f, z), m, p);
        }

        static void SegmentZ(Transform p, string name, float x, float z0, float z1, float t, Material m,
            bool flip = false, bool partition = false)
        {
            var size = partition ? new Vector3(t, Height, z1 - z0) : new Vector3(t, Height, z1 - z0);
            BVBuilder.Box(name, size, new Vector3(x, Height * .5f, (z0 + z1) * .5f), m, p);
        }

        static void BoxAbove(Transform p, string name, float x0, float x1, float bottom, float z, float t, Material m)
        {
            float h = Height - bottom;
            BVBuilder.Box(name, new Vector3(x1 - x0, h, t), new Vector3((x0 + x1) * .5f, bottom + h * .5f, z), m, p);
        }

        /// <summary>带窗的北墙：按窗洞把墙切成左/中/右三段，再补窗台下墙与窗上过梁。</summary>
        static void WallWithWindows(Transform p, string name, float z, float x0, float x1,
            float winA, float winB, float winW, float sill, float top, float t, Material m)
        {
            float a0 = winA - winW * .5f, a1 = winA + winW * .5f;
            float b0 = winB - winW * .5f, b1 = winB + winW * .5f;
            SegmentX(p, name + "_1", x0, a0, z, t, m);
            SegmentX(p, name + "_2", a1, b0, z, t, m);
            SegmentX(p, name + "_3", b1, x1, z, t, m);
            foreach (var (label, cx, half) in new[] { ("A", winA, winW * .5f), ("B", winB, winW * .5f) })
            {
                BVBuilder.Box(name + "_Sill_" + label, new Vector3(half * 2f, sill, t),
                    new Vector3(cx, sill * .5f, z), m, p);
                BVBuilder.Box(name + "_Header_" + label, new Vector3(half * 2f, Height - top, t),
                    new Vector3(cx, (top + Height) * .5f, z), m, p);
                Window(p, name + "_Pane_" + label, new Vector3(cx, (sill + top) * .5f, z), winW, top - sill, t);
            }
        }

        static void WallWithWindowZ(Transform p, string name, float x, float z0, float z1,
            float winZ, float winW, float sill, float top, float t, Material m)
        {
            float a0 = winZ - winW * .5f, a1 = winZ + winW * .5f;
            SegmentZ(p, name + "_1", x, z0, a0, t, m);
            SegmentZ(p, name + "_2", x, a1, z1, t, m);
            BVBuilder.Box(name + "_Sill", new Vector3(t, sill, winW), new Vector3(x, sill * .5f, winZ), m, p);
            BVBuilder.Box(name + "_Header", new Vector3(t, Height - top, winW), new Vector3(x, (top + Height) * .5f, winZ), m, p);
            Window(p, name + "_Pane", new Vector3(x, (sill + top) * .5f, winZ), winW, top - sill, t, rotate: true);
        }

        /// <summary>窗：玻璃面 + 四边框 + 一道中挺。玻璃不参与碰撞，也不吃光照——用它冒充室外的亮。</summary>
        static void Window(Transform p, string name, Vector3 at, float width, float height, float t, bool rotate = false)
        {
            var glass = GlassMat();
            // 厚度按 x 给的（东西向墙用），不能再绕 Y 转——转了厚度会跑到 z 上，窗面就侧对了。
            float yaw = 0f;
            var paneSize = rotate ? new Vector3(.02f, height, width) : new Vector3(width, height, .02f);
            BVBuilder.Box(name, paneSize, at, glass, p, yaw, false);

            var frame = BVBuilder.PbrMat("#3E3128", .30f);
            float bar = .05f;
            float halfW = width * .5f, halfH = height * .5f;
            if (!rotate)
            {
                BVBuilder.Box(name + "_FrameL", new Vector3(bar, height + bar, .06f), at + new Vector3(-halfW, 0, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameR", new Vector3(bar, height + bar, .06f), at + new Vector3(halfW, 0, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameT", new Vector3(width, bar, .06f), at + new Vector3(0, halfH, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameB", new Vector3(width, bar, .06f), at + new Vector3(0, -halfH, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_Mullion", new Vector3(.03f, height, .04f), at, frame, p, yaw, false);
            }
            else
            {
                BVBuilder.Box(name + "_FrameL", new Vector3(.06f, height + bar, bar), at + new Vector3(0, 0, -halfW), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameR", new Vector3(.06f, height + bar, bar), at + new Vector3(0, 0, halfW), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameT", new Vector3(.06f, bar, width), at + new Vector3(0, halfH, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_FrameB", new Vector3(.06f, bar, width), at + new Vector3(0, -halfH, 0), frame, p, yaw, false);
                BVBuilder.Box(name + "_Mullion", new Vector3(.04f, height, .03f), at, frame, p, yaw, false);
            }
        }

        // ————————————————————————————— 家具 —————————————————————————————

        static void Rug(Transform p, Vector3 at, Vector2 size, Material m)
        {
            BVBuilder.Box("Rug", new Vector3(size.x, .015f, size.y), at, m, p, 0f, false);
            BVBuilder.Box("Rug_Border", new Vector3(size.x + .08f, .01f, size.y + .08f), at + new Vector3(0, -.004f, 0), BVBuilder.PbrMat("#2E2E26", .08f), p, 0f, false);
        }

        static void Sofa(Transform p, Vector3 at, Material fabric, Material legs)
        {
            BVBuilder.Box("Sofa_Seat", new Vector3(2.0f, .22f, .85f), at + new Vector3(0, .42f, 0), fabric, p);
            BVBuilder.Box("Sofa_Back", new Vector3(2.0f, .62f, .22f), at + new Vector3(0, .74f, .32f), fabric, p);
            BVBuilder.Box("Sofa_ArmL", new Vector3(.22f, .34f, .85f), at + new Vector3(-1.0f, .58f, 0), fabric, p);
            BVBuilder.Box("Sofa_ArmR", new Vector3(.22f, .34f, .85f), at + new Vector3(1.0f, .58f, 0), fabric, p);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -.9f : .9f;
                float z = i < 2 ? -.34f : .34f;
                BVBuilder.Box("Sofa_Leg_" + i, new Vector3(.08f, .3f, .08f), at + new Vector3(x, .15f, z), legs, p);
            }
            // 靠垫：两个，让座位不是一块平板
            BVBuilder.Box("Sofa_Cushion_L", new Vector3(.62f, .34f, .18f), at + new Vector3(-.48f, .70f, .2f), BVBuilder.PbrMat("#7A6A54", .12f), p);
            BVBuilder.Box("Sofa_Cushion_R", new Vector3(.62f, .34f, .18f), at + new Vector3(.48f, .70f, .2f), BVBuilder.PbrMat("#7A6A54", .12f), p);
        }

        static void LowTable(Transform p, Vector3 at, Material wood)
        {
            BVBuilder.Box("LowTable_Top", new Vector3(1.1f, .06f, .6f), at + new Vector3(0, .40f, 0), wood, p);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -.48f : .48f;
                float z = i < 2 ? -.24f : .24f;
                BVBuilder.Box("LowTable_Leg_" + i, new Vector3(.07f, .37f, .07f), at + new Vector3(x, .185f, z), wood, p);
            }
            // 桌上：一本摊开的册子（占位纸面，正文由可读物负责）
            BVBuilder.Box("LowTable_Book", new Vector3(.28f, .02f, .20f), at + new Vector3(.22f, .44f, .02f), BVBuilder.PbrMat("#CFC4AE", .12f), p, 12f, false);
        }

        static Material PbrTexMat(string hex, float smoothness, string diffRel, string normRel, Vector2 tiling)
        {
            var mat = BVBuilder.PbrMat(hex, smoothness);
            const string pbrRoot = "Assets/Art/PBR/PolyHaven/";
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(pbrRoot + diffRel);
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(pbrRoot + normRel);
            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", .75f);
                mat.EnableKeyword("_NORMALMAP");
            }
            return mat;
        }

        static void Shelf(Transform p, Vector3 at, Material wood, Material paper)
        {
            BVBuilder.Box("Shelf_Side_S", new Vector3(.30f, 1.8f, .04f), at + new Vector3(0, 0, -.60f), wood, p);
            BVBuilder.Box("Shelf_Side_N", new Vector3(.30f, 1.8f, .04f), at + new Vector3(0, 0, .60f), wood, p);
            BVBuilder.Box("Shelf_Top", new Vector3(.32f, .05f, 1.26f), at + new Vector3(0, .92f, 0), wood, p);
            BVBuilder.Box("Shelf_Back", new Vector3(.04f, 1.8f, 1.2f), at + new Vector3(-.13f, 0, 0), wood, p, 0f, false);
            var spineColors = new[] { paper, BVBuilder.PbrMat("#6B4B3A", .18f), BVBuilder.PbrMat("#3B4D5E", .18f), BVBuilder.PbrMat("#7A3E36", .18f), BVBuilder.PbrMat("#6E6342", .18f) };
            for (int i = 0; i < 4; i++)
            {
                float y = -.72f + i * .48f;
                BVBuilder.Box("Shelf_Board_" + i, new Vector3(.30f, .04f, 1.2f), at + new Vector3(0, y, 0), wood, p);
                for (int b = 0; b < 5; b++)
                {
                    if ((i + b) % 3 == 0) continue;
                    float z = -.46f + b * .22f + (i % 2) * .03f;
                    float h = .22f + ((i * 7 + b * 3) % 4) * .02f;
                    BVBuilder.Box("Shelf_Book_" + i + "_" + b, new Vector3(.16f, h, .045f),
                        at + new Vector3(.02f, y + .02f + h * .5f, z), spineColors[(i + b) % spineColors.Length], p, 0f, false);
                }
            }
        }

        /// <summary>钉在北墙左侧空段的巨钟草图：纸面朝屋里（-Z），钟面 + 两根指针 + 几行注记。</summary>
        static void ClockSketch(Transform p, Vector3 at, Material paper, Material ink)
        {
            BVBuilder.Box("ClockSketch_Paper", new Vector3(.62f, .78f, .04f), at, paper, p, 0f, false);
            BVBuilder.Box("ClockSketch_Nail", new Vector3(.03f, .03f, .03f), at + new Vector3(0, .42f, -.03f), ink, p, 0f, false);

            const float r = .17f;
            var face = at + new Vector3(0, .06f, -.03f);
            BVBuilder.Box("ClockSketch_Face", new Vector3(r * 2f, r * 2f, .012f), face, ink, p, 0f, false);
            BVBuilder.Box("ClockSketch_Dial", new Vector3(r * 1.7f, r * 1.7f, .012f), face + new Vector3(0, 0, -.007f), paper, p, 0f, false);
            BVBuilder.Box("ClockSketch_Hand_Long", new Vector3(.014f, .10f, .012f), face + new Vector3(0, .03f, -.014f), paper, p, 0f, false);
            BVBuilder.Box("ClockSketch_Hand_Short", new Vector3(.06f, .014f, .012f), face + new Vector3(.02f, 0, -.014f), paper, p, 0f, false);

            for (int i = 0; i < 4; i++)
                BVBuilder.Box("ClockSketch_Line_" + i, new Vector3(.30f - i * .04f, .012f, .01f),
                    at + new Vector3(0, -.16f - i * .05f, -.026f), ink, p, 0f, false);
        }

        static void Bed(Transform p, Vector3 at, Material frameMat, Material linen, Material stripe)
        {
            BVBuilder.Box("Bed_Frame", new Vector3(1.05f, .34f, 2.0f), at + new Vector3(0, .20f, 0), frameMat, p);
            BVBuilder.Box("Bed_Mattress", new Vector3(1.0f, .18f, 1.92f), at + new Vector3(0, .46f, 0), linen, p);
            BVBuilder.Box("Bed_Duvet", new Vector3(1.03f, .07f, 1.30f), at + new Vector3(0, .585f, .28f), BVBuilder.PbrMat("#B9AE9C", .10f), p, 0f, false);
            for (int i = 0; i < 2; i++)
                BVBuilder.Box("Bed_Stripe_" + i, new Vector3(1.04f, .012f, .07f), at + new Vector3(0, .622f, .10f + i * .28f), stripe, p, 0f, false);
            BVBuilder.Box("Bed_Pillow", new Vector3(.52f, .14f, .30f), at + new Vector3(0, .62f, -.72f), linen, p, 0f, false);
            BVBuilder.Box("Bed_Headboard", new Vector3(1.15f, .92f, .10f), at + new Vector3(0, .62f, -1.03f), frameMat, p);
            BVBuilder.Box("Bed_Throw", new Vector3(1.06f, .04f, .55f), at + new Vector3(0, .57f, .55f), BVBuilder.PbrMat("#6E4A35", .10f), p, 0f, false);
        }

        static void SideTable(Transform p, Vector3 at, Material wood)
        {
            BVBuilder.Box("SideTable_Top", new Vector3(.52f, .05f, .52f), at + new Vector3(0, .52f, 0), wood, p);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -.21f : .21f;
                float z = i < 2 ? -.21f : .21f;
                BVBuilder.Box("SideTable_Leg_" + i, new Vector3(.05f, .5f, .05f), at + new Vector3(x, .25f, z), wood, p);
            }
            // 台灯（带暖光点光源，照亮卧室床头）
            BVBuilder.Box("SideTable_LampBase", new Vector3(.12f, .04f, .12f), at + new Vector3(-.14f, .56f, .14f), BVBuilder.PbrMat("#3E3128", .30f), p, 0f, false);
            BVBuilder.Box("SideTable_LampStem", new Vector3(.03f, .30f, .03f), at + new Vector3(-.14f, .72f, .14f), BVBuilder.PbrMat("#8C6A3F", .55f), p, 0f, false);
            BVBuilder.Box("SideTable_LampShade", new Vector3(.22f, .14f, .22f), at + new Vector3(-.14f, .93f, .14f), BVBuilder.PbrMat("#E6D4A8", .15f), p, 0f, false);
            BVBuilder.PointLight("SideTable_LampLight", at + new Vector3(-.14f, .92f, .14f), "#F5C078", 4.5f, 1.4f, realtime: true, parent: p);
        }

        static void Wardrobe(Transform p, Vector3 at, Material wood)
        {
            BVBuilder.Box("Wardrobe_Body", new Vector3(.34f, 2.0f, 1.1f), at + new Vector3(0, 1.0f, 0), wood, p);
            BVBuilder.Box("Wardrobe_DoorL", new Vector3(.02f, 1.86f, .52f), at + new Vector3(-.18f, 1.02f, -.27f), BVBuilder.PbrMat("#4A3A2C", .30f), p, 0f, false);
            BVBuilder.Box("Wardrobe_DoorR", new Vector3(.02f, 1.86f, .52f), at + new Vector3(-.18f, 1.02f, .27f), BVBuilder.PbrMat("#4A3A2C", .30f), p, 0f, false);
            BVBuilder.Box("Wardrobe_Handle", new Vector3(.03f, .12f, .03f), at + new Vector3(-.20f, 1.02f, 0f), BVBuilder.PbrMat("#8C6A3F", .55f), p, 0f, false);
        }

        static void Desk(Transform p, Vector3 at, Material wood, Material paper)
        {
            BVBuilder.Box("Desk_Top", new Vector3(1.2f, .06f, .6f), at + new Vector3(0, .75f, 0), wood, p);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -.54f : .54f;
                float z = i < 2 ? -.25f : .25f;
                BVBuilder.Box("Desk_Leg_" + i, new Vector3(.06f, .72f, .06f), at + new Vector3(x, .36f, z), wood, p);
            }
            BVBuilder.Box("Desk_Drawer", new Vector3(.44f, .16f, .52f), at + new Vector3(.32f, .62f, 0), BVBuilder.PbrMat("#4A3A2C", .30f), p);
            // 桌上：图纸 + 一支笔 + 课本叠 + 书包靠在桌腿旁 + 暖色书桌台灯
            BVBuilder.Box("Desk_Paper", new Vector3(.40f, .008f, .30f), at + new Vector3(-.28f, .784f, .04f), paper, p, -8f, false);
            BVBuilder.Box("Desk_Textbook_1", new Vector3(.24f, .035f, .18f), at + new Vector3(-.42f, .798f, -.14f), BVBuilder.PbrMat("#3B4D5E", .18f), p, 6f, false);
            BVBuilder.Box("Desk_Textbook_2", new Vector3(.22f, .028f, .16f), at + new Vector3(-.41f, .830f, -.13f), BVBuilder.PbrMat("#7A3E36", .18f), p, -4f, false);
            BVBuilder.Box("Schoolbag_Body", new Vector3(.32f, .38f, .14f), at + new Vector3(-.66f, .19f, -.10f), BVBuilder.PbrMat("#5C3D28", .24f), p, 14f, false);
            BVBuilder.Box("Schoolbag_Flap", new Vector3(.33f, .16f, .15f), at + new Vector3(-.66f, .31f, -.10f), BVBuilder.PbrMat("#4A301F", .24f), p, 14f, false);
            BVBuilder.PointLight("Desk_WarmLamp", at + new Vector3(-.44f, 1.15f, .16f), "#F2BE72", 4.0f, 1.25f, realtime: true, parent: p);
            BVBuilder.Box("Desk_Pencil", new Vector3(.16f, .012f, .012f), at + new Vector3(-.10f, .79f, -.14f), BVBuilder.PbrMat("#8C6A3F", .4f), p, 20f, false);
            // 墙边地上：旧书包与课本
            BVBuilder.Box("SchoolBag", new Vector3(.30f, .34f, .18f), at + new Vector3(-.62f, .17f, .5f), BVBuilder.PbrMat("#5A4A3A", .14f), p, 8f);
            BVBuilder.Box("SchoolBook_1", new Vector3(.24f, .04f, .17f), at + new Vector3(-.58f, .02f, .78f), BVBuilder.PbrMat("#7A5A44", .18f), p, -12f, false);
            BVBuilder.Box("SchoolBook_2", new Vector3(.22f, .035f, .16f), at + new Vector3(-.56f, .055f, .78f), paper, p, -6f, false);
        }

        // ————————————————————————————— 门 —————————————————————————————

        static GameObject Door(Transform p, Vector3 hingeAt, Material wood, Material metal)
        {
            var root = new GameObject("AnthonyDoor");
            root.transform.SetParent(p, false);
            root.transform.position = hingeAt;

            var pivot = new GameObject("LeafPivot");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = Vector3.zero;

            float width = DoorX1 - DoorX0 - .06f;
            var leaf = BVBuilder.Box("Leaf", new Vector3(width, DoorTop - .04f, .05f),
                hingeAt + new Vector3(width * .5f, (DoorTop - .04f) * .5f, 0), wood, pivot.transform);
            BVBuilder.Box("Leaf_Panel", new Vector3(width - .18f, .9f, .012f),
                hingeAt + new Vector3(width * .5f, 1.35f, -.03f), BVBuilder.PbrMat("#4A3A2C", .30f), pivot.transform, 0f, false);
            BVBuilder.Box("Leaf_Handle", new Vector3(.05f, .05f, .10f),
                hingeAt + new Vector3(width - .12f, 1.02f, .06f), metal, pivot.transform, 0f, false);

            var door = root.AddComponent<HouseDoor>();
            door.Leaf = pivot.transform;
            door.OpenAngle = -94f;      // 向屋里开
            door.PromptText = "推开房门";
            return root;
        }

        // ————————————————————————————— 玩家与接线 —————————————————————————————

        static void Rig()
        {
            var managers = new GameObject("RuntimeManagers");
            var game = managers.AddComponent<PrototypeGameManager>();
            game.WorldOnly = true;
            game.FallSafePoint = Spawn;
            game.RespawnPoint = Spawn;
            game.RespawnYaw = SpawnYaw;
            managers.AddComponent<MemoryAmbience>().Game = game;
            var perspectives = managers.AddComponent<PerspectiveManager>();
            perspectives.Game = game;
            game.Perspectives = perspectives;

            var go = new GameObject("Player");
            go.transform.position = Spawn;
            go.transform.rotation = Quaternion.Euler(0, SpawnYaw, 0);
            go.layer = 2;
            go.tag = "Player";
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = .3f; cc.center = new Vector3(0, .875f, 0);
            cc.stepOffset = .25f; cc.skinWidth = .03f;
            var player = go.AddComponent<FirstPersonController>();
            player.Game = game;
            game.Player = player;

            var cam = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(go.transform, false);
            cam.transform.localPosition = new Vector3(0, 1.5f, 0);
            cam.fieldOfView = 70;
            cam.nearClipPlane = .06f;
            cam.farClipPlane = 120;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.03f, .04f, .05f);
            cam.gameObject.AddComponent<AudioListener>();
            player.View = cam;

            var interactor = go.AddComponent<PlayerInteractor>();
            interactor.Game = game;
            interactor.View = cam;

            var hud = managers.AddComponent<MVDHUD>();
            hud.Game = game;
            hud.Interactor = interactor;

            var house = GameObject.Find("Alpha_AnthonyHouse");
            var room = managers.AddComponent<AlphaContentRoom>();
            room.Game = game;
            room.Player = player;
            room.Hud = hud;
            if (house != null)
            {
                room.Sudoku = house.GetComponentInChildren<SudokuPuzzle>();
                room.Note = house.GetComponentInChildren<ReadableNote>();
            }

            RenderSettings.ambientLight = new Color(.24f, .25f, .27f);
            RenderSettings.fog = false;
        }

        // ————————————————————————————— 工具 —————————————————————————————

        static Transform Anchor(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject("Anchor_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            return go.transform;
        }

        /// <summary>独立材质（金属/玻璃这种不该跟 PbrMat 缓存混用的）。同名资产复用。</summary>
        static Material OwnMat(string name, string hex, float smoothness, float metallic = 0f)
        {
            string path = "Assets/Art/PBR/Proc/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            if (ColorUtility.TryParseHtmlString(hex, out var color)) material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material GlassMat()
        {
            string path = "Assets/Art/PBR/Proc/Proc_AnthonyGlass.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "AnthonyGlass" };
            if (ColorUtility.TryParseHtmlString("#DCE7EF", out var color)) material.color = color;
            material.SetFloat("_Smoothness", .85f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 0f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(.52f, .57f, .62f) * 1.0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void ExportPrefab(GameObject instance)
        {
            if (!AssetDatabase.IsValidFolder("Assets/MVD/Prefabs")) AssetDatabase.CreateFolder("Assets/MVD", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/MVD/Prefabs", "AlphaHouses");
            PrefabUtility.SaveAsPrefabAssetAndConnect(instance, PrefabPath, InteractionMode.AutomatedAction);
            Debug.Log("[AnthonyHouse] Prefab：" + PrefabPath);
        }

        static void AddToBuildSettings()
        {
            var current = EditorBuildSettings.scenes;
            foreach (var scene in current)
            {
                if (scene.path != ScenePath) continue;
                if (!scene.enabled) { scene.enabled = true; EditorBuildSettings.scenes = current; }
                return;
            }
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(current)
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            EditorBuildSettings.scenes = list.ToArray();
        }
    }

    /// <summary>住宅里用到的 #73/#78 内容件。都是 #92 指定的正式实现，不在这里另写一套。</summary>
    internal static class HouseProps
    {
        public const string BoxPrefab = "Assets/MVD/Art/Props/Puzzles/Box_Anthony.prefab";
        public const string DocumentPrefab = "Assets/MVD/Art/Props/Puzzles/DocumentProp.prefab";
        public const string DiaryData = "Assets/MVD/Resources/Puzzles/Doc_Diary.asset";

        /// <summary>积木盒：#73 的 BoxProjectionPuzzle（puzzles-content 的 Box_Anthony），不是数独。</summary>
        public static GameObject ProjectionBox(Transform parent, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefab);
            if (prefab == null) throw new FileNotFoundException("缺少积木盒 Prefab：" + BoxPrefab + "，先运行 Build Puzzle Content。");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            root.name = "Alpha_ProjectionBox";
            root.transform.position = at;
            root.transform.rotation = Quaternion.identity;
            var puzzle = root.GetComponent<BoxProjectionPuzzle>();
            if (puzzle == null) throw new InvalidOperationException("Box_Anthony 上没有 BoxProjectionPuzzle。");
            puzzle.PuzzleId = "box.anthony";
            puzzle.Label = "打开铜扣木盒";
            // 策划未定 item.anthony_key，不发钥匙；解开后出现的是日记（由装配层激活）。
            puzzle.RewardId = "";
            return root;
        }

        /// <summary>日记：DocumentProp + Doc_Diary（#78 的 ItemDocumentData 阅读页），默认收起，盒解开后出现。</summary>
        public static GameObject Diary(Transform parent, Vector3 at, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DocumentPrefab);
            if (prefab == null) throw new FileNotFoundException("缺少读物 Prefab：" + DocumentPrefab);
            var data = AssetDatabase.LoadAssetAtPath<ItemDocumentData>(DiaryData);
            if (data == null) throw new FileNotFoundException("缺少日记数据：" + DiaryData);

            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            root.name = "Alpha_Diary";
            root.transform.position = at;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var examine = root.GetComponent<ItemExamine>();
            if (examine == null) throw new InvalidOperationException("DocumentProp 上没有 ItemExamine。");
            examine.Data = data;
            examine.Label = data.Label;
            return root;
        }
    }
}
