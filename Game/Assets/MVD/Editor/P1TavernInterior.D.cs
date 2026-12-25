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
    /// <summary>
    /// 地下酒馆 v10 的 D 布局（T1002）。α 平面照旧摆好之后，在已保存的厅里就地重排，剧情与交互的接线不重烘：
    /// 吧台换成 BC01 模块拼的紧凑 L 形，平面转 30°，落在 (8.1,2.3) 起 2.9×2.2 的位；背柜靠东墙；钢琴挪到北墙 x=8.5；
    /// 三组卡座靠西墙；α 的 L 形吧台整组撤下，酒具、报纸与伊万锚点迁到新吧台。
    /// 坐标是厅内局部值：原点在前左内角，X 向右，Z 向深处，Y=0 为室内地面（v10 第 2.2 节）。
    /// 重复运行结果不变：每一步按「旧位或新位」认物件，再写到固定的目标位。
    /// </summary>
    public static partial class P1TavernInterior
    {
        public const string DRootName = "TavernD";
        /// <summary>吧台对客一侧的站立点，朝柜台。给交谈、动线和碰撞测试用。</summary>
        public const string AnchorCounterTalk = "Anchor_CounterTalk";
        public const string AnchorPianoSeat = "Anchor_PianoSeat";
        public const string AnchorPianoExit = "Anchor_PianoExit";

        const string TavernPrefabs = "Assets/Art/Props/Tavern/Prefabs/";
        const string DLightingProfile = "Assets/MVD/Art/PostFX/TavernLowLight.asset";

        // —— v10 layoutDraft（局部坐标）——
        const float BarX = 9.55f, BarZ = 3.4f;   // 吧台矩形的旋转中心
        const float BarYaw = -30f;                // 平面图 +30°；Unity 绕 Y 取 -30，端点见 LayoutD.csv 的 BarFrame
        const float Top = 1.05f;                  // BC01 模块台面高
        const float DiningSeatGap = .24f;
        internal static readonly Vector3 IvanServicePoint = new(-.31f, .02f, .06f);

        static readonly List<string> dRows = new();

        /// <summary>厅内局部坐标 → 世界坐标。换算到旧图坐标系再加偏移 O。</summary>
        static Vector3 D(float x, float y, float z) => At(x - 24f, Floor + y, z - 16.9f);

        [MenuItem("Tools/Group 9/Tavern/Apply D Layout to LayoutB")]
        public static void RunD()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("LayoutB 缺酒馆壳体 P0_BasementBar。");
            ApplyD(hall.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB。");
            Debug.Log("[TavernD] D 布局已写入 LayoutB：" + dRows.Count + " 条记录");
        }

        /// <summary>供布置管线调用：LayoutB 生成时紧接在 α 平面之后做 D 重排（P1TownLayoutB）。origin 与 PlaceAlpha 的同一个。</summary>
        public static void PlaceD(Transform hall, Vector3 origin)
        {
            O = origin;
            try
            {
                ReworkD(hall, Load<Material>(BarJoinery));
                ApplyDLighting(hall);
            }
            finally { O = Vector3.zero; }
        }

        /// <summary>只重设 D 灯光，不重烘反射；供 T03 灯光 A/B 使用。</summary>
        [MenuItem("Tools/Group 9/Tavern/Re-light D Without Rebake")]
        public static void ReLightD()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!hall) throw new InvalidOperationException("LayoutB 缺酒馆壳体 P0_BasementBar。");
            ApplyDLighting(hall.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB 酒馆灯光。");
            Debug.Log("[TavernD] D 灯光已重设（未重烘反射）");
        }

        [MenuItem("Tools/Group 9/Tavern/Apply Low Light to LayoutB")]
        public static void RunDLighting()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!hall) throw new InvalidOperationException("LayoutB 缺酒馆壳体 P0_BasementBar。");
            var layout = GameObject.Find(BVBuilder.RootName + "/LayoutB");
            if (!layout) throw new InvalidOperationException("LayoutB 缺街面地块。");
            P1TownLayoutB.FitTavernRoofDeck(layout.transform);
            ApplyDLighting(hall.transform);
            BakeReflection(hall.transform, LayoutBCubemap);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB 酒馆灯光。");
            Debug.Log("[TavernD] LOW_LIGHT_SAVED");
        }

        static void ApplyDLighting(Transform hall)
        {
            var root = hall.Find(InteriorRootName) ?? throw new InvalidOperationException("酒馆缺少 D 布局陈设。");
            var lights = hall.GetComponentsInChildren<Light>(true).ToLookup(light => light.name);
            void SetLights(string name, float intensity, float range, float kelvin = 2600f)
            {
                foreach (var light in lights[name])
                {
                    light.intensity = intensity;
                    light.range = range;
                    light.color = Color.white;
                    light.useColorTemperature = true;
                    light.colorTemperature = kelvin;
                }
            }

            // TL03 的相对权重由不同灯型、照射范围和实机曝光共同表现。
            SetLights("TavernAmbient", 2.0f, 4.0f, 3000f);
            SetLights("Lamp_Bar", 4.2f, 3.0f);
            SetLights("Lamp_Ceiling", 2.1f, 2.8f);
            SetLights("TavernPendant_Piano", 5.2f, 3.1f);
            SetLights("TavernPendant_West", 2.7f, 2.8f);
            SetLights("TavernPendant_East", 2.9f, 2.9f);
            SetLights("Lamp_Wall", 5.5f, 3.3f);
            SetLights("Lamp_East", 4.0f, 3.0f);
            SetLights("Lamp_South", 5.0f, 3.3f);
            SetLights("Lamp_Stair", 6.0f, 4.0f);
            SetLights("DoorGapLight", 2.5f, 3.2f, 4600f);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DLightingProfile);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, DLightingProfile);
                AssetDatabase.AddObjectToAsset(profile.Add<ColorAdjustments>(), profile);
                AssetDatabase.AddObjectToAsset(profile.Add<Bloom>(), profile);
            }
            if (!profile.TryGet<ColorAdjustments>(out var grade) || !profile.TryGet<Bloom>(out var bloom))
                throw new InvalidOperationException("酒馆后处理缺少颜色调整或 Bloom。");
            grade.postExposure.Override(-.55f);
            grade.saturation.Override(-18f);
            bloom.intensity.Override(.10f);
            EditorUtility.SetDirty(grade);
            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);

            const string volumeName = "Tavern local low light";
            var existing = root.Find(volumeName);
            var zone = existing ? existing.gameObject : new GameObject(volumeName, typeof(BoxCollider), typeof(Volume));
            zone.transform.SetParent(root, false);
            var floor = hall.GetComponentsInChildren<Renderer>().First(renderer => renderer.name == "Floor");
            var bounds = FrameBounds(floor.gameObject, root);
            var localMeter = root.InverseTransformVector(Vector3.up).magnitude;
            zone.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y + 1.23f * localMeter, bounds.center.z);
            var area = zone.GetComponent<BoxCollider>();
            area.size = new Vector3(bounds.size.x, 2.35f * localMeter, bounds.size.z);
            area.isTrigger = true;
            var volume = zone.GetComponent<Volume>();
            volume.isGlobal = false;
            volume.blendDistance = .24f;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        static void ApplyD(Transform hall)
        {
            PlaceD(hall, hall.position);
            BakeReflection(hall, LayoutBCubemap);   // 原生 Baked 在 URP 批处理下产不出纹理（已实测），沿用 HDR 自定义 cubemap
        }

        static void ReworkD(Transform hall, Material joinery)
        {
            var root = hall.Find(InteriorRootName) ?? throw new InvalidOperationException("酒馆缺 " + InteriorRootName);
            dRows.Clear();
            dRows.Add("item,prefab,minX,minZ,maxX,maxZ,height");
            var originW = D(0f, 0f, 0f);

            // 最早几轮的 D 布局把 TavernD 挂在厅根上（不是 TavernInterior 之下），之后一直和新布局叠着，
            // 多出一整套吧台、卡座和圆桌。这里把厅里所有同名根都清掉再建，重跑才是幂等的。
            foreach (var stale in hall.GetComponentsInChildren<Transform>(true))
            {
                if (!stale) continue;                       // 子物体随父物体一起销毁过，引用会失效
                if (stale.name == DRootName) Object.DestroyImmediate(stale.gameObject);
            }
            var d = new GameObject(DRootName).transform;
            d.SetParent(root, false);
            d.position = originW;

            // α 的 L 形吧台 4.3 m 宽，整体转 30° 会穿东墙：撤下，酒具在新台面上重摆。
            var oldBar = root.Find("BarUnit");
            if (oldBar != null) Object.DestroyImmediate(oldBar.gameObject);
            var eastArch = root.Find("Arch_East");
            if (eastArch != null) Object.DestroyImmediate(eastArch.gameObject);   // 它框的是已让位给吧台的东墙卡座

            // ——— 吧台：局部 X 沿柜身，+Z 朝厅（对客面）———
            var bar = new GameObject("BarModule").transform;
            bar.SetParent(d, false);
            bar.SetPositionAndRotation(D(BarX, 0f, BarZ), Quaternion.Euler(0f, BarYaw, 0f));
            dRows.Add($"BarFrame,rotation centre,{BarX},{BarZ},{BarX},{BarZ},0");
            // 前柜贴矩形的西北边：转角在西端，两节 BC01 向东北；西端再接一节 BC01 向东南收口。
            var corner = Vendor(bar, bar, "3dassets_BC01_2", "CounterCorner", -1.08f, 0f, .73f);
            var runA = Vendor(bar, bar, "3dassets_BC01", "CounterA", -.11f, 0f, .73f);
            var runB = Vendor(bar, bar, "3dassets_BC01", "CounterB", 1.09f, 0f, .73f);
            var back = Vendor(bar, bar, "3dassets_BC01", "CounterReturn", -1.08f, 0f, -.24f, -90f);
            foreach (var piece in new[] { corner, runA, runB, back }) Block(bar, FrameBounds(piece, bar));
            foreach (var piece in new[] { corner, runA, runB, back }) Note(piece, d, piece.name.Replace("Counter", "BC01 "));

            // 转角留给报纸，手拉酒头在 A 节，伊万站在旁边的调酒位。
            // B 节是出杯端与账台。酒头把手朝柜内。
            var taps = Vendor(bar, bar, "3dassets_TP01", "HandPullTap", .22f, Top, .56f, 180f);
            Tavern(bar, bar, "pub_mix_station", -.40f, Top, .56f, 180f);
            Tavern(bar, bar, "pub_bottle_bitters", -.22f, Top, .66f, 168f);
            Tavern(bar, bar, "pub_bottle_syrup", -.32f, Top, .48f, 195f);
            var pass = Tavern(bar, bar, "pub_pass_tray", .82f, Top, .56f, 180f);
            var coaster = FrameBounds(Part(pass, "GEO-CorkCoaster").gameObject, bar);
            Tavern(bar, bar, "pub_highball", coaster.center.x, coaster.max.y, coaster.center.z);
            P1RoomAssets.Place(bar, "hotel_book", bar.TransformPoint(new Vector3(1.38f, Top, .64f)), 158f).name = "ServiceLedger";
            Tavern(bar, bar, "pub_service_wear", .78f, Top, .44f);
            Tavern(bar, bar, "pub_service_wear", 1.52f, Top, .50f, 182f);
            Tavern(bar, bar, "pub_bottle_stoneware", -1.08f, Top, -.50f, 18f);
            Note(taps, d, "3dassets_TP01");

            // 吧凳沿对客面，背朝厅。
            var stools = new[]
            {
                Vendor(bar, bar, "PolyHaven_bar_chair_round_01", "Stool BS11", -.32f, 0f, 1.46f, 180f),
                Vendor(bar, bar, "3dassets_BS13", "Stool BS13", .47f, 0f, 1.46f, 180f),
                Vendor(bar, bar, "3dassets_BS12", "Stool BS12", 1.26f, 0f, 1.46f, 180f),
            };
            foreach (var stool in stools) { Solid(stool); Note(stool, d, "stool"); }

            // ——— 柜外：背柜靠东墙（独立锚点，不随吧台转）———
            var backA = Vendor(d, d, "3dassets_BK01", "BackBarA", 11.56f, 0f, 4.10f, -90f);
            var backB = Vendor(d, d, "3dassets_BK01", "BackBarB", 11.56f, 0f, 5.30f, -90f);
            Block(d, FrameBounds(backA, d));
            Block(d, FrameBounds(backB, d));
            Note(backA, d, "3dassets_BK01");
            Note(backB, d, "3dassets_BK01");
            // 陈列规则：每层从左端起按给定序列摆，占到该层长度的 75%（displayDensity），间距取固定种子。
            var a = backA.transform;
            Fill(a, a, new[] { Claret, Round, Longneck, Square, Clear }, .96f, .02f, -0.49f, .31f, 11);
            Fill(a, a, new[] { Bitters, Syrup }, 1.08f, 0f, -0.49f, .31f, 12);
            Fill(a, a, new[] { "innerscene_GL03" }, 1.32f, 0f, -0.49f, .31f, 13);
            Fill(a, a, new[] { "3dassets_GL06", "innerscene_GL07" }, 1.56f, 0f, -0.49f, .31f, 14);
            Fill(a, a, new[] { "innerscene_BT02", Flask, Ale }, 1.80f, 0f, -0.49f, .31f, 15);
            var b = backB.transform;
            Fill(b, b, new[] { Mug, Highball, Ale }, .96f, .02f, .18f, .52f, 21);
            Fill(b, b, new[] { Glass, "innerscene_GL03" }, 1.08f, 0f, -0.49f, .31f, 22);
            Fill(b, b, new[] { "innerscene_GL05" }, 1.32f, 0f, -0.49f, .31f, 23);
            Fill(b, b, new[] { "innerscene_GL04" }, 1.56f, 0f, -0.49f, .31f, 24);
            Fill(b, b, new[] { Wine, Coupe }, 1.80f, 0f, -0.49f, .31f, 25);
            MoveTo(GameObject.Find("CC0_wine_bottles_01"), a, -.16f, .96f, .02f, 8f);
            MoveTo(GameObject.Find("CC0_brass_goblets"), a, .40f, 1.08f, 0f, -12f);
            Note(GameObject.Find("CC0_brass_goblets"), d, "GL09");
            // 挂杯架吊在吧台台面正上方，四根立柱顶到顶板：杯底离台面约 1 m，柜顶那层留空。
            // 原先架在背柜顶上 (y=1.98)：架子和倒挂的杯子穿进了顶层 0.27 m 高的黄铜高脚杯。
            var ceilingY = CeilingY(hall, originW);
            foreach (var (x, name) in new[] { (-.10f, "GlassRackA"), (1.10f, "GlassRackB") })
            {
                var rack = Vendor(bar, bar, "3dassets_CP02", name, x, 0f, .73f);
                var rackSize = FrameBounds(rack, bar).size;
                rack.transform.position += bar.TransformVector(new Vector3(0f, ceilingY - rackSize.y - .01f, 0f));
                Note(rack, d, "3dassets_CP02");
                for (int slot = 0; slot < 4; slot++)
                    Hang(rack.transform, slot % 2 == 0 ? Wine : Coupe, (slot - 1.5f) * .26f);
            }
            FitGlassRacks(bar);
            // 洗杯位：一节 BC01 当台，沿用 α 的洗杯池；水槽算 WS02 的复用。
            var wash = Vendor(d, d, "3dassets_BC01", "WashCounter", 11.40f, 0f, 2.90f, -90f);
            Block(d, FrameBounds(wash, d));
            Note(wash, d, "BC01 wash counter");
            var glasswash = Tavern(d, d, "pub_glasswash", 11.46f, Top, 2.90f, 90f);
            Note(glasswash, d, "pub_glasswash");
            Face(glasswash, "GEO-Splashback", Vector3.right);
            var drainer = FrameBounds(Part(glasswash, "GEO-DrainRackArch").gameObject, d);
            Tavern(d, d, "pub_highball", drainer.center.x, drainer.max.y, drainer.center.z);
            BindDrinkService(d, bar, taps.transform, glasswash.transform);

            // 东南角：木桶 BP01，旁边是主线已经放进来的 BP02。储物柜 BS02 是 2 m 宽的玻璃陈列柜（同一组的 CC0 件），
            // 接在背柜以北，同靠东墙。这几件原先都相对旧吧台摆，现在一并挪过来，不另放副本。
            Note(Vendor(d, d, "PolyHaven_wine_barrel_01", "Barrel BP01", 11.38f, 0f, .62f), d, "BP01");
            // BP02 wooden_barrels_01：主线放的这组是旧导入，贴图丢失（桶是白的），旁边还散着十七块断裂桶板。
            // 在这里换成同一模型本次导入的 prefab，去掉桶板，只留两只完整的桶，并排塞在洗杯台与东墙之间。
            foreach (var candidate in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.name != "CC0_wooden_barrels_01") continue;
                var node = candidate;
                while (node != null && node.name != "Tavern_CC0_Upgrades") node = node.parent;
                if (node == null) continue;                       // 街上的那几组不动
                Object.DestroyImmediate(candidate.gameObject);
                break;
            }
            var barrels = Vendor(d, d, "PolyHaven_wooden_barrels_01", "Barrel BP02", 0f, 0f, 0f);
            foreach (var part in barrels.GetComponentsInChildren<Transform>(true).ToArray())
                if (part != barrels.transform && part.name.Contains("piece")) Object.DestroyImmediate(part.gameObject);
            Note(MoveTo(barrels, d, 11.32f, 0f, 1.42f, -35f), d, "BP02");
            // 街角那组木桶（AlphaArtUpgrade/Town_P0_Overhaul 里给街面摆的 props）有十七块断桶板正好落在酒馆地板上、
            // 伸进东墙：这组属于街景，厅里用不到。只关掉落在厅内的那几块，街上的不动。
            int swept = 0;
            foreach (var piece in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!piece.name.StartsWith("wooden_barrels_01_piece")) continue;
                var where = piece.bounds.center - originW;
                if (where.x < 0f || where.x > 11.9f || where.z < -0.5f || where.z > 8.9f || where.y > 2.6f) continue;
                piece.gameObject.SetActive(false);
                swept++;
            }
            if (swept > 0) Debug.Log("[TavernD] 关掉散进厅里的街面断桶板 " + swept + " 块");
            var cabinet = GameObject.Find("CC0_vintage_cabinet_01");
            MoveTo(cabinet, d, 11.435f, 0f, 6.96f, -90f);
            if (cabinet != null) Solid(cabinet);
            Note(cabinet, d, "BS02");
            // PA05 是一整排 2.5 m 长的书（原尺寸），缩到琴盖放得下的 1.3 m，贴后墙立在琴盖上。
            var books = GameObject.Find("CC0_decorative_book_set_01");
            if (books != null)
            {
                // 比例取绝对值：先还原成 1 倍、摆正，再量长边定到 1.30 m。量之前不还原的话，量到的是上一轮缩放后的尺寸，
                // 每跑一轮就再缩一次（跑了两轮就剩 4 cm）。
                books.transform.rotation = d.rotation;
                books.transform.localScale = Vector3.one;
                books.transform.localScale = Vector3.one * (1.30f / FrameBounds(books, d).size.x);
                Note(MoveTo(books, d, 8.50f, 1.29f, 8.35f, 0f), d, "PA05");
                DressBooks(books);
            }
            MoveTo(GameObject.Find("CC0_industrial_wall_lamp"), d, 7.05f, 1.90f, 8.70f, 180f);    // EL01 琴旁的工业壁灯
            MoveTo(GameObject.Find("CC0_industrial_caged_sconce"), d, 11.70f, 1.90f, 3.05f, -90f);

            // ——— 西墙三组卡座（SE102 非对称混合席）：两组沿用 α 的长凳卡座，中间是 BO01———
            // BO01 是两条高背长椅相对而坐、两端敞开的卡座：垂直西墙放，西端贴墙，东端朝厅入座。
            // 转 90° 平行墙放的话，一条椅背横在厅里，东北角还压进北边那组的圆桌。
            var booth = Against(Vendor(d, d, "3dassets_BO01", "BoothBO01", 1.0f, 0f, 4.40f), d, 'W', .21f);
            // 卡座的桌和座椅出自同一组网格。沿实际形状阻挡，保留敞开端的空间。
            foreach (var mesh in booth.GetComponentsInChildren<MeshFilter>())
                mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
            Note(booth, d, "3dassets_BO01");
            BuildBoothSeating(booth);
            ReworkBooths(root, d);

            // ——— 散桌（TA03 圆桌、TA04 方桌）与 CH01 椅———
            var round = FreeTable(d, "3dassets_TA03", "Table TA03", 4.40f, 4.10f);
            var square = FreeTable(d, "3dassets_TA04", "Table TA04", 5.10f, 7.00f);
            foreach (float yaw in new[] { 90f, -90f, 0f, 180f })
                DiningChair(d, round, "3dassets_CH01", "Chair CH01", yaw);
            DiningChair(d, square, "3dassets_CH01", "Chair CH01", 90f);
            DiningChair(d, square, "3dassets_CH01", "Chair CH01", 0f);
            DiningChair(d, square, "PolyHaven_dining_chair_02", "Chair CH04", -90f);

            // ——— 北墙：琴区以西是高背长椅 BO03 的僻座，拱厅湾是皮长椅 BO04 + 转角 BO05———
            var snug = Against(Vendor(d, d, "3dassets_BO03", "SnugSettle BO03", 3.10f, 0f, 8.53f, 180f), d, 'N', 8.79f);
            Solid(snug);
            Note(snug, d, "3dassets_BO03");
            Table(d, 2.95f - 24f, 7.45f - 16.9f, "SnugTable");
            var snugTable = d.Find("SnugTable");
            snugTable.localScale = new Vector3(.82f, 1f, .82f);
            Object.DestroyImmediate(snugTable.GetComponent<CapsuleCollider>());
            Solid(snugTable.gameObject);
            var snugTop = FrameBounds(snugTable.gameObject, d);
            Seat(d, 3.35f - 24f, snugTop.min.z - DiningSeatGap - .24f - 16.9f, 0f);
            // 这把椅子正好落在僻座桌与方桌西椅之间的通道里，椅背把 0.84 m 的净宽又吃掉一半。
            // 长椅 BO03 已经提供座位，撤掉这把多余的椅子，让通道真的能过人。
            var extraSeat = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == "pub_chair" && t.position.x > snugTop.max.x + .1f &&
                            Mathf.Abs(t.position.z - snugTop.center.z) < 1.5f)
                .OrderBy(t => Vector3.Distance(t.position, snugTop.center)).FirstOrDefault();
            if (extraSeat != null) extraSeat.position += d.TransformVector(Vector3.back * .62f);
            Note(snugTable.gameObject, d, "pub_table");
            Vendor(d, d, "PolyHaven_mantel_clock_01", "MantelClock DC02", snugTop.center.x + .12f, snugTop.max.y, snugTop.center.z - .10f, 172f);
            // 僻座桌与方桌西椅之间只有 0.49 m，角色胶囊（半径 .22 + skin .08）过不去。
            // 整组桌/钟/长椅向西让 0.20 m，把净通道拉到 0.69 m；座位不动，间距只会更宽。
            var snugShift = d.TransformVector(Vector3.left * .35f);
            snug.transform.position += snugShift;
            snugTable.position += snugShift;
            var snugClock = GameObject.Find("MantelClock DC02");
            if (snugClock) snugClock.transform.position += snugShift;
            // 转角件 BO05 的两块高背板朝 +X / +Z，座面朝西南：接在长椅东端、同靠北墙，座面才连成一圈。
            var banquette = Against(Vendor(d, d, "3dassets_BO04", "Banquette BO04", 4.55f, 0f, 8.55f, 180f), d, 'N', 8.79f);
            var turn = Against(Vendor(d, d, "3dassets_BO05", "BanquetteCorner BO05", 5.56f, 0f, 8.555f, 180f), d, 'N', 8.79f);
            Solid(banquette);
            Solid(turn);
            Note(banquette, d, "3dassets_BO04");
            Note(turn, d, "3dassets_BO05");

            // ——— 琴旁的听琴角（东北角）：圆桌调到与其他桌面接近的高度 ———
            FreeTable(d, "PolyHaven_round_wooden_table_01", "Table TA01", 10.30f, 7.20f, .75f);
            var tub = Against(Vendor(d, d, "3dassets_LS03", "TubArmchair LS03", 9.77f, 0f, 8.40f, 180f), d, 'N', 8.79f);
            var armchair = Against(Vendor(d, d, "PolyHaven_ArmChair_01", "Armchair LS02", 10.85f, 0f, 8.40f, 180f), d, 'N', 8.79f);
            Solid(tub);
            Solid(armchair);
            Note(tub, d, "3dassets_LS03");
            Note(armchair, d, "PolyHaven_ArmChair_01");

            // ——— 梁柱（ST102）：一根东西向通长横梁搭在两根柱上。梁用厅里已有拱梁的截面和木料（它们只到 x=5.7 就悬空了），
            //     柱位按梁取齐：v10 给的 z=5.5 / 5.8 差 0.3 m，取 5.65；让出来的那根旧拱梁由这根通长的替下———
            var vaultOak = joinery;
            foreach (var beam in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (beam.name == "TavernVaultBeam_1")
                {
                    vaultOak = beam.sharedMaterial;
                    Object.DestroyImmediate(beam.gameObject);
                    break;
                }
            BVBuilder.Box("TavernVaultBeam_D", new Vector3(11.62f, .22f, .24f), D(6f, 2.52f, 5.65f), vaultOak, d, collision: false);
            foreach (var (x, name) in new[] { (7.30f, "Column E"), (3.20f, "Column W") })
            {
                // 柱身约 .57 m 见方，1.1 m 高处前后各挑出一块小搁板（酒馆里搁酒的 posh 架）：搁板朝南北，对着站客的两面。
                var column = Vendor(d, d, "3dassets_C_CL01", name, x, 0f, 5.65f, 0f, 2.41f / 2.56f);
                var shaft = FrameBounds(column, d);
                shaft.size = new Vector3(shaft.size.x, shaft.size.y, shaft.size.x);
                shaft.center = new Vector3(x, shaft.size.y * .5f, 5.65f);
                Block(d, shaft);
                Note(column, d, "candidate pillar (CL01)");
            }

            Against(Vendor(d, d, "3dassets_DC05", "CoatRail DC05", 1.75f, 1.62f, 8.70f, 180f), d, 'N', 8.81f);
            Against(Vendor(d, d, "3dassets_DC06", "Chalkboard DC06", 11.70f, 1.20f, 1.75f, -90f), d, 'E', 11.81f);
            Against(Vendor(d, d, "3dassets_DC07", "WallShelf DC07", 3.10f, 1.80f, 8.70f, 180f), d, 'N', 8.81f);
            Against(Vendor(d, d, "3dassets_DC08", "WallClock DC08", 6.88f, 1.95f, 8.70f, 180f), d, 'N', 8.81f);
            Against(Vendor(d, d, "PolyHaven_fancy_picture_frame_01", "PictureFrame DC01", 2.40f, 1.85f, .20f, 0f), d, 'S', .10f);
            Solid(Against(Vendor(d, d, "PolyHaven_vintage_grandfather_clock_01", "GrandfatherClock DC03", .75f, 0f, 8.60f, 180f), d, 'N', 8.81f));
            var oldRail = root.Find("CoatRail_W");
            if (oldRail != null) Object.DestroyImmediate(oldRail.gameObject);
            foreach (var (x, z) in new[] { (4.40f, 4.10f), (5.10f, 7.00f) })
                Vendor(d, d, "PolyHaven_wooden_candlestick", "Candlestick DC04", x + .16f, .75f, z - .12f);

            DressD(d);

            // ——— 接线物件迁位：钢琴、吊灯、壁灯、锚点———
            var piano = root.Find("Piano");
            float pianoShift = 0f;
            if (piano != null)
            {
                var before = FrameBounds(piano.gameObject, d);
                pianoShift = 8.5f - before.center.x;
                piano.position += d.TransformVector(new Vector3(pianoShift, 0f, 0f));
                PianoAnchors(piano);
            }
            var barLight = bar.TransformPoint(new Vector3(-1.08f, 0f, .73f));
            Shift(hall, "Lamp_Bar", Fixture(root, "pub_pendant", originW, new Vector2(8.40f, 7.17f), new Vector2(barLight.x - originW.x, barLight.z - originW.z)), barLight);
            Shift(hall, "TavernPendant_Piano", Fixture(root, "pub_pendant", originW, new Vector2(3.10f, 7.95f), new Vector2(8.50f, 7.95f)), d.TransformPoint(new Vector3(8.50f, 0f, 7.95f)));
            Shift(hall, "TavernPendant_East", Fixture(root, "pub_pendant", originW, new Vector2(10.32f, 2.90f), new Vector2(5.10f, 7.00f)), d.TransformPoint(new Vector3(5.10f, 0f, 7.00f)));
            Shift(hall, "Lamp_East", Fixture(root, "pub_wall_lantern", originW, new Vector2(11.64f, 4.60f), new Vector2(11.64f, 8.38f)), d.TransformPoint(new Vector3(11.64f, 0f, 8.38f)));
            // α 的第四盏吊灯（原先在琴位旁）被前几次挪动留在了吧台内侧，和挂杯架打架；
            // 按现在的实际位置找到它，挂回钢琴上方（琴的射灯一直在 (8.50,7.95)，缺的是罩子）。
            Shift(hall, "TavernPendant_Piano", Fixture(root, "pub_pendant", originW, new Vector2(9.40f, 4.20f)), d.TransformPoint(new Vector3(8.50f, 0f, 7.95f)));
            // 西墙中间卡座的吊灯：α 的罩子挂在旧西卡座，现在跟着 BO01 的桌心。
            Shift(hall, "TavernPendant_West", Fixture(root, "pub_pendant", originW, new Vector2(1.68f, 4.05f)), d.TransformPoint(new Vector3(1.0f, 0f, 4.4f)));
            var service = hall.Find("Lamp_Ceiling");
            if (service != null)
            {
                var over = bar.TransformPoint(new Vector3(.30f, 0f, -.30f));
                service.position = new Vector3(over.x, service.position.y, over.z);
                service.LookAt(new Vector3(over.x, over.y - 1.2f, over.z));
            }
            var anchors = root.Find("Anchors");
            if (anchors != null)
            {
                // 伊万站柜内工作区：v10 的 (9.5,3.8) 正好落在柜身内缘上，沿柜内法线退 0.30 m。
                var ivan = anchors.Find(AnchorIvan);
                var ivanBody = anchors.Find("Alpha_Ivan");
                if (ivan != null)
                {
                    // 人物是锚点的兄弟而不是子物体（P1AlphaStory 按 Anchor_Ivan 的位置放，再登记进 AlphaStoryDirector）：
                    // 锚点怎么动，人物跟着做同一个刚体变换，不销毁重建。
                    var from = ivan.position;
                    var fromTurn = ivan.rotation;
                    var to = bar.TransformPoint(IvanServicePoint);
                    var toTurn = bar.rotation;
                    if (ivanBody != null)
                    {
                        ivanBody.position = to + toTurn * Quaternion.Inverse(fromTurn) * (ivanBody.position - from);
                        ivanBody.rotation = toTurn * Quaternion.Inverse(fromTurn) * ivanBody.rotation;
                    }
                    ivan.SetPositionAndRotation(to, toTurn);
                }
                // 报纸摊在转角台面正中，报头朝柜内：客人站在对客面读是正的（报纸的报头在本地 +Z）。
                // 它的数独交互体（Alpha_NewspaperSudoku）沿用「锚点上方 1.2 cm、同朝向」。
                var paper = anchors.Find(AnchorNewspaper);
                if (paper != null)
                {
                    paper.SetPositionAndRotation(bar.TransformPoint(new Vector3(-1.08f, Top, .78f)), bar.rotation * Quaternion.Euler(0f, 188f, 0f));
                    var sudoku = GameObject.Find("Alpha_NewspaperSudoku");
                    if (sudoku != null) sudoku.transform.SetPositionAndRotation(paper.position + Vector3.up * .012f, paper.rotation);
                }
                var talk = anchors.Find(AnchorCounterTalk);
                if (talk == null) { talk = new GameObject(AnchorCounterTalk).transform; talk.SetParent(anchors, true); }
                // 交谈站位：三只吧凳沿对客面排开，凳间只有 0.33 m，胶囊站不进去；站到凳子外侧，离台缘约 1 m，朝柜台。
                talk.SetPositionAndRotation(bar.TransformPoint(new Vector3(.075f, .02f, 2.10f)), bar.rotation * Quaternion.Euler(0f, 180f, 0f));
            }

            var csv = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "Docs/Levels/酒馆v10/LayoutD.csv"));
            Directory.CreateDirectory(Path.GetDirectoryName(csv));
            File.WriteAllLines(csv, dRows);
        }

        // ————————————————— 放置工具 —————————————————

        /// <summary>按 frame 的局部包围盒落位：中心落在 (x,z)，底面落在 y。包围盒取各网格自身包围盒的八角，
        /// 物件相对 frame 转过角度后仍然紧，不受世界轴对齐包围盒膨胀的影响。</summary>
        static GameObject Put(Transform parent, Transform frame, string path, string name, float x, float y, float z, float yaw = 0f, float scale = 1f)
        {
            var prefab = Load<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.localScale = prefab.transform.localScale * scale;
            go.transform.rotation = frame.rotation * Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            var bounds = FrameBounds(go, frame);
            go.transform.position += frame.TransformVector(new Vector3(x - bounds.center.x, y - bounds.min.y, z - bounds.center.z));
            return go;
        }

        static GameObject Vendor(Transform parent, Transform frame, string id, string name, float x, float y, float z, float yaw = 0f, float scale = 1f) =>
            Put(parent, frame, TavernPrefabs + id + ".prefab", name, x, y, z, yaw, scale);

        static GameObject Tavern(Transform parent, Transform frame, string id, float x, float y, float z, float yaw = 0f) =>
            Put(parent, frame, Kit + id + ".prefab", id, x, y, z, yaw);

        /// <summary>把已在场景里的物件（如 α 主线烘进去的 CC0 道具）按局部包围盒挪到新位，朝向整体换成 yaw。</summary>
        static GameObject MoveTo(GameObject go, Transform frame, float x, float y, float z, float yaw)
        {
            if (go == null) return null;
            go.transform.rotation = frame.rotation * Quaternion.Euler(0f, yaw, 0f);
            var b = FrameBounds(go, frame);
            go.transform.position += frame.TransformVector(new Vector3(x - b.center.x, y - b.min.y, z - b.center.z));
            return go;
        }

        static Bounds FrameBounds(GameObject go, Transform frame)
        {
            var toFrame = frame.worldToLocalMatrix;
            var bounds = default(Bounds);
            bool first = true;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                // 关掉的渲染体不算占地：有的组合件要把散落的零件收起来只留主体。
                if (!filter.sharedMesh || (filter.GetComponent<Renderer>() is { enabled: false })) continue;
                var matrix = toFrame * filter.transform.localToWorldMatrix;
                var box = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = matrix.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            if (first) throw new InvalidOperationException(go.name + " 没有网格");
            return bounds;
        }

        /// <summary>frame 局部的一块碰撞盒（与 frame 同向）。</summary>
        static void Block(Transform frame, Bounds local)
        {
            var go = new GameObject("Collision");
            go.transform.SetParent(frame, false);
            go.transform.localPosition = local.center;
            var box = go.AddComponent<BoxCollider>();
            box.size = local.size;
        }

        /// <summary>给自身带朝向的物件加贴合的盒碰撞。</summary>
        static void Solid(GameObject go)
        {
            if (go == null) return;
            var local = FrameBounds(go, go.transform);
            var box = go.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = local.size;
        }

        static void Note(GameObject go, Transform d, string prefab)
        {
            if (go == null) return;
            var b = FrameBounds(go, d);
            dRows.Add($"{go.name},{prefab},{b.min.x:F2},{b.min.z:F2},{b.max.x:F2},{b.max.z:F2},{b.size.y:F2}");
        }

        const string DarkWood = "Assets/Art/Environment/Residences/RepairmanResidence/Textures/dark_wood/";
        const string DressRoot = "Assets/MVD/Materials/Tavern/D/";

        /// <summary>下载件自带的是 glTF 里的纯色材质（浅橙木、正红软垫）。按它在模型里担的角色换成工程材质：
        /// 木作三档用 Poly Haven dark_wood（CT02/BW01），软垫换成酒馆皮革；铜铁、玻璃保留原件。
        /// 只改场景里这些实例的材质槽，不动共享材质文件。</summary>
        static void DressD(Transform d)
        {
            var roles = TavernMaterialRoles.Ensure();
            var keep = new HashSet<string> { "HandPullTap", "Column E", "Column W" };
            foreach (var renderer in d.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool banquette = renderer.transform.parent != null && renderer.transform.parent.name == "Banquette BO04";
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].name.StartsWith("3dassets_", StringComparison.Ordinal)) continue;
                    for (var node = renderer.transform; node != null && node != d; node = node.parent)
                        if (keep.Contains(node.name)) { slots = null; break; }
                    if (slots == null) break;
                    string slug = slots[i].name.Substring("3dassets_".Length);
                    int cut = slug.LastIndexOf('_');
                    string asset = cut > 0 ? slug.Substring(0, cut) : slug;
                    string role = cut > 0 ? slug.Substring(cut + 1) : "";
                    var swap = RoleMaterial(roles, asset, role, banquette);
                    if (swap == null) continue;
                    slots[i] = swap;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
        }

        /// <summary>按资产语义槽给角色材质，不再用 wood/dark/accent 后缀猜。</summary>
        static Material RoleMaterial(Dictionary<string, Material> roles, string asset, string role, bool banquette)
        {
            switch (role)
            {
                case "dark": return roles["DarkIron"];
                case "soft": return roles["Leather"];
                case "metal": return roles["Steel"];
                case "floor": return roles["Stone"];
                case "accent": return banquette ? roles["Leather"] : roles["Brass"];
                case "surface":
                    if (asset is "BC01" or "BC01_2" or "TA03" or "TA04" or "TL12") return roles["WoodTop"];
                    if (asset is "BK01" or "DC05" or "DC06" or "DC07" or "DC08") return roles["WoodPanel"];
                    return roles["WoodFrame"];
                default: return null;
            }
        }

        /// <summary>只重挂现有 D 陈设的材质，不重排布局；供 T02 迭代和正式图修复使用。</summary>
        [MenuItem("Tools/Group 9/Tavern/Re-dress D Materials")]
        public static void ReDressD()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!hall) throw new InvalidOperationException("LayoutB 缺酒馆壳体 P0_BasementBar。");
            var d = hall.transform.Find(InteriorRootName + "/" + DRootName) ?? hall.transform.Find(DRootName);
            if (!d) throw new InvalidOperationException("酒馆缺 " + DRootName + " 陈设。");
            DressD(d);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存 LayoutB。");
            Debug.Log("[TavernD] D 陈设材质角色已重挂");
        }

        /// <summary>
        /// PA05 的 FBX 是 Blender 导的，材质名是数字（51.339 之类），Unity 导入时没把封面贴图挂上，整排书是白的。
        /// 每个网格的名字里带着封面号（book_hardcover_01_cover02），贴图就在同一目录的 textures/ 下，按名字逐本挂材质。
        /// </summary>
        static void DressBooks(GameObject books)
        {
            const string textures = "Assets/Art/Props/PolyHaven/decorative_book_set_01/textures/";
            const string folder = "Assets/MVD/Materials/Tavern/Books/";
            var cache = new Dictionary<string, Material>();
            foreach (var renderer in books.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.name;
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(textures + name + "_1k.png");
                if (texture == null) continue;
                if (!cache.TryGetValue(name, out var material))
                {
                    string asset = folder + name + ".mat";
                    material = AssetDatabase.LoadAssetAtPath<Material>(asset);
                    if (material == null)
                    {
                        Directory.CreateDirectory(Path.GetFullPath(folder));
                        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                        material.SetTexture("_BaseMap", texture);
                        material.SetFloat("_Smoothness", .3f);
                        AssetDatabase.CreateAsset(material, asset);
                    }
                    cache[name] = material;
                }
                renderer.sharedMaterial = material;
            }
            if (cache.Count > 0) Debug.Log("[TavernD] PA05 书封贴图挂上 " + cache.Count + " 本");
        }

        static Material Wood(string name, Color tint)
        {
            var path = DressRoot + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetFullPath(DressRoot));
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            // Poly Haven 的 Unity 版贴图组：金属度在 R，光滑度在 A。
            material.SetTexture("_BaseMap", Load<Texture2D>(DarkWood + "Color.jpg"));
            material.SetTexture("_BumpMap", Load<Texture2D>(DarkWood + "NormalGL.jpg"));
            material.SetTexture("_MetallicGlossMap", Load<Texture2D>(DarkWood + "MetallicSmoothness.png"));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.SetFloat("_BumpScale", .6f);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f);
            material.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>贴墙：把物件推到离某面墙固定距离处（墙皮外表面）。</summary>
        static GameObject Against(GameObject go, Transform d, char wall, float face)
        {
            if (go == null) return null;
            var b = FrameBounds(go, d);
            float push = wall == 'E' ? face - b.max.x : wall == 'W' ? face - b.min.x : wall == 'N' ? face - b.max.z : face - b.min.z;
            go.transform.position += d.TransformVector(wall is 'W' or 'E' ? new Vector3(push, 0f, 0f) : new Vector3(0f, 0f, push));
            return go;
        }

        /// <summary>顶板下皮离室内地面的高度（D 局部）。</summary>
        static float CeilingY(Transform hall, Vector3 originW)
        {
            var ceiling = hall.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Ceiling" && r.enabled);
            return ceiling != null ? ceiling.bounds.min.y - originW.y : 2.64f;
        }

        static Bounds FreeTable(Transform d, string id, string name, float x, float z, float scale = 1f)
        {
            var table = Vendor(d, d, id, name, x, 0f, z, scale: scale);
            Solid(table);
            Note(table, d, id);
            return FrameBounds(table, d);
        }

        static void DiningChair(Transform d, Bounds table, string id, string name, float yaw)
        {
            var chair = Vendor(d, d, id, name, table.center.x, 0f, table.center.z, yaw);
            var away = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            var axis = new Vector3(Mathf.Abs(away.x), 0f, Mathf.Abs(away.z));
            var chairBounds = FrameBounds(chair, d);
            chair.transform.position += d.TransformVector(away * (Vector3.Dot(table.extents + chairBounds.extents, axis) + DiningSeatGap));
            Solid(chair);
            Note(chair, d, id);
        }

        /// <summary>陈列规则：从 from 起沿 x 轴按序列摆，右缘超过 till 就停（约占该层 75%）。间距由固定种子给出。</summary>
        static void Fill(Transform parent, Transform frame, string[] ids, float y, float z, float from, float till, int seed)
        {
            var random = new System.Random(seed);
            float cursor = from + .04f;
            for (int placed = 0; placed < 24; placed++)
            {
                string id = ids[placed % ids.Length];
                // pub_* 是工程原有的酒具 prefab，其余是下载件：各在各的目录。
                var go = Put(parent, frame, id.StartsWith("pub_", StringComparison.Ordinal) ? Kit + id + ".prefab" : TavernPrefabs + id + ".prefab",
                    id, cursor, y, z, (float)(random.NextDouble() * 40 - 20));
                cursor = FrameBounds(go, frame).max.x + .018f + (float)(random.NextDouble() * .022);
                if (cursor > till) break;
            }
        }

        /// <summary>倒挂一只杯子：杯底朝上插进架子，杯口下垂到 topY 之下。</summary>
        internal static void FitGlassRacks(Transform bar)
        {
            foreach (string id in new[] { "GlassRackA", "GlassRackB" })
            {
                var rack = bar.Find(id);
                var support = rack.Find("wall-mounted-glass-rack");
                var frame = FrameBounds(support.gameObject, rack);
                var metal = support.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                var cups = rack.Cast<Transform>().Where(cup => cup.name == Wine || cup.name == Coupe).ToArray();
                if (cups.Length != 4) throw new InvalidOperationException(id + " 应有四只高脚杯");
                var guides = rack.Find("Stem guides");
                if (!guides)
                {
                    guides = new GameObject("Stem guides").transform;
                    guides.SetParent(rack, false);
                }
                void Rail(string name, Vector3 size, Vector3 center)
                {
                    var part = guides.Find(name);
                    if (!part)
                    {
                        part = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                        part.name = name;
                        part.SetParent(guides, false);
                        Object.DestroyImmediate(part.GetComponent<Collider>());
                    }
                    part.localPosition = center;
                    part.localScale = size;
                    part.GetComponent<Renderer>().sharedMaterial = metal;
                }
                float y = frame.min.y;
                foreach (int side in new[] { -1, 1 })
                    Rail("Header " + side, new Vector3(.96f, .042f, .016f), new Vector3(0, y - .014f, side * .154f));
                for (int i = 0; i < cups.Length; i++)
                {
                    var cup = cups[i];
                    var bounds = FrameBounds(cup.gameObject, rack);
                    float x = (i - 1.5f) * .24f;
                    // 杯底压在两根托条上，杯梗从中间 18 mm 的缝隙穿过。全程使用架内坐标。
                    cup.localPosition += new Vector3(x - bounds.center.x, y - .018f - bounds.max.y, -bounds.center.z);
                    if (PrefabUtility.IsPartOfPrefabInstance(cup)) PrefabUtility.RecordPrefabInstancePropertyModifications(cup);
                    foreach (int side in new[] { -1, 1 })
                        Rail($"Runner {i} {side}", new Vector3(.014f,.009f,.306f), new Vector3(x + side * .016f, y - .028f, 0));
                }
            }
        }

        static void Hang(Transform frame, string id, float x)
        {
            var cup = Tavern(frame, frame, id, x, 0f, 0f);
            var b = FrameBounds(cup, frame);
            cup.transform.RotateAround(frame.TransformPoint(b.center), frame.right, 180f);
        }

        static Transform Fixture(Transform root, string name, Vector3 originW, params Vector2[] near)
        {
            Transform best = null;
            var bestDistance = float.MaxValue;
            foreach (var t in root.Cast<Transform>())
            {
                if (t.name != name) continue;
                var here = new Vector2(t.position.x - originW.x, t.position.z - originW.z);
                foreach (var spot in near)
                {
                    var distance = Vector2.Distance(here, spot);
                    if (distance < bestDistance) { bestDistance = distance; best = t; }
                }
            }
            return bestDistance < .8f ? best : null;
        }

        /// <summary>灯具实物与它的光源一起平移到目标点（只动水平位置）。</summary>
        static void Shift(Transform hall, string lightName, Transform fixture, Vector3 target)
        {
            // 光源和灯罩不总在同一个原点（α 的灯位在旧吧台上方，罩子另挂），所以各按各的目标位放：
            // 罩子平移，光源的 x/z 直接落到目标下方，高度不动。
            // 同名灯有多只时按“离这只灯罩最近”配对，不能永远取第一只（A08）。
            var candidates = hall.GetComponentsInChildren<Transform>(true).Where(t => t.name == lightName).ToArray();
            var light = fixture != null && candidates.Length > 0
                ? candidates.OrderBy(t => (t.position - fixture.position).sqrMagnitude).First()
                : candidates.FirstOrDefault();
            if (fixture != null)
                fixture.position += new Vector3(target.x - fixture.position.x, 0f, target.z - fixture.position.z);
            if (light != null)
                light.position = new Vector3(target.x, light.position.y, target.z);
        }

        /// <summary>α 的卡座单元（长凳 + 圆桌 + 椅 + 杯）挪到 D 位：西南组到 z=2.0，西北组到 z=6.8；
        /// 东墙两组让位给吧台与背柜，撤下（prefab 仍在工程里，D 的东墙不再设卡座）。</summary>
        /// <summary>
        /// TAV-10：BO01 原资产进深只有 1.53 m，两条长椅对坐太挤，且分件不能单独平移。
        /// 保留 BO01 根与资产记录，隐藏原网格/碰撞，按 1.98 m 进深重建长椅、靠背、坐垫和桌子；
        /// 新件用 MeshCollider，保持“卡座空隙不被整块 BoxCollider 封住”的测试契约。
        /// </summary>
        static void BuildBoothSeating(GameObject booth)
        {
            for (int i = booth.transform.childCount - 1; i >= 0; i--)
            {
                var child = booth.transform.GetChild(i);
                if (child.name.StartsWith("BO01 rebuilt ")) Object.DestroyImmediate(child.gameObject);
            }
            foreach (var renderer in booth.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
            foreach (var collider in booth.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

            var oak = Surface("TavernOak");
            var leather = Surface("TavernLeather");
            var brass = Surface("TavernBrass");
            foreach (int side in new[] { -1, 1 })
            {
                // 座位前沿 z=±.44，靠背外沿 ±.99，总进深 1.98 m。
                Part("BO01 rebuilt bench base", new Vector3(1.30f, .42f, .52f), new Vector3(0f, .21f, side * .70f), oak);
                Part("BO01 rebuilt seat cushion", new Vector3(1.24f, .06f, .48f), new Vector3(0f, .45f, side * .70f), leather);
                Part("BO01 rebuilt backrest", new Vector3(1.30f, .58f, .06f), new Vector3(0f, .74f, side * .96f), oak);
                Part("BO01 rebuilt back cushion", new Vector3(1.18f, .38f, .05f), new Vector3(0f, .80f, side * .925f), leather);
                Part("BO01 rebuilt brass rail", new Vector3(1.22f, .025f, .025f), new Vector3(0f, 1.02f, side * .99f), brass);
            }
            Part("BO01 rebuilt table top", new Vector3(1.02f, .055f, .58f), new Vector3(0f, .75f, 0f), oak);
            Part("BO01 rebuilt table apron", new Vector3(.86f, .10f, .46f), new Vector3(0f, .68f, 0f), oak);
            Part("BO01 rebuilt table pedestal", new Vector3(.14f, .64f, .14f), new Vector3(0f, .34f, 0f), oak);
            Part("BO01 rebuilt table foot", new Vector3(.58f, .04f, .38f), new Vector3(0f, .02f, 0f), oak);

            void Part(string name, Vector3 size, Vector3 local, Material material)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(booth.transform, false);
                var scale = booth.transform.lossyScale;
                go.transform.localPosition = local;
                go.transform.localScale = new Vector3(size.x / Mathf.Max(.001f, scale.x),
                    size.y / Mathf.Max(.001f, scale.y), size.z / Mathf.Max(.001f, scale.z));
                var box = go.GetComponent<BoxCollider>();
                if (box) Object.DestroyImmediate(box);
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                go.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        [MenuItem("Tools/Group 9/Tavern/Re-dress Booth BO01")]
        public static void ReDressBooth()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var booth = GameObject.Find("BoothBO01");
            if (!booth) throw new InvalidOperationException("Town 里找不到 BoothBO01");
            BuildBoothSeating(booth);
            // 一次性把僻座桌/长椅/钟向西让 0.20 m，已让过就不重复。
            var snugTable = GameObject.Find("SnugTable");
            if (snugTable)
            {
                var b = FrameBounds(snugTable, snugTable.transform.root);
                var extraSeat = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(t => t.name == "pub_chair" && t.position.x > b.max.x + .1f &&
                                Mathf.Abs(t.position.z - b.center.z) < 1.5f)
                    .OrderBy(t => Vector3.Distance(t.position, b.center)).FirstOrDefault();
                if (extraSeat != null) extraSeat.position += Vector3.back * .62f;
                // 之前误删过这把椅子：若附近没有 pub_chair，就按同一预制体补回南侧安全位。
                var safe = new Vector3(7.35f, -2.7f, 1.50f);
                bool present = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(t => t.name == "pub_chair" && Vector3.Distance(t.position, safe) < .25f);
                if (!present)
                {
                    var layout = GameObject.Find("P0_BasementBar")?.transform.Find("TavernInterior/TavernD");
                    if (layout)
                    {
                        var chair = P1RoomAssets.Place(layout, "pub_chair", safe, 180f);
                        var shape = P1RoomAssets.Bounds(chair);
                        var box = chair.AddComponent<BoxCollider>();
                        box.center = chair.transform.InverseTransformPoint(shape.center);
                        box.size = new Vector3(.43f, shape.size.y, .44f);
                    }
                }
            }
            if (snugTable && snugTable.transform.position.x > 6.65f)
            {
                var shift = Vector3.left * .15f;
                snugTable.transform.position += shift;
                var snug = GameObject.Find("SnugSettle BO03");
                if (snug) snug.transform.position += shift;
                var clock = GameObject.Find("MantelClock DC02");
                if (clock) clock.transform.position += shift;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, TitleSceneBuilder.TownScenePath))
                throw new IOException("卡座重建保存失败：" + TitleSceneBuilder.TownScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TavernD] BO01 卡座已按 1.98 m 进深重建（TAV-10）");
        }

        static void ReworkBooths(Transform root, Transform d)
        {
            var names = new HashSet<string> { "pub_wall_bench", "pub_chair", "pub_tumbler", "Booth_W_NTable", "Booth_W_STable", "Booth_E_NTable", "Booth_E_STable" };
            // 先把每个成员的坐标记下来再动：撤下的单元销毁之后就不能再读它的坐标了。
            var spots = root.Cast<Transform>().Where(t => t != null && names.Contains(t.name))
                .ToDictionary(t => t, t => FrameBounds(t.gameObject, d).center);
            foreach (var bench in spots.Keys.Where(t => t.name == "pub_wall_bench").ToArray())
            {
                var here = new Vector2(spots[bench].x, spots[bench].z);
                Vector2? aimed = null;
                foreach (var (known, target) in new[] { (new Vector2(.53f, 2.7f), new Vector2(.53f, 2.0f)), (new Vector2(.53f, 5.4f), new Vector2(.53f, 6.8f)) })
                    if (Vector2.Distance(here, known) < .25f) aimed = target;
                bool drop = here.x > 6f;
                if (aimed == null && !drop)
                {
                    if (Mathf.Abs(here.y - 2f) < .25f) aimed = new Vector2(.53f, 2f);
                    else if (Mathf.Abs(here.y - 6.8f) < .25f) aimed = new Vector2(.53f, 6.8f);
                    else continue;
                }
                var unit = spots.Keys.Where(t => (spots[t].x > 6f) == drop && Mathf.Abs(spots[t].z - here.y) < 1.1f).ToList();
                if (drop)
                {
                    foreach (var t in unit) Object.DestroyImmediate(t.gameObject);
                    continue;
                }
                var delta = d.TransformVector(new Vector3(aimed.Value.x - here.x, 0f, aimed.Value.y - here.y));
                foreach (var t in unit) t.position += delta;
                var table = unit.Single(t => t.name == "Booth_W_STable" || t.name == "Booth_W_NTable");
                var chair = unit.Single(t => t.name == "pub_chair");
                var edge = FrameBounds(table.gameObject, d).max.x;
                var chairEdge = FrameBounds(chair.gameObject, d).min.x;
                chair.position += d.TransformVector(Vector3.right * (edge + DiningSeatGap - chairEdge));
                Note(bench.gameObject, d, "pub_wall_bench");
                Note(table.gameObject, d, "pub_table");
                Note(chair.gameObject, d, "pub_chair");
                // P1AlphaContent 拆了西桌的胶囊碰撞，另放了一只按旧包围盒做的隐形盒：桌子挪，盒子跟着挪。
                if (Mathf.Abs(aimed.Value.y - 2.0f) < .01f)
                    foreach (var box in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (box.name == "West booth table collision") box.position += delta;
            }
        }

        /// <summary>琴位三锚点：Approach 沿用 Anchor_Piano（琴凳前、面朝琴键）；Seat 在琴凳面上、朝琴键；Exit 是琴凳前 0.9 m 的起身位。</summary>
        static void PianoAnchors(Transform piano)
        {
            var benchNode = Array.Find(piano.GetComponentsInChildren<Transform>(true), t => t.name == "Bench");
            if (benchNode == null) return;
            var bench = P1RoomAssets.Bounds(benchNode.gameObject);
            var approach = piano.Find(AnchorPiano);
            Vector3 foot = approach != null ? approach.position : bench.min;
            // α 的接近锚点贴着琴凳前沿，胶囊半径 0.22 m 会压进凳子。挪到凳前 0.55 m，站在琴键正前方。
            if (approach != null) approach.position = new Vector3(bench.center.x, foot.y, bench.min.z - .55f);
            foreach (var (name, point) in new[] { (AnchorPianoSeat, bench.center), (AnchorPianoExit, new Vector3(bench.center.x, foot.y, bench.min.z - .9f)) })
            {
                var anchor = piano.Find(name);
                if (anchor == null) { anchor = new GameObject(name).transform; anchor.SetParent(piano, true); }
                anchor.SetPositionAndRotation(point, approach != null ? approach.rotation : piano.rotation * Quaternion.Euler(0f, 180f, 0f));
            }
        }
    }
}
