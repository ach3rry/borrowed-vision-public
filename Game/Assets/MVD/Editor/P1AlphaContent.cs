using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #92 统一试玩的内容装配：把已完成的独立成果按「一个场景、一套实现」摆进 Town。
    ///
    /// 由 P1AlphaMainline.Run 在电话/连线/钢琴/酒馆门接好之后调用，只在正式图上加东西：
    ///   · 安东尼住宅（#97 走查版几何）——积木盒用 puzzles-content 的 BoxProjectionPuzzle，日记用 ItemDocumentData；
    ///   · 教堂（#97 可通行中殿）——替换旧壳体，石柱用 ColumnOrderPuzzle（统一 ID pillar.church），
    ///     内室门只认公共背包里的 item.church_key；
    ///   · 街心巨钟（#93 独立 Prefab）——维修面板挪到巨钟自带的 PanelAnchor；
    ///   · 酒馆报纸数独（puzzles-content 的 Sudoku4x4）、六件可读资料与结局漫画。
    /// 圣经由伊万赠送、只在背包里读；约伯的问题在主教的对话里，教堂里没有第二本书、也没有知识锁石座。
    ///
    /// 不重复实现任何谜题：场景里只实例化既定 Prefab/组件，答案、奖励与完成态都走各模块原有契约。
    /// 位置是「先能走通」的装配值，美术定稿后由正式美术替换，不写进 Docs 当最终布局。
    /// </summary>
    public static class P1AlphaContent
    {
        const string HousePrefab = "Assets/MVD/Prefabs/AlphaHouses/AnthonyResidence.prefab";
        const string ChurchPrefab = "Assets/MVD/Prefabs/AlphaChurch/ChurchNave.prefab";
        const string ClockPrefab = "Assets/Art/Environment/Architecture/TownClock/TownClockLandmark.prefab";
        const string DataDir = "Assets/MVD/Resources/Puzzles/";
        const string EnvMaterials = "Assets/Art/Environment/EnvKit/Materials/";

        // —— 装配位置（世界坐标）。都是在 LayoutB 现有空地上，未做美术修形。——
        // 安东尼住宅放下街东段南侧（x≥16 才是实心地），门朝街（局部入口在 -Z，转 180 后朝 +Z）。
        // 精细版进深 6.4 m，后墙必须贴住 Edge_S4/S5 的店面墙（z=-14.0），所以前脸从旧宅的 -9.8 前移到 -7.6；
        // 右边缘 26.25 保持旧宅门的街面位置（世界 x≈23.4），门仍对着同一条人行道。
        // 街道“P1 LayoutB street paving”铺到 z=-9.35（顶面 y=.07），会从住宅前 1.75 m 的玄关地面上方穿过；
        // 住宅整体抬到 .10，让室内木地板压过柏油面，同时门口只留 3 cm 台阶。
        static readonly Vector3 HouseAt = new Vector3(TownLayoutConfig.AnthonyDoor.x, 0.10f, TownLayoutConfig.AnthonyDoor.z);
        const float HouseYaw = 180f;
        // 教堂在广场北侧：入口朝南（局部 -Z），中殿向 +Z 延伸；不覆盖广场中心与巨钟。
        static readonly Vector3 ChurchAt = ChurchStep12Layout.Entrance;
        const float ChurchYaw = 0f;
        // 巨钟在广场东侧，钟面朝广场中心。
        public static readonly Vector3 ClockAt = new Vector3(TownLayoutConfig.ClockStand.x, 0.06f, TownLayoutConfig.ClockStand.z);
        const float ClockYaw = 0f;

        public const string RootName = "AlphaContentRoot";

        public sealed class Assembly
        {
            public PuzzleInventory Inventory;
            public PuzzleInventoryPanel Bag;
            public Keyring Keys;
            public List<AlphaMainlineFlow.ContentStation> Stations = new List<AlphaMainlineFlow.ContentStation>();
            public TownClockLandmark Clock;
        }

        /// <summary>把内容摆进当前打开的场景；返回装配层需要接线的东西。</summary>
        public static Assembly Apply(Transform root, PrototypeGameManager game, FirstPersonController player,
            GridLinePanel clockPanel)
        {
            var assembly = new Assembly();
            // 幂等：上一次装配出来的内容整根删掉，避免重复点击菜单叠出第二座房子/第二个盒子。
            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);
            var holder = new GameObject(RootName);
            holder.transform.SetParent(root, false);

            assembly.Inventory = holder.AddComponent<PuzzleInventory>();
            assembly.Bag = holder.AddComponent<PuzzleInventoryPanel>();
            assembly.Bag.Inventory = assembly.Inventory;
            assembly.Bag.View = player.View;
            assembly.Keys = holder.AddComponent<Keyring>();
            assembly.Keys.Inventory = assembly.Inventory;

            BuildHouse(holder.transform, game, assembly);
            BuildChurch(holder.transform, game, assembly);
            BuildClock(holder.transform, clockPanel, assembly);
            BuildTavern(holder.transform, assembly);
            return assembly;
        }

        // ————————————————————————————— 安东尼住宅 —————————————————————————————

        static void BuildHouse(Transform root, PrototypeGameManager game, Assembly assembly)
        {
            var house = Instantiate(HousePrefab, root, HouseAt, HouseYaw, "Alpha_AnthonyHouse");
            // 精细版前门是 Doors/FrontDoor；先按名字取，取不到再退回第一个门。
            var door = house.transform.Find("Doors/FrontDoor")?.GetComponent<HouseDoor>()
                ?? house.GetComponentInChildren<HouseDoor>(true);
            if (door == null) throw new InvalidOperationException("AnthonyResidence 缺少前门 HouseDoor，检查 AnthonyResidenceBuilder。");
            door.Game = game;
            door.PromptText = "开门";
            door.OpenAngle = 90f;
            // 门锁面板由 Prefab 自带（与实验室同一块），这里只接线，不再另摆一块。
            var lockPanel = house.transform.Find("Interactions/Front door line lock")?.GetComponent<GridLinePanel>();
            if (lockPanel == null) throw new InvalidOperationException("AnthonyResidence 缺少门口连线锁面板。");
            lockPanel.Label = "查看安东尼家的连线门锁";
            door.Latch = lockPanel;
            PrefabUtility.RecordPrefabInstancePropertyModifications(door);
            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation { Id = "grid.anthony", Grid = lockPanel, DoorToUnlock = door });

            var box = house.GetComponentInChildren<BoxProjectionPuzzle>(true);
            if (box == null) throw new InvalidOperationException("AnthonyResidence 里没有积木盒（应是 BoxProjectionPuzzle，不是数独）。");
            var diary = FindDeep(house.transform, "Alpha_Diary");
            var diaryExamine = diary != null ? diary.GetComponent<ItemExamine>() : null;
            if (diaryExamine == null) throw new InvalidOperationException("AnthonyResidence 缺少日记（ItemExamine）。");

            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation
            {
                Id = "box.anthony",
                Panel = box,
                Fov = 52f,
                EnableOnSolved = diary.gameObject,   // 盒解开后日记才出现
            });
            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation
            {
                Id = "doc.diary",
                Panel = diaryExamine,
                ClueId = "clue.box_projection",      // 读到日记才揭示教堂钥匙盒的目标
            });
            DressResidenceEntrance(house.transform);
        }

        /// <summary>精细版自带屋顶、壁纸和家具，这里只补门口的招牌、灯和落水管。</summary>
        static void DressResidenceEntrance(Transform house)
        {
            var oak = Finish("Env_Wood_Dark");
            void Trim(string label, Vector3 size, float x, float y, float z) =>
                BVBuilder.Box(label, size, house.TransformPoint(new Vector3(x, y, z)), oak, house, HouseYaw, false);
            foreach (float x in new[] { 2.308f, 3.392f })
            {
                Trim("Entrance casing", new Vector3(.096f, 2.15f, .064f), x, 1.075f, -.029f);
                Trim("Entrance plinth", new Vector3(.116f, .21f, .088f), x, .105f, -.04f);
            }
            Trim("Entrance lintel", new Vector3(1.18f, .126f, .076f), 2.85f, 2.211f, -.034f);
            Trim("Entrance drip cap", new Vector3(1.26f, .036f, .133f), 2.85f, 2.292f, -.062f);
            Trim("Entrance sill", new Vector3(1.01f, .035f, .11f), 2.85f, .0175f, -.055f);
            BVBuilder.PointLight("Anthony entrance fill", house.TransformPoint(new Vector3(2.85f, 2.02f, -.62f)),
                "#FFD4A5", 3.4f, 1.5f, true, house);
            var drain = Instantiate("Assets/Art/Environment/Industrial/DrainSet.prefab", house,
                house.TransformPoint(new Vector3(8.2f, 0f, -.25f)), HouseYaw, "House rainwater pipe");
            drain.transform.localScale = Vector3.one * .73f;
            foreach (var collider in drain.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }

        // ————————————————————————————— 教堂 —————————————————————————————

        static void BuildChurch(Transform root, PrototypeGameManager game, Assembly assembly)
        {
            // 旧教堂壳体在这里被真正可通行的中殿替换：不叠两套壳体和碰撞。
            var old = GameObject.Find("LayoutB_Church");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var church = Instantiate(ChurchPrefab, root, ChurchAt, ChurchYaw, "Alpha_ChurchNave");
            DressChurch(church.transform);

            var columns = church.GetComponentInChildren<ColumnOrderPuzzle>(true);
            if (columns == null) throw new InvalidOperationException("ChurchNave 缺少 ColumnOrderPuzzle。");
            ChurchStep12Layout.ArrangeColumns(columns);
            foreach (var bench in church.GetComponentsInChildren<Transform>(true))
            {
                if (bench.name != "Pew_R_09" && bench.name != "Pew_L_09") continue;
                bench.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bench.gameObject);
            }
            columns.PuzzleId = "pillar.church";
            columns.Game = game;
            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation { Id = "pillar.church", Columns = columns });
            // 柱子顺序仍是 #77 的候选（未由策划确认），不改数据，只统一 ID。

            var innerDoor = church.GetComponentInChildren<HouseDoor>(true);
            if (innerDoor == null) throw new InvalidOperationException("ChurchNave 缺少内室门 HouseDoor。");
            innerDoor.Game = game;
            innerDoor.Keys = assembly.Keys;
            innerDoor.KeyId = "item.church_key";       // 与钥匙盒奖励同一 ID，不另存第二份钥匙状态
            innerDoor.PromptText = "推开内室的门";
            innerDoor.RequiredEvent = AlphaStoryDirector.OutroKey("church.key");
            PrefabUtility.RecordPrefabInstancePropertyModifications(innerDoor);

            // 钥匙盒、圣经、结局漫画都由教堂 Prefab 自带（P1ChurchNave.Contents），这里只接线。
            var box = church.GetComponentInChildren<BoxProjectionPuzzle>(true);
            if (box == null) throw new InvalidOperationException("ChurchNave 缺少钥匙盒 BoxProjectionPuzzle。");
            box.PuzzleId = "box.church_key";
            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation
            {
                Id = "box.church_key",
                Panel = box,
                RewardId = box.Data.RewardId,
            });
            if (box.Data.RewardId != innerDoor.KeyId)
                throw new InvalidOperationException("教堂钥匙盒与内室门的钥匙 ID 必须一致。");

            var comic = church.GetComponentInChildren<EndingComic>(true);
            if (comic != null)
                assembly.Stations.Add(new AlphaMainlineFlow.ContentStation { Id = "comic.ending", Comic = comic });
        }

        // ————————————————————————————— 巨钟 —————————————————————————————

        static void BuildClock(Transform root, GridLinePanel clockPanel, Assembly assembly)
        {
            // 巨钟的指针挂在内嵌的 FBX 上：模型晚于 Prefab 导入时，旧引用会短暂变空。
            // 装进正式图前强制重导一次，保证机芯零件都解析出来（否则只能看到空钟面）。
            var clock = Instantiate(ClockPrefab, root, ClockAt, ClockYaw, "Alpha_TownClock");
            assembly.Clock = clock.GetComponent<TownClockLandmark>();
            if (assembly.Clock == null) throw new InvalidOperationException("TownClockLandmark.prefab 缺少 TownClockLandmark 组件。");
            if (assembly.Clock.HourHand == null || assembly.Clock.MinuteHand == null)
                Debug.LogWarning("[AlphaContent] 巨钟指针引用为空：钟面不会走字，检查 TownClockLandmark.prefab 的内嵌模型引用。");

            // 维修面板挪到巨钟自带的检修位：面板与机芯是同一件东西，不再放一块孤立的板。
            var anchor = assembly.Clock.PanelAnchor;
            if (anchor == null || clockPanel == null) return;
            var stance = assembly.Clock.PlayerStand != null ? assembly.Clock.PlayerStand.position : anchor.position - clock.transform.forward;
            var outward = stance - anchor.position;
            outward.y = 0f;
            outward.Normalize();
            clockPanel.transform.SetParent(anchor, true);
            clockPanel.transform.SetPositionAndRotation(anchor.position + outward * .36f + Vector3.up * .15f,
                Quaternion.LookRotation(-outward, Vector3.up));
            BVBuilder.Box("Clock panel bracket", new Vector3(.42f, .22f, .39f),
                anchor.position + outward * .16f + Vector3.up * .15f,
                Finish("Env_Iron_Black"), clock.transform, ClockYaw, false);
            BVBuilder.PointLight("Clock panel task light", clockPanel.transform.position + outward * .37f + Vector3.up * .77f,
                "#F5D2A4", 2.1f, 1.8f, true, clock.transform);
            assembly.Clock.SetDialTime(8, 0);
        }

        // ————————————————————————————— 酒馆 —————————————————————————————

        static void BuildTavern(Transform root, Assembly assembly)
        {
            var hall = GameObject.Find("P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("找不到成品酒馆容器 P0_BasementBar。");
            var anchor = FindDeep(hall.transform, P1TavernInterior.AnchorNewspaper);
            if (anchor == null) throw new InvalidOperationException("酒馆缺少 " + P1TavernInterior.AnchorNewspaper);

            var data = Load<Sudoku4x4Data>("Sudoku_Newspaper");
            if (data == null) throw new FileNotFoundException("缺少报纸数独数据，先运行 Build Puzzle Content。");

            var table = FindDeep(hall.transform, "Booth_W_STable");
            if (table == null) throw new InvalidOperationException("酒馆缺少西南卡座的桌子。");
            var capsule = table.GetComponent<CapsuleCollider>();
            if (capsule != null) UnityEngine.Object.DestroyImmediate(capsule);
            var bounds = P1RoomAssets.Bounds(table.gameObject);
            float tableTop = bounds.max.y;
            BVBuilder.Box("West booth table collision", new Vector3(bounds.size.x, tableTop - bounds.min.y, bounds.size.z),
                new Vector3(bounds.center.x, (bounds.min.y + tableTop) * .5f, bounds.center.z),
                Finish("Env_Wood_Warm"), root).GetComponent<Renderer>().enabled = false;

            // 吧台上已有同一题面的实体报纸，沿它的锚点放交互组件。
            var prop = new GameObject("Alpha_NewspaperSudoku");
            prop.transform.SetParent(root, false);
            prop.transform.position = anchor.position + Vector3.up * .012f;
            prop.transform.rotation = anchor.rotation;
            var collider = prop.AddComponent<BoxCollider>();
            collider.size = new Vector3(.39f, .18f, .31f);
            collider.center = new Vector3(0f, .085f, 0f);
            var puzzle = prop.AddComponent<Sudoku4x4Puzzle>();
            puzzle.Data = data;
            puzzle.Label = data.Label;
            puzzle.PuzzleId = data.PuzzleId;
            var speaker = prop.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .4f;
            puzzle.Speaker = speaker;

            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation
            {
                Id = "sudoku.tavern",
                Panel = puzzle,
            });

            var door = hall.GetComponentInChildren<TavernDoor>();
            var lockAnchor = FindDeep(door.transform, P1TavernInterior.AnchorDoorLock);
            if (lockAnchor == null) throw new InvalidOperationException("酒馆缺少门锁锚点。");
            // 门板上的铁箍比锁面更靠外，面板贴门会把两条铜带压在格线上；整体向玩家方向挪 5.5cm。
            var outward = Quaternion.Euler(0f, lockAnchor.eulerAngles.y + 180f, 0f) * Vector3.back * .055f;
            var lockPanel = PlaceGrid("TavernLineLock", root, lockAnchor.position + outward,
                lockAnchor.eulerAngles.y + 180f, .46f);
            // 面板原来放在 root 上：门一开，它就悬在门洞正中，玩家推门进来会撞在一块看不见的铜板上。
            // 锚点本来就在门扇上（+Z 朝门外读面板的人），挂过去，开门时随门扇一起让开。
            lockPanel.transform.SetParent(lockAnchor, true);
            lockPanel.ViewAnchor.localPosition = new Vector3(0f, .14f, -2.75f);
            lockPanel.ViewAnchor.LookAt(lockPanel.Face);
            lockPanel.Label = "查看酒馆铜板门锁";
            assembly.Stations.Add(new AlphaMainlineFlow.ContentStation { Id = "grid.tavern", Grid = lockPanel, HideGridOnSolved = true });
        }

        static GridLinePanel PlaceGrid(string asset, Transform parent, Vector3 at, float yaw, float scale)
        {
            var instance = Instantiate("Assets/Art/Props/GridLinePanels/" + asset + ".prefab", parent, at, yaw, asset);
            instance.transform.localScale = Vector3.one * scale;
            var panel = instance.GetComponent<GridLinePanel>();
            panel.HandleEscape = false;
            return panel;
        }

        static Material Finish(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(EnvMaterials + name + ".mat");
            if (material == null) throw new FileNotFoundException(EnvMaterials + name + ".mat");
            return material;
        }

        static void DressResidence(Transform house)
        {
            var plaster = Finish("Env_Plaster_Exterior");
            foreach (Transform part in house)
                if ((part.name.StartsWith("Wall_S", StringComparison.Ordinal) ||
                    part.name == "Wall_E" || part.name.StartsWith("Porch_Wall", StringComparison.Ordinal)) &&
                    part.TryGetComponent<MeshRenderer>(out var renderer))
                    renderer.sharedMaterial = plaster;
            var slate = Finish("Env_Roof_Slate");
            foreach (int side in new[] { -1, 1 })
            {
                var roof = BVBuilder.Box("Slate roof", new Vector3(3.74f, .14f, 4.72f),
                    house.TransformPoint(new Vector3(.10f + side * 1.69f, 3.45f, 2.07f)), slate, house, collision: false);
                roof.transform.rotation = house.rotation * Quaternion.Euler(0, 0, -side * 22f);
            }
            var stone = Finish("Env_Stone_Grey");
            BVBuilder.Box("Street foundation course", new Vector3(4.6f, .35f, .12f),
                house.TransformPoint(new Vector3(.91f, .175f, -.22f)), stone, house, collision: false);
            var drain = Instantiate("Assets/Art/Environment/Industrial/DrainSet.prefab", house,
                house.TransformPoint(new Vector3(2.86f, 0f, -.19f)), HouseYaw, "House rainwater pipe");
            drain.transform.localScale = Vector3.one * .73f;
            foreach (var collider in drain.GetComponentsInChildren<Collider>()) collider.enabled = false;
            ReuseResidentialFurniture(house);
            BVBuilder.PointLight("Bookcase lamp fill", house.TransformPoint(new Vector3(-2.15f, 1.85f, 1.22f)),
                "#F2BD82", 1.45f, 2.65f, true, house);
            BVBuilder.PointLight("Anthony entrance fill", house.TransformPoint(new Vector3(-1.9f, 2.15f, -1.65f)),
                "#FFD4A5", 3.9f, 2.2f, true, house);
        }

        static void ReuseResidentialFurniture(Transform house)
        {
            const string path = "Assets/Art/Environment/Residences/AntonyHouse/AntonyHouse.prefab";
            var source = Instantiate(path, null, Vector3.zero, 0f, "Antony furniture source");
            try
            {
                var renderers = source.GetComponentsInChildren<MeshRenderer>(true);
                CopyGroup("Antony oak bookcase", "Shelf_", new Vector3(-2.81f, 0f, 1.35f), 180f,
                    "Antony_ShelfBack", "Antony_ShelfBoard", "Antony_ShelfSide", "Antony_Book");
                var head = Array.Find(renderers, part => part.name == "Antony_Headboard");
                var frame = Array.Find(renderers, part => part.name == "Antony_BedFrame");
                if (head == null || frame == null) throw new InvalidOperationException("AntonyHouse 缺少可复用的床架或床头。");
                float bedTurn = head.bounds.center.z > frame.bounds.center.z ? 180f : 0f;
                CopyGroup("Antony furnished bed", "Bed_", new Vector3(2.55f, 0f, 1.60f), bedTurn,
                    "Antony_BedFrame", "Antony_BedPost", "Antony_Headboard", "Antony_HeadPanel", "Antony_Mattress",
                    "Antony_Blanket", "Antony_Fringe", "Antony_Pillow");

                void CopyGroup(string name, string oldPrefix, Vector3 feet, float yaw, params string[] prefixes)
                {
                    var parts = Array.FindAll(renderers, part => Array.Exists(prefixes,
                        prefix => part.name.StartsWith(prefix, StringComparison.Ordinal)));
                    if (parts.Length == 0) throw new InvalidOperationException("AntonyHouse 缺少 " + name);
                    var bounds = parts[0].bounds;
                    foreach (var part in parts) bounds.Encapsulate(part.bounds);
                    var origin = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    var holder = new GameObject(name).transform;
                    holder.SetParent(house, false);
                    holder.SetLocalPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
                    foreach (var part in parts)
                    {
                        var mesh = new GameObject(part.name);
                        mesh.transform.SetParent(holder, false);
                        mesh.transform.SetLocalPositionAndRotation(part.transform.position - origin, part.transform.rotation);
                        mesh.transform.localScale = part.transform.lossyScale;
                        mesh.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                        mesh.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
                    }

                    // 原通路、地板和碰撞沿用已验证的单层屋；关闭同一位置的原家具外观。
                    foreach (Transform child in house)
                        if (child.name.StartsWith(oldPrefix, StringComparison.Ordinal) && child.TryGetComponent<MeshRenderer>(out var old))
                            old.enabled = false;
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        static void DressChurch(Transform church)
        {
            if (church.Find(ChurchStep12Layout.ArchitectureName)) return;
            var masonry = P1FiveActFinishes.Finish("AlphaNaveMasonry", EnvMaterials + "Env_Stone_OldMasonry.mat",
                "#A7A39A", .25f, new Vector2(4f, 4f));
            var stone = Finish("Env_Stone_Grey");
            foreach (Transform part in church)
            {
                if (!part.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                if (part.name.StartsWith("Wall_", StringComparison.Ordinal) ||
                    part.name.StartsWith("Porch_Wall", StringComparison.Ordinal))
                    renderer.sharedMaterial = masonry;
                else if (part.name.StartsWith("Floor_", StringComparison.Ordinal))
                    renderer.sharedMaterial = stone;
            }
            church.Find("Pews").gameObject.SetActive(false);
            const string furnishings = "Assets/Art/Props/ChurchKit/";
            for (int row = 0; row < 7; row++)
                foreach (int side in new[] { -1, 1 })
                    Instantiate(furnishings + "ChurchPew.prefab", church,
                        church.TransformPoint(new Vector3(side * 3.4f, 0f, -11f + row * 1.75f)), 0f, "Nave pew");
            foreach (int side in new[] { -1, 1 })
            {
                var at = church.TransformPoint(new Vector3(side * 3.6f, 0f, 2.5f));
                Instantiate(furnishings + "CandleStand.prefab", church, at, 0f, "Nave candle stand");
                // 烛台原来只有 1.65 m 射程、4.7 强度，整条中殿是全黑的；提到能照到两排长椅的距离。
                BVBuilder.PointLight("Nave candle light", at + Vector3.up * 1.7f, "#E5B575", 7.2f, 4.4f, true, church);
            }
        }


        // ————————————————————————————— 工具 —————————————————————————————

        static T Load<T>(string assetName) where T : ScriptableObject =>
            AssetDatabase.LoadAssetAtPath<T>(DataDir + assetName + ".asset");

        static GameObject Instantiate(string prefabPath, Transform parent, Vector3 world, float yaw, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new FileNotFoundException("缺少 Prefab：" + prefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = name;
            instance.transform.position = world;
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return instance;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child;
            return null;
        }
    }
}
