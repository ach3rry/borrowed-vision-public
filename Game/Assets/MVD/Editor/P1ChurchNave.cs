using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using Group9.MVD.ProceduralFire;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #77 教堂大厅与内室的可走几何 + 机关接线。
    /// 中轴：入口（-Z）→ 中殿 → 圣坛屏（五根机关石柱）→ 圣坛 → 内室厚木门 → 内室。
    /// 机关柱沉入地面后才过得去；木门另外上锁，钥匙由 #73 的钥匙盒给出。
    /// 只建几何、碰撞、锚点与逻辑组件，不做美术精修：长椅/烛台/读经台等 #96 的正式家具到位后
    /// 逐个替换本文件里的 Pews/Chancel 家具即可。
    /// 幂等重建：每次从空场景重建并重导 Prefab。
    /// </summary>
    public static class P1ChurchNave
    {
        public const string ScenePath = "Assets/MVD/Scenes/ChurchNave.unity";
        const string PrefabDir = "Assets/MVD/Prefabs/AlphaChurch";
        public const string PrefabPath = PrefabDir + "/ChurchNave.prefab";

        // —— 轮廓（局部坐标，入口门槛为 z = NaveSouthZ）——
        const float NaveHalfW = 6.5f;      // 中殿净宽的一半
        const float NaveSouthZ = -13.5f;   // 入口墙内表面
        const float ScreenZ = 5.0f;        // 圣坛屏
        const float ChancelHalfW = 3.2f;
        const float ChancelNorthZ = 9.5f;  // 内室门所在墙
        const float InnerNorthZ = 15.0f;
        const float NaveHeight = 9.0f;
        const float ChancelHeight = 6.0f;
        const float InnerHeight = 5.0f;
        const float T = .4f;               // 墙厚

        const float OpeningHalfW = 2.5f;   // 圣坛屏开口
        const float OpeningTop = 5.6f;
        const float InnerDoorHalfW = .95f; // 内室门洞 1.9 宽
        const float InnerDoorTop = 2.9f;

        // 四烛机关（Debug BUG-007）：四根矮柱只做机关，不再挡路；挡路交给圣坛屏的铁栅。
        const float PillarGap = 1.15f;
        const float PillarHeight = 1.15f;
        const string ModelRoot = "Assets/BorrowedVision/FourFlames/Models/";

        static string ModelPrefab(string name) => ModelRoot + name + ".prefab";

        public static readonly Vector3 Spawn = new Vector3(0f, .06f, 1.2f);
        public const float SpawnYaw = 0f;

        [MenuItem("Tools/Group 9/P1/Church Nave (Build Scene + Prefab)")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BuildChurch();
                Rig();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("教堂场景保存失败：" + ScenePath);
                AssetDatabase.SaveAssets();
                // Prefab 刚重建过：重新套上扫描铁门与拱洞补片，避免只存在于手工编辑里的美术步骤丢失。
                ChurchGateArt.Apply();
                AddToBuildSettings();
                Debug.Log("[ChurchNave] 完成：" + ScenePath);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void WireStandaloneKeyBox()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            WireStandaloneKeyBox(UnityEngine.Object.FindAnyObjectByType<AlphaContentRoom>());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存教堂钥匙盒接线。");
            Debug.Log("[ChurchNave] KEY_BOX_WIRED");
        }

        static void WireStandaloneKeyBox(AlphaContentRoom room)
        {
            var church = GameObject.Find("Alpha_ChurchNave");
            if (!room || !church) throw new InvalidOperationException("教堂样板缺少装配组件或建筑根对象。");
            room.KeyBox = church.GetComponentInChildren<BoxProjectionPuzzle>(true);
            room.Keys = room.GetComponent<Keyring>();
            if (!room.KeyBox || !room.Keys || string.IsNullOrEmpty(room.KeyBox.RewardId))
                throw new InvalidOperationException("教堂样板缺少钥匙盒奖励或钥匙串。");
        }

        /// <summary>只建教堂本身（不含玩家）。测试也走这里。</summary>
        public static GameObject BuildChurch()
        {
            var root = new GameObject("Alpha_ChurchNave");
            root.transform.position = Vector3.zero;

            var stone = BVBuilder.PbrMat("#7E7A70", .16f);
            var stoneDark = BVBuilder.PbrMat("#5E5A52", .14f);
            var floorStone = BVBuilder.PbrMat("#6A665C", .10f);
            var innerStone = BVBuilder.PbrMat("#58606B", .12f);
            var wood = BVBuilder.PbrMat("#4A3524", .30f);
            var woodDark = BVBuilder.PbrMat("#33251A", .28f);
            var cloth = BVBuilder.PbrMat("#5A2E2E", .10f);
            var wax = BVBuilder.PbrMat("#E4D8B8", .08f);
            var robeBishop = BVBuilder.PbrMat("#3E3F46", .12f);
            var robeFerry = BVBuilder.PbrMat("#262830", .10f);
            var skin = BVBuilder.PbrMat("#C6B29A", .08f);
            var bronze = OwnMat("Proc_ChurchBronze", "#8A6A3A", .55f, .85f);
            var gold = OwnMat("Proc_ChurchGold", "#8E7238", .50f, .85f);
            var glass = GlassMat();

            var t = root.transform;
            Shell(t, floorStone, stone, stoneDark, glass, bronze);
            Screen(t, stone, stoneDark);
            var puzzle = Columns(t, stone, bronze);
            Pews(t, wood, woodDark);
            Chancel(t, stone, stoneDark, wood, cloth, gold, wax);
            var tableau = InnerRoom(t, innerStone, stoneDark, wood, woodDark, bronze, robeBishop, robeFerry, skin, wax);
            Anchors(t, tableau);
            Contents(t, bronze);
            ProceduralFireBake.ApplyChurchCandles(t);
            ChurchStep12Layout.Configure(t);

            RenderSettings.ambientLight = new Color(.23f, .24f, .27f);
            RenderSettings.fog = false;

            ExportPrefab(root);
            return root;
        }

        // ————————————————————————————— 壳体 —————————————————————————————

        static void Shell(Transform p, Material floor, Material wall, Material dark, Material glass, Material bronze)
        {
            // 地面：中殿 / 圣坛 / 内室分三段
            BVBuilder.Box("Floor_Nave", new Vector3(NaveHalfW * 2f, .1f, ScreenZ - NaveSouthZ),
                new Vector3(0f, -.05f, (NaveSouthZ + ScreenZ) * .5f), floor, p);
            BVBuilder.Box("Floor_Chancel", new Vector3(ChancelHalfW * 2f, .1f, ChancelNorthZ - ScreenZ),
                new Vector3(0f, -.05f, (ScreenZ + ChancelNorthZ) * .5f), floor, p);
            BVBuilder.Box("Floor_Inner", new Vector3(ChancelHalfW * 2f, .1f, InnerNorthZ - ChancelNorthZ),
                new Vector3(0f, -.05f, (ChancelNorthZ + InnerNorthZ) * .5f), floor, p);

            // 中轴石板路：从门口一直到圣坛屏，颜色略浅，给玩家一条可读的路线
            BVBuilder.Box("Floor_Aisle", new Vector3(1.9f, .012f, ScreenZ - NaveSouthZ - 1.2f),
                new Vector3(0f, .006f, (NaveSouthZ + ScreenZ) * .5f - .6f), BVBuilder.PbrMat("#847F74", .10f), p, 0f, false);

            SideWall(p, "Wall_W", -(NaveHalfW + T * .5f), wall, dark, glass, -1f);
            SideWall(p, "Wall_E", NaveHalfW + T * .5f, wall, dark, glass, 1f);

            // 圣坛两侧墙：比中殿矮，接上内室的侧墙
            foreach (float side in new[] { -1f, 1f })
                BVBuilder.Box("Chancel_Wall_" + side, new Vector3(T, ChancelHeight, ChancelNorthZ - ScreenZ),
                    new Vector3(side * (ChancelHalfW + T * .5f), ChancelHeight * .5f, (ScreenZ + ChancelNorthZ) * .5f), wall, p);

            // 南墙：入口门洞 1.8 × 3.0
            const float doorHalfW = .9f, doorTop = 3.0f;
            float sz = NaveSouthZ - T * .5f;
            BVBuilder.Box("Wall_S_W", new Vector3(NaveHalfW - doorHalfW, NaveHeight, T),
                new Vector3(-(NaveHalfW + doorHalfW) * .5f, NaveHeight * .5f, sz), wall, p);
            BVBuilder.Box("Wall_S_E", new Vector3(NaveHalfW - doorHalfW, NaveHeight, T),
                new Vector3((NaveHalfW + doorHalfW) * .5f, NaveHeight * .5f, sz), wall, p);
            BVBuilder.Box("Wall_S_Header", new Vector3(doorHalfW * 2f, NaveHeight - doorTop, T),
                new Vector3(0f, (doorTop + NaveHeight) * .5f, sz), wall, p);
            ChurchDoorFrame(p, "Entry", new Vector3(0f, 0f, NaveSouthZ - T * .5f), doorHalfW * 2f, doorTop, .3f, dark, bronze);

            // 檐下的一段门廊：开了门不要直接看见空世界的黑
            Porch(p, floor, wall, dark);

            // 屋顶：两坡
            Roof(p, "Roof_Nave", 0f, NaveHalfW + .5f, NaveHeight, NaveHeight + 2.2f,
                NaveSouthZ - .4f, ScreenZ + .3f, dark);
            Roof(p, "Roof_Chancel", 0f, ChancelHalfW + .3f, ChancelHeight, ChancelHeight + 1.5f,
                ScreenZ, InnerNorthZ, dark);
            BVBuilder.Box("Ceiling_Inner", new Vector3(ChancelHalfW * 2f + .6f, .2f, InnerNorthZ - ChancelNorthZ),
                new Vector3(0f, InnerHeight + .1f, (ChancelNorthZ + InnerNorthZ) * .5f), dark, p, 0f, false);

            // 顶棚：两坡屋顶的下方封一层平顶，仰视时不会是一块黑色的三角
            BVBuilder.Box("Ceiling_Nave", new Vector3(NaveHalfW * 2f, .12f, ScreenZ - NaveSouthZ),
                new Vector3(0f, NaveHeight - .06f, (NaveSouthZ + ScreenZ) * .5f), wall, p, 0f, false);
            BVBuilder.Box("Ceiling_Chancel", new Vector3(ChancelHalfW * 2f, .12f, ChancelNorthZ - ScreenZ),
                new Vector3(0f, ChancelHeight - .06f, (ScreenZ + ChancelNorthZ) * .5f), wall, p, 0f, false);
            foreach (var z in new[] { -9.5f, -4.5f, .5f })
                BVBuilder.Box("Beam_" + z, new Vector3(NaveHalfW * 2f, .34f, .38f),
                    new Vector3(0f, NaveHeight - .32f, z), dark, p, 0f, false);

            // 扶壁柱：给侧墙节奏，也遮住窗间墙的平板感
            foreach (var z in new[] { -11.4f, -7.4f, -3.4f, .6f, 3.6f })
                foreach (float side in new[] { -1f, 1f })
                    BVBuilder.Box("Pilaster_" + z + "_" + side, new Vector3(.36f, NaveHeight, .5f),
                        new Vector3(side * (NaveHalfW - .18f), NaveHeight * .5f, z), wall, p);

            // 光：高窗的冷光 + 门口的天光
            BVBuilder.PointLight("Light_W1", new Vector3(-5.6f, 6.2f, -8f), "#BFD2E6", 15f, 2.4f, realtime: true, parent: p);
            BVBuilder.PointLight("Light_E1", new Vector3(5.6f, 6.2f, -2f), "#BFD2E6", 15f, 2.2f, realtime: true, parent: p);
            BVBuilder.PointLight("Light_Entry", new Vector3(0f, 4.4f, -11.6f), "#C8D6E4", 11f, 1.4f, realtime: true, parent: p);
        }

        /// <summary>侧墙：按窗洞切成若干段，窗洞处只补窗台墙、窗上墙、玻璃与框。</summary>
        static void SideWall(Transform p, string name, float x, Material wall, Material dark, Material glass, float side)
        {
            var windows = new[] { -10f, -6f, -2f, 2f };
            const float winW = 1.6f, sill = 4.2f, top = 7.2f;
            float cursor = NaveSouthZ;
            for (int i = 0; i < windows.Length; i++)
            {
                float z = windows[i];
                Segment(x, cursor, z - winW * .5f, wall, p, name + "_" + i);
                BVBuilder.Box(name + "_Sill_" + i, new Vector3(T, sill, winW),
                    new Vector3(x, sill * .5f, z), wall, p);
                BVBuilder.Box(name + "_Header_" + i, new Vector3(T, NaveHeight - top, winW),
                    new Vector3(x, (top + NaveHeight) * .5f, z), wall, p);
                Window(p, name + "_Pane_" + i, new Vector3(x, (sill + top) * .5f, z), winW, top - sill, glass, dark, side);
                cursor = z + winW * .5f;
            }
            Segment(x, cursor, ScreenZ, wall, p, name + "_End");
        }

        static void Segment(float x, float z0, float z1, Material wall, Transform p, string name)
        {
            if (z1 - z0 < .02f) return;
            BVBuilder.Box(name, new Vector3(T, NaveHeight, z1 - z0),
                new Vector3(x, NaveHeight * .5f, (z0 + z1) * .5f), wall, p);
        }

        /// <summary>尖拱窗的近似：玻璃面 + 四边框 + 中挺 + 拱顶石。</summary>
        static void Window(Transform p, string name, Vector3 at, float width, float height,
            Material glass, Material frame, float side)
        {
            BVBuilder.Box(name, new Vector3(.02f, height, width), at, glass, p, 0f, false);
            float bar = .07f, halfW = width * .5f, halfH = height * .5f;
            float x = at.x - side * .03f;
            BVBuilder.Box(name + "_FrameL", new Vector3(.10f, height + bar, bar), new Vector3(x, at.y, at.z - halfW), frame, p, 0f, false);
            BVBuilder.Box(name + "_FrameR", new Vector3(.10f, height + bar, bar), new Vector3(x, at.y, at.z + halfW), frame, p, 0f, false);
            BVBuilder.Box(name + "_FrameT", new Vector3(.10f, bar, width), new Vector3(x, at.y + halfH, at.z), frame, p, 0f, false);
            BVBuilder.Box(name + "_FrameB", new Vector3(.10f, bar, width), new Vector3(x, at.y - halfH, at.z), frame, p, 0f, false);
            BVBuilder.Box(name + "_Mullion", new Vector3(.06f, height, .04f), new Vector3(x, at.y, at.z), frame, p, 0f, false);
            Block(name + "_ArchL", new Vector3(.12f, .55f, .10f), new Vector3(x, at.y + halfH + .18f, at.z - halfW * .45f),
                new Vector3(0f, 0f, side * 32f), frame, p, false);
            Block(name + "_ArchR", new Vector3(.12f, .55f, .10f), new Vector3(x, at.y + halfH + .18f, at.z + halfW * .45f),
                new Vector3(0f, 0f, -side * 32f), frame, p, false);
        }

        /// <summary>两坡屋顶：两块斜板，只做遮挡，不要碰撞。</summary>
        static void Roof(Transform p, string name, float cx, float halfSpan, float eaveY, float ridgeY,
            float z0, float z1, Material mat)
        {
            float rise = ridgeY - eaveY;
            float run = halfSpan;
            float length = Mathf.Sqrt(run * run + rise * rise);
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float cz = (z0 + z1) * .5f;
            float depth = z1 - z0;
            Block(name + "_W", new Vector3(length, .22f, depth),
                new Vector3(cx - run * .5f, eaveY + rise * .5f, cz), new Vector3(0f, 0f, angle), mat, p, false);
            Block(name + "_E", new Vector3(length, .22f, depth),
                new Vector3(cx + run * .5f, eaveY + rise * .5f, cz), new Vector3(0f, 0f, -angle), mat, p, false);
            BVBuilder.Box(name + "_Ridge", new Vector3(.28f, .16f, depth),
                new Vector3(cx, ridgeY + .04f, cz), mat, p, 0f, false);
        }

        static void Porch(Transform p, Material floor, Material wall, Material dark)
        {
            const float halfW = 2.0f, backZ = NaveSouthZ - 2.6f, h = 4.2f;
            float cz = (NaveSouthZ + backZ) * .5f;
            BVBuilder.Box("Porch_Floor", new Vector3(halfW * 2f, .12f, NaveSouthZ - backZ),
                new Vector3(0f, -.06f, cz), floor, p);
            BVBuilder.Box("Porch_WallW", new Vector3(.3f, h, NaveSouthZ - backZ),
                new Vector3(-halfW, h * .5f, cz), wall, p);
            BVBuilder.Box("Porch_WallE", new Vector3(.3f, h, NaveSouthZ - backZ),
                new Vector3(halfW, h * .5f, cz), wall, p);
            BVBuilder.Box("Porch_Lintel", new Vector3(halfW * 2f, .4f, NaveSouthZ - backZ),
                new Vector3(0f, h, cz), dark, p);
            BVBuilder.Box("Porch_Step", new Vector3(3.2f, .16f, .5f), new Vector3(0f, -.02f, backZ - .1f), dark, p);
            BVBuilder.PointLight("Porch_Lamp", new Vector3(0f, 3.4f, cz), "#C9A26A", 6f, 1.1f, realtime: true, parent: p);
        }

        // ————————————————————————————— 圣坛屏与机关柱 —————————————————————————————

        static void Screen(Transform p, Material wall, Material dark)
        {
            float pierW = NaveHalfW - OpeningHalfW;
            foreach (float side in new[] { -1f, 1f })
            {
                BVBuilder.Box("Screen_Pier_" + side, new Vector3(pierW, NaveHeight, .35f),
                    new Vector3(side * (OpeningHalfW + pierW * .5f), NaveHeight * .5f, ScreenZ), wall, p);
                BVBuilder.Box("Screen_Base_" + side, new Vector3(pierW + .2f, .55f, .55f),
                    new Vector3(side * (OpeningHalfW + pierW * .5f), .27f, ScreenZ), dark, p);
            }
            BVBuilder.Box("Screen_Header", new Vector3(OpeningHalfW * 2f, NaveHeight - OpeningTop, .35f),
                new Vector3(0f, (OpeningTop + NaveHeight) * .5f, ScreenZ), wall, p);
            BVBuilder.Box("Screen_Arch", new Vector3(OpeningHalfW * 2f + .5f, .3f, .5f),
                new Vector3(0f, OpeningTop + .15f, ScreenZ), dark, p);

            // 开口处的石门槛：柱子沉下去以后这里是一个明显的门槛，不是破洞
            BVBuilder.Box("Screen_Threshold", new Vector3(OpeningHalfW * 2f, .06f, .5f),
                new Vector3(0f, .03f, ScreenZ), BVBuilder.PbrMat("#8C877B", .10f), p, 0f, false);

        }

        static ColumnOrderPuzzle Columns(Transform p, Material stone, Material bronze)
        {
            var holder = new GameObject("ColumnPuzzle");
            holder.transform.SetParent(p, false);
            var puzzle = holder.AddComponent<ColumnOrderPuzzle>();

            // 左到右（从玩家正常进门的方向看）：1 圣杯、2 圣经、3 十字架、4 另一只圣杯。
            // Debug 包确认的正确顺序 2 → 4 → 3 → 1。
            string[] relics = { "圣杯", "圣经", "十字架", "圣杯" };
            var columns = new List<ChurchColumn>();
            for (int i = 0; i < relics.Length; i++)
            {
                int number = i + 1;
                float x = (i - 1.5f) * PillarGap;
                var go = new GameObject("Column_" + number + "_" + relics[i]);
                go.transform.SetParent(holder.transform, false);
                go.transform.position = new Vector3(x, 0f, ScreenZ);

                // 柱座和柱头只是外观：碰撞只留在柱身上，宽出来的边沿不能把两柱之间的通道挤窄。
                var pedestal = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(
                    UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefab("Pedestal_P01")), go.transform);
                if (pedestal == null) throw new InvalidOperationException("缺少 P01 柱身 Prefab。");
                pedestal.name = "Pedestal P01";
                pedestal.transform.localPosition = Vector3.zero;
                pedestal.transform.localRotation = Quaternion.identity;

                // 柱顶的圣物：P01 柱身 + CH01 圣杯 / BK02 圣经 / CR01 十字架（两只圣杯共网格、各自成实例）。
                string relicPrefab = relics[i] switch
                {
                    "圣经" => "Bible_BK02",
                    "十字架" => "Cross_CR01",
                    _ => "Chalice_CH01",
                };
                var relic = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(
                    UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefab(relicPrefab)), go.transform);
                if (relic == null) throw new InvalidOperationException("缺少圣物 Prefab：" + relicPrefab);
                relic.name = "Relic " + relics[i];
                // 柱冠上一块与柱身同材质的薄石座，圣物坐在石座上，不直接插进柱头。
                const float plinth = .045f;
                BVBuilder.Box("Relic plinth", new Vector3(.24f, plinth, .24f),
                    new Vector3(x, PillarHeight + plinth * .5f, ScreenZ), stone, go.transform, 0f, false);
                BVBuilder.Box("Relic plinth lip", new Vector3(.27f, .012f, .27f),
                    new Vector3(x, PillarHeight + .006f, ScreenZ), bronze, go.transform, 0f, false);
                relic.transform.localPosition = new Vector3(0f, PillarHeight + plinth, 0f);
                relic.transform.localRotation = Quaternion.identity;

                // 公共程序化燃烧（Procedural Fire v1.3）：BR01 火盆还没拿到，先按矩阵给的挂点
                // （柱前 (0,.65,-.30)）用铁托把真实炭床托住；取得 BR01 后只换托架，不动逻辑。
                var fire = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(
                    UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(FourFlamesFireBake.PrefabPath), go.transform);
                if (fire == null) throw new InvalidOperationException("缺少火盆 Prefab，先运行 Tools/MVD/Fire/Build Church Brazier Prefab。");
                fire.name = "Brazier fire";
                fire.transform.localPosition = new Vector3(0f, 0f, -.30f);
                fire.transform.localRotation = Quaternion.identity;
                var controller = fire.GetComponent<ProceduralFireController>();
                if (controller == null) throw new InvalidOperationException("火盆 Prefab 缺少 ProceduralFireController。");
                controller.Seed = 11 + number * 37;
                var column = go.AddComponent<ChurchColumn>();
                column.ColumnId = "col-" + number;
                column.Inscription = relics[i];
                column.Controller = controller;
                column.PromptText = "点燃" + relics[i] + "石柱";
                column.Source = null;
                column.Puzzle = puzzle;
                columns.Add(column);
            }

            puzzle.Columns = columns.ToArray();
            puzzle.Order = new[] { "col-2", "col-4", "col-3", "col-1" };
            // 统一稳定 ID（#92 第 4 条）：原 church.columns 与 pillar.church 是同一把锁
            puzzle.PuzzleId = "pillar.church";

            // 铁栅：矮柱不再挡路，解开前由它在圣坛屏开口处拦住玩家，解开后升进拱里。
            var barrierRoot = new GameObject("ChancelBarrier");
            barrierRoot.transform.SetParent(p, false);
            var grate = new GameObject("Grate").transform;
            grate.SetParent(barrierRoot.transform, false);
            grate.position = new Vector3(0f, 0f, ScreenZ);
            var iron = BVBuilder.PbrMat("#2A2B2A", .34f);
            for (int bar = -4; bar <= 4; bar++)
            {
                float x = bar * .55f;
                BVBuilder.Box("Bar_" + bar, new Vector3(.06f, 2.5f, .06f), new Vector3(x, 1.25f, ScreenZ),
                    iron, grate, 0f, false);
                BVBuilder.Box("Bar tip_" + bar, new Vector3(.08f, .10f, .08f), new Vector3(x, 2.52f, ScreenZ),
                    iron, grate, 0f, false);
            }
            foreach (float y in new[] { .34f, 1.32f, 2.30f })
                BVBuilder.Box("Rail_" + y, new Vector3(4.6f, .07f, .07f), new Vector3(0f, y, ScreenZ), iron, grate, 0f, false);
            var blocker = barrierRoot.AddComponent<BoxCollider>();
            blocker.center = new Vector3(0f, 1.28f, ScreenZ);
            blocker.size = new Vector3(4.9f, 2.56f, .16f);
            var barrier = barrierRoot.AddComponent<ChurchBarrier>();
            barrier.Grate = grate;
            barrier.Blocker = blocker;
            puzzle.Barrier = barrier;

            // 屏前一块刻着题面的石板（原文见 Debug 包 config/pillar_riddle.txt）
            var plaque = new GameObject("RiddlePlaque");
            plaque.transform.SetParent(p, false);
            plaque.transform.position = new Vector3(-3.55f, 1.72f, ScreenZ - .22f);
            BuildPlaqueArt(plaque.transform, bronze);
            var note = plaque.AddComponent<ReadableNote>();
            note.ContentId = "note.church.riddle";
            note.Title = "圣坛屏上的刻字";
            note.Body = "四柱静立，四焰未明，\n" +
                        "首焰不居两端，末焰不属圣经；\n" +
                        "十字架之焰不先于双杯，亦不在其后；\n" +
                        "先蒙光的圣杯，远离圣经；\n" +
                        "圣经与受难之印，不可接连燃起。\n" +
                        "愿明辨之人循序燃起四焰，\n" +
                        "因凡祈求的，就得着；寻找的，就寻见；\n" +
                        "叩门的，就给他开门。";

            return puzzle;
        }

        const string RiddleText = "四柱静立，四焰未明，\n首焰不居两端，\n末焰不属圣经；\n十字架之焰不先于双杯，\n亦不在其后；\n先蒙光的圣杯，远离圣经；\n圣经与受难之印，\n不可接连燃起。\n愿明辨之人循序燃起四焰。";

        /// <summary>石板铭文的外观：深色石面、凸起铜框、暖金刻字，字收在版面里不压边。可重入，先清旧件再建。</summary>
        internal static void BuildPlaqueArt(Transform plaque, Material bronze)
        {
            foreach (var part in plaque.GetComponentsInChildren<Transform>(true))
                if (part != plaque && part.parent == plaque) UnityEngine.Object.DestroyImmediate(part.gameObject);
            var face = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Props/ChurchKit/NaveSlate.mat");
            Vector3 at = plaque.position;
            BVBuilder.Box("Plaque Back", new Vector3(1.18f, 1.50f, .10f), at, bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Face", new Vector3(1.02f, 1.34f, .05f), at + new Vector3(0f, 0f, -.055f), face, plaque, 0f, false);
            BVBuilder.Box("Plaque Frame top", new Vector3(1.18f, .075f, .05f), at + new Vector3(0f, .7125f, -.075f), bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Frame bottom", new Vector3(1.18f, .075f, .05f), at + new Vector3(0f, -.7125f, -.075f), bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Frame left", new Vector3(.075f, 1.35f, .05f), at + new Vector3(-.5525f, 0f, -.075f), bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Frame right", new Vector3(.075f, 1.35f, .05f), at + new Vector3(.5525f, 0f, -.075f), bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Inner top", new Vector3(.94f, .018f, .02f), at + new Vector3(0f, .575f, -.083f), bronze, plaque, 0f, false);
            BVBuilder.Box("Plaque Inner bottom", new Vector3(.94f, .018f, .02f), at + new Vector3(0f, -.575f, -.083f), bronze, plaque, 0f, false);
            var oak = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Props/ChurchKit/NaveShadowOak.mat");
            foreach(float side in new[]{-1f,1f})
            {
                BVBuilder.Box("Rebated stile",new Vector3(.047f,1.47f,.02f),at+new Vector3(side*.5525f,0,-.104f),oak,plaque,0,false);
                BVBuilder.Box("Rebated rail",new Vector3(1.058f,.047f,.02f),at+new Vector3(0,side*.7125f,-.104f),oak,plaque,0,false);
                BVBuilder.Box("Cross finial",new Vector3(.012f,.102f,.016f),at+new Vector3(0,side*.575f,-.096f),bronze,plaque,0,false);
            }
            var carved = new GameObject("Plaque inscription");
            carved.transform.SetParent(plaque, false);
            carved.transform.localPosition = new Vector3(0f, 0f, -.086f);
            var text = carved.AddComponent<TextMesh>();
            text.font = Group9.MVD.BVUi.FigmaTitleFont();
            text.fontSize = 48;
            text.characterSize = .0136f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.lineSpacing = 1.16f;
            text.color = new Color(.84f, .73f, .50f, 1f);
            text.richText = true;
            text.text = RiddleText;
            carved.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            carved.AddComponent<Group9.MVD.SignFace>();
        }

        static Material FlameMaterial()
        {
            var material = BVBuilder.PbrMat("#FF8A33", .1f);
            material.SetColor("_EmissionColor", new Color(1f, .55f, .18f) * 2.2f);
            material.EnableKeyword("_EMISSION");
            return material;
        }

        /// <summary>门楣的燃烧材质；环半径按浮雕在模型空间的半宽量一次，改模型后重跑本针。</summary>
        static Material BurnMaterial()
        {
            string path = "Assets/MVD/ProceduralFire/Generated/OuroborosBurn.mat";
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing && Mathf.Approximately(existing.GetFloat("_CrackScale"), 9f) && existing.GetFloat("_VertexPath") > .5f) return existing;
            if (existing) UnityEditor.AssetDatabase.DeleteAsset(path);
            Directory.CreateDirectory("Assets/MVD/ProceduralFire/Generated");
            var shader = Shader.Find("MVD/Procedural Fire/Ouroboros Surface Burn");
            if (!shader) throw new InvalidOperationException("缺少衔尾蛇表面燃烧 Shader。");
            var material = new Material(shader) { name = "OuroborosBurn" };
            material.SetFloat("_RingRadius", .82f);
            material.SetFloat("_RingWidth", .28f);
            material.SetFloat("_CrackScale", 9f);
            material.SetFloat("_VertexPath", 1f);
            material.SetFloat("_Intensity", 4.6f);
            material.SetColor("_BaseColor", BVUi.Hex("#5C5244"));
            material.SetFloat("_Seed", 3.1f);
            UnityEditor.AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static ParticleSystem SparkEmitter(Transform parent)
        {
            var go = new GameObject("Ouroboros sparks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            var sparks = go.AddComponent<ParticleSystem>();
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.15f, .6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.004f, .012f);
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = .75f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var emission = sparks.emission;
            emission.rateOverTime = 0f;
            var colour = sparks.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, .9f, .55f), 0f), new GradientColorKey(new Color(1f, .25f, .04f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var sparkMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/ProceduralFire/Spark.mat");
            if (sparkMaterial) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkMaterial;
            return sparks;
        }

        static AudioClip LoadClip(string name)
        {
            foreach (string folder in new[] { TownMVDGenerator.Root + "Audio/AlphaFoley/", "Assets/MVD/Audio/Immersive/" })
            {
                string path = folder + name + ".wav";
                var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null) return clip;
            }
            Debug.LogWarning("[ChurchNave] 缺少音效：" + name);
            return null;
        }

        // ————————————————————————————— 长椅与圣坛 —————————————————————————————

        static void Pews(Transform p, Material wood, Material dark)
        {
            var holder = new GameObject("Pews").transform;
            holder.SetParent(p, false);
            for (int row = 0; row < 7; row++)
            {
                float z = -11.0f + row * 1.75f;
                foreach (float side in new[] { -1f, 1f })
                    Pew(holder, new Vector3(side * 3.4f, 0f, z), 2.7f, wood, dark);
            }
        }

        static void Pew(Transform p, Vector3 at, float length, Material wood, Material dark)
        {
            BVBuilder.Box("Pew_Seat", new Vector3(length, .07f, .42f), at + new Vector3(0f, .46f, 0f), wood, p);
            BVBuilder.Box("Pew_Back", new Vector3(length, .50f, .07f), at + new Vector3(0f, .74f, -.21f), wood, p);
            BVBuilder.Box("Pew_BackCap", new Vector3(length, .06f, .12f), at + new Vector3(0f, .99f, -.21f), dark, p, 0f, false);
            BVBuilder.Box("Pew_Kneeler", new Vector3(length, .06f, .18f), at + new Vector3(0f, .16f, .32f), dark, p);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (length * .5f - .04f);
                BVBuilder.Box("Pew_End", new Vector3(.07f, 1.0f, .56f), at + new Vector3(x, .5f, -.02f), wood, p);
                BVBuilder.Box("Pew_EndFoot", new Vector3(.10f, .10f, .62f), at + new Vector3(x, .05f, -.02f), dark, p);
            }
            BVBuilder.Box("Pew_Shelf", new Vector3(length - .2f, .04f, .16f), at + new Vector3(0f, .70f, -.32f), dark, p, 0f, false);
        }

        static void Chancel(Transform p, Material stone, Material dark, Material wood, Material cloth, Material gold, Material wax)
        {
            // 两级台阶 + 祭坛台座
            BVBuilder.Box("Dais_Step1", new Vector3(4.4f, .16f, .50f), new Vector3(0f, .08f, 6.10f), dark, p);
            BVBuilder.Box("Dais_Step2", new Vector3(3.9f, .16f, .50f), new Vector3(0f, .24f, 6.60f), dark, p);
            BVBuilder.Box("Dais", new Vector3(3.6f, .40f, 2.4f), new Vector3(0f, .40f, 8.05f), stone, p);

            // 祭坛：台身 + 台面 + 台布 + 正面饰板
            BVBuilder.Box("Altar_Body", new Vector3(2.2f, .85f, .75f), new Vector3(0f, 1.02f, 8.10f), wood, p);
            BVBuilder.Box("Altar_Top", new Vector3(2.4f, .10f, .90f), new Vector3(0f, 1.50f, 8.10f), stone, p);
            BVBuilder.Box("Altar_Cloth", new Vector3(2.3f, .02f, .98f), new Vector3(0f, 1.56f, 8.10f), cloth, p, 0f, false);
            BVBuilder.Box("Altar_Front", new Vector3(1.30f, .36f, .03f), new Vector3(0f, 1.10f, 7.72f), cloth, p, 0f, false);
            BVBuilder.Box("Altar_Front_CrossV", new Vector3(.05f, .26f, .015f), new Vector3(0f, 1.10f, 7.70f), gold, p, 0f, false);
            BVBuilder.Box("Altar_Front_CrossH", new Vector3(.19f, .05f, .015f), new Vector3(0f, 1.15f, 7.70f), gold, p, 0f, false);

            // 十字与烛台
            BVBuilder.Box("Cross_V", new Vector3(.08f, .62f, .08f), new Vector3(0f, 1.86f, 8.42f), gold, p, 0f, false);
            BVBuilder.Box("Cross_H", new Vector3(.46f, .08f, .08f), new Vector3(0f, 2.02f, 8.42f), gold, p, 0f, false);
            foreach (float side in new[] { -1f, 1f })
            {
                BVBuilder.Box("Candle_Stick_" + side, new Vector3(.10f, .42f, .10f),
                    new Vector3(side * 1.02f, 1.76f, 8.10f), gold, p, 0f, false);
                BVBuilder.Box("Candle_" + side, new Vector3(.06f, .34f, .06f),
                    new Vector3(side * 1.02f, 2.14f, 8.10f), wax, p, 0f, false);
            }
            BVBuilder.PointLight("Light_Altar", new Vector3(0f, 2.6f, 7.6f), "#E0B26A", 11f, 2.4f, realtime: true, parent: p);

            // 读经台（#96 的 Lectern 到位后替换）
            BVBuilder.Box("Lectern_Stem", new Vector3(.16f, 1.10f, .16f), new Vector3(-1.55f, .55f, 7.05f), wood, p);
            Block("Lectern_Slope", new Vector3(.62f, .06f, .48f), new Vector3(-1.55f, 1.18f, 7.05f),
                new Vector3(28f, 0f, 0f), wood, p, true);
            BVBuilder.Box("Lectern_Book", new Vector3(.44f, .03f, .32f),
                new Vector3(-1.55f, 1.24f, 7.05f), BVBuilder.PbrMat("#D8CDB4", .10f), p, 0f, false);

            BVBuilder.PointLight("Light_Chancel", new Vector3(-2.4f, 4.6f, 6.4f), "#C6CEDA", 9f, 1.1f, realtime: true, parent: p);
        }

        // ————————————————————————————— 内室 —————————————————————————————

        static InnerRoomTableau InnerRoom(Transform p, Material stone, Material dark, Material wood, Material woodDark,
            Material bronze, Material robeBishop, Material robeFerry, Material skin, Material wax)
        {
            // 侧墙（冷蓝灰石）+ 木护墙
            foreach (float side in new[] { -1f, 1f })
            {
                BVBuilder.Box("Inner_Wall_" + side, new Vector3(T, InnerHeight, InnerNorthZ - ChancelNorthZ),
                    new Vector3(side * (ChancelHalfW + T * .5f), InnerHeight * .5f, (ChancelNorthZ + InnerNorthZ) * .5f), stone, p);
                BVBuilder.Box("Inner_Wainscot_" + side, new Vector3(.06f, 1.0f, InnerNorthZ - ChancelNorthZ),
                    new Vector3(side * (ChancelHalfW - .03f), .55f, (ChancelNorthZ + InnerNorthZ) * .5f), dark, p, 0f, false);
            }

            // 内室门所在墙：中间 1.9 宽门洞
            float wz = ChancelNorthZ + T * .5f;
            float pierW = ChancelHalfW - InnerDoorHalfW;
            foreach (float side in new[] { -1f, 1f })
                BVBuilder.Box("Inner_Front_" + side, new Vector3(pierW, ChancelHeight, T),
                    new Vector3(side * (InnerDoorHalfW + pierW * .5f), ChancelHeight * .5f, wz), stone, p);
            BVBuilder.Box("Inner_Front_Header", new Vector3(InnerDoorHalfW * 2f, ChancelHeight - InnerDoorTop, T),
                new Vector3(0f, (InnerDoorTop + ChancelHeight) * .5f, wz), stone, p);

            // 北墙：神像龛
            BVBuilder.Box("Inner_North", new Vector3(ChancelHalfW * 2f + T * 2f, InnerHeight, T),
                new Vector3(0f, InnerHeight * .5f, InnerNorthZ + T * .5f), stone, p);
            BVBuilder.Box("Inner_Niche_Back", new Vector3(2.2f, 2.9f, .16f),
                new Vector3(0f, 1.55f, InnerNorthZ - .10f), stone, p, 0f, false);

            // 厚木门：铰链在左侧门框，门扇绕 Y 转 96°，静置朝向 -Z
            var pivot = new GameObject("InnerDoor_Pivot");
            pivot.transform.SetParent(p, false);
            pivot.transform.position = new Vector3(-InnerDoorHalfW, 0f, ChancelNorthZ);
            var leafAt = new Vector3(0f, 1.45f, ChancelNorthZ);
            BVBuilder.Box("InnerDoor_Leaf", new Vector3(InnerDoorHalfW * 2f, 2.85f, .14f), leafAt, woodDark, pivot.transform);
            for (int i = 0; i < 4; i++)
                BVBuilder.Box("InnerDoor_Plank_" + i, new Vector3(.045f, 2.72f, .02f),
                    leafAt + new Vector3(-.66f + i * .44f, 0f, -.08f), wood, pivot.transform, 0f, false);
            for (int i = 0; i < 6; i++)
                BVBuilder.Box("InnerDoor_Stud_" + i, new Vector3(.04f, .04f, .02f),
                    leafAt + new Vector3(-.68f + (i % 3) * .68f, .62f - (i / 3) * 1.24f, -.09f), bronze, pivot.transform, 0f, false);

            BVBuilder.Box("InnerDoor_Handle", new Vector3(.05f, .16f, .05f),
                leafAt + new Vector3(.82f, -.10f, -.12f), bronze, pivot.transform, 0f, false);

            var door = pivot.AddComponent<HouseDoor>();
            door.Leaf = pivot.transform;
            door.OpenAngle = 96f;
            door.Duration = .8f;
            door.PromptText = "推开内室的木门";
            // 与 #73 钥匙盒的奖励同一个 ID：门只查公共背包，不另存一份钥匙。
            door.KeyId = "item.church_key";

            ChurchDoorFrame(p, "InnerDoor", new Vector3(0f, 0f, ChancelNorthZ), InnerDoorHalfW * 2f, InnerDoorTop, .34f, dark, bronze);
            const string reliefPath = "Assets/Art/Props/ChurchKit/ChurchOuroboros_BurnPath.fbx";
            var reliefModel = AssetDatabase.LoadAssetAtPath<GameObject>(reliefPath);
            if (reliefModel == null) throw new FileNotFoundException("内室门楣缺少衔尾蛇浮雕。", reliefPath);
            var relief = (GameObject)PrefabUtility.InstantiatePrefab(reliefModel, p);
            relief.name = "Ouroboros lintel relief";
            relief.transform.localPosition = new Vector3(0f, 3.49f, ChancelNorthZ - .085f);
            // 表面传播燃烧（OuroborosBurnLab 计划 5.2）：石雕保持完整，裂纹沿环向依次点亮。
            var burnMaterial = BurnMaterial();
            var reliefRenderers = relief.GetComponentsInChildren<MeshRenderer>();
            foreach (var renderer in reliefRenderers) renderer.sharedMaterial = burnMaterial;
            var burn = relief.AddComponent<SurfaceBurnController>();
            burn.Targets = reliefRenderers;
            burn.Glow = BVBuilder.PointLight("Ouroboros burn glow",
                relief.transform.position + new Vector3(0f, 0f, .40f), "#FF8A3A", 2.1f, 2.6f, true, relief.transform);
            var sparks = SparkEmitter(relief.transform);
            burn.Sparks = sparks;
            var burnSound = relief.AddComponent<AudioSource>();
            burnSound.playOnAwake = false;
            burnSound.spatialBlend = 1f;
            burnSound.minDistance = .6f;
            burnSound.maxDistance = 6f;
            burnSound.rolloffMode = AudioRolloffMode.Linear;
            burnSound.clip = LoadClip("Switch");
            burn.Sound = burnSound;
            var burnTrigger = relief.AddComponent<DoorOpenBurnTrigger>();
            burnTrigger.Door = door;
            burnTrigger.Burn = burn;

            // 神像：基座 + 2.1m 石像；灯放在人眼高度外侧，别贴在石面上过曝
            float statueZ = InnerNorthZ - .62f;
            BVBuilder.Box("Statue_Base", new Vector3(1.4f, .95f, 1.15f), new Vector3(0f, .475f, statueZ), dark, p);
            BVBuilder.Box("Statue_Plinth", new Vector3(1.05f, .16f, .88f), new Vector3(0f, 1.03f, statueZ), stone, p);
            Figure(p, "Statue", new Vector3(0f, 1.11f, statueZ), 180f, dark, woodDark, woodDark, 1.15f);

            // 龛前两只落地烛台
            foreach (float side in new[] { -1f, 1f })
                FloorCandle(p, new Vector3(side * 1.35f, 0f, statueZ - .55f), bronze, wax);

            BVBuilder.PointLight("Light_Inner", new Vector3(0f, 3.1f, InnerNorthZ - 2.6f), "#D9A85F", 9f, 2.2f, realtime: true, parent: p);

            // —— 演出：主教祷告 → 起身离场；摆渡人随后升起来 ——
            var tableauGo = new GameObject("InnerRoomTableau");
            tableauGo.transform.SetParent(p, false);
            tableauGo.transform.position = new Vector3(0f, 1.5f, ChancelNorthZ + 2.6f);
            var trigger = tableauGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(ChancelHalfW * 2f - .6f, 2.6f, 4.4f);
            var tableau = tableauGo.AddComponent<InnerRoomTableau>();

            var bishop = Figure(p, "Bishop", new Vector3(-1.85f, 0f, InnerNorthZ - 1.55f), 55f, robeBishop, dark, skin, 1f);
            var exit = new GameObject("BishopExit");
            exit.transform.SetParent(p, false);
            exit.transform.position = new Vector3(1.55f, 0f, ChancelNorthZ + .85f);
            var ferry = Figure(p, "Ferryman", new Vector3(1.6f, 0f, ChancelNorthZ + 2.5f), 180f, robeFerry, dark, skin, 1.06f);
            // 桨必须挂在摆渡人身上，否则他沉在地下时桨会浮在半空
            Block("Ferryman_Oar", new Vector3(.06f, 2.3f, .06f), ferry.position + new Vector3(.42f, 1.05f, .10f),
                new Vector3(12f, 0f, 10f), wood, ferry, false);

            tableau.Bishop = bishop;
            tableau.BishopExit = exit.transform;
            tableau.Ferryman = ferry;
            tableau.FerrymanRise = new Vector3(0f, -2.2f, 0f);

            return tableau;
        }

        /// <summary>落地烛台：底座 + 杆 + 烛盘 + 蜡烛，全部落地，不悬空。</summary>
        static void FloorCandle(Transform p, Vector3 at, Material metal, Material wax)
        {
            BVBuilder.Box("Candle_Base", new Vector3(.30f, .06f, .30f), at + new Vector3(0f, .03f, 0f), metal, p);
            BVBuilder.Box("Candle_Stem", new Vector3(.07f, 1.02f, .07f), at + new Vector3(0f, .57f, 0f), metal, p);
            BVBuilder.Box("Candle_Pan", new Vector3(.22f, .05f, .22f), at + new Vector3(0f, 1.10f, 0f), metal, p);
            BVBuilder.Box("Candle_Wax", new Vector3(.07f, .38f, .07f), at + new Vector3(0f, 1.31f, 0f), wax, p, 0f, false);
        }

        static void ChurchDoorFrame(Transform p, string name, Vector3 at, float width, float top,
            float depth, Material dark, Material bronze)
        {
            float halfW = width * .5f;
            BVBuilder.Box(name + "_JambL", new Vector3(.18f, top, depth), at + new Vector3(-halfW - .09f, top * .5f, 0f), dark, p);
            BVBuilder.Box(name + "_JambR", new Vector3(.18f, top, depth), at + new Vector3(halfW + .09f, top * .5f, 0f), dark, p);
            BVBuilder.Box(name + "_Lintel", new Vector3(width + .36f, .22f, depth), at + new Vector3(0f, top + .11f, 0f), dark, p);
            BVBuilder.Box(name + "_Threshold", new Vector3(width + .2f, .08f, .22f), at + new Vector3(0f, .04f, 0f), dark, p);
            BVBuilder.Box(name + "_HingeL", new Vector3(.05f, .18f, .05f), at + new Vector3(-halfW + .02f, top - .3f, -.1f), bronze, p, 0f, false);
            BVBuilder.Box(name + "_HingeR", new Vector3(.05f, .18f, .05f), at + new Vector3(-halfW + .02f, .6f, -.1f), bronze, p, 0f, false);
        }

        static Transform Figure(Transform p, string name, Vector3 at, float yaw,
            Material robe, Material trim, Material skin, float scale)
        {
            var root = new GameObject(name);
            root.transform.SetParent(p, false);
            root.transform.position = at;

            BVBuilder.Box("Hem", new Vector3(.58f, .12f, .40f), at + new Vector3(0f, .06f, 0f), robe, root.transform);
            BVBuilder.Box("Robe_Lower", new Vector3(.52f, .86f, .34f), at + new Vector3(0f, .53f, 0f), robe, root.transform);
            BVBuilder.Box("Robe_Upper", new Vector3(.44f, .68f, .30f), at + new Vector3(0f, 1.28f, 0f), robe, root.transform);
            BVBuilder.Box("Belt", new Vector3(.46f, .07f, .32f), at + new Vector3(0f, .98f, 0f), trim, root.transform, 0f, false);
            // 肩比腰宽，剪影才像人而不是柱子
            BVBuilder.Box("Shoulders", new Vector3(.60f, .14f, .34f), at + new Vector3(0f, 1.62f, 0f), robe, root.transform);
            BVBuilder.Box("Cowl", new Vector3(.27f, .26f, .27f), at + new Vector3(0f, 1.79f, 0f), robe, root.transform);
            BVBuilder.Box("Face", new Vector3(.16f, .15f, .09f), at + new Vector3(0f, 1.77f, -.145f), skin, root.transform, 0f, false);
            // 两条垂下的手臂：没有它们，远看只是一个柱子
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "L" : "R";
                BVBuilder.Box("Arm_" + tag, new Vector3(.12f, .58f, .15f), at + new Vector3(side * .29f, 1.20f, 0f), robe, root.transform);
                BVBuilder.Box("Hand_" + tag, new Vector3(.10f, .12f, .12f), at + new Vector3(side * .29f, .85f, 0f), skin, root.transform, 0f, false);
            }

            root.transform.localScale = Vector3.one * scale;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return root.transform;
        }

        // ————————————————————————————— 锚点 —————————————————————————————

        static void Anchors(Transform p, InnerRoomTableau tableau)
        {
            Anchor(p, "Entry", new Vector3(0f, .02f, NaveSouthZ + 1.2f));
            Anchor(p, "NaveCenter", new Vector3(0f, .02f, -3.5f));
            Anchor(p, "Screen", new Vector3(0f, .02f, ScreenZ - 1.4f));
            Anchor(p, "ColumnPuzzle", new Vector3(0f, .02f, ScreenZ - 1.0f));
            Anchor(p, "Altar", new Vector3(0f, .02f, 7.5f));
            Anchor(p, "InnerDoor", new Vector3(0f, .02f, ChancelNorthZ - 1.1f));
            Anchor(p, "InnerRoom", new Vector3(0f, .02f, ChancelNorthZ + 1.2f));
            Anchor(p, "Statue", new Vector3(0f, .02f, InnerNorthZ - 1.9f));
            Anchor(p, "RiddlePlaque", new Vector3(-4.0f, .02f, ScreenZ - .8f));
            Anchor(p, "KeyBoxSlot", new Vector3(-1.55f, .02f, 7.05f));
            if (tableau != null && tableau.BishopExit != null)
                Anchor(p, "PerformanceExit", tableau.BishopExit.position);
        }

        static Transform Anchor(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject("Anchor_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            return go.transform;
        }

        // ————————————————————————————— 内容件（#73/#78）—————————————————————————————

        /// <summary>
        /// 教堂自带的三件内容：钥匙盒（#73 积木投影，奖励 item.church_key）、圣经（约伯记题面）、
        /// 结局漫画（#78 播放器）。都从既定 Prefab 实例化，不在这里另写一套谜题。
        /// </summary>
        static void Contents(Transform p, Material bronze)
        {
            var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Art/Props/Puzzles/Box_ChurchKey.prefab");
            if (boxPrefab == null) throw new FileNotFoundException("缺少 Box_ChurchKey.prefab，先运行 Build Puzzle Content。");
            var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, p);
            box.name = "Alpha_ChurchKeyBox";
            box.transform.position = new Vector3(-1.55f, .92f, 7.05f);
            box.transform.rotation = Quaternion.identity;
            var puzzle = box.GetComponent<BoxProjectionPuzzle>();
            if (puzzle == null) throw new InvalidOperationException("Box_ChurchKey 缺少 BoxProjectionPuzzle。");
            puzzle.PuzzleId = "box.church_key";
            puzzle.Label = "打开圣坛上的木盒";

            // 圣经由伊万赠送、只在背包里读：教堂里不再摆第二本（同一份 doc.bible 会重复发放、读档对不上）。
            ContentsComic(p);
        }

        static void ContentsComic(Transform p)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Prefabs/AlphaContent/EndingComicFrame.prefab");
            if (prefab == null) throw new FileNotFoundException("缺少 EndingComicFrame.prefab，先运行 Alpha Content Lab。");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, p);
            instance.name = "EndingComicFrame";
            instance.transform.position = new Vector3(0f, 1.75f, InnerNorthZ - .6f);
            instance.transform.rotation = Quaternion.identity;   // 正面朝 -Z，进门就看得到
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
            managers.AddComponent<Keyring>();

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

            // 刻字走 #78 的阅读面板：装配层只接一个 Note，其余槽位留空
            var church = GameObject.Find("Alpha_ChurchNave");
            var room = managers.AddComponent<AlphaContentRoom>();
            room.Game = game;
            room.Player = player;
            room.Hud = hud;
            if (church != null) room.Note = church.GetComponentInChildren<ReadableNote>();
            WireStandaloneKeyBox(room);

            RenderSettings.ambientLight = new Color(.23f, .24f, .27f);
            RenderSettings.fog = false;
        }

        static GameObject KeyProp(Transform parent, Vector3 at)
        {
            var root = new GameObject("Key_ChurchInner");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            var bronze = OwnMat("Proc_ChurchBronze", "#8A6A3A", .55f, .85f);
            BVBuilder.Box("Key_Shaft", new Vector3(.03f, .22f, .02f), at, bronze, root.transform, 0f, false);
            BVBuilder.Box("Key_Bow", new Vector3(.10f, .09f, .02f), at + new Vector3(0f, .14f, 0f), bronze, root.transform, 0f, false);
            BVBuilder.Box("Key_Bit", new Vector3(.07f, .09f, .02f), at + new Vector3(.04f, -.12f, 0f), bronze, root.transform, 0f, false);
            var hit = root.AddComponent<BoxCollider>();
            hit.size = new Vector3(.20f, .34f, .18f);
            hit.center = new Vector3(.02f, .02f, 0f);
            var item = root.AddComponent<KeyItem>();
            item.KeyId = "key.church.inner";
            item.DisplayName = "黄铜钥匙";
            return root;
        }

        // ————————————————————————————— 工具 —————————————————————————————

        static GameObject Block(string name, Vector3 size, Vector3 pos, Vector3 euler, Material mat,
            Transform parent, bool collision)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.localScale = size;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            return go;
        }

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
            string path = "Assets/Art/PBR/Proc/Proc_ChurchGlass.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ChurchGlass" };
            if (ColorUtility.TryParseHtmlString("#CFDCE8", out var color)) material.color = color;
            material.SetFloat("_Smoothness", .85f);
            material.SetFloat("_Metallic", 0f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(.48f, .56f, .64f) * 1.05f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void ExportPrefab(GameObject instance)
        {
            if (!AssetDatabase.IsValidFolder("Assets/MVD/Prefabs")) AssetDatabase.CreateFolder("Assets/MVD", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/MVD/Prefabs", "AlphaChurch");
            PrefabUtility.SaveAsPrefabAssetAndConnect(instance, PrefabPath, InteractionMode.AutomatedAction);
            Debug.Log("[ChurchNave] Prefab：" + PrefabPath);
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
            var list = new List<EditorBuildSettingsScene>(current)
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
