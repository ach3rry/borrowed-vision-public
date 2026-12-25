using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    /// <summary>#64 可走布局样板：B 案「坡地上下街」直接落成独立 Unity 场景。
    /// 拓扑取 Tools/Blender/layout_candidates.py 的 B 白模（上位高差定 4.2m，
    /// 大街台阶 14×0.3 与西缘缓步巷双路线上山）。地标复用成品 Prefab
    /// （教堂 / 巡检所），旅馆为白体（出生点在门外），酒馆为白体壳但
    /// 走通真实动线：下沉门廊 → 北门 → 室内下行梯 → 暗吧间；
    /// 巨构为双体槽缝白体（南北贯通，可走入仰视天光）。
    /// 幂等重建，点光全部实时无阴影（零烘焙依赖）；
    /// 独立场景不影响 Town_MVD_V03 及其测试。</summary>
    public static class P1TownLayoutB
    {
        const string ScenePath = TitleSceneBuilder.TownScenePath;
        const float UpperY = 0f;

        // —— 开局与恢复的三个锚点（单一事实来源：生成器写入场景，测试引用这里，不各写一份坐标）——
        /// <summary>旅馆房内出生点：床南侧走道。到床净空 +0.46m（#9）。</summary>
        public static readonly Vector3 SpawnPoint = new Vector3(-9.8f, 3.75f, 1.65f);
        /// <summary>出生朝向：面朝床头油灯（yaw 0 = +z，90 = +x）。睁眼先看到房间——床、床头柜、亮着的油灯——
        /// 而不是房门外的空走道。</summary>
        public const float SpawnYaw = -48.7f;
        /// <summary>跌落恢复点：旅馆门前下街街面（街面顶 y=0）。</summary>
        public static readonly Vector3 FallSafePoint = new Vector3(-10f, .06f, -4f);
        /// <summary>旅馆房间地板顶面高度。</summary>
        public const float RoomFloor = 3.6f;

        [MenuItem("Tools/Group 9/P1/Town Layout B (Walkable Prototype)")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                // SaveScene 返回 false 时不能继续报「完成」——保存失败 = 本次重建无效（PR65 复审）。
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("LayoutB 场景保存失败：" + ScenePath);
                AssetDatabase.SaveAssets();
                AddToBuildSettings();
                Debug.Log("[LayoutB] 完成：" + ScenePath);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                // 交互菜单（非批处理）下异常不应直接退出编辑器——用户正在用 Unity Editor（PR65 复审）。
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/Group 9/P1/LayoutB Update Surface Footsteps")]
        public static void RebuildFootsteps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            WireFootsteps();
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("无法保存 LayoutB 脚步接线。");
            Debug.Log("[LayoutBFootsteps] Scene saved.");
        }

        public static void Apply() => Apply(false);

        internal static void Apply(bool unified)
        {
            var t = BVBuilder.Root("LayoutB");
            var ground = BVBuilder.PbrMat("#4E4F4D", .35f);
            var upper = BVBuilder.PbrMat("#555653", .35f);
            // 街面/广场不再用高光泽：smoothness .55 会让路面在掠射角把整片夜空（含云）当镜子反射，
            // 实机看着像一滩水（巡检 12_north_street / 13_east_lot）。湿意交给水洼与光池，路面本身保持干石。
            var road = BVBuilder.PbrMat("#2C2F31", .12f);
            var plaza = BVBuilder.PbrMat("#43463F", .16f);
            var mass = BVBuilder.PbrMat("#6A6A67", .45f);
            var dark = BVBuilder.PbrMat("#2A2C2E", .4f);
            var stairMat = BVBuilder.PbrMat("#767673", .5f);
            var porchMat = BVBuilder.PbrMat("#5C5E5A", .5f);
            var berm = BVBuilder.PbrMat("#4A4B48", .4f);
            var bulb = BulbMat();
            if (unified)
            {
                stairMat = P1StreetArchitecture.LayoutBStreetMaterial("DressedStone");
                porchMat = P1StreetArchitecture.LayoutBStreetMaterial("ThresholdSetts");
                var verge = P1FiveActFinishes.Finish("LayoutBStreetVerge",
                    "Assets/Art/Environment/EnvKit/Materials/Env_Stone_Grey.mat",
                    "#70736C", .16f, new Vector2(7f, 9f));
                ground = verge;
                upper = verge;
            }

            // —— 地面：下城四块拼合（y0，给酒馆壳体 x[5,15] z[-15.5,-5.5] 留地坑）
            //      + 上城台地（y4.2，西/南缘成崖坎）——
            // 地面八块拼合：梯井开口 x[9.1,10.9] z[-8.6,-7.6]（成品酒馆入口），
            // 坑位覆盖搬入的酒馆厅 x[4,16] z[-4.4,4.6] 与梯井 z[-8.6,-3.3]
            BVBuilder.Box("Ground_W", new Vector3(49, .5f, 70), new Vector3(-20.5f, -.25f, 15), ground, t);
            BVBuilder.Box("Ground_E", new Vector3(49, .5f, 70), new Vector3(40.5f, -.25f, 15), ground, t);
            BVBuilder.Box("Ground_NMid", new Vector3(12, .5f, 10.8f), new Vector3(10, -.25f, -14.6f), ground, t);
            BVBuilder.Box("Ground_SW", new Vector3(5.102f, .5f, 15.2f), new Vector3(6.551f, -.25f, -1.6f), ground, t);
            BVBuilder.Box("Ground_SE", new Vector3(5.102f, .5f, 15.2f), new Vector3(13.449f, -.25f, -1.6f), ground, t);
            BVBuilder.Box("Ground_ApronS", new Vector3(1.8f, .5f, 1.6f), new Vector3(10, -.25f, -8.4f), ground, t);
            BVBuilder.Box("Ground_ApronN", new Vector3(1.8f, .5f, 9.4f), new Vector3(10, -.25f, 1.3f), ground, t);
            if (unified) FitTavernRoofDeck(t);
            BVBuilder.Box("Ground_S", new Vector3(12, .5f, 44), new Vector3(10, -.25f, 28), ground, t);
            BVBuilder.Box("Ground_Upper", new Vector3(42, 4.7f, 36), new Vector3(39, UpperY - 2.35f, 30), upper, t);
            BVBuilder.Box("Berm_W", new Vector3(1, 2, 70), new Vector3(-44.5f, 1, 15), berm, t);
            BVBuilder.Box("Berm_E", new Vector3(1, 2, 70), new Vector3(64.5f, 1, 15), berm, t);
            BVBuilder.Box("Berm_S", new Vector3(110, 2, 1), new Vector3(10, 1, -19.5f), berm, t);
            BVBuilder.Box("Berm_N", new Vector3(110, 2, 1), new Vector3(10, 1, 49.5f), berm, t);

            // —— 街道铺面（B 白模坐标）——
            // 路面沿梯井开口 x[9.1,10.9] 切孔——整块路板底面会挡住下行玩家的头部（ChatGPT 复审归因）
            BVBuilder.Box("Road_LowerStreet_W", new Vector3(29.1f, .06f, 5), new Vector3(-5.45f, .03f, -3), road, t);
            BVBuilder.Box("Road_LowerStreet_E", new Vector3(22.6f, .06f, 5), new Vector3(22.2f, .03f, -3), road, t);
            if (unified)
            {
                BVBuilder.Box("Ground_ChurchTerrace", new Vector3(42, 4.7f, 14), new Vector3(42, UpperY - 2.35f, 55), upper, t);
                BVBuilder.Box("Ground_UpperWestVerge", new Vector3(5, 4.7f, 25), new Vector3(15.5f, UpperY - 2.35f, 27.5f), upper, t);
                TownClockSquareBuilder.PlaceLayoutB(t);
            }
            else
            {
                BVBuilder.Box("Road_Plaza", new Vector3(24, .06f, 18), new Vector3(34, UpperY + .03f, 24), plaza, t);
                BVBuilder.Box("Road_UpperStreet", new Vector3(30, .06f, 5), new Vector3(43, UpperY + .03f, 18), road, t);
            }

            // —— 平地主街与广场连通铺面（已取消上下街高差与台阶） ——
            // 绕住宅东墙转向钟楼，路口留出通往住宅前门的横巷。
            BVBuilder.Box("Road_SquareConnector", new Vector3(4f, .06f, 15.5f), new Vector3(31.5f, .03f, 7.25f), road, t);
            BVBuilder.Box("Road_HomeLane", new Vector3(11.6f, .06f, 2.4f), new Vector3(23.7f, .03f, 12.3f), stairMat, t);
            BVBuilder.Box("Road_WestLane", new Vector3(3.2f, .06f, 14f), new Vector3(16.3f, .03f, 6.5f), stairMat, t);
            if (unified)
            {
                BVBuilder.Box("West lane landing", new Vector3(2.88f, .06f, 3f),
                    new Vector3(16.56f, .03f, 13.5f), stairMat, t);
                P1StreetArchitecture.FinishLayoutBStreet(t);
            }

            // —— 旅馆实楼（出生点在楼上房间）：南墙留门出街+上层真窗洞（可透视），
            //      楼上 5×4 房间窗朝街，双向折返内梯（18 级×0.2+休息平台+栏杆），楼下门厅开放 ——
            var glass = GlassMat();
            BVBuilder.Box("Hotel_S_A", new Vector3(4.9f, 9, .3f), new Vector3(-14.05f, 4.5f, -2.5f), mass, t);
            BVBuilder.Box("Hotel_S_C", new Vector3(5.7f, 9, .3f), new Vector3(-6.35f, 4.5f, -2.5f), mass, t);
            BVBuilder.Box("Hotel_S_WinSill", new Vector3(1.2f, 4.15f, .3f), new Vector3(-9.8f, 2.075f, -2.5f), mass, t);
            BVBuilder.Box("Hotel_S_WinLintel", new Vector3(1.6f, 3.15f, .3f), new Vector3(-10, 7.425f, -2.5f), mass, t);
            var hotelWindow = BVBuilder.Box("Hotel_S_Window", new Vector3(1.5f, 1.6f, .06f), new Vector3(-10, 5, -2.5f), glass, t);
            BVBuilder.Box("Hotel_N", new Vector3(13, 9, .3f), new Vector3(-10, 4.5f, 6.5f), mass, t);
            BVBuilder.Box("Hotel_W", new Vector3(.3f, 9, 9), new Vector3(-16.5f, 4.5f, 2), mass, t);
            BVBuilder.Box("Hotel_E", new Vector3(.3f, 9, 9), new Vector3(-3.5f, 4.5f, 2), mass, t);
            // 楼上：房间 5×4（地板顶 3.6）+ 西走道；梯井开口 x[-5.85,-4.85]
            // 房间表面与 V03 旅馆同一批材质：植物纹墙纸 / 灰泥天花 / 木地板（#9：房间「有生活痕迹」主要靠墙纸）。
            var hotelWall = P1FiveActFinishes.HotelWallpaper();
            var hotelCeil = P1FiveActFinishes.HotelCeiling();
            var hotelBoards = P1FiveActFinishes.Finish("HotelBoards", TownMVDGenerator.Root + "Art/Materials/P1_Night_FacadeTimber.mat", "#706253", .20f, new Vector2(3f, 2f));
            BVBuilder.Box("Hotel_RoomFloor", new Vector3(5, .1f, 6.35f), new Vector3(-10, 3.55f, .825f), hotelBoards, t);
            BVBuilder.Box("Hotel_Slab_W", new Vector3(1.65f, .1f, 6.35f), new Vector3(-6.675f, 3.55f, .825f), hotelBoards, t);
            // 走道东缘栏杆：沿梯井开口西缘（x=−5.88），但在楼梯入口段（z[−1.05,0.6]）断开——
            // 玩家从走道进入楼梯 A/B 要横穿这里，不能挡。分两段：楼梯 B 上半段 + 走道南延段。
            BVBuilder.Box("Hotel_Rail_W", new Vector3(.06f, .7f, 3.1f), new Vector3(-5.88f, 3.95f, 2.15f), porchMat, t);
            BVBuilder.Box("Hotel_Rail_W_South", new Vector3(.06f, .7f, 1.3f), new Vector3(-5.88f, 3.95f, -1.7f), porchMat, t);
            BVBuilder.Box("Hotel_RoomN", new Vector3(5, 2.6f, .15f), new Vector3(-10, 4.9f, 4), hotelWall, t);
            BVBuilder.Box("Hotel_RoomW", new Vector3(.15f, 2.6f, 6.35f), new Vector3(-12.5f, 4.9f, .825f), hotelWall, t);
            BVBuilder.Box("Hotel_RoomCeil", new Vector3(5, .1f, 6.35f), new Vector3(-10, 6.25f, .825f), hotelCeil, t);
            // 房间南墙 = 旅馆外墙（z=−2.35 内面），窗洞与外墙对齐 x[−10.8,−9.2] y[4.15,5.85]
            BVBuilder.Box("Hotel_RoomS_W", new Vector3(1.7f, 2.6f, .15f), new Vector3(-11.65f, 4.9f, -2.35f), hotelWall, t);
            BVBuilder.Box("Hotel_RoomS_E", new Vector3(1.7f, 2.6f, .15f), new Vector3(-8.35f, 4.9f, -2.35f), hotelWall, t);
            BVBuilder.Box("Hotel_RoomS_Sill", new Vector3(1.6f, .55f, .15f), new Vector3(-10, 3.875f, -2.35f), hotelWall, t);
            BVBuilder.Box("Hotel_RoomS_Lintel", new Vector3(1.6f, .35f, .15f), new Vector3(-10, 6.025f, -2.35f), hotelWall, t);
            // 房间东墙入口 gap z[1.2,2.8]
            BVBuilder.Box("Hotel_RoomE_S", new Vector3(.15f, 2.6f, 3.55f), new Vector3(-7.5f, 4.9f, -.575f), hotelWall, t);
            BVBuilder.Box("Hotel_RoomE_N", new Vector3(.15f, 2.6f, 1.2f), new Vector3(-7.5f, 4.9f, 3.4f), hotelWall, t);
            // 双向折返梯：梯级 .2 / 踏步 .5 / 宽 1.0；A 九级北上 → 平台 → B 九级南下 → 西走道
            for (int i = 0; i < 9; i++)
                BVBuilder.Box($"Hotel_StairA_{i}", new Vector3(1.0f, .2f, .5f),
                    new Vector3(-4.1f, .1f + .2f * i, -1.05f + .5f * i), porchMat, t);
            BVBuilder.Box("Hotel_StairLanding", new Vector3(1.25f, .2f, 1.0f), new Vector3(-4.225f, 1.7f, 3.7f), porchMat, t);
            for (int i = 0; i < 9; i++)
                BVBuilder.Box($"Hotel_StairB_{i}", new Vector3(1.0f, .2f, .5f),
                    new Vector3(-5.35f, 1.9f + .2f * i, 3.45f - .5f * i), porchMat, t);
            BVBuilder.Box("Hotel_StairRail_B", new Vector3(.06f, .7f, 3.1f), new Vector3(-5.9f, 4.1f, 2.15f), porchMat, t);
            BVBuilder.Box("Hotel_Roof", new Vector3(13.4f, .25f, 9.4f), new Vector3(-10, 9.1f, 2), mass, t);
            // —— 房间陈设：复用 V03 旅馆的成品资产（#9：不重做方块）——
            //      旧铁床架 + 床品 + 枕头 / 床头柜 + 油灯 + 闹钟 + 书 / 行李箱。
            //      布局按本图朝向定：床头靠西墙（实心），床占 z[2.17,3.27]；出生点在床南侧走道 (−9.8,1.65)，
            //      到床净空 +0.46m、到房门 +1.93m。陈设挂独立根 P1_LayoutB_HotelFurnishings，与房间壳体分开维护。
            var furniture = BVBuilder.Root("P1_LayoutB_HotelFurnishings");
            // 与 V03 旅馆同一批表面材质（床品/毯子/细木），两间房的布料颜色由同一处维护。
            var (hotelJoinery, hotelLinens, hotelBlanket, hotelPadded) = P1FiveActFinishes.HotelMaterials();
            var bedFrame = P1HotelFurnishings.DressBed(furniture, new Vector3(-11.35f, RoomFloor, 2.72f),
                hotelLinens, hotelBlanket, hotelPadded);
            // 碰撞用单位立方体代理（V03 同款做法）：FBX 根节点带轴转换+旋转，直接在它上面
            // AddComponent<BoxCollider>() 会让局部 center/size 被重解释——上一版撞出一面 60m 长的隐形墙。
            var bedBounds = P1RoomAssets.Bounds(bedFrame);
            BVBuilder.Box("BedCollider", bedBounds.size, bedBounds.center, dark, furniture)
                .GetComponent<Renderer>().enabled = false;
            var stand = P1HotelFurnishings.Place(furniture, "BedsideTable", "side_table_01",
                new Vector3(-11.9f, RoomFloor, 3.5f), 90f, 1f, "#856D58");
            var standTop = P1RoomAssets.Bounds(stand).max.y;
            var lampFoot = new Vector3(-11.965f, standTop, 3.555f);
            P1HotelFurnishings.Place(furniture, "BedsideOilLamp", "vintage_oil_lamp", lampFoot, 0f, .77f, "#77604A");
            P1HotelFurnishings.Place(furniture, "BedsideAlarmClock", "alarm_clock_01",
                new Vector3(-11.794f, standTop, 3.395f), 72f, .9f, "#A29B8D");
            P1RoomAssets.Place(furniture, "hotel_book", new Vector3(-11.77f, standTop - .31f, 3.5f), -7f);
            var suitcase = P1HotelFurnishings.Place(furniture, "GuestSuitcase", "vintage_suitcase",
                new Vector3(-7.95f, RoomFloor, .5f), 13f, .92f, "#847C69");
            var caseBounds = P1RoomAssets.Bounds(suitcase);
            BVBuilder.Box("SuitcaseCollider", caseBounds.size, caseBounds.center, dark, furniture)
                .GetComponent<Renderer>().enabled = false;
            // 三面墙的护墙板（与 V03 同一套 Lining：凸面板 + 竖梃 + 三道横档，高度相对地板）。
            // 南墙的护墙板顶在 +0.72，窗台在 +0.90，不挡窗洞。
            var hotelWainscot = P1FiveActFinishes.HotelWainscot();
            P1HotelFurnishings.Lining("Wainscot_West", new Vector3(-12.40f, RoomFloor, 2f), 3.70f, 90f, 5, furniture, hotelJoinery, hotelWainscot);
            P1HotelFurnishings.Lining("Wainscot_North", new Vector3(-10f, RoomFloor, 3.89f), 4.70f, 0f, 6, furniture, hotelJoinery, hotelWainscot);
            // 南墙护墙板沿窗洞断开：左段 x[−12.35,−10.8]、右段 x[−9.2,−7.65]，各宽 1.55m。
            // 窗台在 +0.55，护墙板顶 +0.72 会挡住窗台下沿——必须断开。
            P1HotelFurnishings.Lining("Wainscot_South_W", new Vector3(-11.575f, RoomFloor, -2.30f), 1.55f, 0f, 2, furniture, hotelJoinery, hotelWainscot);
            P1HotelFurnishings.Lining("Wainscot_South_E", new Vector3(-8.425f, RoomFloor, -2.30f), 1.55f, 0f, 2, furniture, hotelJoinery, hotelWainscot);
            var bedsideLamp = BVBuilder.PointLight("Lamp_HotelRoom", lampFoot + new Vector3(.09f, .22f, .05f),
                "#F1C290", 2.85f, 1.42f, realtime: true, parent: t);
            P1LayoutBHotelFinish.Apply(furniture, bedsideLamp, hotelWindow.transform);
            // 走道：原先没有任何照明，是个黑洞。一盏壁灯级暖光让人看得见梯口栏杆。
            BVBuilder.PointLight("Lamp_HotelCorridor", new Vector3(-6.7f, RoomFloor + 2.2f, 2f), "#D9A441", 5f, 1.2f, realtime: true, parent: t);
            BVBuilder.PointLight("Lamp_HotelHall", new Vector3(-10, 3.2f, -1), "#D9A441", 6f, .9f, realtime: true, parent: t);
            Lamp("Lamp_HotelDoor", new Vector3(-11.8f, 0, -3.4f), bulb, t, 6f, 1.4f);
            P1LayoutBHotelFrontage.Apply(t);
            // 窗尘：复用 #84 `codex/art-lighting-sample` 的 WorkshopDust（透视锥 + 普通深度遮挡）。
            // 只放在真有光的地方——旅店南窗的月光与酒馆梯口的街灯，别撒成全局噪点。
            DustShaft(t, new Vector3(-10f, 4.58f, -2.2f), Quaternion.Euler(26f, 0f, 0f), .78f);

            // —— 北街排面：书店 + 两填充体，围合下街 ——
            if (!unified)
            {
                BVBuilder.Box("Shop_Book", new Vector3(9, 8, 7), new Vector3(2, 4, 6), mass, t);
                BVBuilder.Box("Filler_A", new Vector3(8, 7, 7), new Vector3(14, 3.5f, 6), mass, t);
            }

            // —— 酒馆成品接入：BasementBarBuilder 整体搬入（厅 x[4,16] z[-4.4,4.6]，
            //      梯井 x[9.1,10.9] 从街南 -8.1 下行 15×0.18 入吧 -2.7），雨棚标记入口 ——
            BasementBarBuilder.Build();
            var bar = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (bar == null) throw new InvalidOperationException("成品酒馆容器缺失");
            bar.transform.position = TownLayoutConfig.TavernRoot;
            // α0.1 酒馆按 PlaceAlpha 摆（#87 独立资产：卡座、琴区、双扇 TavernDoor、人物/道具锚点）；旧 Place 留给 V03。
            // 内部坐标仍是 V03 旧图世界值，origin 传容器世界位；反射仍落本图专属资产（不写 α 样板的资产）。
            // 门的 Game 引用与 α 主线接线由 P1AlphaMainline.Run 在本图生成后补上。
            P1TavernInterior.PlaceAlpha(bar.transform,
                P1FiveActFinishes.Finish("BarJoinery", TownMVDGenerator.Root + "Art/Materials/P1_Night_FacadeTimber.mat", "#775E48", .29f, new Vector2(1.5f, 1f)),
                bar.transform.position, P1TavernInterior.LayoutBCubemap);
            // 地下酒馆 v10 的 D 布局：α 平面摆完就地重排，本图的酒馆不再是 α 平面。
            P1TavernInterior.PlaceD(bar.transform, bar.transform.position);
            var canopyMat = BVBuilder.PbrMat("#33373A", .5f);
            foreach (var (cx, cz) in new[] { (9f, -8.8f), (11f, -8.8f), (9f, -7.4f), (11f, -7.4f) })
                BVBuilder.Box("Tavern_CanopyPost", new Vector3(.12f, 2.6f, .12f), new Vector3(cx, 1.3f, cz), canopyMat, t);
            BVBuilder.Box("Tavern_CanopyRoof", new Vector3(3.2f, .15f, 2.4f), new Vector3(10, 2.7f, -8.1f), dark, t);
            BVBuilder.PointLight("Lamp_TavernWell", new Vector3(10, 2.2f, -8.1f), "#D9A441", 6f, 1.2f, realtime: true, parent: t);

            // —— 地标：教堂与巡检所成品 Prefab ——
            if (!unified) LandmarkChurch(t);
            LandmarkRailhouse(t);

            // —— 巨构成品：SplitMonument（candidate A，12.9×17×26.9m），槽缝 x≈49.4 南北贯通 ——
            if (!unified)
            {
                LandmarkMonument(t);
                BVBuilder.PointLight("Lamp_MonoSlot", new Vector3(49.4f, UpperY + 1.5f, 20), "#7FD4D8", 9f, .7f, realtime: true, parent: t);
            }

            // —— 街灯：下街两盏 + 梯口一盏 + 广场两盏 + 上街一盏 ——
            if (unified)
            {
                TownClockSquareBuilder.StreetLantern(t, new Vector3(-4f, 0f, -5.9f));
                TownClockSquareBuilder.StreetLantern(t, new Vector3(16f, 0f, -5.9f));
                TownClockSquareBuilder.StreetLantern(t, new Vector3(17.75f, 0f, 1.1f));
                TownClockSquareBuilder.StreetLantern(t, new Vector3(28.8f, UpperY, 14.9f));
                TownClockSquareBuilder.StreetLantern(t, new Vector3(56f, UpperY, 20.6f));
            }
            else
            {
                Lamp("Lamp_Lower_1", new Vector3(-4, 0, -5.6f), bulb, t, 8f, 1.3f);
                Lamp("Lamp_Lower_2", new Vector3(16, 0, -5.6f), bulb, t, 8f, 1.3f);
                Lamp("Lamp_Stairs", new Vector3(17.6f, 0, 2), bulb, t, 7f, 1.2f);
                Lamp("Lamp_Plaza_W", new Vector3(24, UpperY, 21), bulb, t, 9f, 1.3f);
                Lamp("Lamp_Plaza_E", new Vector3(44, UpperY, 21), bulb, t, 9f, 1.3f);
                Lamp("Lamp_UpperStreet", new Vector3(56, UpperY, 20.6f), bulb, t, 8f, 1.2f);
            }

            Atmosphere();
            if (unified)
            {
                RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(TownMVDGenerator.Root + "Art/PostFX/BV_NightOvercast.mat");
                RenderSettings.fogColor = new Color(.27f, .31f, .36f);
                RenderSettings.fogDensity = .018f;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.53f, .57f, .63f);
                RenderSettings.ambientEquatorColor = new Color(.37f, .4f, .44f);
                RenderSettings.ambientGroundColor = new Color(.24f, .23f, .21f);
                RenderSettings.sun.intensity = .76f;
                var volume = new GameObject("Town colour grade").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset");
                if (!RenderSettings.skybox || !volume.sharedProfile)
                    throw new InvalidOperationException("LayoutB 缺少共享夜空或 URP 后处理。");
            }
            // 酒馆反射必须在环境光、月光、雾全部配好之后烘（#20 审查）——玻璃/酒瓶/金属
            // 反射到的才是最终环境。Atmosphere 是最后一个改光照/雾的步骤，所以放它后面。
            var tavernHall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            P1TavernInterior.BakeReflection(tavernHall.transform, P1TavernInterior.LayoutBCubemap);
            Rig(SpawnPoint, SpawnYaw);
            if (unified)
            {
                var view = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>().View;
                view.clearFlags = CameraClearFlags.Skybox;
                view.fieldOfView = 66f;
                var cameraData = view.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = true;
                // T06：夜雨城镇的高频墙纸/石材在移动时会闪，开 TAA 压掉；MSAA 2x 仍保留。
                cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
            }
            WireFootsteps();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if (unified) FitFlatStreet(t);
        }

        internal static void FitTavernRoofDeck(Transform layout)
        {
            // 保持街面高程与梯井开口，避免上方的地块底面压进酒馆天花板。
            const float depth = .16f;
            foreach (string name in new[] { "Ground_SW", "Ground_SE", "Ground_ApronN" })
            {
                var slab = layout.Find(name);
                if (!slab) throw new InvalidOperationException("缺少酒馆上方地块 " + name);
                var scale = slab.localScale;
                scale.y = depth;
                slab.localScale = scale;
                var position = slab.localPosition;
                position.y = -depth * .5f;
                slab.localPosition = position;
            }
        }

        internal static void FitFlatStreet(Transform layout)
        {
            // Ground_E 已经托住整个广场，留一层地面以免闪烁。
            layout.Find("Ground_Upper").gameObject.SetActive(false);
            layout.Find("Ground_UpperWestVerge").gameObject.SetActive(false);
            var terrace = layout.Find("Ground_ChurchTerrace");
            terrace.localPosition = new Vector3(42f, -2.35f, 58f);
            terrace.localScale = new Vector3(42f, 4.7f, 16f);

            // 北边界在这里让出教堂中殿和内室所在的地块。
            var northWall = layout.Find("Berm_N");
            northWall.localPosition = new Vector3(-10.5f, 1f, 49.5f);
            northWall.localScale = new Vector3(69f, 2f, 1f);
            if (!layout.Find("Berm_N_East"))
            {
                BVBuilder.Box("Berm_N_East", new Vector3(20f, 2f, 1f), new Vector3(55f, 1f, 49.5f),
                    northWall.GetComponent<Renderer>().sharedMaterial, layout);
            }

            var landing = layout.Find("West lane landing");
            landing.localPosition = new Vector3(16.56f, .03f, 14.25f);
            landing.localScale = new Vector3(2.88f, .06f, 1.5f);
            // 广场北沿 z=30 与教堂前院南沿共边。
        }

        static void Atmosphere()
        {
            // 阴天暮色：天/雾比纯黑高一点，远处街屋才有空气层次；数值是固定目标值。
            var night = new Color(.082f, .096f, .118f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = night;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .0092f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.335f, .365f, .405f);
            RenderSettings.ambientEquatorColor = new Color(.275f, .292f, .322f);
            RenderSettings.ambientGroundColor = new Color(.125f, .132f, .145f);
            RenderSettings.ambientLight = new Color(.24f, .26f, .30f);
            var lightGo = new GameObject("MoonLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.91f, .94f, 1f);
            light.intensity = .86f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(46f, -32f, 0);
            RenderSettings.sun = light;
            var perspectives = UnityEngine.Object.FindAnyObjectByType<PerspectiveManager>();
            if (perspectives != null) perspectives.Sun = light;
        }

        /// <summary>台阶段：从 from 到 to（俯视 xz），n 级，宽 w，每级升高 rise。</summary>
        static void Stairs(string prefix, Vector2 from, Vector2 to, int n, float w, float rise,
                           Material mat, Transform parent)
        {
            var dir = to - from;
            float run = dir.magnitude / n;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++)
            {
                var p = from + dir * ((i + .5f) / n);
                BVBuilder.Box($"{prefix}_{i}", new Vector3(w, rise, run + .04f),
                    new Vector3(p.x, rise * (i + .5f), p.y), mat, parent, yaw);
            }
        }

        static void Lamp(string name, Vector3 basePos, Material bulb, Transform parent, float range, float intensity)
        {
            var poleMat = BVBuilder.PbrMat("#33373A", .5f);
            BVBuilder.Box(name + "_Pole", new Vector3(.14f, 3.4f, .14f), basePos + new Vector3(0, 1.7f, 0), poleMat, parent);
            BVBuilder.Box(name + "_Head", new Vector3(.4f, .3f, .4f), basePos + new Vector3(0, 3.5f, 0), bulb, parent, 0f, false);
            BVBuilder.PointLight(name + "_Light", basePos + new Vector3(0, 3.3f, 0), "#D9A441", range, intensity, realtime: true, parent: parent);
        }

        /// <summary>可透视窗玻璃（透明档，微弱不发光）：窗洞里看得见街灯。</summary>
        static Material GlassMat()
        {
            string path = "Assets/Art/PBR/Proc/Proc_LayoutB_Glass.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "LayoutB_Glass" };
            m.color = new Color(.75f, .82f, .85f, .25f);
            m.SetFloat("_Smoothness", .8f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>一束窗光里的浮尘。Scale 约 0.8 = 3 m 长的锥；粒子参数在 Prefab 上调。</summary>
        internal static GameObject DustShaft(Transform parent, Vector3 pos, Quaternion rot, float scale)
        {
            const string path = "Assets/Art/Props/WorkshopEffects/WorkshopDust.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[LayoutB] 缺少窗尘 Prefab：" + path);
                return null;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = "Window dust";
            instance.transform.SetPositionAndRotation(pos, rot);
            instance.transform.localScale = Vector3.one * scale;
            return instance;
        }

        static Material BulbMat()
        {
            string path = "Assets/Art/PBR/Proc/Proc_LayoutB_Bulb.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "LayoutB_Bulb" };
            m.color = new Color(.85f, .64f, .26f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(.91f, .66f, .34f) * 2.2f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void LandmarkChurch(Transform t)
        {
            var prefab = P1EraSetup.ImportChurch();
            var church = (GameObject)PrefabUtility.InstantiatePrefab(prefab, t);
            church.name = "LayoutB_Church";
            church.transform.position = new Vector3(32, UpperY, 34);
            church.transform.rotation = Quaternion.Euler(0, 180f, 0);

            // 可进入：双开门扇绕各自外铰链内开 100°（嵌板/门带随转），逐网格碰撞
            var doorPlus = new System.Collections.Generic.List<Transform>();
            var doorMinus = new System.Collections.Generic.List<Transform>();
            Transform leafPlus = null, leafMinus = null;
            foreach (var tr in church.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name.StartsWith("Church_DoorLeaf_+1", StringComparison.Ordinal)) leafPlus = tr;
                if (tr.name.StartsWith("Church_DoorLeaf_-1", StringComparison.Ordinal)) leafMinus = tr;
                if (tr.name.Contains("Church_Door"))
                {
                    if (tr.name.Contains("_+1")) doorPlus.Add(tr);
                    else if (tr.name.Contains("_-1")) doorMinus.Add(tr);
                }
            }
            if (leafPlus != null)
            {
                var b = leafPlus.GetComponent<MeshRenderer>().bounds;
                var pivot = new Vector3(b.max.x, b.center.y, b.center.z); // 东铰链
                foreach (var tr in doorPlus) tr.RotateAround(pivot, Vector3.up, -100f);
            }
            if (leafMinus != null)
            {
                var b = leafMinus.GetComponent<MeshRenderer>().bounds;
                var pivot = new Vector3(b.min.x, b.center.y, b.center.z); // 西铰链
                foreach (var tr in doorMinus) tr.RotateAround(pivot, Vector3.up, 100f);
            }
            foreach (var tr in doorPlus) StripColliders(tr);
            foreach (var tr in doorMinus) StripColliders(tr);
            // 门楣装饰板（WoodTympanum）在闭合门后整块填充门洞：开门状态下删除
            foreach (var tr in church.GetComponentsInChildren<Transform>(true))
                if (tr.name == "Church_Portal_WoodTympanum")
                { UnityEngine.Object.DestroyImmediate(tr.gameObject); break; }
            var colliders = 0;
            foreach (var filter in church.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null || filter.GetComponent<MeshCollider>() != null) continue;
                // 门扇子树不参与碰撞（开着的门不需要）
                bool underDoor = false;
                for (var p = filter.transform; p != null; p = p.parent)
                    if (p == leafPlus || p == leafMinus) { underDoor = true; break; }
                // 塔楼string course 在源模型里是贯穿塔基的实心板（外饰带），
                // 挡住门厅通行——剥掉其碰撞（可见面全部在墙体内）
                if (filter.name.StartsWith("Church_TowerCornice", StringComparison.Ordinal)) continue;
                if (underDoor) continue;
                var mc = filter.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = filter.sharedMesh;
                colliders++;
            }
            // 中殿两盏烛光（实时无阴影）：进门后读得到石壁与祭坛方向
            BVBuilder.PointLight("Lamp_Church_Nave_A", new Vector3(32, UpperY + 3.2f, 29.5f), "#D9A441", 8f, .9f, realtime: true, parent: t);
            BVBuilder.PointLight("Lamp_Church_Nave_B", new Vector3(32, UpperY + 3.2f, 36f), "#E8C87A", 9f, .8f, realtime: true, parent: t);
            Debug.Log($"[LayoutB] 教堂门扇内开，逐网格碰撞 {colliders} 只，中殿烛光 2 盏。");
        }

        static void StripColliders(Transform root)
        {
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
        }

        /// <summary>巨构成品：FBX 槽位 Monument_* → Unity 材质表，逐网格碰撞。</summary>
        static void LandmarkMonument(Transform t)
        {
            const string kit = "Assets/Art/Environment/Architecture/SplitMonument/";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(kit + "SplitMonument.fbx");
            if (source == null) throw new FileNotFoundException(kit + "SplitMonument.fbx");
            var mono = (GameObject)PrefabUtility.InstantiatePrefab(source, t);
            mono.name = "LayoutB_Monument";
            mono.transform.position = new Vector3(47.5f, UpperY, 24f);
            foreach (var r in mono.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].name.StartsWith("Monument_", StringComparison.Ordinal)) continue;
                    var mapped = MonumentMat(slots[i].name);
                    if (slots[i] != mapped) { slots[i] = mapped; changed = true; }
                }
                if (changed) r.sharedMaterials = slots;
            }
            foreach (var filter in mono.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null || filter.GetComponent<MeshCollider>() != null) continue;
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
        }

        /// <summary>巨构四材质：Formed 粗野混凝土 / PrecastEdges 预制边 / 氧化钢 / 维护玻璃。</summary>
        static Material MonumentMat(string key)
        {
            string dir = "Assets/Art/Environment/Architecture/SplitMonument/";
            string path = dir + key + "_Urp.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key + "_Urp" };
            switch (key)
            {
                case "Monument_Concrete_Formed":
                    m.color = new Color(.48f, .52f, .54f); m.SetFloat("_Smoothness", .38f);
                    break;
                case "Monument_Concrete_PrecastEdges":
                    m.color = new Color(.55f, .58f, .60f); m.SetFloat("_Smoothness", .30f);
                    break;
                case "Monument_OxidizedSteel":
                    m.color = new Color(.31f, .35f, .37f); m.SetFloat("_Smoothness", .45f);
                    m.SetFloat("_Metallic", .55f);
                    break;
                case "Monument_MaintenanceGlass":
                    m.color = new Color(.50f, .65f, .66f, .40f); m.SetFloat("_Smoothness", .8f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_ZWrite", 0f);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    break;
                default:
                    throw new InvalidOperationException("未识别的巨构材质 " + key);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void LandmarkRailhouse(Transform t)
        {
            var prefab = P1RailhouseSetup.ImportRailhouse();
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, t);
            house.name = "LayoutB_Railhouse";
            house.transform.position = new Vector3(-34, 0, 6);
            house.transform.rotation = Quaternion.Euler(0, 180f, 0);
            // 进出化：开门扇+逐网格碰撞+室内灯（与 V03 同一套 DressHouse）
            P1RailhouseSetup.DressHouse(house, t);
        }

        static Bounds BoundsOf(GameObject go)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        /// <summary>玩家装置：与 TownMVDGenerator.Player 同构（身高收至 1.62 过教堂门洞；
        /// stepOffset .35 过 0.3 踏步）。spawn 由调用方给（旅馆房内出生）。</summary>
        static void Rig(Vector3 spawn, float yaw)
        {
            var managers = new GameObject("RuntimeManagers");
            var game = managers.AddComponent<PrototypeGameManager>();
            game.WorldOnly = true;
            // #15 审查：跌落/重置坐标按本图配置，不再用旧灰盒 (-230,.05,-160)（在 LayoutB 范围外）。
            game.FallSafePoint = FallSafePoint;                // 旅馆门前下街街面（顶面 y=0）
            game.RespawnPoint = spawn;                           // 房内出生，重开 = 开局状态
            game.RespawnYaw = yaw;
            managers.AddComponent<MemoryAmbience>().Game = game;
            var perspectives = managers.AddComponent<PerspectiveManager>();
            perspectives.Game = game;
            game.Perspectives = perspectives;
            var moonGo = GameObject.Find("MoonLight");
            if (moonGo != null) perspectives.Sun = moonGo.GetComponent<Light>();

            var go = new GameObject("Player");
            go.transform.position = spawn;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.layer = 2;
            go.tag = "Player"; // PhotoInspect/交互依赖 Player tag（PR65 复审）
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.72f;
            cc.radius = .22f;
            cc.center = new Vector3(0, .86f, 0);
            cc.stepOffset = .28f;
            cc.skinWidth = .02f;
            var player = go.AddComponent<FirstPersonController>();
            player.Game = game;
            game.Player = player;
            var cam = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(go.transform, false);
            cam.transform.localPosition = new Vector3(0, 1.65f, 0);   // 与控制器 EyeHeight 一致：只在这里设一次
            cam.fieldOfView = 70;
            cam.nearClipPlane = .06f;
            cam.farClipPlane = 1100;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.gameObject.AddComponent<AudioListener>();
            player.View = cam;
            var interactor = go.AddComponent<PlayerInteractor>();
            interactor.Game = game;
            interactor.View = cam;
            var hud = managers.AddComponent<MVDHUD>();
            hud.Game = game;
            hud.Interactor = interactor;
            // 照片模式（#30）：与 V03 一致挂在管理器上，进场即可用 P 进出，不建第二台相机。
            var photo = managers.AddComponent<PhotoMode>();
            photo.Game = game;
        }

        static void AddToBuildSettings()
        {
            var current = EditorBuildSettings.scenes;
            // 已存在但禁用的条目：重新启用，而不是直接 return（PR65 复审）。
            foreach (var s in current)
            {
                if (s.path != ScenePath) continue;
                if (!s.enabled) { s.enabled = true; EditorBuildSettings.scenes = current; }
                return;
            }
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(current) { new EditorBuildSettingsScene(ScenePath, true) };
            EditorBuildSettings.scenes = list.ToArray();
        }

        internal static void WireFootsteps()
        {
            var player = GameObject.Find("Player");
            var footsteps = player.GetComponent<SurfaceFootsteps>() ?? player.AddComponent<SurfaceFootsteps>();
            var speaker = player.GetComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.volume = .27f;
            speaker.spatialBlend = .24f;
            speaker.outputAudioMixerGroup = AssetDatabase.LoadAssetAtPath<AudioMixer>(
                ImmersiveAudioAssets.DirectoryPath + "/TownSoundscape.mixer").FindMatchingGroups("Interaction").Single();

            string root = BVBuilder.RootName + "/";
            var wood = new System.Collections.Generic.List<Collider>
            {
                Floor(root + "LayoutB/Hotel_RoomFloor"),
                Floor(root + "LayoutB/Hotel_Slab_W"),
                Floor(root + "P0_BasementBar/Floor"),
            };
            var hall = GameObject.Find(root + "P0_BasementBar");
            wood.AddRange(hall.GetComponentsInChildren<Collider>().Where(collider =>
                collider.name.StartsWith("FloorTile_", StringComparison.Ordinal)));
            var houseFloor = GameObject.Find("AlphaMainline/AlphaContentRoot/Alpha_AnthonyHouse/Floor");
            if (houseFloor != null) wood.Add(houseFloor.GetComponent<Collider>());
            var repairHome = GameObject.Find("AlphaMainline/Alpha_RepairmanHouse");
            if (repairHome != null)
            {
                var building = repairHome.transform.Find("Building");
                wood.AddRange(repairHome.GetComponentsInChildren<Collider>().Where(collider =>
                    collider.name.StartsWith("Repair_Floor", StringComparison.Ordinal) ||
                    collider.transform.parent == building && collider.name is "Interior" or "Shell" or "Floor"));
            }
            footsteps.WoodFloors = wood.Distinct().ToArray();
            footsteps.WoodSteps = LoadSteps("Wood");
            footsteps.StoneSteps = LoadSteps("Stone");
        }

        public static void RefreshFootsteps()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            WireFootsteps();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存正式场景脚步接线。");
            Debug.Log("[LayoutB] FOOTSTEPS_WIRED");
        }

        static Collider Floor(string path)
        {
            var floor = GameObject.Find(path)?.GetComponent<Collider>();
            return floor ?? throw new InvalidOperationException("脚步接线缺少地面碰撞体：" + path);
        }

        static AudioClip[] LoadSteps(string surface)
        {
            return Enumerable.Range(1, 4).Select(i =>
            {
                string path = $"{TownMVDGenerator.Root}Audio/AlphaFoley/{surface}Step{i}.wav";
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException(path);
            }).ToArray();
        }
    }
}
