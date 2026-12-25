using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>《目之所及》α0.1 酒馆平面（#19/#20）。与旧图共用壳体和家具件，只换布局：
    /// 入口在南墙正中，L 形吧台整件挪到入口右前方，两侧卡座，西北深处是琴区。
    /// 坐标都是壳体局部值（与 BasementBarBuilder 同一坐标系），随 origin 平移。</summary>
    public static partial class P1TavernInterior
    {
        public const string AlphaScenePath = TownMVDGenerator.Root + "Scenes/Examples/TavernAlpha.unity";
        /// <summary>α 平面专属反射，不写 V03 / LayoutB 那两份。</summary>
        public const string AlphaCubemap = "Assets/Art/Props/RoomKit/Tavern/Reflection/Alpha_Tavern.cubemap";
        public const string AnchorIvan = "Anchor_Ivan";
        public const string AnchorNewspaper = "Anchor_Newspaper";
        public const string AnchorPiano = "Anchor_Piano";
        /// <summary>门锁面板（#72 TavernLineLock）的安放点：在东扇外侧锁板处，+Z 朝门外读面板的人，随门扇转动。</summary>
        public const string AnchorDoorLock = "Anchor_DoorLock";

        const string PianoPrefab = "Assets/Art/Props/RoomKit/UprightPiano/UprightPiano.prefab";
        const string BrickSet = "Assets/Art/PBR/PolyHaven/brick_wall_07/";
        const string DoorName = "TavernDoor";

        // —— 厅内净空 x[-23.85,-12.15] z[-15.96,-8.05]；门洞在梯井北端 x[-18.85,-17.15] ——
        /// <summary>L 形吧台整件相对旧位的平移：东端离东墙 1.2 m，留出工作人员进出口。</summary>
        const float BarShiftX = 2.6f;
        const float PianoX = -20.9f;
        /// <summary>门线：贴齐梯井两侧短墙的端头。壳体原来给的门位是 -16.10，门外皮到平地的南沿（-16.70，
        /// 再往南就高一级）不到 0.6 m，和人物胶囊的直径差不多——人贴门站着其实踩在台阶棱上，不是踩在平地上。</summary>
        const float DoorZ = -15.94f;
        const float DoorHalfWidth = .85f;
        const float DoorHeight = 2.15f;
        const float DoorOpenAngle = 95f;
        /// <summary>吊灯上抬量：顶板厚 0.15 m，线头抬这么多正好没进顶板里。</summary>
        const float PendantLift = .14f;
        /// <summary>样板场景的街面出生点：梯口正南，面朝梯口。</summary>
        public static readonly Vector3 AlphaSpawn = new Vector3(-18f, .06f, -22.6f);

        [MenuItem("Tools/Group 9/P1/Tavern Alpha Sample (a0.1)")]
        public static void RunAlpha()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                BakeAssets();
                BasementBarBuilder.Build();
                var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar").transform;
                PlaceAlpha(hall, Load<Material>(BarJoinery), Vector3.zero, AlphaCubemap);
                BuildAlphaApron(hall);
                AlphaAtmosphere();
                // 反射必须等环境光、月光、雾配好之后再烘（#20 审查）。
                BakeReflection(hall, AlphaCubemap);
                var game = AlphaRig(AlphaSpawn, 0f);
                // 门只认显式接进来的游戏管理器：提示消息和「门口有人不关门」都靠它。
                foreach (var door in hall.GetComponentsInChildren<TavernDoor>()) door.Game = game;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, AlphaScenePath))
                    throw new IOException("酒馆样板场景保存失败：" + AlphaScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log("[TavernAlpha] 完成：" + AlphaScenePath);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>给 #64 的局部装配入口：按 α 平面摆酒馆（纯布置，不烘反射）。调用方先跑
        /// BasementBarBuilder.Build 并把壳体搬到最终位，再把壳体世界位作为 origin 传入——
        /// 偏移只在这一处进，内部坐标全是壳体局部值；支持平移，不支持旋转的壳体。
        /// 锚点的壳体局部变换与碰撞盒见 Docs/Engineering/ScenePipeline.md 的「酒馆」一节；
        /// 非零偏移由 EditMode 的 TavernAlphaPlaceTests 守着。光照配好后另调 BakeReflection。</summary>
        public static void PlaceAlpha(Transform hall, Material joinery, Vector3 origin, string cubemapAssetPath)
        {
            O = origin;
            try { BuildAlpha(hall, joinery, cubemapAssetPath); }
            finally { O = Vector3.zero; }
            FixMissingParticleMaterials(hall);
        }

        /// <summary>壳体里那只「烟」用的是默认粒子材质——URP 下解析不到，实机是两块品红。
        /// 粒子本来就该是极淡的浮尘，这里给所有缺材质的粒子渲染器挂一份随工程交付的软圆点材质。</summary>
        internal static void FixMissingParticleMaterials(Transform hall)
        {
            Material fallback = null;
            foreach (var particles in hall.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                var current = particles.sharedMaterial;
                if (current != null && current.shader != null && current.shader.isSupported) continue;
                fallback ??= DustMaterial();
                particles.sharedMaterial = fallback;
            }
        }

        const string DustMaterialPath = "Assets/MVD/Art/Materials/P0_DustSmoke.mat";

        static Material DustMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            if (existing != null) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) throw new InvalidOperationException("缺少 URP 粒子着色器，无法给浮尘配材质。");
            var material = new Material(shader) { name = "P0_DustSmoke" };
            material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            material.SetColor("_BaseColor", new Color(.24f, .27f, .30f, .5f));
            material.SetFloat("_Surface", 1f);        // Transparent
            material.SetFloat("_Blend", 0f);          // Alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            Directory.CreateDirectory(Path.GetDirectoryName(DustMaterialPath) ?? "Assets/MVD/Art/Materials");
            AssetDatabase.CreateAsset(material, DustMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }

        static Transform ShellPart(Transform hall, string name)
        {
            return hall.Find(name) ?? throw new InvalidOperationException($"酒馆壳体缺 {name}——先跑 BasementBarBuilder.Build。");
        }

        static void BuildAlpha(Transform hall, Material joinery, string cubemapAssetPath)
        {
            ShellPart(hall, "Counter").gameObject.SetActive(false);
            for (int i = 0; i < 6; i++) ShellPart(hall, "Table" + i).gameObject.SetActive(false);
            ShellPart(hall, "Jukebox").gameObject.SetActive(false); // 琴区接替点唱机
            var root = hall.Find(InteriorRootName);
            if (root == null)
            {
                root = new GameObject(InteriorRootName).transform;
                root.SetParent(hall, false);
            }
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);

            AlphaSurfaces(root, joinery);
            var counter = AlphaBar(root);
            AlphaDoor(root, joinery);
            AlphaBooth(root, "Booth_W_N", -23.85f, 1, -11.5f, true);
            AlphaBooth(root, "Booth_W_S", -23.85f, 1, -14.2f, false);
            AlphaBooth(root, "Booth_E_N", -12.15f, -1, -13.0f, true);
            AlphaBooth(root, "Booth_E_S", -12.15f, -1, -15.0f, true);
            // 两侧卡座与钢琴之后才定拱：钢琴拱的跨度要按琴的真实宽度让开琴身。
            var piano = AlphaPiano(root);
            var brass = Surface("TavernBrass");
            AlphaAlcove(root, "Alcove_W", -21.6f, 1, joinery, brass);
            AlphaAlcove(root, "Alcove_E", -14.4f, -1, joinery, brass);
            AlphaArches(root, P1RoomAssets.Bounds(piano).extents.x);

            foreach (float x in new[] { -20f, -16f })
                BVBuilder.Box("CeilingBeam", new Vector3(.18f, .20f, 8.7f),
                    At(x, -.28f, -12.4f), joinery, root, collision: false);

            var anchors = new GameObject("Anchors").transform;
            anchors.SetParent(root, false);
            // 伊万在吧台出杯端。报纸在对客一侧，避开杯具与工作台账。
            AlphaAnchor(anchors, AnchorIvan, At(-13.5f, Floor + .02f, -8.95f), 180f);
            var countertop = Part(counter, "GEO-ZincCountertop").bounds;
            var paperAt = new Vector3(countertop.center.x - 1.34f, countertop.max.y, countertop.min.z + .18f);
            AlphaAnchor(anchors, AnchorNewspaper, paperAt, 8f);
            AlphaNewspaper(anchors.Find(AnchorNewspaper));

            AlphaLights(hall, root);

            // 金属与玻璃没有环境回填时只剩窄高光边；一张盒投影探针罩住整个厅。
            // 这里只建探针并绑已有反射，不烘——烘焙见 BakeReflection。
            var probeGo = new GameObject("TavernReflection");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.position = At(-18f, -1.48f, -12.35f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.boxProjection = true;
            probe.size = new Vector3(11.4f, 2.3f, 8.6f);
            probe.center = Vector3.zero;
            probe.intensity = 1f;
            var previous = AssetDatabase.LoadAssetAtPath<Cubemap>(cubemapAssetPath);
            if (previous != null)
            {
                probe.customBakedTexture = previous;
                probe.bakedTexture = previous;
            }
        }

        /// <summary>旧砖墙皮与分格木地板。地面分成 3 m 见方的格子，相邻格轮换三种略有差别的木色，
        /// 免得整块地是同一张图反复铺。</summary>
        static void AlphaSurfaces(Transform root, Material joinery)
        {
            const string timber = TownMVDGenerator.Root + "Art/Materials/P1_Night_FacadeTimber.mat";
            // 底图是灰色旧木板，本身偏暗；色调要给浅，一乘才是暗部还读得出的暖木。一张图五块板 ≈ 2 m，
            // 3 m 的格子铺三遍，板宽约 0.2 m。
            var boards = new[]
            {
                P1FiveActFinishes.Finish("TavernAlphaBoardsA", timber, "#BE966C", .14f, new Vector2(3f, 3f)),
                P1FiveActFinishes.Finish("TavernAlphaBoardsB", timber, "#AD8766", .14f, new Vector2(3f, 3f)),
                P1FiveActFinishes.Finish("TavernAlphaBoardsC", timber, "#C4A07C", .13f, new Vector2(3f, 3f)),
            };
            var xs = new[] { -23.85f, -20.85f, -17.85f, -14.85f, -12.15f };
            var zs = new[] { -16.85f, -13.92f, -10.98f, -8.05f };
            for (int i = 0; i < xs.Length - 1; i++)
                for (int j = 0; j < zs.Length - 1; j++)
                    BVBuilder.Box($"FloorTile_{i}{j}", new Vector3(xs[i + 1] - xs[i], .02f, zs[j + 1] - zs[j]),
                        At((xs[i] + xs[i + 1]) * .5f, Floor + .01f, (zs[j] + zs[j + 1]) * .5f),
                        boards[(i + j) % boards.Length], root);

            var brickWide = AlphaBrick("TavernAlphaBrickWide", new Vector2(1.95f, 1.25f));
            var brickSide = AlphaBrick("TavernAlphaBrickSide", new Vector2(1.465f, 1.25f));
            var brickSouth = AlphaBrick("TavernAlphaBrickSouth", new Vector2(2.475f, 1.25f));
            var wallX = new[] { -23.85f, -19.95f, -16.05f, -12.15f };
            for (int i = 0; i < wallX.Length - 1; i++)
                BVBuilder.Box($"Brick_N{i}", new Vector3(wallX[i + 1] - wallX[i], 2.5f, .04f),
                    At((wallX[i] + wallX[i + 1]) * .5f, Floor + 1.25f, -8.07f), brickWide, root, collision: false);
            // 东西墙皮一直铺到南墙：门两侧凹进去的那 0.9 m 侧墙也是厅内墙面，不铺会露一道灰石。
            var wallZ = new[] { -16.83f, -13.9f, -10.97f, -8.05f };
            for (int i = 0; i < wallZ.Length - 1; i++)
                foreach (int side in new[] { -1, 1 })
                    BVBuilder.Box(side < 0 ? $"Brick_W{i}" : $"Brick_E{i}", new Vector3(.04f, 2.5f, wallZ[i + 1] - wallZ[i]),
                        At(side < 0 ? -23.83f : -12.17f, Floor + 1.25f, (wallZ[i] + wallZ[i + 1]) * .5f),
                        brickSide, root, collision: false);
            // 砖皮收到梯井侧墙里 2 cm。铺到侧墙的内侧面时，端面和梯井墙面共面，墙面会闪出一条竖线。
            foreach (float x in new[] { -21.485f, -14.515f })
                BVBuilder.Box("Brick_S", new Vector3(4.73f, 2.5f, .04f), At(x, Floor + 1.25f, -16.83f),
                    brickSouth, root, collision: false);

            // 护墙板从南墙一直交圈到东西墙。南墙两段比东西墙高 2 mm：转角处两块板叠在一起，
            // 同高的话叠合面上的顶面会闪。
            AlphaWainscot(root, joinery, "Wainscot_W", new Vector2(-23.85f, -16.85f), new Vector2(-23.85f, -9.3f), Vector2.right);
            AlphaWainscot(root, joinery, "Wainscot_E", new Vector2(-12.19f, -16.85f), new Vector2(-12.19f, -11.4f), Vector2.left);
            AlphaWainscot(root, joinery, "Wainscot_S_W", new Vector2(-23.85f, -16.85f), new Vector2(-19.14f, -16.85f), Vector2.up, .002f);
            AlphaWainscot(root, joinery, "Wainscot_S_E", new Vector2(-16.86f, -16.85f), new Vector2(-12.15f, -16.85f), Vector2.up, .002f);

            // 梯井两侧短墙朝厅的两个面（贴挂衣处的侧面、朝厅的端头）原先露着灰石，包上砖皮；
            // 侧面下半截接一段护墙板，和南墙的交圈连上。侧皮北端多包 4 cm，把外角补齐。
            var brickPier = AlphaBrick("TavernAlphaBrickPier", new Vector2(.445f, 1.25f));
            var brickEnd = AlphaBrick("TavernAlphaBrickEnd", new Vector2(.12f, 1.25f));
            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "W" : "E";
                // 西短墙 x[-19.14,-18.90]，东短墙 x[-17.10,-16.86]；皮贴在朝厅的那个面上。
                BVBuilder.Box("Brick_Stair" + suffix, new Vector3(.04f, 2.5f, .89f),
                    At(side < 0 ? -19.16f : -16.84f, Floor + 1.25f, -16.365f), brickPier, root, collision: false);
                BVBuilder.Box("Brick_StairEnd" + suffix, new Vector3(.24f, 2.5f, .04f),
                    At(side < 0 ? -19.02f : -16.98f, Floor + 1.25f, -15.94f), brickEnd, root, collision: false);
            }
            AlphaWainscot(root, joinery, "Wainscot_StairW", new Vector2(-19.18f, -16.81f), new Vector2(-19.18f, -15.96f), Vector2.left);
            AlphaWainscot(root, joinery, "Wainscot_StairE", new Vector2(-16.82f, -16.81f), new Vector2(-16.82f, -15.96f), Vector2.right);

            // 西墙卡座之间的挂衣钩（黄铜）。东端让开西南卡座上方那道拱的起拱石。
            AlphaCoatRail(root, "CoatRail_W", new Vector2(-23.85f, -13.15f), new Vector2(-23.85f, -11.98f),
                Vector2.right, joinery, Surface("TavernBrass"));
        }

        /// <summary>贴墙构件的本地坐标系：原点在墙段中点的厅内地面上，+X 沿墙，+Z 是墙的外法线。
        /// a、b 是墙面上的两端（Vector2 的 y 是世界 z）；offset 是外皮离墙面的距离。</summary>
        static Transform WallFrame(Transform root, string name, Vector2 a, Vector2 b, Vector2 normal, float offset)
        {
            var frame = new GameObject(name).transform;
            frame.SetParent(root, false);
            Vector2 middle = (a + b) * .5f;
            frame.position = At(middle.x, Floor, middle.y) + new Vector3(normal.x, 0f, normal.y) * offset;
            frame.rotation = Quaternion.Euler(0f, Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg, 0f);
            return frame;
        }

        /// <summary>墙面框架里的一块料：at 是沿墙、离地（自 Floor 量）的位置，depth 是外表面离框架原点的距离，
        /// roll 绕墙法线转。</summary>
        static GameObject WallBlock(Transform frame, string name, Vector3 size, Vector2 at, float depth, Material material, float roll = 0f)
        {
            var block = BVBuilder.Box(name, size, Vector3.zero, material, frame, collision: false);
            block.transform.localPosition = new Vector3(at.x, at.y, depth - size.z * .5f);
            block.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            return block;
        }

        /// <summary>靠墙一段深木护墙板：凸面板、压顶、踢脚、竖梃。a、b 给在墙面上，normal 指向厅内。</summary>
        static void AlphaWainscot(Transform root, Material joinery, string name, Vector2 a, Vector2 b, Vector2 normal, float lift = 0f)
        {
            float length = Vector2.Distance(a, b), foot = .02f + lift;
            var frame = WallFrame(root, name, a, b, normal, .04f);
            WallBlock(frame, name + "Board", new Vector3(length, 1.18f, .055f), new Vector2(0f, foot + .59f), .055f, joinery);
            WallBlock(frame, name + "Capping", new Vector3(length + .1f, .071f, .092f), new Vector2(0f, foot + 1.181f), .092f, joinery);
            WallBlock(frame, name + "Skirting", new Vector3(length + .05f, .136f, .084f), new Vector2(0f, foot + .068f), .084f, joinery);
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / .62f));
            for (int bay = 0; bay <= bays; bay++)
                WallBlock(frame, name + "Stile", new Vector3(.045f, 1.07f, .071f),
                    new Vector2(-length * .5f + length * bay / bays, foot + .535f), .071f, joinery);
        }

        /// <summary>一根横木轨加三只黄铜挂钩。</summary>
        static void AlphaCoatRail(Transform root, string name, Vector2 a, Vector2 b, Vector2 normal, Material joinery, Material brass)
        {
            var frame = WallFrame(root, name, a, b, normal, .04f);
            WallBlock(frame, name + "Rail", new Vector3(Vector2.Distance(a, b), .12f, .06f), new Vector2(0f, -1.04f - Floor), .06f, joinery);
            for (int hook = 0; hook < 3; hook++)
            {
                float x = (hook - 1) * .39f;
                WallBlock(frame, name + "HookNeck", new Vector3(.027f, .028f, .087f), new Vector2(x, -1.045f - Floor), .1435f, brass);
                WallBlock(frame, name + "HookTip", new Vector3(.028f, .057f, .027f), new Vector2(x, -1.027f - Floor), .1515f, brass);
            }
        }

        /// <summary>门旁凹进去的墙带做成挂衣处：长凳贴南墙，凳上方是原有的壁灯，靠梯井一侧的墙上挂衣钩。
        /// 凳面朝北对着厅，北缘留在凹墙里，不占厅内的通行带。side = +1 挂衣钩在凳子东侧（西门洞），-1 西侧。</summary>
        static void AlphaAlcove(Transform root, string name, float x, int side, Material joinery, Material brass)
        {
            var bench = Model(root, "pub_wall_bench", x, Floor, -16.47f);
            bench.name = name + "Bench";
            Collision(bench, new Vector3(1.84f, .98f, .58f), At(x, Floor + .49f, -16.47f));
            AlphaCoatRail(root, name + "CoatRail", new Vector2(x + side * 1.185f, -16.85f), new Vector2(x + side * 2.355f, -16.85f),
                Vector2.up, joinery, brass);
        }

        static void AlphaNewspaper(Transform anchor)
        {
            var paper = Surface("TavernPaper");
            PrintBox("Newspaper folded sheets", new Vector3(.378f, .002f, .292f), new Vector3(.001f, .001f, -.001f), paper);
            PrintBox("Newspaper top sheet", new Vector3(.376f, .0008f, .290f), new Vector3(0f, .0024f, 0f), paper);
            // 头版直接使用阅读 UI 的 Figma 报纸裁切（去掉 ESC/键盘等界面控件），
            // 不再用 Box 横条 + TextMesh 拼一版与世界不一致的假铅字（TAV-07）。
            var front = GameObject.CreatePrimitive(PrimitiveType.Quad);
            front.name = "Newspaper front page";
            Object.DestroyImmediate(front.GetComponent<Collider>());
            front.transform.SetParent(anchor, false);
            front.transform.localPosition = new Vector3(0f, .0032f, 0f);
            front.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            front.transform.localScale = new Vector3(.375f, .289f, 1f);
            var frontRenderer = front.GetComponent<MeshRenderer>();
            frontRenderer.sharedMaterial = NewspaperFront();
            frontRenderer.shadowCastingMode = ShadowCastingMode.Off;

            void PrintBox(string name, Vector3 size, Vector3 at, Material material) =>
                BVBuilder.Box(name, size, anchor.TransformPoint(at), material, anchor, anchor.eulerAngles.y, false);
        }

        /// <summary>只把正式 Town 里的实体报纸换成与阅读界面同一张头版，不重建酒馆。</summary>
        [MenuItem("Tools/Group 9/Tavern/Re-dress Newspaper Front Page")]
        public static void RedressNewspaper()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            Transform anchor = null;
            foreach (var candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (candidate.name == AnchorNewspaper) { anchor = candidate; break; }
            if (anchor == null) throw new InvalidOperationException("Town 里找不到 " + AnchorNewspaper);
            for (int i = anchor.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(anchor.GetChild(i).gameObject);
            AlphaNewspaper(anchor);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, TitleSceneBuilder.TownScenePath))
                throw new IOException("报纸重铺后场景保存失败：" + TitleSceneBuilder.TownScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tavern] 报纸头版已换成 Figma 裁切（TAV-07）");
        }

        /// <summary>清理琴键前的装饰谱纸。</summary>
        [MenuItem("Tools/Group 9/Tavern/Re-dress Piano Music")]
        public static void RedressPiano()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var piano = GameObject.Find("Piano");
            if (!piano) throw new InvalidOperationException("Town 里找不到 Piano");
            for (int i = piano.transform.childCount - 1; i >= 0; i--)
            {
                var child = piano.transform.GetChild(i);
                if (child.name == "Piano sheet music")
                    Object.DestroyImmediate(child.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, TitleSceneBuilder.TownScenePath))
                throw new IOException("钢琴陈设保存失败：" + TitleSceneBuilder.TownScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Tavern] 琴键前方已清空");
        }

        const string NewspaperFrontTexture = "Assets/MVD/Resources/UI/Figma/Read/Newspaper_Front.png";
        const string NewspaperFrontMaterial = "Assets/MVD/Materials/Tavern/NewspaperFront.mat";

        /// <summary>世界里的头版与阅读界面共用同一张图；Unlit 保证纸面文字在酒馆暗光下仍可读。</summary>
        static Material NewspaperFront()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(NewspaperFrontMaterial);
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetFullPath("Assets/MVD/Materials/Tavern/"));
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "NewspaperFront" };
                AssetDatabase.CreateAsset(material, NewspaperFrontMaterial);
            }
            material.SetTexture("_BaseMap", Load<Texture2D>(NewspaperFrontTexture));
            material.SetColor("_BaseColor", new Color(.86f, .82f, .74f));   // 酒馆暖光下略压亮
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>四面墙上各一道浅弧砖拱：钢琴上方、吧台与钢琴之间、两侧卡座上方。大面平砖墙没有分划，
        /// 拱凸出砖皮 7 cm，靠自身的投影读出结构。北墙没有护墙板，两道拱从地面立门柱；
        /// 其中钢琴那道的跨度按琴的真实半宽 pianoHalf 让开琴身。</summary>
        static void AlphaArches(Transform root, float pianoHalf)
        {
            var pale = AlphaBrickPick("TavernAlphaVoussoirA", 506, 172, 128, 28);
            var red = AlphaBrickPick("TavernAlphaVoussoirB", 296, 214, 132, 30);
            var jamb = AlphaBrick("TavernAlphaBrickJamb", new Vector2(.12f, .51f));
            float pianoSpan = 2f * (pianoHalf + .22f);
            // 两道拱的门柱之间留 8 cm；门柱中心在起拱点外 4 cm、本身宽 24 cm。
            float hallX = PianoX + pianoSpan * .5f + .04f + .12f + .08f + .79f;
            var north = new Vector2(0f, -1f);
            AlphaArch(root, "Arch_Piano", new Vector2(PianoX, -8.05f), north, pianoSpan, .45f, true, pale, red, jamb);
            AlphaArch(root, "Arch_Hall", new Vector2(hallX, -8.05f), north, 1.5f, .42f, true, pale, red, jamb);
            AlphaArch(root, "Arch_West", new Vector2(-23.85f, -14.2f), Vector2.right, 1.9f, .48f, false, pale, red, jamb);
            AlphaArch(root, "Arch_East", new Vector2(-12.15f, -15.0f), Vector2.left, 1.9f, .48f, false, pale, red, jamb);
        }

        /// <summary>贴墙的弧拱（圆弧小于半圆），照砖拱的做法砌：一块砖顺半径立着放，长约 22 cm、宽约 10 cm，
        /// 块数取奇数，正中一块是放大三成的拱心石。砖以红的为主，每四块夹一块浅的。两端是起拱石，
        /// 有门柱时再加门柱和柱脚，把拱从地面托起来。起拱线取护墙板压顶的高度。</summary>
        static void AlphaArch(Transform root, string name, Vector2 center, Vector2 normal, float span, float rise,
            bool jambs, Material pale, Material red, Material jambBrick)
        {
            const float ring = .22f, proud = .07f, spring = 1.2365f;
            var frame = WallFrame(root, name, center - normal, center + normal, normal, .04f);
            float radius = (rise * rise + span * span * .25f) / (2f * rise);
            float axisY = spring - (radius - rise);
            float sweep = 2f * Mathf.Acos(span * .5f / radius);
            float middle = radius + ring * .5f;
            int bricks = Mathf.Clamp(Mathf.RoundToInt(middle * sweep / .1f), 5, 41);
            if (bricks % 2 == 0) bricks++;
            float step = sweep * Mathf.Rad2Deg / bricks;
            float width = 2f * middle * Mathf.Sin(step * .5f * Mathf.Deg2Rad) + .004f;
            for (int i = 0; i < bricks; i++)
            {
                float degrees = 90f - sweep * Mathf.Rad2Deg * .5f + (i + .5f) * step, radians = degrees * Mathf.Deg2Rad;
                bool keystone = i == bricks / 2;
                // 砖的长边顺着半径：石块的局部 X 转到这个弧度角上。
                WallBlock(frame, name + (keystone ? "Keystone" : "Brick"),
                    new Vector3(ring + (keystone ? .06f : 0f), width + (keystone ? .03f : 0f), proud + .02f),
                    new Vector2(Mathf.Cos(radians) * middle, axisY + Mathf.Sin(radians) * middle),
                    proud, keystone || i % 4 == 1 ? pale : red, degrees);
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * (span * .5f + .04f);
                WallBlock(frame, name + "Impost", new Vector3(.24f, .10f, proud + .02f), new Vector2(x, spring - .05f), proud, pale);
                if (!jambs) continue;
                WallBlock(frame, name + "Jamb", new Vector3(.24f, spring - .22f, proud + .02f), new Vector2(x, spring * .5f + .01f), proud, jambBrick);
                WallBlock(frame, name + "Plinth", new Vector3(.30f, .12f, proud + .06f), new Vector2(x, .06f), proud + .04f, red);
            }
        }

        /// <summary>拱券石直接用砖皮贴图里的一块整砖。(x, y) 是这块砖内沿在贴图里的左上角（像素），
        /// width × height 是内沿的尺寸。整块内沿铺满立方体的正面：局部 X 是砖的长边，局部 Y 是砖的宽边。</summary>
        static Material AlphaBrickPick(string name, int x, int y, int width, int height)
        {
            string path = Kit + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetTexture("_BaseMap", Load<Texture2D>(BrickSet + "brick_wall_07_diff_1k.jpg"));
            material.SetTexture("_BumpMap", Load<Texture2D>(BrickSet + "brick_wall_07_nor_gl_1k.jpg"));
            material.SetFloat("_BumpScale", .55f);
            material.EnableKeyword("_NORMALMAP");
            var scale = new Vector2(width / 1024f, height / 1024f);
            var offset = new Vector2(x / 1024f, 1f - (y + height) / 1024f);
            material.SetTextureScale("_BaseMap", scale);
            material.SetTextureScale("_BumpMap", scale);
            material.SetTextureOffset("_BaseMap", offset);
            material.SetTextureOffset("_BumpMap", offset);
            material.color = Html("#867466");
            material.SetFloat("_Smoothness", .22f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>旧砖墙皮：Poly Haven brick_wall_07（CC0，一张约 2 m 见方），按墙段长度定真实尺度。</summary>
        static Material AlphaBrick(string name, Vector2 tiling)
        {
            string path = Kit + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetTexture("_BaseMap", Load<Texture2D>(BrickSet + "brick_wall_07_diff_1k.jpg"));
            material.SetTexture("_BumpMap", Load<Texture2D>(BrickSet + "brick_wall_07_nor_gl_1k.jpg"));
            material.SetFloat("_BumpScale", .55f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_BumpMap", tiling);
            material.color = Html("#7A6A5E");
            material.SetFloat("_Smoothness", .22f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>L 形吧台整件不拆：配件坐标都相对旧位，所以先按旧位装配，再整件平移。</summary>
        static GameObject AlphaBar(Transform root)
        {
            var unit = new GameObject("BarUnit").transform;
            unit.SetParent(root, false);
            var counter = Model(unit, "pub_service_counter", -18f, Floor, CounterZ, 180f);
            Collision(counter, new Vector3(4.08f, 1.07f, .91f), At(-18f, Floor + .535f, CounterZ));
            var backbar = Model(unit, "pub_back_cabinet", -18f, Floor, BackbarZ, 180f);
            Collision(backbar, new Vector3(4.10f, 2.2f, .47f), At(-18f, Floor + 1.1f, BackbarZ));
            Stock(backbar);
            var wing = Model(unit, "pub_counter_return", -19.72f, Floor, -8.86f);
            Face(wing, "GEO-GuestPanel", Vector3.left);
            Collision(wing, new Vector3(.65f, 1.07f, 1.06f), At(-19.72f, Floor + .535f, -8.86f));
            var canopy = Model(unit, "pub_bar_canopy", -18f, Floor, -8.85f, 180f);
            Face(canopy, "GEO-Frieze", Vector3.back);
            HangGlasses(canopy);
            ServiceStations(counter, backbar, wing);
            BVBuilder.Box("ServiceSconce", new Vector3(.28f, .044f, .052f),
                At(-17.64f, -.523f, -9.23f), Surface("TavernServiceSteel"), canopy.transform, collision: false);
            BVBuilder.Box("ServiceSconceDiffuser", new Vector3(.22f, .006f, .028f),
                At(-17.64f, -.547f, -9.23f), Surface("TavernBulbSconce"), canopy.transform, collision: false);
            unit.position += new Vector3(BarShiftX, 0f, 0f);
            return counter;
        }

        /// <summary>厚木搭接双扇门，门线贴齐梯井短墙的端头。铰链在短墙内侧，向厅内开：西扇关着时向东展开、
        /// 开时向北转，东扇对称。锁态由 TavernDoor 持有。四处几何是特意定的：
        /// ① 门扇落在转轴南侧、北面过转轴——像真的内开门，转到任何角度都不啃门框；
        /// ② 两扇各比半门洞短 1 cm，再各伸出一块半厚的舌头在门中线搭接 2 cm，两块舌头背靠背——
        ///    合起来没有缝。留缝的话，人沿梯道中线走下来、视线正对门，交互射线会从缝里穿过去，拿不到门；
        /// ③ 门扇顶和壳体石门头顶板之间的空当，用一根门头木料封上；
        /// ④ 壳体的石门头顶板跟着门线挪，北面与短墙端头齐平。</summary>
        static void AlphaDoor(Transform root, Material joinery)
        {
            var brass = Surface("TavernBrass");
            var steel = Surface("TavernServiceSteel");
            var doorObject = new GameObject(DoorName);
            doorObject.transform.SetParent(root, false);
            doorObject.transform.position = At(-18f, Floor, DoorZ);
            var door = doorObject.AddComponent<TavernDoor>();
            door.OpenAngles = new[] { -DoorOpenAngle, DoorOpenAngle };
            var hinges = new Transform[2];
            const float lap = .02f, plane = -.03f;
            float leaf = DoorHalfWidth - .01f, bottom = Floor + .012f;
            for (int i = 0; i < hinges.Length; i++)
            {
                float dir = i == 0 ? 1f : -1f;
                float hingeX = -18f - dir * DoorHalfWidth;
                var hinge = new GameObject(i == 0 ? "HingeW" : "HingeE").transform;
                hinge.SetParent(doorObject.transform, false);
                hinge.localPosition = new Vector3(-dir * DoorHalfWidth, 0f, 0f);
                hinges[i] = hinge;
                float mid = hingeX + dir * leaf * .5f;
                BVBuilder.Box("Leaf", new Vector3(leaf, DoorHeight, .06f),
                    At(mid, bottom + DoorHeight * .5f, DoorZ + plane), joinery, hinge);
                // 西扇伸上半厚、东扇伸下半厚：从外看东扇压着西扇，从厅里看反过来。
                BVBuilder.Box(i == 0 ? "LapUpper" : "LapLower", new Vector3(lap, DoorHeight, .03f),
                    At(hingeX + dir * (leaf + lap * .5f), bottom + DoorHeight * .5f, DoorZ + plane + (i == 0 ? .015f : -.015f)),
                    joinery, hinge);
                foreach (int face in new[] { -1, 1 })
                {
                    float skin = DoorZ + plane + face * .036f;
                    BVBuilder.Box("Panel_Upper", new Vector3(leaf - .26f, .92f, .012f),
                        At(mid, bottom + 1.50f, skin), joinery, hinge, collision: false);
                    BVBuilder.Box("Panel_Lower", new Vector3(leaf - .26f, .56f, .012f),
                        At(mid, bottom + .62f, skin), joinery, hinge, collision: false);
                    BVBuilder.Box("KickPlate", new Vector3(leaf - .10f, .22f, .012f),
                        At(mid, bottom + .13f, skin), steel, hinge, collision: false);
                    BVBuilder.Box("Handle", new Vector3(.03f, .30f, .03f),
                        At(hingeX + dir * (leaf - .09f), bottom + 1.02f, DoorZ + plane + face * .045f), brass, hinge, collision: false);
                }
                if (i != 1) continue;
                foreach (int face in new[] { -1, 1 })
                    BVBuilder.Box("LockPlate", new Vector3(.14f, .18f, .020f),
                        At(hingeX + dir * (leaf - .10f), bottom + .70f, DoorZ + plane + face * .036f), brass, hinge, collision: false);
                var anchor = new GameObject(AnchorDoorLock);
                anchor.transform.SetParent(hinge, false);
                anchor.transform.localPosition = new Vector3(dir * (leaf - .10f), bottom - Floor + .70f, plane - .05f);
                anchor.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            const float head = .10f, jamb = .20f;
            foreach (float x in new[] { -18.90f, -17.10f })
                BVBuilder.Box("DoorJamb", new Vector3(.10f, DoorHeight + head, jamb),
                    At(x, Floor + (DoorHeight + head) * .5f, DoorZ - .08f), joinery, root, collision: false);
            BVBuilder.Box("DoorHead", new Vector3(DoorHalfWidth * 2f + .20f, head, jamb),
                At(-18f, Floor + .012f + DoorHeight + head * .5f, DoorZ - .08f), joinery, root, collision: false);
            var lintel = root.parent.Find("DoorHeader") ?? throw new InvalidOperationException("酒馆壳体缺 DoorHeader。");
            lintel.position = At(-18f, -.35f, DoorZ - .11f);
            door.Hinges = hinges;
        }

        /// <summary>靠墙卡座：长凳贴墙、圆桌、对面一把椅子。facing = +1 西墙（朝东），-1 东墙。
        /// 长凳模型的正面是它的本地 +Z：西墙要转 +90 才朝东；-90 是背朝桌子、面朝墙。</summary>
        static void AlphaBooth(Transform root, string name, float wallX, int facing, float z, bool dressed)
        {
            var bench = Model(root, "pub_wall_bench", wallX + facing * .38f, Floor, z, facing * 90f);
            Collision(bench, new Vector3(.58f, .98f, 1.84f), At(wallX + facing * .38f, Floor + .49f, z));
            Table(root, wallX + facing * 1.53f, z, name + "Table");
            Seat(root, wallX + facing * 2.38f, z + .08f, facing * 78f);
            if (!dressed) return;
            Model(root, Glass, wallX + facing * 1.59f, Floor + .775f, z - .18f);
            Model(root, Glass, wallX + facing * 1.62f, Floor + .775f, z - .09f);
        }

        /// <summary>独立立式钢琴（#66 已合入的 Prefab）贴北墙，琴凳一侧朝南对着厅里。</summary>
        static GameObject AlphaPiano(Transform root)
        {
            var piano = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(PianoPrefab), root);
            piano.name = "Piano";
            var bench = Array.Find(piano.GetComponentsInChildren<Transform>(true), t => t.name == "Bench");
            if (bench == null) throw new InvalidOperationException("立式钢琴 Prefab 缺琴凳。");
            float front = Mathf.Sign(piano.transform.InverseTransformPoint(bench.position).z);
            piano.transform.rotation = Quaternion.Euler(0f, front > 0f ? 180f : 0f, 0f);
            var bounds = P1RoomAssets.Bounds(piano);
            float foot = Floor + .02f;
            piano.transform.position += new Vector3(PianoX + O.x - bounds.center.x, foot + O.y - bounds.min.y, -8.07f + O.z - bounds.max.z);
            bounds = P1RoomAssets.Bounds(piano);
            // 琴位交互锚点：站在琴凳前、面朝琴键的位置。
            var anchor = new GameObject(AnchorPiano);
            anchor.transform.SetParent(piano.transform, true);
            anchor.transform.position = new Vector3(bounds.center.x, foot + O.y, bounds.min.z - .15f);
            anchor.transform.LookAt(new Vector3(bounds.center.x, foot + O.y, bounds.max.z));
            return piano;
        }

        static void AlphaAnchor(Transform parent, string name, Vector3 position, float yaw)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, true);
            anchor.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>厅内灯值是对着共用的后处理（<see cref="AlphaAtmosphere"/> 挂的 BV_GlobalVolume，ACES 分级）调的。
        /// ACES 的暗部压得很狠：同样一组灯，不挂后处理时读得出，挂上就成片发黑。所以这里的强度看着大，
        /// 其实只是把厅从分级曲线的暗趾里抬出来；实际画面见 Deliverables/Media/TavernAlpha。</summary>
        static void AlphaLights(Transform hall, Transform root)
        {
            // 吧台吊灯：142 度会把锌面照成过曝白斑，收窄放暗。
            var barLight = ShellPart(hall, "Lamp_Bar").GetComponent<Light>();
            AlphaPendant(root, barLight, -18.20f + BarShiftX, -9.73f, 1.8f, 3.4f);
            barLight.spotAngle = 112f;
            barLight.innerSpotAngle = 60f;
            barLight.shadows = LightShadows.Soft;
            barLight.shadowStrength = .54f;

            // 厅灯改作吧台工作面聚光，照亮台面、瓶架和出杯端。
            var service = ShellPart(hall, "Lamp_Ceiling").GetComponent<Light>();
            service.transform.position = At(-17.64f + BarShiftX, -.57f, -9.23f);
            service.type = LightType.Spot;
            service.color = Html("#E8D3B1");
            service.range = 3.8f;
            service.intensity = 3.6f;
            service.spotAngle = 118f;
            service.innerSpotAngle = 70f;
            service.transform.LookAt(At(-17.82f + BarShiftX, -1.68f, -8.69f));

            // 壁灯：西墙一盏顺带照亮琴区侧面，东墙一盏，南墙门两侧各一盏——
            // 进门第一眼看到的是暖光而不是黑厅。西墙那盏沿用壳体自带的 Lamp_Wall。
            var wall = ShellPart(hall, "Lamp_Wall").GetComponent<Light>();
            AlphaLantern(root, wall, null, At(-23.81f, -1.45f, -10.65f), Vector3.right, 15f, 4.75f);
            AlphaLantern(root, null, "Lamp_East", At(-12.19f, -1.45f, -12.30f), Vector3.left, 13f, 4.2f);
            foreach (float x in new[] { -21.6f, -14.4f })
                AlphaLantern(root, null, "Lamp_South", At(x, -1.45f, -16.81f), Vector3.forward, 15f, 4.5f);

            // 门外梯道里的壁灯，挂在梯井西墙上、门的南侧。没有它，从梯道看门是一块黑，
            // 人走下十五级石阶只看得见门缝一道冷光。灯体底沿离台阶面约 1.85 m，高过人的头顶——
            // 梯道净宽只有 1.8 m，挂在胸口高度的话，人贴墙走时镜头会穿进灯里。
            AlphaLantern(root, null, "Lamp_Stair", At(-18.90f, -.85f, -16.55f), Vector3.right, 12f, 5.5f);
            // 梯口那盏灯落下来的光柱里补一点浮尘（#84 WorkshopDust，只在光里看得见）。
            P1TownLayoutB.DustShaft(root, At(-18.90f, -.1f, -16.55f), Quaternion.Euler(96f, 0f, 0f), .55f);

            // 吊灯只挂在桌面上方和琴键上方，不挂在通行区：罩口离地约 1.7 m，挂在人要走的地方会挡视线。
            AlphaPendant(root, AlphaPendantLight(root, "TavernPendant_West"), -22.32f, -12.85f, 9.5f, 3.3f);
            AlphaPendant(root, AlphaPendantLight(root, "TavernPendant_East"), -13.68f, -14f, 9.5f, 3.3f);
            // 琴位吊灯挂在琴键正上方，调白放弱：金色琴键提示要在灯下仍与象牙键分得开（#20）。
            AlphaPendant(root, AlphaPendantLight(root, "TavernPendant_Piano"), PianoX, -8.95f, 3.4f, 3f, Html("#F4EBDD"));

            // 暗部反弹：五盏不投影的暖点光，当从桌面和地面弹回来的光，把座位区、吧台前和厅中段从近黑里抬出来。
            // 不是均匀提亮全厅——离灯远的角落仍然暗，天花板仍然黑。
            foreach (var bounce in new[]
                     {
                         (-20.6f, -1.3f, -13.2f, 20f, 9f), (-15.4f, -1.3f, -13.8f, 19f, 8f), (-21f, -1.3f, -10.6f, 12f, 7f),
                         (-17.6f, -1.3f, -10.4f, 12f, 7f), (-15.2f, -1.6f, -11.9f, 14f, 7f),
                     })
            {
                var bounceObject = new GameObject("TavernAmbient");
                bounceObject.transform.SetParent(root, false);
                bounceObject.transform.position = At(bounce.Item1, bounce.Item2, bounce.Item3);
                var bounceLight = bounceObject.AddComponent<Light>();
                bounceLight.type = LightType.Point;
                bounceLight.color = Html("#96755A");
                bounceLight.intensity = bounce.Item4;
                bounceLight.range = bounce.Item5;
                bounceLight.shadows = LightShadows.None;
            }

            // 入口门下冷光，让梯段与门前平台可辨。
            var doorGap = Array.Find(hall.GetComponentsInChildren<Light>(true), l => l.name == "DoorGapLight");
            if (doorGap != null)
            {
                doorGap.range = 3.2f;
                doorGap.intensity = 2.5f;
            }
        }

        static Light AlphaPendantLight(Transform root, string name)
        {
            var lampObject = new GameObject(name);
            lampObject.transform.SetParent(root, false);
            var light = lampObject.AddComponent<Light>();
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .6f;
            return light;
        }

        /// <summary>摆一盏壁灯并点亮：墙板背面嵌进墙面 5 mm（齐平不共面），灯泡落在玻璃罩正中。
        /// pub_wall_lantern 是按包围盒中心落位的，直接拿墙面坐标去摆，墙板会离墙悬空、灯泡落到罩子外。
        /// wallPoint 给在墙面上，高度取灯体底沿；normal 是墙的水平外法线。existing 给了就挪那盏灯，否则新建。</summary>
        static void AlphaLantern(Transform root, Light existing, string name, Vector3 wallPoint, Vector3 normal, float intensity, float range)
        {
            var lantern = P1RoomAssets.Place(root, "pub_wall_lantern", wallPoint, Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg);
            var glass = Array.Find(lantern.GetComponentsInChildren<Renderer>(), r => r.name == "GEO-LanternGlass");
            if (glass == null) throw new InvalidOperationException("pub_wall_lantern 里找不到玻璃罩 GEO-LanternGlass");
            Vector3 bulb = glass.bounds.center;
            var flat = new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z));
            float halfDepth = Vector3.Dot(WorldBounds(lantern).extents, flat);
            Vector3 shift = normal * (halfDepth - .005f);
            lantern.transform.position += shift;
            var light = existing;
            if (light == null)
            {
                var lampObject = new GameObject(name);
                lampObject.transform.SetParent(root, false);
                light = lampObject.AddComponent<Light>();
            }
            light.transform.position = bulb + shift;
            SetLantern(light, intensity, range);
        }

        static Bounds WorldBounds(GameObject model)
        {
            var bounds = new Bounds(model.transform.position, Vector3.zero);
            bool first = true;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        static void SetLantern(Light light, float intensity, float range)
        {
            light.type = LightType.Point;
            light.color = Html("#E4BA8E");
            light.intensity = intensity;
            light.range = range;
        }

        /// <summary>吊灯抬高 <see cref="PendantLift"/>。pub_pendant 的线长按 2.5 m 层高定死，原位挂时罩口离地
        /// 只有 1.55 m，正好挡在人眼前。线、罩、灯泡一起上移，顶上的吊线盒留在天花板，多出来的线头没进顶板看不见。</summary>
        static void AlphaPendant(Transform root, Light light, float x, float z, float intensity, float range, Color? tint = null)
        {
            int before = root.childCount;
            Pendant(root, light, x, z, intensity, range);
            var fixture = root.GetChild(before);
            if (fixture.name != "pub_pendant") throw new InvalidOperationException("吊灯定位失败：" + fixture.name);
            foreach (var part in fixture.GetComponentsInChildren<Transform>(true))
                if (part != fixture && part.name != "GEO-PendantCanopy") part.position += Vector3.up * PendantLift;
            light.transform.position += Vector3.up * PendantLift;
            // 灯要留在罩子里。Pendant 把灯放在灯泡网格下方 7.3 cm，可这盏灯的罩沿只比灯泡底沿低 5 cm，
            // 照那个数放，灯掉在罩沿下面 2 cm。抬回罩沿之上 2 cm——仍在灯泡网格下方。
            float rim = WorldBounds(fixture.gameObject).min.y;
            if (light.transform.position.y < rim + .02f)
                light.transform.position = new Vector3(light.transform.position.x, rim + .02f, light.transform.position.z);
            if (tint.HasValue) light.color = tint.Value;
        }

        /// <summary>样板自带的街面与入口门架。只在样板场景里建；正式地图的地面、开口和临街立面由 #64 负责。</summary>
        internal static void BuildAlphaApron(Transform hall)
        {
            var stone = BVBuilder.PbrMat("#3D434B", 0.55f);
            var iron = BVBuilder.PbrMat("#14161A", .3f);
            // 梯井开口 x[-19.14,-16.86] z[-20.25,-16.75]：三块板围出开口，第四块盖在厅顶保持街面标高。
            BVBuilder.Box("SampleApron_W", new Vector3(7.86f, .2f, 7.25f), At(-23.07f, -.1f, -20.375f), stone, hall);
            BVBuilder.Box("SampleApron_E", new Vector3(7.86f, .2f, 7.25f), At(-12.93f, -.1f, -20.375f), stone, hall);
            BVBuilder.Box("SampleApron_S", new Vector3(2.28f, .2f, 3.75f), At(-18f, -.1f, -22.125f), stone, hall);
            BVBuilder.Box("SampleApron_N", new Vector3(18f, .05f, 8.85f), At(-18f, -.025f, -12.325f), stone, hall);
            // 入口门架：梯口两侧立柱、横梁、招牌、灯。灯下移到招牌底下，人从下面走过不碰头。
            foreach (float x in new[] { -19.45f, -16.55f })
                BVBuilder.Box("EntryGantryPost", new Vector3(.12f, 2.6f, .12f), At(x, 1.3f, -20.45f), iron, hall);
            BVBuilder.Box("EntryGantryBeam", new Vector3(3.02f, .12f, .12f), At(-18f, 2.62f, -20.45f), iron, hall, collision: false);
            BVBuilder.Box("EntrySignBack", new Vector3(1.5f, .5f, .03f), At(-18f, 2.3f, -20.5f), Surface("TavernBrass"), hall, collision: false);
            BVBuilder.Box("EntrySignBoard", new Vector3(1.42f, .42f, .03f), At(-18f, 2.3f, -20.525f), iron, hall, collision: false);
            BVBuilder.Box("EntryGantryLamp", new Vector3(.22f, .12f, .22f), At(-18f, 1.86f, -20.5f), Surface("TavernBulb"), hall, collision: false);
            BVBuilder.PointLight("Lamp_TavernEntry", At(-18f, 1.66f, -20.5f), "#D9A441", 6.5f, 7f, realtime: true, parent: hall);
        }

        /// <summary>与 LayoutB 的 Atmosphere 同一套雾、环境光、月光——酒馆反射烘到的才是那个场景的环境。
        /// 后处理读共用的 BV_GlobalVolume：不挂的话，在样板里调的灯搬进带后处理的场景就不是同一个亮度。</summary>
        internal static void AlphaAtmosphere()
        {
            var night = new Color(.043f, .055f, .078f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = night;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .011f;
            RenderSettings.ambientLight = new Color(.24f, .26f, .30f);
            var lightObject = new GameObject("MoonLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.91f, .94f, 1f);
            light.intensity = .55f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            RenderSettings.sun = light;
            // 反射烘焙用的是另一台新建相机，默认不做后处理，烘出来的立方图不受这份分级影响。
            var grade = new GameObject("GlobalVolume").AddComponent<Volume>();
            grade.isGlobal = true;
            grade.sharedProfile = Load<VolumeProfile>(TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset");
        }

        /// <summary>样板场景的玩家装置，与 P1TownLayoutB 的装置同构；跌落恢复点回到梯口街面。</summary>
        static PrototypeGameManager AlphaRig(Vector3 spawn, float yaw)
        {
            var managers = new GameObject("RuntimeManagers");
            var game = managers.AddComponent<PrototypeGameManager>();
            game.WorldOnly = true;
            game.FallSafePoint = spawn;
            game.RespawnPoint = spawn;
            game.RespawnYaw = yaw;
            managers.AddComponent<MemoryAmbience>().Game = game;
            var perspectives = managers.AddComponent<PerspectiveManager>();
            perspectives.Game = game;
            game.Perspectives = perspectives;
            var moon = GameObject.Find("MoonLight");
            if (moon != null) perspectives.Sun = moon.GetComponent<Light>();

            var go = new GameObject("Player");
            go.transform.position = spawn;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.layer = 2;
            go.tag = "Player";
            var body = go.AddComponent<CharacterController>();
            body.height = 1.75f;
            body.radius = .3f;
            body.center = new Vector3(0, .875f, 0);
            body.stepOffset = .25f;
            body.skinWidth = .03f;
            var player = go.AddComponent<FirstPersonController>();
            player.Game = game;
            game.Player = player;
            var camera = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.SetParent(go.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.5f, 0);
            camera.fieldOfView = 70;
            camera.nearClipPlane = .06f;
            camera.farClipPlane = 1100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            // URP 里运行时新建的相机默认不做后处理，要显式打开（V03 里 P0Task9Linkage 给玩家相机开的也是这个）。
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.gameObject.AddComponent<AudioListener>();
            player.View = camera;
            var interactor = go.AddComponent<PlayerInteractor>();
            interactor.Game = game;
            interactor.View = camera;
            var hud = managers.AddComponent<MVDHUD>();
            hud.Game = game;
            hud.Interactor = interactor;
            return game;
        }
    }
}
