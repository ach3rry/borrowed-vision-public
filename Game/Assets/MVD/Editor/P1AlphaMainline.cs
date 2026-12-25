using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #64/#71 正式主线增量装配：在已生成的 Town 场景内接入 α0.1 谜题模块与运行时接线。
    /// 必须在 P1TownLayoutB.Run 之后运行（酒馆由 PlaceAlpha 提供）。幂等：同名根对象先删除再重建。
    /// 关键依赖（酒馆琴体、酒馆门）缺失或数量不对时直接失败，不静默跳过——否则会生成一张
    /// 「看起来装好了、实际进不去也存不了」的图。
    /// 这是「可移动壳体 + 锚点」的装配样板，不是最终美术，也不代表正式三日流程。
    /// </summary>
    public static class P1AlphaMainline
    {
        const string ScenePath = TitleSceneBuilder.TownScenePath;
        const string PhonePrefab = "Assets/Art/Props/RotaryPhone/RotaryPhone.prefab";
        const string ClockPrefab = "Assets/Art/Props/GridLinePanels/ClockRepairPanel.prefab";
        const string RootName = "AlphaMainline";

        static readonly Vector3 ClockAt = new Vector3(27.0f, 0.2f, 21.0f);

        [MenuItem("Tools/Group 9/P1/Alpha Mainline Wire (LayoutB)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Apply(scene);
        }

        internal static void Apply(Scene scene)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            foreach (var legacyPaper in Object.FindObjectsByType<Sudoku4x4Puzzle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (legacyPaper.name == "Alpha_NewspaperSudoku") Object.DestroyImmediate(legacyPaper.gameObject);

            var root = new GameObject(RootName);
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var player = game != null ? game.Player : Object.FindAnyObjectByType<FirstPersonController>();
            if (game == null || player == null) throw new System.InvalidOperationException("LayoutB 缺少 PrototypeGameManager/Player，请先运行 P1TownLayoutB。");

            var input = root.AddComponent<AlphaInputCoordinator>();
            input.Game = game;
            input.Player = player;
            input.OverlayMode = GameplayMode.Inspect;
            input.ManageBagShortcut = false;

            var home = PlaceRepairmanHome(root.transform, game, player);
            var phone = Place<RotaryPhone>(PhonePrefab, home, RepairmanAnchor(home, "Anchor_Phone").position, "Alpha Phone");
            var clock = Place<GridLinePanel>(ClockPrefab, root.transform, ClockAt, "Alpha Clock Panel");
            // ESC 统一由协调器处理；模块自己的 ESC 在叠层期间也不生效，避免同帧双触发。
            phone.HandleEscape = false;
            clock.HandleEscape = false;

            // 钢琴：酒馆（P1TavernInterior.PlaceAlpha）自带琴体，这里只挂挑战、演奏驱动和 E 入口，不另放琴。
            var piano = SingleInScene<UprightPiano>("酒馆琴体 UprightPiano");
            var challenge = piano.GetComponent<PianoBassChallenge>() ?? piano.gameObject.AddComponent<PianoBassChallenge>();
            challenge.Piano = piano;
            challenge.UseTavernScore();

            var practice = piano.GetComponent<UprightPianoPractice>() ?? piano.gameObject.AddComponent<UprightPianoPractice>();
            practice.Piano = piano;
            practice.View = player.View;
            practice.ShowInstructions = true;
            practice.ShowWorkshopNavigation = false;
            practice.BassChallenge = challenge;
            var pianoUse = piano.GetComponent<InteractRelay>() ?? piano.gameObject.AddComponent<InteractRelay>();
            pianoUse.PromptText = "弹一段琴";

            var door = SingleInScene<TavernDoor>("酒馆门 TavernDoor");
            door.Game = game;   // 门的提示与「门口有人不关门」依赖它

            if (phone.Data.PuzzleId != AlphaPuzzleState.PhonePuzzleId || phone.Data.PuzzleId != "phone." + phone.Data.DialNumber())
                throw new System.InvalidOperationException("电话目录与正式剧情不一致，请检查 Exchange.json。");
            var phoneBridge = Bridge(root.transform, "Bridge Phone", phone.Data.PuzzleId, false);
            var clockBridge = Bridge(root.transform, "Bridge Clock", "grid.clock", false);
            var pianoBridge = Bridge(root.transform, "Bridge Piano", "piano.bass", false);
            var doorBridge = Bridge(root.transform, "Bridge Tavern Door", "door.tavern", true);

            WireRestore(phone, phoneBridge);
            WireRestore(clock, clockBridge);
            WireRestore(piano.GetComponent<PianoBassChallenge>(), pianoBridge);
            WireDoor(door, doorBridge);

            var flow = root.AddComponent<AlphaMainlineFlow>();
            flow.Game = game;
            flow.Player = player;
            flow.Input = input;
            flow.Phone = phone;
            flow.PhoneId = phoneBridge.PuzzleId;
            flow.ClockPanel = clock;
            flow.PianoPractice = practice;
            flow.PianoUse = pianoUse;
            flow.TavernDoor = door;
            flow.TavernApproach = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar/Stair13").transform;
            flow.PhoneBridge = phoneBridge;
            flow.ClockBridge = clockBridge;
            flow.PianoBridge = pianoBridge;
            flow.DoorBridge = doorBridge;
            flow.TitleScene = TitleSceneBuilder.TitleScenePath;
            flow.StageRules.Add(new AlphaMainlineFlow.StageRule { OnSolved = "grid.tavern", DoorId = flow.DoorId, Unlock = true });
            flow.PhoneClues = new[]
            {
                WorkbenchClue("AriesNote", "Anchor_Clue_Aries"),
                WorkbenchClue("ScorpioNotice", "Anchor_Clue_Scorpio"),
                WorkbenchClue("LibraToolbox", "Anchor_Clue_Libra"),
                WorkbenchClue("AquariusDirectory", "Anchor_Clue_Aquarius"),
            };
            PlaceExchangeClues(home, phone, flow.PhoneClues);

            // —— 内容装配（#92）：住宅/教堂/巨钟/报纸数独/知识锁/读物/结局漫画 ——
            var content = P1AlphaContent.Apply(root.transform, game, player, clock);
            flow.Inventory = content.Inventory;
            flow.Bag = content.Bag;
            flow.Keys = content.Keys;
            flow.Content = content.Stations;
            door.LockPanel = content.Stations.Find(station => station.Id == "grid.tavern").Grid;
            flow.Landmark = content.Clock;
            game.GetComponent<MVDHUD>().Alpha = flow;
            // 手感（#24）：走 2.1 m/s、Shift 4.0 m/s，加速/制动分开；跳高 .46 m。
            player.Sensitivity = .09f;
            player.Speed = 2.1f;
            player.SprintSpeed = 4.0f;
            player.SmoothMovement = true;
            player.JumpHeight = .46f;
            player.GetComponent<PlayerInteractor>().Range = 3.0f;
            // TownCompact 3.3：街面方向招牌取消（金匙酒馆/钟表广场），路线交给环境引导与光尘。
            P1TownLayoutB.WireFootsteps();

            RotaryPhoneClue WorkbenchClue(string asset, string anchor) =>
                Place<RotaryPhoneClue>("Assets/Art/Props/RotaryPhone/" + asset + ".prefab", home,
                    RepairmanAnchor(home, anchor).position, asset);

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Alpha 主线装配场景保存失败。");
            AssetDatabase.SaveAssets();
            Debug.Log("[AlphaMainline] 已装配电话/连线面板、酒馆琴体演奏、门接线与 " +
                      content.Stations.Count + " 个内容站：" + ScenePath);
        }

        internal static void PlaceExchangeClues(Transform home, RotaryPhone phone, RotaryPhoneClue[] clues)
        {
            if (home.TryGetComponent<RepairmanResidence>(out var residence))
            {
                var basePoint = RepairmanAnchor(home,"Anchor_Phone");
                basePoint.SetPositionAndRotation(home.TransformPoint(new Vector3(4.64f,.7846f,7.72f)),home.rotation * Quaternion.Euler(0,180,0));
                var book = RepairmanAnchor(home,ClueAnchors[3]);
                book.SetPositionAndRotation(home.TransformPoint(new Vector3(5.085f,.7846f,7.73f)),home.rotation * Quaternion.Euler(0,-5,0));
                foreach (var point in new[]{basePoint,book})
                    if (PrefabUtility.IsPartOfPrefabInstance(point)) PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                PlaceAt(phone.transform, basePoint);
                for (int i = 0; i < ClueAnchors.Length; i++)
                    PlaceAt(clues[i].transform, RepairmanAnchor(home, ClueAnchors[i]));
                residence.Phone = phone;
                residence.Clues = clues;
                return;
            }
            var desktop = RepairmanAnchor(home, "Repair_DeskOilcloth").GetComponent<Renderer>().bounds;
            var phoneAt = RepairmanAnchor(home, "Anchor_Phone").position;
            phoneAt.y = desktop.max.y + .001f;
            phone.transform.position = phoneAt;
            // 台面左侧是检修记录，右侧用可翻阅电话簿替换装饰登记册。
            clues[0].transform.position = new Vector3(desktop.min.x + .14f, desktop.max.y + .0035f, desktop.center.z - .085f);
            clues[3].transform.position = new Vector3(desktop.max.x - .24f, desktop.max.y + .001f, desktop.center.z + .01f);
            foreach (var part in home.GetComponentsInChildren<Transform>(true))
                if (part.name.StartsWith("Repair_DeskLedger", System.StringComparison.Ordinal))
                    part.gameObject.SetActive(false);
        }

        static readonly string[] ClueAnchors = {
            "Anchor_Clue_Aries", "Anchor_Clue_Scorpio", "Anchor_Clue_Libra", "Anchor_Clue_Aquarius"
        };

        static void PlaceAt(Transform item, Transform anchor)
        {
            item.SetPositionAndRotation(anchor.position, anchor.rotation);
            if (PrefabUtility.IsPartOfPrefabInstance(item)) PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }

        [MenuItem("Tools/Group 9/P1/接入维修师住宅初定方案")]
        public static void RefreshRepairmanResidence()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
            if (!flow || !story) throw new System.InvalidOperationException("正式小镇缺少主线或剧情。");
            var previous = flow.Phone.transform.parent;
            var home = PlaceRepairmanHome(previous.parent, flow.Game, flow.Player);
            flow.Phone.transform.SetParent(home, true);
            foreach (var clue in flow.PhoneClues) clue.transform.SetParent(home, true);
            PlaceExchangeClues(home, flow.Phone, flow.PhoneClues);
            story.SpawnPoint.SetPositionAndRotation(flow.Game.RespawnPoint, Quaternion.Euler(0f, flow.Game.RespawnYaw, 0f));
            story.SpawnYaw = flow.Game.RespawnYaw;
            Object.DestroyImmediate(previous.gameObject);
            P1TownLayoutB.WireFootsteps();
            Physics.SyncTransforms();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存平面小镇。");
            Debug.Log("[AlphaMainline] 维修师住宅初定方案已接入平面小镇。");
        }

        static Transform PlaceRepairmanHome(Transform root, PrototypeGameManager game, FirstPersonController player)
        {
            const string residencePath = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(residencePath);
            if (prefab == null) throw new FileNotFoundException("请先导出维修师住宅初定方案。", residencePath);
            var home = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, root)).transform;
            home.name = "Alpha_RepairmanHouse";
            var residence = home.GetComponent<RepairmanResidence>();
            home.position += TownLayoutConfig.ResidenceEntry - residence.Entry.position;   // 统一布局单源（TownCompact）
            foreach (var door in home.GetComponentsInChildren<HouseDoor>()) door.Game = game;
            var entrance = residence.FrontDoor;
            entrance.OpenAngle = -90f;
            entrance.PromptText = "开门";
            PrefabUtility.RecordPrefabInstancePropertyModifications(entrance);

            // 外墙在室内净尺寸处收边，四角各留出一个墙厚的空隙。
            var building = entrance.transform.parent.parent;
            var render = building.Find("Shell").GetComponent<MeshRenderer>().sharedMaterials[1];
            foreach (float x in new[] { -.15f, 5.95f })
                foreach (float z in new[] { -.15f, 8.25f })
                    BVBuilder.Box("Residence corner pier", new Vector3(.322f, 3.1f, .322f),
                        building.TransformPoint(new Vector3(x, 1.55f, z)), render, home);
            var spawn = residence.Spawn.position;
            float yaw = residence.Spawn.eulerAngles.y;
            game.RespawnPoint = spawn;
            game.RespawnYaw = yaw;
            player.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, yaw, 0f));
            return home;
        }

        static Transform RepairmanAnchor(Transform home, string name)
        {
            foreach (var node in home.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            throw new System.InvalidOperationException("维修师住所缺少锚点 " + name);
        }

        static T SingleInScene<T>(string label) where T : Component
        {
            var found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (found.Length != 1)
                throw new System.InvalidOperationException(
                    "LayoutB 需要" + label + "恰好一个，实际 " + found.Length + " 个。请先运行 P1TownLayoutB（酒馆已切到 PlaceAlpha）。");
            return found[0];
        }

        static T Place<T>(string prefabPath, Transform parent, Vector3 at, string name) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new FileNotFoundException("缺少 Prefab：" + prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = at;
            var component = go.GetComponent<T>();
            if (component == null) throw new System.InvalidOperationException(prefabPath + " 缺少 " + typeof(T).Name);
            return component;
        }

        static AlphaPuzzleBridge Bridge(Transform parent, string name, string id, bool door)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var bridge = go.AddComponent<AlphaPuzzleBridge>();
            bridge.PuzzleId = id;
            bridge.IsDoor = door;
            return bridge;
        }

        static void WireRestore(MonoBehaviour module, AlphaPuzzleBridge bridge)
        {
            // 用动态 bool 参数（不是 AddBoolPersistentListener 的静态值），否则恢复永远传 false。
            if (module is RotaryPhone phone)
                UnityEditor.Events.UnityEventTools.AddPersistentListener(bridge.ApplyRestoredSolved, phone.RestoreSolved);
            else if (module is GridLinePanel panel)
                UnityEditor.Events.UnityEventTools.AddPersistentListener(bridge.ApplyRestoredSolved, panel.RestoreSolved);
            else if (module is PianoBassChallenge piano)
                UnityEditor.Events.UnityEventTools.AddPersistentListener(bridge.ApplyRestoredSolved, piano.RestoreSolved);
        }

        /// <summary>门走原子双状态恢复，并把锁/开变化接回桥接记账（#90 复审）。</summary>
        static void WireDoor(TavernDoor door, AlphaPuzzleBridge bridge)
        {
            ClearFormerBridge(door.OnLockedChanged, nameof(AlphaPuzzleBridge.RecordDoorStateLocked));
            ClearFormerBridge(door.OnOpenChanged, nameof(AlphaPuzzleBridge.RecordDoorStateOpen));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(bridge.ApplyRestoredDoorAtomic, door.Restore);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(door.OnLockedChanged, bridge.RecordDoorStateLocked);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(door.OnOpenChanged, bridge.RecordDoorStateOpen);
        }

        static void ClearFormerBridge(UnityEventBase change, string method)
        {
            for (int i = change.GetPersistentEventCount() - 1; i >= 0; i--)
                if (change.GetPersistentTarget(i) == null && change.GetPersistentMethodName(i) == method)
                    UnityEditor.Events.UnityEventTools.RemovePersistentListener(change, i);
        }
    }
}
