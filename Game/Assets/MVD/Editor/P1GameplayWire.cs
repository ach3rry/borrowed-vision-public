using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>V03 玩法针：把沉浸式玩法（对话/借眼/检视/档案）接进 Town_MVD_V03。
    /// 只加玩法，不动场景既有美术调校——不变式见 文档/计划/2026-11-24-计划A-玩法迁移进V03.md。
    /// 幂等：可重复运行（先删旧 ImmersionGenerated 与旧组件再建）。契约测试：BVSceneTests T61–T64。</summary>
    public static class P1GameplayWire
    {
        const string GeneratedRoot = "ImmersionGenerated";
        const string Art = ImmersiveTownGenerator.Art;

        /// <summary>重建链（P1Fenestration.Run 等）重铺临街建筑后调用：把被重铺抹掉的玩法接线补回来。
        /// 只在场景已接过玩法时生效；没接过则什么都不做。
        /// 已知会被重建抹掉的一项：书店死门 RecessedDoor 以激活态回来，堵在可开合的门前（2026-11-24 由 T63 抓出）。</summary>
        public static void RepairAfterRebuild()
        {
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null || game.Experience == null) return;       // 未接玩法：不插手
            var bookshop = GameObject.Find("GeneratedEnvironment/Bookshop");
            var dead = bookshop == null ? null : bookshop.transform.Find("RecessedDoor");
            if (dead == null) { Debug.LogWarning("[P1GameplayWire] 重建后找不到 GeneratedEnvironment/Bookshop/RecessedDoor，书店门状态待核。"); return; }
            if (dead.gameObject.activeSelf)
            {
                dead.gameObject.SetActive(false);
                Debug.Log("[P1GameplayWire] 重建后已重新关闭书店死门（可开合的门让位）。");
            }
        }

        // —— V03 书店实测（原点 (-49,0,18)，临街面 z=11，室内 x∈[-52.6,-45.4] z∈[11,25]，门洞 x=-46.38）——
        static readonly Vector4 BookshopZone = new Vector4(-52.6f, -45.4f, 11f, 25f);
        static readonly Vector3 CanopyPosition = new Vector3(-49, 3, 10);         // 临街面外的雨棚下
        static readonly Vector3 OldRadioPosition = new Vector3(-52.0f, 1.2f, 15.6f);
        static readonly Vector3 DeskPosition = new Vector3(-51.9f, 0, 14.8f);

        [MenuItem("Tools/Group 9/P1/Wire Gameplay (V03)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请停止运行后再接线。");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null) throw new InvalidOperationException("V03 缺 PrototypeGameManager。");
            if (game.Perspectives == null) throw new InvalidOperationException("V03 的 PrototypeGameManager.Perspectives 未连。");

            // —— ① 幂等清理：只碰 ImmersionGenerated 与 RuntimeManagers 上的玩法组件 ——
            var old = GameObject.Find(GeneratedRoot);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            foreach (var component in game.GetComponents<Component>())
                if (component is ImmersiveExperience || component is ItemInspection || component is ImmersiveVision
                    || component is ImmersiveHUD || component is SpatialSoundscape)
                    UnityEngine.Object.DestroyImmediate(component);
            // 站长身上的旧人形（上轮放的 prefab 子实例）也要清，否则越叠越多
            foreach (var stale in UnityEngine.Object.FindObjectsByType<HumanoidNpcBehaviour>(UnityEngine.FindObjectsInactive.Include))
                UnityEngine.Object.DestroyImmediate(stale.gameObject);

            // —— ② 组件与连线（全在 RuntimeManagers 上：ItemInspection 要求 HUD 与 Experience 同对象）——
            var root = new GameObject(GeneratedRoot).transform;
            var experience = game.gameObject.AddComponent<ImmersiveExperience>();
            experience.Game = game; game.Experience = experience;
            experience.Interactor = game.Player.GetComponent<PlayerInteractor>();   // 不改 Range（V03 为 3）
            experience.BookshopZone = BookshopZone;
            game.GetComponent<MVDHUD>().enabled = false;                             // 关旧 HUD，防叠画（保留可回滚）
            var sound = game.gameObject.AddComponent<SpatialSoundscape>();
            sound.Game = game;
            ImmersiveAudioAssets.Configure(sound);
            sound.BookshopZone = BookshopZone; sound.CanopyPosition = CanopyPosition; sound.BroadcastPosition = OldRadioPosition;
            experience.Sound = sound;
            var hud = game.gameObject.AddComponent<ImmersiveHUD>(); hud.Experience = experience;
            experience.Inspection = game.gameObject.AddComponent<ItemInspection>(); experience.Inspection.Experience = experience;
            // 照片模式不在此挂：ImmersiveExperience.Start 运行时注册（幂等），存量场景免重建（#47）
            experience.Records = ImmersiveProps.LoadRecords();
            var ctx = ImmersiveProps.CreateContext(root, experience);

            // —— ③ 交互物 ——
            experience.BookDoor = BuildBookshopEntrance(ctx);
            ImmersiveProps.HistoryBook(ctx, DeskPosition + new Vector3(-.15f, 1.25f, -.8f), 90f);
            ImmersiveProps.OldPhotograph(ctx, DeskPosition + new Vector3(-.15f, 1.25f, .1f), 90f);
            ImmersiveProps.OldRadio(ctx, OldRadioPosition, 90f);
            experience.Drawer = ImmersiveProps.ArchiveInterior(ctx, new Vector3(76, 0, 0));
            experience.ArchiveDoor = ImmersiveProps.Door(ctx, "ArchiveSwingDoor", new Vector3(64, 0, -1.3f), -90, 2.6f, 2.6f, 100, SceneAction.ArchiveDoor);
            var archiveOld = game.Door; if (archiveOld != null) archiveOld.SetActive(false);   // 原封存门让位给可开合的门

            // —— ④ 三视角：复用已生成的 profile 资产；两个记忆印记只在对应视角显形 ——
            var vision = game.gameObject.AddComponent<ImmersiveVision>();
            experience.Vision = vision; vision.Experience = experience; game.Perspectives.Immersion = vision;
            vision.RevealShader = Shader.Find("Group9/Immersion/MemoryReveal");
            var profiles = ImmersiveProps.LoadProfiles();
            foreach (var profile in profiles) if (profile == null) throw new FileNotFoundException("视角配置资产缺失（Immersion/Data/Vision_*.asset）。");
            vision.Profiles = profiles;
            var stationMark = ImmersiveProps.Mark(ctx, "StationMemoryMark", new Vector3(-42, 2, 6.77f), 0f, "07\n末班车后留灯", "station_mark");
            var archiveMark = ImmersiveProps.Mark(ctx, "ArchiveMemoryMark", new Vector3(55, 1.9f, -6.2f), -90f, "07\n联络台 / 旧线", "past_mark");
            vision.Bindings = new[]
            {
                new VisionBinding { Target = stationMark, VisibleIn = PerspectiveId.StationMaster },
                new VisionBinding { Target = archiveMark, VisibleIn = PerspectiveId.Archivist },
            };
            foreach (var binding in vision.Bindings) binding.Target.SetActive(false);

            // —— ⑤ NPC：站长换成真人形 prefab（V03 原为空网格占位）；档案员=程序化人偶 ——
            ImmersiveProps.StreetNotice(ctx, new Vector3(-60, 1.45f, 3.8f));
            var station = GameObject.Find("npc_station_master");
            if (station == null) throw new InvalidOperationException("V03 缺 npc_station_master。");
            StationMasterAssets.Place(station, game, ImmersiveProps.StationTimetable(ctx), station.transform.position, 180f);
            var archivistNpc = GameObject.Find("npc_archivist");
            Vector3 archivistFeet = archivistNpc != null ? new Vector3(archivistNpc.transform.position.x, 0, archivistNpc.transform.position.z) : new Vector3(58, 0, -7);
            if (archivistNpc != null)
            {
                var mr = archivistNpc.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
            ImmersiveProps.Archivist(ctx, archivistFeet, 0f);
            ImmersiveProps.Shelter(ctx, "TimetableShelter", new Vector3(-64, 0, 8), false);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("玩法针未能保存场景。");
            Debug.Log($"[P1GameplayWire] 玩法接线完成：{experience.Records.Length} 条资料 / 9 个交互物 / 3 视角 / 站长=真 prefab / 档案员 @({archivistFeet.x:F0},{archivistFeet.z:F0})。场景 {scene.path}");
        }

        /// <summary>V03 书店原门 RecessedDoor 是带碰撞的死门 → 失活它（保留可回滚），在同一门洞装可开合的门。
        /// 门洞按 V03 场景实测（YAML 碰撞盒）：左壁 ShopCentralPier 右缘 x=-46.99、右壁 ShopPartyPier 左缘 x=-45.77（净宽 1.22）；
        /// 上沿 GroundFloorHead 下缘 y=2.68 —— 门高取 2.60 留 8cm 余量，否则门扇插进横梁碰撞体，SwingDoor 会判"有东西挡门"而打不开。</summary>
        static SwingDoor BuildBookshopEntrance(ImmersiveProps.Ctx ctx)
        {
            // V03 的 7 栋临街建筑各有一扇同名 RecessedDoor：GameObject.Find 会任意命中一扇——必须按路径找书店那扇。
            var bookshop = GameObject.Find("GeneratedEnvironment/Bookshop");
            var dead = bookshop == null ? null : bookshop.transform.Find("RecessedDoor");
            if (dead == null) throw new InvalidOperationException("V03 书店原门 GeneratedEnvironment/Bookshop/RecessedDoor 不存在（场景结构变了，核对门洞坐标）。");
            dead.gameObject.SetActive(false);
            // 铰点在门洞左缘、临街面 z=11；门扇沿铰点局部 +X 伸出；开向室内（-100°）。
            return ImmersiveProps.Door(ctx, "BookshopSwingDoor", new Vector3(-46.99f, 0, 11.0f), 0f, 1.20f, 2.60f, -100f, SceneAction.BookDoor);
        }
    }
}
