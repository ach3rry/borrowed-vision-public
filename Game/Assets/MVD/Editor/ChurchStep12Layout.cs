using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Group9.MVD.ProceduralFire;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>Step12 施工局部坐标。正式场景只在教堂根上应用一次世界坐标。</summary>
    static partial class ChurchStep12Layout
    {
        internal static readonly Vector3 Entrance = new(TownLayoutConfig.ChurchEntrance.x, .51f, TownLayoutConfig.ChurchEntrance.z);
        internal const string ArchitectureName = "Step12 architecture";
        const string Kit = "Assets/Art/Props/ChurchKit/";
        const string DressingName = "Step12 furnishings";
        internal static readonly Vector3 BishopNave = new(2.35f, 0f, 16.55f);
        static readonly Vector3 BishopPrayer = new(-1.65f, Platform, InnerWallZ + 2.3f);
        static readonly Vector3 FerrymanRest = new(.95f, Platform, InnerWallZ + 3f);
        const float BoxZ = GateZ + .225f + 1.75f;
        static readonly List<(Mesh mesh, Material material)> MeshParts = new();

        [MenuItem("Tools/Group 9/P1/Apply Step12 Church to LayoutB")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var prefab = PrefabUtility.LoadPrefabContents(P1ChurchNave.PrefabPath);
            try
            {
                Configure(prefab.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, P1ChurchNave.PrefabPath))
                    throw new IOException("无法保存 Step12 教堂 Prefab。");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var layout = GameObject.Find(BVBuilder.RootName + "/LayoutB").transform;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var church = flow.transform.Find("AlphaContentRoot/Alpha_ChurchNave");
            if (!church || !church.Find(ArchitectureName)) throw new InvalidOperationException("正式小镇缺 Step12 教堂实例。");
            foreach (var part in church.Cast<Transform>().Where(part => part.name is "Nave pew" or "Nave candle stand" or "Nave candle light" or "教堂").ToArray())
                if (PrefabUtility.IsAddedGameObjectOverride(part.gameObject)) Object.DestroyImmediate(part.gameObject);
            var oldArt = GameObject.Find(P1FullArtUpgrade.RootName + "/Church_CC0_Upgrades");
            if (oldArt) Object.DestroyImmediate(oldArt);

            church.SetPositionAndRotation(Entrance, Quaternion.identity);
            PrefabUtility.RecordPrefabInstancePropertyModifications(church);
            FitStory(church);
            P1TownLayoutB.FitFlatStreet(layout);
            var streetArt = GameObject.Find(P1FullArtUpgrade.RootName + "/Town_P0_Overhaul");
            if (streetArt) P1FullArtUpgrade.ClearChurchBackdrop(streetArt.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存正式小镇教堂布局。");
            FitStandalone();
            AssetDatabase.SaveAssets();
            Debug.Log("[Church] STEP12_LAYOUT_SAVED");
        }

        static void FitStandalone()
        {
            var scene = EditorSceneManager.OpenScene(P1ChurchNave.ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            game.FallSafePoint = P1ChurchNave.Spawn;
            game.RespawnPoint = P1ChurchNave.Spawn;
            game.Player.transform.SetPositionAndRotation(P1ChurchNave.Spawn, Quaternion.identity);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存教堂测试场出生点。");
        }

        internal static void Configure(Transform church)
        {
            bool previous = church.Find(ArchitectureName);
            if (previous)
                foreach (string name in new[] { ArchitectureName, DressingName }) Delete(church.Find(name));
            if (!previous) MoveLegacyFurnishings(church);
            var puzzle = church.GetComponentInChildren<ColumnOrderPuzzle>(true);
            ArrangeColumns(puzzle);
            var barrier = church.GetComponentInChildren<ChurchBarrier>(true);
            foreach (var renderer in barrier.Grate.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = ChurchMaterial("Iron");
            var door = church.GetComponentInChildren<HouseDoor>(true);
            door.OpenAngle = -96f;
            var leaf = door.transform.Find("InnerDoor_Leaf");
            leaf.localScale = new Vector3(1.84f, 2.81f, .14f);
            // 门扇底边抬到门槛顶面（y .32）之上 1 cm，旧值 1.42 会让门扇下半截插进门槛和地板。
            leaf.localPosition = new Vector3(.95f, 1.495f, 0f);
            var comic = church.Find("EndingComicFrame");
            comic.localPosition = new Vector3(2.54f, 1.70f, 24.08f);
            comic.localRotation = Quaternion.Euler(0f, 90f, 0f);
            // 幂等：门框必须贴住扩容后的内室前墙。门扇是由 HouseDoor 打开的，位置归 door 组件管；
            // 这里只把门洞（Pivot/Jamb/Lintel/Threshold/Hinge）按绝对 z 对齐到 InnerWallZ，重跑多少次都对。
            FitDoorToInnerWall(church);
            // 幂等：雕像底座原来摞了 Base + Plinth + CarveStatue 自带 pedestal 三层，
            // 中间的 Plinth(y≈1.0) 同时插进上下两层造成穿模。删掉它，Base 顶面正好接住 pedestal 底面。
            Delete(church.Find("Statue_Plinth"));
            // 幂等：铭文石板原先压在雕屏与尖拱上穿模，移到圣坛屏左侧干净的墙面上，并重做外观（深石面/铜框/暖金字）。
            var plaque = church.Find("RiddlePlaque");
            if (plaque)
            {
                plaque.localPosition = new Vector3(-3.55f, 1.72f, 20.0f);
                P1ChurchNave.BuildPlaqueArt(plaque, Need<Material>("Assets/Art/PBR/Proc/Proc_ChurchBronze.mat"));
                var plaqueAnchor = church.Find("Anchor_RiddlePlaque");
                if (plaqueAnchor) plaqueAnchor.localPosition = new Vector3(-3.55f, .24f, 18.95f);
            }

            BuildArchitecture(church);
            var area = Node(church, DressingName, Vector3.zero);
            CarveStatue(church.Find("Statue"));
            DressInterior(area, church);
            BuildLighting(area);
            SaveSurfaces(church.Find(ArchitectureName));
            FitInterior(church);
        }

        internal static void ArrangeColumns(ColumnOrderPuzzle puzzle)
        {
            for (int i = 0; i < puzzle.Columns.Length; i++)
            {
                var column = puzzle.Columns[i].transform;
                // 中间两柱为祭坛背后留出通道，外侧两柱位于雕花屏前。
                float setback = i == 1 || i == 2 ? .34f : .57f;
                column.localPosition = new Vector3((i - 1.5f) * 1.82f, Platform, GateZ - setback);
                var relic = column.Cast<Transform>().Single(t => t.name.StartsWith("Relic ") &&
                    !t.name.StartsWith("Relic plinth"));
                relic.localRotation = Quaternion.Euler(0f, (i == 2 ? 90f : 0f) + (i - 1.5f) * 10f, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(relic);
                if (PrefabUtility.IsPartOfPrefabInstance(column))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(column);
            }
        }

        static void AlignInnerRoom(Transform church)
        {
            void Depth(Transform t, float z)
            {
                var p = t.localPosition;
                t.localPosition = new Vector3(p.x, p.y, z);
            }
            foreach (string name in new[] { "Statue", "Statue_Base", "Anchor_Statue" })
                Depth(church.Find(name), InnerWallZ + 4.55f);
            foreach (string name in new[] { "Anchor_PlayerView", "Anchor_InnerRoom" })
                Depth(church.Find(name), InnerWallZ + 1.3f);
            foreach (string name in new[] { "BishopExit", "Anchor_BishopExit", "Anchor_PerformanceExit" })
                Depth(church.Find(name), InnerWallZ - .35f);
            Depth(church.Find("Anchor_InnerDoor"), InnerWallZ - 1.1f);
            Depth(church.Find("Ouroboros lintel relief"), InnerWallZ - .36f);
            Depth(church.Find("EndingComicFrame"), InnerWallZ + 2.08f);
            var tableau = church.GetComponentInChildren<InnerRoomTableau>(true);
            Depth(tableau.transform, InnerWallZ + 2.67f);
            tableau.Bishop.localPosition = church.Find("Anchor_BishopPrayer").localPosition = BishopPrayer;
            tableau.Ferryman.localPosition = church.Find("Anchor_FerrymanReveal").localPosition = FerrymanRest;
            foreach (string name in new[] { "Alpha_ChurchKeyBox", "Anchor_KeyBoxSlot", "Anchor_KeyBoxInteract" })
                Depth(church.Find(name), BoxZ);
            var area = church.Find(DressingName);
            Depth(area.Find("Key box table top"), BoxZ);
            void Rows(Transform parent, string name, int perRow, float centre, float halfGap)
            {
                var parts = parent.Cast<Transform>().Where(t => t.name == name)
                    .OrderByDescending(t => t.localPosition.z).Take(2 * perRow).ToArray();
                if (parts.Length != perRow * 2) throw new InvalidOperationException(name + " 数量不足");
                for (int i = 0; i < parts.Length; i++)
                    Depth(parts[i], centre + (i < perRow ? halfGap : -halfGap));
            }
            Rows(area, "Key box table leg", 2, BoxZ, .18f);
            Rows(area, "Inner votive fire", 4, InnerWallZ + 4.3f, .35f);
            foreach (Transform part in area)
            {
                switch (part.name)
                {
                    case "Statue cool key": Depth(part, InnerWallZ + 2.9f); break;
                    case "Statue face fill": Depth(part, InnerWallZ + 2.55f); break;
                    case "Ferryman rim": Depth(part, InnerWallZ + 3.9f); break;
                    case "Votive group": Depth(part, InnerWallZ + 4.3f); break;
                }
            }
            var fill = area.Find("Key box fill");
            fill.localPosition = new Vector3(2.02f, 1.89f, BoxZ - .38f);
            fill.GetComponent<Light>().intensity = 1.65f;
        }

        /// <summary>把内室门洞（不含门扇）按绝对坐标贴到扩容后的内室前墙上，消除门与墙之间的裂缝。</summary>
        static void FitDoorToInnerWall(Transform church)
        {
            // 旧内室墙 z=22 时，门洞主体在 z=22.32，两侧铰链在 z=22.22。
            const float oldWall = 22f;
            float wallZ = InnerWallZ;
            // 新内室前墙厚 0.55（后表面 wallZ + .275）。门框/门套绝对定位，重跑幂等：
            // 木门套整个挪到墙后一侧并外扩 2 cm（内沿 x=±0.97），不再和门洞侧壁 x=±0.95 共面；
            // 门楣同步后移；合页贴到新门套内沿；门槛仍骑在墙厚中间。
            foreach (var part in church.Cast<Transform>())
            {
                if (!part.name.StartsWith("InnerDoor_", StringComparison.Ordinal)) continue;
                // 门扇/铆钉/横板属于 door 节点，位置由 HouseDoor 与 leaf 摆位负责，不要覆盖。
                if (part.name is "InnerDoor_Leaf" || part.name.StartsWith("InnerDoor_Plank", StringComparison.Ordinal)
                    || part.name.StartsWith("InnerDoor_Stud", StringComparison.Ordinal)) continue;
                switch (part.name)
                {
                    case "InnerDoor_JambL": part.localPosition = new Vector3(-1.06f, 1.69f, wallZ + .395f); break;
                    case "InnerDoor_JambR": part.localPosition = new Vector3(1.06f, 1.69f, wallZ + .395f); break;
                    case "InnerDoor_Lintel": part.localPosition = new Vector3(0f, 3.25f, wallZ + .395f); break;
                    case "InnerDoor_Threshold": part.localPosition = new Vector3(0f, .28f, wallZ + .32f); break;
                    case "InnerDoor_HingeL": part.localPosition = new Vector3(-.95f, 2.84f, wallZ + .295f); break;
                    case "InnerDoor_HingeR": part.localPosition = new Vector3(-.95f, .84f, wallZ + .295f); break;
                    case "InnerDoor_Handle": break;
                    default:
                        // 旧门洞残留件同样按旧墙偏移平移（保持原行为）。
                        var p = part.localPosition;
                        float oldZ = p.z;
                        if (oldZ >= oldWall - .5f && oldZ <= oldWall + .6f)
                            part.localPosition = new Vector3(p.x, p.y, wallZ + (oldZ - oldWall));
                        break;
                }
            }
            // 门的交互锚点同步移到门洞前，避免玩家站在墙里开门。
            var anchor = church.Find("Anchor_InnerDoor");
            if (anchor) anchor.localPosition = new Vector3(0f, .24f, wallZ - 1.1f);
        }

        static void MoveLegacyFurnishings(Transform church)
        {
            string[] obsolete = { "Floor_", "Roof_", "Wall_", "Entry_", "Porch_", "Screen_", "Pilaster_", "Beam_", "Ceiling_",
                "Chancel_Wall_", "Inner_Wall_", "Inner_Wainscot_", "Inner_Front_", "Inner_North", "Inner_Niche_Back", "Dais", "Light_" };
            foreach (var part in church.Cast<Transform>().ToArray())
            {
                if (part.name == "Pews" || part.name == "Lectern_Book" || obsolete.Any(prefix => part.name.StartsWith(prefix, StringComparison.Ordinal)))
                    Delete(part);
                else if (part.name.StartsWith("Altar_", StringComparison.Ordinal) || part.name.StartsWith("Cross_", StringComparison.Ordinal)
                    || part.name.StartsWith("Candle_Stick", StringComparison.Ordinal) || part.name is "Candle_-1" or "Candle_1")
                    part.localPosition += new Vector3(0f, -.36f, 10.45f);
                else if (part.name is "Lectern_Stem" or "Lectern_Slope") Delete(part);
                else if (part.name.StartsWith("InnerDoor_", StringComparison.Ordinal))
                    // 门框原本贴着旧内室墙（z≈22）；内室后移后必须跟着新前墙 InnerWallZ 走，否则门和中墙之间裂开一道缝。
                    part.localPosition += new Vector3(0f, .24f, 12.5f + (InnerWallZ - 22f));
            }

            var puzzle = church.GetComponentInChildren<ColumnOrderPuzzle>(true);
            var barrier = puzzle.Barrier;
            barrier.transform.localPosition = new Vector3(0f, Platform, GateZ);
            barrier.Grate.localPosition = Vector3.zero;
            barrier.Grate.localScale = new Vector3(.70f, 1.08f, 1f);
            barrier.Lift = 2.92f;
            var blocker = (BoxCollider)barrier.Blocker;
            blocker.center = new Vector3(0f, 1.4f, 0f);
            blocker.size = new Vector3(3.32f, 2.8f, .16f);

            Move(church, "RiddlePlaque", new Vector3(-3.55f, 1.72f, 20.0f));
            Move(church, "Alpha_ChurchKeyBox", new Vector3(2.65f, 1.09f, 20.55f));
            Move(church, "Ouroboros lintel relief", new Vector3(0f, 3.76f, 21.64f));
            Move(church, "Statue_Base", new Vector3(0f, .65f, 26.55f));
            church.Find("Statue_Base").localScale = new Vector3(1.55f, .82f, 1.10f);
            Delete(church.Find("Statue_Plinth"));
            Move(church, "Statue", new Vector3(0f, 1.06f, 26.55f));
            church.Find("Statue").localScale = Vector3.one * (2.25f / 1.92f);

            var tableau = church.GetComponentInChildren<InnerRoomTableau>(true);
            tableau.transform.localPosition = new Vector3(0f, 1.60f, 24.67f);
            tableau.GetComponent<BoxCollider>().size = new Vector3(5.25f, 2.55f, 4.78f);
            tableau.Bishop.localPosition = BishopPrayer;
            tableau.Ferryman.localPosition = FerrymanRest;
            tableau.BishopExit.localPosition = new Vector3(0f, Platform, 21.65f);

            foreach (var (name, at) in new (string, Vector3)[]
            {
                ("Road", new(0f, -.45f, -6f)), ("Entry", new(0f, 0f, 1.2f)), ("NaveCenter", new(0f, 0f, 11f)),
                ("BishopTalk", new(.6f, 0f, 17.1f)), ("Bible", new(-1.45f, 0f, 17.1f)), ("Screen", new(0f, .24f, 20.25f)),
                ("ColumnPuzzle", new(0f, .24f, 19.5f)), ("Altar", new(0f, .24f, 18.55f)), ("RiddlePlaque", new(-3.55f, .24f, 18.95f)),
                ("KeyBoxSlot", new(2.65f, 1.09f, 20.55f)), ("KeyBoxInteract", new(2.05f, .24f, 20.55f)),
                ("InnerDoor", new(0f, .24f, 21.15f)), ("InnerRoom", new(0f, .24f, 23.3f)), ("PlayerView", new(0f, .24f, 23.3f)),
                ("Statue", new(0f, .24f, 26.55f)), ("BishopPrayer", BishopPrayer), ("BishopExit", new(0f, .24f, 21.65f)),
                ("PerformanceExit", new(0f, .24f, 21.65f)), ("FerrymanReveal", FerrymanRest)
            })
            {
                var anchor = church.Find("Anchor_" + name);
                if (anchor) anchor.localPosition = at;
                else Node(church, "Anchor_" + name, at);
            }

            foreach (var part in church.Cast<Transform>().Where(part => part.name is "Candle_Base" or "Candle_Stem" or "Candle_Pan" or "Candle_Wax").ToArray())
            {
                float side = Mathf.Sign(part.localPosition.x);
                part.localPosition = new Vector3(side * 4.85f, part.localPosition.y, 16.8f);
            }
            foreach (var fire in church.GetComponentsInChildren<ProceduralFireController>(true).Where(fire => fire.gameObject.name.StartsWith("Church candle fire ", StringComparison.Ordinal)))
            {
                var at = fire.transform.localPosition;
                fire.transform.localPosition = at.z < 10f ? at + new Vector3(0f, -.36f, 10.45f) : new Vector3(Mathf.Sign(at.x) * 4.85f, at.y, 16.8f);
            }
        }

        static void DressInterior(Transform area, Transform church)
        {
            var wood = ChurchMaterial("Door_Oak");
            var dark = BVBuilder.PbrMat("#3C3029", .26f);
            var trim = ChurchMaterial("Stone_DressedEdges");
            foreach (int side in new[] { -1, 1 })
            {
                var at = new Vector3(side * 2.10f, .24f, 19.75f);
                Box(area, "Reredos carved panel", at + Vector3.up * 1.35f, new Vector3(.65f, 2.7f, .35f), wood);
                ArchBorder(area, at + new Vector3(0f, .28f, -.18f), Quaternion.identity, .48f, 2.19f, .047f, dark);
                Box(area, "Reredos stone base", at + Vector3.up * .09f, new Vector3(.72f, .18f, .39f), trim);
            }
            Box(area, "Key box table top", new Vector3(2.65f, 1.05f, 20.55f), new Vector3(.48f, .08f, .48f), wood);
            foreach (float x in new[] { 2.47f, 2.83f })
                foreach (float z in new[] { 20.37f, 20.73f })
                    Box(area, "Key box table leg", new Vector3(x, .63f, z), new Vector3(.069f, .78f, .069f), dark);
            AddChancelFurniture(area, wood, dark);
            DressSideAisles(area, church.Find("Statue"));
            AddChandelier(area, 8.5f, 200);
            AddChandelier(area, 13.5f, 220);
            AddCandles(area);
        }

        static void AddChancelFurniture(Transform area, Material wood, Material dark)
        {
            var seat = new Vector3(5.15f, Platform, 18.8f);
            Box(area, "Bishop chair oak pedestal", seat + Vector3.up * .21f, new Vector3(.77f, .42f, .63f), wood);
            Box(area, "Bishop chair cushion", seat + Vector3.up * .47f, new Vector3(.69f, .095f, .58f), BVBuilder.PbrMat("#5A3836", .18f));
            Box(area, "Bishop chair carved back", seat + new Vector3(0f, 1.03f, .285f), new Vector3(.69f, 1.52f, .13f), wood);
            ArchBorder(area, seat + new Vector3(0f, .58f, .21f), Quaternion.identity, .55f, 1.25f, .046f, dark);
            foreach (float side in new[] { -.35f, .35f })
            {
                Box(area, "Bishop chair arm support", seat + new Vector3(side, .59f, -.20f), new Vector3(.09f, .35f, .09f), wood);
                Box(area, "Bishop chair arm rail", seat + new Vector3(side, .77f, 0f), new Vector3(.11f, .10f, .63f), dark);
            }

            var pulpit = new Vector3(-5.15f, Platform, 18.75f);
            Box(area, "Pulpit base", pulpit + Vector3.up * .42f, new Vector3(.85f, .84f, .85f), dark);
            for (int i = 0; i < 5; i++)
            {
                float angle = 72f * i;
                Quaternion facing = Quaternion.Euler(0f, angle, 0f);
                var baseAt = pulpit + facing * new Vector3(0f, 0f, .43f);
                Box(area, "Pulpit five-sided oak panel", baseAt + Vector3.up * 1.35f, new Vector3(.63f, 1.04f, .076f), wood).rotation = facing;
                Box(area, "Pulpit moulded rail", baseAt + Vector3.up * 1.93f, new Vector3(.69f, .13f, .13f), dark, false).rotation = facing;
                ArchBorder(area, baseAt + facing * new Vector3(0f, .97f, .044f), facing, .44f, .71f, .047f, dark);
            }
            for (int i = 0; i < 3; i++)
                Box(area, "Pulpit stair", pulpit + new Vector3(0f, .14f + i * .14f, .96f - i * .24f),
                    new Vector3(.59f, .28f + i * .28f, .25f), wood);

            const string cabinet = "Assets/Art/Props/PolyHaven/GothicCabinet_01/GothicCabinet_01_1k";
            var storage = FitAsset(area, "CB01 gothic cabinet", cabinet + ".fbx", new Vector3(-5.8f, Platform, 21.12f),
                new Vector3(.85f, 2.4f, .65f), true);
            var material = Glass("Cabinet finish", "#514136");
            material.DisableKeyword("_EMISSION");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", Need<Texture2D>(cabinet + ".fbm/GothicCabinet_01_diff_1k.jpg"));
            EditorUtility.SetDirty(material);
            foreach (var renderer in storage.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
            AddThreeDrawerCommode(area);
        }

        /// <summary>侧廊石雕与挂布：沿侧墙做三段浅浮雕盲龛，祭坛前两侧挂旧织物，供现有掠射灯读层次。</summary>
        static void DressSideAisles(Transform area, Transform statue)
        {
            var stone = ChurchMaterial("Stone_DressedEdges");
            var dark = BVBuilder.PbrMat("#3C3029", .26f);
            var oxide = BVBuilder.PbrMat("#4A2A26", .20f);
            var cold = BVBuilder.PbrMat("#2C3540", .18f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 6.42f;
                for (int i = 0; i < 3; i++)
                {
                    float z = 8.0f + i * 2.6f;
                    Box(area, "Side aisle relief back", new Vector3(x, 1.55f, z), new Vector3(.14f, 2.1f, 1.10f), stone);
                    Box(area, "Side aisle relief inset", new Vector3(x - side * .075f, 1.55f, z),
                        new Vector3(.06f, 1.62f, .74f), dark, false);
                    Box(area, "Side aisle relief base", new Vector3(x - side * .09f, .42f, z),
                        new Vector3(.10f, .30f, 1.02f), stone, false);
                    foreach (float offset in new[] { -.24f, 0f, .24f })
                        Box(area, "Side aisle relief figure", new Vector3(x - side * .105f, 1.55f + Mathf.Abs(offset) * .6f, z + offset),
                            new Vector3(.045f, 1.12f - Mathf.Abs(offset) * 1.5f, .13f), stone, false);
                    Box(area, "Side aisle relief canopy", new Vector3(x - side * .10f, 2.66f, z),
                        new Vector3(.08f, .16f, .86f), dark, false);
                }
                // 祭坛前的挂布：直接落在侧墙内侧，现有 textile grazing light 正打在这里。
                float clothZ = 16.8f;
                var cloth = side < 0 ? oxide : cold;
                Box(area, "Hanging textile", new Vector3(x - side * .10f, 3.20f, clothZ),
                    new Vector3(.055f, 2.35f, 1.18f), cloth, false);
                Box(area, "Hanging textile hem", new Vector3(x - side * .10f, 2.02f, clothZ),
                    new Vector3(.065f, .07f, 1.24f), dark, false);
                Box(area, "Hanging textile rod", new Vector3(x - side * .10f, 4.38f, clothZ),
                    new Vector3(.05f, .05f, 1.32f), BVBuilder.PbrMat("#6B5A42", .4f), false);
            }
        }

        /// <summary>三抽屉哥特矮柜：Poly Haven CC0 模型，放在高坛东北侧，配一盏 61° 掠射光。</summary>
        static void AddThreeDrawerCommode(Transform area)
        {
            const string root = "Assets/Art/Props/PolyHaven/GothicCommode_01/";
            var commode = FitAsset(area, "Three drawer gothic commode", root + "GothicCommode_01_1k.fbx",
                new Vector3(5.75f, Platform, 21.10f), new Vector3(.92f, 1.05f, .55f), true);
            var material = Glass("Commode finish", "#514136");
            material.DisableKeyword("_EMISSION");
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", Need<Texture2D>(root + "Textures/GothicCommode_01_diff_1k.jpg"));
            material.SetTexture("_BumpMap", Need<Texture2D>(root + "Textures/GothicCommode_01_nor_gl_1k.jpg"));
            material.SetTexture("_MetallicGlossMap", Need<Texture2D>(root + "Textures/GothicCommode_01_urp_mask_1k.png"));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            foreach (var renderer in commode.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
            for (int drawer = 0; drawer < 3; drawer++)
                Box(area, "Commode drawer pull", new Vector3(5.75f, Platform + .28f + drawer * .27f, 21.10f - .31f),
                    new Vector3(.16f, .035f, .045f), BVBuilder.PbrMat("#8F7453", .55f), false);
        }

        static void AddChandelier(Transform p, float z, int seed)
        {
            var iron = ChurchMaterial("Iron");
            var wax = BVBuilder.PbrMat("#D6BF93", .26f);
            var center = new Vector3(0f, 6.5f, z);
            Vector3 Ring(float turn) => center + new Vector3(Mathf.Cos(turn) * .75f, 0f, Mathf.Sin(turn) * .75f);
            for (int section = 0; section < 16; section++)
                Bar(p, "Wrought iron chandelier hoop", Ring(section * Mathf.PI / 8f), Ring((section + 1) * Mathf.PI / 8f), .059f, iron);
            for (int i = 0; i < 4; i++)
            {
                var point = Ring(Mathf.PI * .5f * i);
                Bar(p, "Chandelier hang rod", point, center + Vector3.up * 1.38f, .031f, iron);
                Box(p, "Chandelier candle pan", point + Vector3.up * .05f, new Vector3(.115f, .035f, .115f), iron, false);
                Box(p, "Chandelier wax", point + Vector3.up * .12f, new Vector3(.053f, .115f, .053f), wax, false);
                ProceduralFireBake.Create(p, point + Vector3.up * .179f, FireUse.Candle, seed + i, true).name = "Chandelier flame";
            }
            Bar(p, "Chandelier suspension", center + Vector3.up * 1.38f, center + Vector3.up * 5.48f, .034f, iron);
            LightAt(p, "Chandelier pooled light", center + Vector3.up * .24f, "#E6BF90", 5.5f, .49f);
        }

        static void AddCandles(Transform root)
        {
            var wax = BVBuilder.PbrMat("#D6BF93", .26f);
            var bronze = ChurchMaterial("Bell_Bronze");
            int seed = 1900;
            foreach (float x in new[] { -2.15f, -1.75f, 1.75f, 2.15f })
                foreach (float z in new[] { 25.95f, 26.65f })
                {
                    var at = new Vector3(x, Platform, z);
                    Box(root, "Low brass candle foot", at + Vector3.up * .036f, new Vector3(.18f, .072f, .18f), bronze, false);
                    var candle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    candle.name = "Inner votive wax";
                    candle.transform.SetParent(root, false);
                    float h = .24f + (seed % 3) * .035f;
                    candle.transform.localPosition = at + Vector3.up * (.072f + h * .5f);
                    candle.transform.localScale = new Vector3(.064f, h * .5f, .064f);
                    Delete(candle.GetComponent<Collider>());
                    candle.GetComponent<MeshRenderer>().sharedMaterial = wax;
                    Box(root, "Votive wick", at + Vector3.up * (.076f + h), Vector3.one * .008f, bronze, false);
                    ProceduralFireBake.Create(root, at + Vector3.up * (.081f + h), FireUse.Candle, seed++, true).name = "Inner votive fire";
                }
        }

        static void BuildLighting(Transform p)
        {
            LightAt(p, "Porch_Lamp", new(0f, 3.15f, -.8f), "#D3BA98", 5.4f, 1.1f);
            ChurchSpot(p, "Porch reflected daylight", new(0f, 3.4f, .5f), new(0f, .2f, 5f), "#BAC8D8", 8f, 74f, 2.5f);
            LightAt(p, "Nave bounced light from west", new(-2.8f, 4.8f, 8.5f), "#B1BFCE", 7.5f, 1.25f);
            LightAt(p, "Nave bounced light from east", new(2.8f, 4.6f, 13.5f), "#BBC7D1", 7.5f, 1.25f);
            ChurchSpot(p, "West high-window light", new(-3.50f, 8.55f, 9.25f), new(-.70f, .25f, 10.5f), "#A9C6E8", 12f, 62f, 5.6f, true);
            ChurchSpot(p, "East high-window light", new(3.50f, 8.40f, 12.75f), new(1.15f, .25f, 14.7f), "#B2C1D7", 12f, 66f, 5.0f, true);
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float z in new[] { 7.50f, 14.50f })
                    ChurchSpot(p, "Side aisle stone bounce", new(side * 5.1f, 3.6f, z - 1f),
                        new(side * 6.1f, .65f, z + .30f), "#B9C4CE", 4.4f, 67f, 1.85f);
                ChurchSpot(p, "Liturgical textile grazing light", new(side * 5.40f, 4.8f, 17.50f),
                    new(side * 6.43f, 3.75f, 16.80f), "#D9BB95", 2.5f, 54f, 1.25f);
            }
            ChurchSpot(p, "Chancel key light", new(0f, 4.5f, 17.2f), new(0f, .6f, 19.05f), "#D2D0C9", 6.1f, 76f, 3.2f);
            ChurchSpot(p, "Commode raking light", new(4.72f, 2.55f, 20.1f), new(5.75f, .7f, 21.1f), "#D4AD85", 3.2f, 61f, 1.30f);
            LightAt(p, "Inscription fill", new(-3.55f, 2.6f, 18.8f), "#D7B984", 4.2f, 1.0f);
            LightAt(p, "Key box fill", new(2.2f, 2.4f, 20.8f), "#D8B48C", 2.6f, .7f);
            ChurchSpot(p, "Statue cool key", new(-.68f, 4.3f, 24.9f), new(0f, 1.85f, 26.57f), "#A7B9CC", 5.2f, 61f, 3.1f);
            ChurchSpot(p, "Statue face fill", new(0f, 3.4f, 24.55f), new(0f, 1.55f, 26.5f), "#D7CCB6", 3.6f, 48f, 3.6f);
            LightAt(p, "Ferryman rim", new(2.28f, 3.5f, 25.9f), "#BBCBDD", 3f, 1.05f);
            foreach (float x in new[] { -1.88f, 1.88f })
            {
                var glow = LightAt(p, "Votive group", new(x, .82f, 26.30f), "#FFFFFF", 2.8f, .63f);
                glow.useColorTemperature = true;
                glow.colorTemperature = 1900f;
            }

            const string audio = "Assets/MVD/Audio/Immersive/";
            var mixer = Need<AudioMixer>(audio + "TownSoundscape.mixer");
            AudioAt(p, "Entrance wind", new(0f, 2f, .35f), Need<AudioClip>(audio + "Wind.wav"), mixer, .09f, 8f, true);
            AudioAt(p, "Upper nave wind", new(-3.75f, 8.75f, 9.25f), Need<AudioClip>(audio + "Wind.wav"), mixer, .06f, 10f, true);
            var bell = AudioAt(p, "Bell tower audio", new(-4.9f, 16f, 2.1f), Need<AudioClip>(audio + "Bell.wav"), mixer, .31f, 37f, false);
            bell.minDistance = 4f;
            var forecourt = Node(p, "Bell forecourt trigger", new(0f, 1.1f, -3.3f));
            var trigger = forecourt.gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(7.6f, 3.4f, 5.3f);
            forecourt.gameObject.AddComponent<ChurchBellTrigger>().Bell = bell;
        }

        static void ChurchSpot(Transform p, string name, Vector3 at, Vector3 target, string color,
            float range, float angle, float brightness, bool shadow = false)
        {
            var light = LightAt(p, name, at, color, range, brightness);
            light.type = LightType.Spot;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .54f;
            light.transform.localRotation = Quaternion.LookRotation(target - at);
            if (shadow) light.shadows = LightShadows.Soft;
        }

        static Light LightAt(Transform p, string name, Vector3 at, string color, float range, float brightness)
        {
            var light = BVBuilder.PointLight(name, at, color, range, brightness, true, p);
            light.shadows = LightShadows.None;
            return light;
        }

        static AudioSource AudioAt(Transform p, string name, Vector3 at, AudioClip clip, AudioMixer mixer, float volume, float range, bool loop)
        {
            var source = Node(p, name, at).gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.outputAudioMixerGroup = mixer.FindMatchingGroups("Environment").Single();
            source.volume = volume;
            source.loop = loop;
            source.playOnAwake = loop;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = .9f;
            source.maxDistance = range;
            return source;
        }

        static void FitStory(Transform church)
        {
            var tableau = church.GetComponentInChildren<InnerRoomTableau>(true);
            foreach (var npc in church.GetComponentsInChildren<AlphaStoryNpc>(true))
            {
                if (npc.PersonId == "bishop" && !npc.Silent) npc.transform.localPosition = BishopNave;
                else if (npc.PersonId == "bishop") { npc.transform.localPosition = BishopPrayer; tableau.Bishop = npc.transform; }
                else if (npc.PersonId == "ferryman") { npc.transform.localPosition = FerrymanRest; tableau.Ferryman = npc.transform; }
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(tableau);
        }

        internal static void DressSanctuary(Transform area)
        {
            Delete(area.Find("Nave lectern"));
            FitAsset(area, "Nave lectern", Kit + "Lectern.prefab", new Vector3(-2.35f, 0, 17.1f), new Vector3(.87f, 1.37f, .74f), true);
            Delete(area.Find("Sanctuary joinery"));
            var trim = Node(area, "Sanctuary joinery", Vector3.zero);
            Material FinishOf(string id) => Need<Material>("Assets/Art/Props/ChurchKit/Nave" + id + ".mat");
            var oak = FinishOf("Oak");
            var shadow = FinishOf("ShadowOak");
            var brass = FinishOf("ChasedBrass");
            var top = area.Find("Key box table top");
            top.localScale = new Vector3(.96f,.08f,.68f);
            top.GetComponent<Renderer>().sharedMaterial = oak;
            void Detail(string name, Vector3 at, Vector3 size, Material mat) => Box(trim,name,at,size,mat,false);
            var centre = new Vector3(2.65f,0,BoxZ);
            Detail("Recessed apron",centre+Vector3.up*.94f,new(.81f,.14f,.53f),shadow);
            Detail("Gilt lip",centre+Vector3.up*1.003f,new(.92f,.014f,.64f),brass);
            Detail("Lower moulding",centre+Vector3.up*.87f,new(.84f,.025f,.56f),oak);
            Detail("Stepped foot",centre+Vector3.up*.28f,new(.92f,.08f,.62f),shadow);
            Detail("Foot bead",centre+Vector3.up*.328f,new(.88f,.016f,.58f),FinishOf("Brass"));
            foreach (Transform leg in area.Cast<Transform>().Where(t=>t.name=="Key box table leg"))
            {
                var offset = leg.localPosition-centre;
                var foot = centre + new Vector3(Mathf.Sign(offset.x)*.36f,0,Mathf.Sign(offset.z)*.22f);
                leg.localPosition = foot + Vector3.up*.63f;
                leg.localScale = new Vector3(.09f,.78f,.09f);
                leg.GetComponent<Renderer>().sharedMaterial = oak;
                foreach(float y in new[]{.37f,.83f})
                {
                    Detail("Capital",foot+Vector3.up*y,new(.125f,.067f,.125f),shadow);
                    Detail("Collar",foot+Vector3.up*y,new(.13f,.012f,.13f),brass);
                }
            }
            foreach(int side in new[]{-1,1})
            {
                Detail("Embroidered fall",new(side*.64f,1.211f,18.49f),new(.28f,.006f,.88f),FinishOf("Damask"));
                foreach(float x in new[]{.52f,.76f})
                    Detail("Woven braid",new(side*x,1.215f,18.49f),new(.012f,.004f,.88f),FinishOf("Braid"));
            }
        }

        static Transform FitAsset(Transform parent, string name, string path, Vector3 at, Vector3 size, bool collision)
        {
            var holder = Node(parent, name, at);
            var asset = (GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(path), holder);
            var bounds = asset.GetComponentInChildren<Renderer>().bounds;
            foreach (var renderer in asset.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var offset = asset.transform.position - bottom;
            var scale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            asset.transform.localScale = Vector3.Scale(asset.transform.localScale, scale);
            asset.transform.localPosition += Vector3.Scale(offset, scale);
            if (collision && !asset.GetComponentInChildren<Collider>())
            {
                var c = holder.gameObject.AddComponent<BoxCollider>();
                c.center = Vector3.up * size.y * .5f;
                c.size = size;
            }
            return holder;
        }

        static void SaveSurfaces(Transform parent)
        {
            var decoration = parent.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => renderer.enabled && !renderer.GetComponent<Collider>()).ToArray();
            var elements = MeshParts.Select(part => (material: part.material, instance: new CombineInstance
                { mesh = part.mesh, transform = Matrix4x4.identity })).ToList();
            foreach (var renderer in decoration)
            {
                var instance = new CombineInstance
                {
                    mesh = renderer.GetComponent<MeshFilter>().sharedMesh,
                    transform = parent.worldToLocalMatrix * renderer.transform.localToWorldMatrix
                };
                elements.Add((renderer.sharedMaterial, instance));
            }
            var groups = elements.GroupBy(part => part.material).ToArray();
            var combined = groups.Select(group =>
            {
                var mesh = new Mesh();
                mesh.CombineMeshes(group.Select(part => part.instance).ToArray(), true, true);
                return mesh;
            }).ToArray();
            var target = new Mesh { name = "Church Step12 masonry and stained surfaces" };
            target.CombineMeshes(combined.Select(mesh => new CombineInstance { mesh = mesh }).ToArray(), false, false);
            const string path = "Assets/MVD/Prefabs/AlphaChurch/ChurchStep12Surfaces.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(target, existing); Object.DestroyImmediate(target); target = existing; }
            else AssetDatabase.CreateAsset(target, path);
            var root = Node(parent, "Rose, lancet and spire mesh", Vector3.zero);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = target;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterials = groups.Select(group => group.Key).ToArray();
            foreach (var mesh in combined) Object.DestroyImmediate(mesh);
            foreach (var part in MeshParts) Object.DestroyImmediate(part.mesh);
            foreach (var renderer in decoration) Delete(renderer.transform);
            MeshParts.Clear();
        }

        static T Need<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) is { } asset && asset
            ? asset : throw new FileNotFoundException("正式教堂资源缺失。", path);

        static Transform Node(Transform p, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(p, false);
            child.localPosition = at;
            return child;
        }

        static void Move(Transform parent, string name, Vector3 at) => parent.Find(name).localPosition = at;

        static void Delete(Object item) { if (item) Object.DestroyImmediate(item is Transform root ? root.gameObject : item); }
    }
}
