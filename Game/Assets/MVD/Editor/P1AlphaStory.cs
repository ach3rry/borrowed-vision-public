using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// α0.2 三日主线在正式图上的装配（#71）：在 P1AlphaMainline 与街景都摆好之后运行，只往场景里加东西。
    ///
    ///   · 巨钟的面板：四天各一块，加上停摆那天（沿用原来的检修面板）和最后一块；按阶段轮换；
    ///   · 剧情导演、对话执行器、小镇时期；
    ///   · 人物：安东尼、伊万、主教（中殿与内室各一位）、摆渡人——内室的两个交给原有的祷告演出；
    ///   · 八点的钟声与工厂的声源、结局分镜的字幕。
    ///
    /// 幂等：同名根对象与上一次加进主线的面板站先清掉再重建。人物 Prefab 缺失时放一个明确的占位体并告警，
    /// 不让整张图因为少一个模型生成不出来。
    /// </summary>
    public static class P1AlphaStory
    {
        public const string RootName = "AlphaStory";
        const string Characters = "Assets/MVD/Characters/";
        const string Panels = "Assets/Art/Props/GridLinePanels/";
        const string Foley = "Assets/MVD/Audio/AlphaFoley/";
        const string StoryAudio = "Assets/MVD/Audio/AlphaStory/";
        const string Mixer = "Assets/MVD/Audio/Immersive/TownSoundscape.mixer";
        public static readonly string[] PanelOrder = { AlphaStoryBake.Day1, AlphaStoryBake.Day2, AlphaStoryBake.Stall };

        static readonly string[] ComicCaptions =
        {
            "钟立起来的时候，镇上还没有烟囱。人们听着钟声，也记得彼此的名字。",
            "后来厂房一栋接一栋。钟还在响，抬头听的人越来越少。",
            "祂提醒过。没有人停下。",
            "于是钟停在三点。人们开始忘记。",
            "修钟的人修好了钟。人们回到岗位。钟声之外的东西，仍没有人去修。",
        };

        [MenuItem("Tools/Group 9/Alpha/Build All α0.2 (Cast + Data + Story + Unified)")]
        public static void BuildAllAlpha02()
        {
            StoryCastAssets.BuildAll();
            PuzzleContentBake.RunData();
            AlphaStoryBake.Run();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            P1AlphaUnified.Run();
            Debug.Log("[AlphaStory] ALPHA02_FULL_BUILD_DONE");
        }

        [MenuItem("Tools/Group 9/Alpha/Story Wire (LayoutB)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            Apply(scene);
            // 重建 NPC 后必须重新接线每人独立的 NpcAnimationSetup controller；否则会退回 Prefab 的共享 Anthony controller。
            NpcAnimationSetup.Run();
            if (!EditorSceneManager.SaveScene(scene, TitleSceneBuilder.TownScenePath))
                throw new IOException("主线装配场景保存失败：" + TitleSceneBuilder.TownScenePath);
            AssetDatabase.SaveAssets();
        }

        public static AlphaStoryDirector Apply(Scene scene)
        {
            var flow = UnityEngine.Object.FindAnyObjectByType<AlphaMainlineFlow>();
            if (flow == null) throw new InvalidOperationException("正式图缺少 AlphaMainlineFlow，请先运行 P1AlphaMainline。");
            var game = flow.Game;
            var player = flow.Player;
            var story = AssetDatabase.LoadAssetAtPath<AlphaStoryData>(AlphaStoryBake.StoryAsset);
            if (story == null) throw new FileNotFoundException("缺少日程表，先运行 Build Story Assets：" + AlphaStoryBake.StoryAsset);

            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);

            var root = new GameObject(RootName);
            root.transform.SetParent(flow.transform, false);

            var runner = root.AddComponent<AlphaDialogueRunner>();
            runner.Game = game;
            runner.Player = player;
            runner.Input = flow.Input;
            runner.Inventory = flow.Inventory;

            var mood = root.AddComponent<AlphaWorldMood>();
            mood.Clock = flow.Landmark;

            var director = root.AddComponent<AlphaStoryDirector>();
            director.Story = story;
            director.Dialogue = runner;
            director.Mood = mood;
            var spawn = new GameObject("Spawn").transform;
            spawn.SetParent(root.transform, false);
            spawn.position = game.RespawnPoint;
            director.SpawnPoint = spawn;
            director.SpawnYaw = game.RespawnYaw;
            director.ExtraGates.Add(new AlphaStoryGate { Id = "doc.bible", Stage = "church.talk" });

            WirePanels(flow, director);
            PlaceCharacters(game, director);
            WireSound(flow, mood);
            WireComic();
            WireSignpostAndAccents(flow, root.transform);

            flow.Story = director;
            Physics.SyncTransforms();
            Debug.Log("[AlphaStory] 已装配三日主线：" + director.Npcs.Count + " 个人物，面板 " +
                      string.Join(" → ", director.ClockPanels));
            return director;
        }

        static bool IsStoryPanel(string id) =>
            !string.IsNullOrEmpty(id) && (id.StartsWith("grid.day", StringComparison.Ordinal) || id == AlphaStoryBake.Stall);

        // ————————————————————————————— 巨钟面板 —————————————————————————————

        static void WirePanels(AlphaMainlineFlow flow, AlphaStoryDirector director)
        {
            // 停摆那天用的就是惯常的检修面板：重跑时从上一次的内容站里取，第一次装配时它是正式图原来那块。
            GridLinePanel stall = flow.Content.Where(station => station != null && station.Id == AlphaStoryBake.Stall)
                .Select(station => station.Grid).FirstOrDefault(panel => panel != null);
            if (stall == null && flow.ClockPanel != null && flow.ClockPanel.name != "ClockFinal") stall = flow.ClockPanel;
            if (stall == null) throw new InvalidOperationException("正式图缺少巨钟检修面板（ClockPanel）。");

            // 其余几块销毁重摆，免得在钟上叠出两层。
            foreach (var station in flow.Content.ToArray())
            {
                if (!IsStoryPanel(station.Id)) continue;
                if (station.Grid != null && station.Grid != stall) UnityEngine.Object.DestroyImmediate(station.Grid.gameObject);
                flow.Content.Remove(station);
            }
            if (flow.ClockPanel != null && flow.ClockPanel != stall) UnityEngine.Object.DestroyImmediate(flow.ClockPanel.gameObject);

            // P1AlphaContent 把检修面板挪到了巨钟自带的检修位：其余几块沿用同一个位姿，轮到谁谁亮着。
            var parent = stall.transform.parent;
            Vector3 position = stall.transform.position;
            Quaternion rotation = stall.transform.rotation;
            Vector3 scale = stall.transform.localScale;
            stall.Label = "查看巨钟的检修面板";
            stall.HandleEscape = false;
            flow.Content.Add(new AlphaMainlineFlow.ContentStation { Id = AlphaStoryBake.Stall, Grid = stall });

            var final = Place("ClockFinal", parent, position, rotation, scale);
            var bridge = flow.ClockBridge;
            if (bridge != null)
            {
                var apply = bridge.ApplyRestoredSolved;
                for (int i = apply.GetPersistentEventCount() - 1; i >= 0; i--)
                    if (apply.GetPersistentTarget(i) == stall) UnityEventTools.RemovePersistentListener(apply, i);
                UnityEventTools.AddPersistentListener(apply, final.RestoreSolved);
            }
            flow.ClockPanel = final;

            var order = new List<string>();
            for (int day = 1; day <= 2; day++)
            {
                var panel = Place("ClockDay" + day, parent, position, rotation, scale);
                flow.Content.Add(new AlphaMainlineFlow.ContentStation { Id = "grid.day" + day, Grid = panel });
                order.Add("grid.day" + day);
            }
            order.Add(AlphaStoryBake.Stall);
            order.Add(flow.ClockId);
            director.ClockPanels = order.ToArray();
        }

        static GridLinePanel Place(string prefab, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Panels + prefab + ".prefab");
            if (asset == null) throw new FileNotFoundException("缺少面板 Prefab，先运行 Build Story Assets：" + prefab);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            instance.name = prefab;
            instance.transform.SetPositionAndRotation(position, rotation);
            instance.transform.localScale = scale;
            var panel = instance.GetComponent<GridLinePanel>();
            panel.HandleEscape = false;   // ESC 统一由输入协调器处理
            return panel;
        }

        // ————————————————————————————— 人物 —————————————————————————————

        static void PlaceCharacters(PrototypeGameManager game, AlphaStoryDirector director)
        {
            AlphaDialogueScript Script(string id) =>
                AssetDatabase.LoadAssetAtPath<AlphaDialogueScript>(AlphaStoryBake.DataDir + "D_" + id + ".asset")
                ?? throw new FileNotFoundException("缺少对话：" + id);

            AlphaStoryNpc.Talk Talk(string stage, string script, string openAfter = "") => new AlphaStoryNpc.Talk
            { Stage = stage, Script = Script(script), OpenStationAfter = openAfter };

            // 幂等：人物挂在住宅/酒馆/教堂子树里，而那些子树是预制体实例——人物是实例的新增子物体，
            // 重跑装配不会自动消失，会叠出两份。先按名清扫再重摆。
            foreach (var node in AllTransforms().Where(n => NpcRootNames.Contains(n.name)).ToList())
                UnityEngine.Object.DestroyImmediate(node.gameObject);

            // —— 安东尼：自家卧室里，门锁接通后才在 ——
            var house = GameObject.Find("Alpha_AnthonyHouse");
            if (house != null)
            {
                var bedroom = Find(house.transform, "Anchor_Bedroom");
                var doorway = Find(house.transform, "Anchor_Doorway");
                if (!bedroom || !doorway) throw new InvalidDataException("安东尼住宅缺少卧室或门口锚点。");
                Vector3 feet = bedroom.position;
                float yaw = Yaw(feet, doorway.position);
                var anthony = Npc("Anthony", "安东尼", "Anthony", "anthony", house.transform, feet, yaw, 1.42f, .26f, game, director);
                anthony.AppearsFromStage = "anthony.door";
                anthony.IdleTalk = Script("idle.anthony");
                anthony.Talks.Add(Talk("anthony.talk", "anthony.talk"));
            }
            else throw new InvalidDataException("场景缺少安东尼住宅。");

            // —— 伊万：吧台后面 ——
            var ivanAnchor = AllTransforms().FirstOrDefault(node => node.name == P1TavernInterior.AnchorIvan);
            if (ivanAnchor != null)
            {
                var ivan = Npc("Ivan", "伊万", "Ivan", "ivan", ivanAnchor.parent, ivanAnchor.position,
                    ivanAnchor.eulerAngles.y, 1.64f, .3f, game, director);
                ivan.IdleTalk = Script("idle.ivan");
                ivan.Talks.Add(Talk("tavern.talk1", "ivan.1"));
                ivan.Talks.Add(Talk("tavern.talk2", "ivan.2"));
                ivan.Talks.Add(Talk("tavern.talk3", "ivan.3"));
            }
            else throw new InvalidDataException("酒馆缺少 Anchor_Ivan。");

            // —— 主教：中殿祭坛旁，讲完话后一直站这里；12-19 用户明确：不要手部动作，主教不进内室 ——
            var church = GameObject.Find("Alpha_ChurchNave");
            if (!church) throw new InvalidDataException("场景缺少正式教堂。");
            var tableau = church.GetComponentsInChildren<InnerRoomTableau>(true).Single();
            director.Tableau = tableau;
            AlphaStoryNpc nave = null;
            if (church != null)
            {
                nave = Npc("Bishop", "主教", "Bishop", "bishop", church.transform,
                    church.transform.TransformPoint(ChurchStep12Layout.BishopNave), church.transform.eulerAngles.y + 180f,
                    1.72f, .28f, game, director);
                nave.IdleTalk = Script("idle.bishop");
                // 约伯的问题就在主教的对话里：第一次从寒暄问起，想清楚再回来只问谜题本身。
                nave.Talks.Add(Talk("church.talk", "bishop.1"));
                nave.Talks.Add(Talk("church.talk", "bishop.1b"));
                nave.Talks.Add(Talk("church.return", "church.key.outro"));
            }
            else Debug.LogWarning("[AlphaStory] 场景里没有教堂，主教未放置。");

            if (tableau != null)
            {
                var reveal = church.transform.Find("Anchor_FerrymanReveal");
                if (!reveal) throw new InvalidDataException("教堂缺少摆渡人显现锚点。");
                // 旧版本在内室另放一个合十祷告的 Alpha_BishopInner；用户现要求他站外面、无手部动作。
                // 清掉旧内室主教，并让 tableau.Bishop 直接指向中殿那一位（不动、不换装、不再加 PrayerHandIK）。
                var staleBishop = tableau.Bishop;
                if (staleBishop != null && (nave == null || staleBishop != nave.transform))
                    UnityEngine.Object.DestroyImmediate(staleBishop.gameObject);
                foreach (var stale in AllTransforms().Where(t => t.name == "Alpha_BishopInner").ToArray())
                    UnityEngine.Object.DestroyImmediate(stale.gameObject);
                if (nave != null) tableau.Bishop = nave.transform;

                Vector3 riseAt = reveal.position;
                float riseYaw = tableau.Ferryman != null ? tableau.Ferryman.eulerAngles.y : 180f;
                var figure = tableau.Ferryman;
                if (figure != null) UnityEngine.Object.DestroyImmediate(figure.gameObject);
                var god = Npc("Ferryman", "摆渡人", "Ferryman", "ferryman", rootOf(tableau), riseAt, riseYaw, 1.90f, .3f, game, director);
                god.LockFacing = true;
                god.TalkPrompt = "与祂交谈";
                god.IdleTalk = Script("idle.ferryman");
                // 12-20 用户：进内室时摆渡人已在；由玩家主动 E 交谈，不自动开口。
                god.Talks.Add(new AlphaStoryNpc.Talk
                { Stage = "church.inner", Script = Script("god"), AfterTableau = true });
                tableau.Ferryman = god.transform;
                tableau.Story = director;
                tableau.InnerDoor = church.GetComponentsInChildren<HouseDoor>(true)
                    .FirstOrDefault(door => door != null && !string.IsNullOrEmpty(door.KeyId));
                tableau.InnerDoorway = church.transform.Find("Anchor_InnerDoor");
                // 12-20 用户：摆渡人「没有神秘感」。压低正面暖光（让兜帽真正遮出脸部阴影），
                // 背后加一盏冷蓝轮廓光；深蓝金线披带 + 三环徽记来自 VestmentBrocade 贴图。
                BVBuilder.PointLight("Ferryman candle bounce", god.transform.position + god.transform.rotation *
                    new Vector3(-.5f, 1.72f, .72f), "#FFE4CE", 1.25f, .44f, true, god.transform);
                BVBuilder.PointLight("Ferryman cold rim", god.transform.position + god.transform.rotation *
                    new Vector3(.58f, 2.10f, -.62f), "#7D9AD6", 1.55f, .56f, false, god.transform);
                // 教堂是预制体实例：对实例组件直接赋值不会落盘（上面的 DestroyImmediate 却会记成移除占位体），
                // 不显式记录覆盖，运行时 Bishop/Ferryman 就指向已删的占位体，一访问就 MissingReferenceException。
                PrefabUtility.RecordPrefabInstancePropertyModifications(tableau);
            }
            else Debug.LogWarning("[AlphaStory] 教堂缺少内室演出（InnerRoomTableau），摆渡人未放置。");
        }

        static IEnumerable<Transform> AllTransforms() =>
            UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        static readonly string[] NpcRootNames =
        {
            "Alpha_Anthony", "Alpha_Ivan", "Alpha_Bishop", "Alpha_Ferryman",
        };

        static Transform rootOf(Component component) => component.transform.parent != null ? component.transform.parent : component.transform;

        static Transform Find(Transform root, string name)
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node;
            return null;
        }

        static float Yaw(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            return Mathf.Abs(delta.x) + Mathf.Abs(delta.z) < .001f ? 0f : Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// 放一个人物。Prefab 在就用它的骨架与动作；不在（还没导入）就放一个看得出是占位的灰色胶囊，
        /// 交互与剧情照常走通。
        /// </summary>
        static AlphaStoryNpc Npc(string id, string display, string prefab, string person, Transform parent,
            Vector3 feet, float yaw, float height, float radius, PrototypeGameManager game, AlphaStoryDirector director)
        {
            var root = new GameObject("Alpha_" + id);
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up * (height * .5f);
            collider.radius = radius;
            collider.height = height;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Characters + prefab + "/" + prefab + ".prefab");
            var npc = root.AddComponent<AlphaStoryNpc>();
            npc.PersonId = person;
            npc.DisplayName = display;
            npc.TalkPrompt = "与" + display + "交谈";
            npc.Game = game;
            npc.Story = director;
            if (asset == null)
                throw new System.IO.InvalidDataException("缺少正式人物 Prefab，不允许用占位胶囊代替：" + Characters + prefab);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
            model.name = "Model";
            FitSilhouette(model.transform, person);
            npc.Animator = model.GetComponentInChildren<Animator>();
            if (npc.Animator == null || npc.Animator.avatar == null || !npc.Animator.avatar.isValid || !npc.Animator.avatar.isHuman)
                throw new System.IO.InvalidDataException("人物 Prefab 缺少有效 Humanoid Animator/Avatar：" + prefab);
            npc.Head = npc.Animator.GetBoneTransform(HumanBodyBones.Head);
            if (npc.Head == null) throw new System.IO.InvalidDataException("人物 Prefab 缺少 Head 骨骼：" + prefab);

            // 表演层：口型、眼神、点头与手势。模型没有表情 blendshape，靠 Mixamo 的 Jaw/眼骨做。
            var acting = root.AddComponent<CharacterActing>();
            acting.Npc = npc;
            acting.Animator = npc.Animator;
            acting.View = game != null && game.Player != null && game.Player.View != null ? game.Player.View.transform : null;
            var eye = root.AddComponent<CharacterEyeIris>();
            eye.Npc = npc; eye.Animator = npc.Animator; eye.Apply();
            var face = root.AddComponent<CharacterFaceMorphs>();
            face.Npc = npc;
            face.Animator = npc.Animator;
            face.Acting = acting;
            acting.Face = face;
            // 12-19 用户：摆渡人嘴唇不要动、身子也不要演。只停用表演层；CharacterFaceMorphs 保留但会跳过他的口型，
            // 只让他眨眼（全关就变蜡像）。
            if (person == "ferryman") acting.enabled = false;
            director.Npcs.Add(npc);
            return npc;
        }

        // ————————————————————————————— 声音 —————————————————————————————

        static void WireSound(AlphaMainlineFlow flow, AlphaWorldMood mood)
        {
            var environment = Group("Environment");
            var bell = flow.Landmark != null && flow.Landmark.Bell != null ? flow.Landmark.Bell.transform : flow.Landmark.transform;
            mood.Chime = Source(mood.transform, "Eight o'clock chime", bell.position, Foley + "ClockThreeChimes.wav",
                false, .8f, 8f, 130f, environment);
            var factory = FactoryCentre(flow.Landmark.transform);
            // 汽笛只在修好的那一刻响一次，由小镇时期自己触发，所以不挂时期开关。
            mood.Whistle = Source(mood.transform, "Factory whistle", factory, StoryAudio + "FactoryWhistle.wav", false, .7f, 10f, 220f, environment);
        }

        static Vector3 FactoryCentre(Transform fallback)
        {
            var points = new List<Vector3>();
            foreach (var node in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (node.name.Contains("FactoryBay") || node.name.Contains("ChimneyStack")) points.Add(node.position);
            return points.Count > 0 ? points.Aggregate(Vector3.zero, (sum, point) => sum + point) / points.Count
                : fallback.position + Vector3.forward * 40f;
        }

        static AlphaPeriodSound PeriodSound(Transform parent, string name, Vector3 at, string clip, bool loop, float volume,
            float near, float far, AudioMixerGroup group, bool inNormal, bool inStalled, bool inRestored)
        {
            var source = Source(parent, name, at, clip, loop, volume, near, far, group);
            if (source == null) return null;
            var period = source.gameObject.AddComponent<AlphaPeriodSound>();
            period.Source = source;
            period.InNormal = inNormal;
            period.InStalled = inStalled;
            period.InRestored = inRestored;
            return period;
        }

        /// <summary>一个空间声源。音频文件不存在时返回 null 并告警——不让一段还没做的声音挡住整张图。</summary>
        static AudioSource Source(Transform parent, string name, Vector3 at, string clip, bool loop, float volume,
            float near, float far, AudioMixerGroup group)
        {
            var audio = AssetDatabase.LoadAssetAtPath<AudioClip>(clip);
            if (audio == null)
            {
                Debug.LogWarning("[AlphaStory] 缺少音频，声源未放：" + clip);
                return null;
            }
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            anchor.transform.position = at;
            var source = anchor.AddComponent<AudioSource>();
            source.clip = audio;
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.minDistance = near;
            source.maxDistance = far;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.outputAudioMixerGroup = group;
            return source;
        }

        static AudioMixerGroup Group(string name)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Mixer);
            return mixer != null ? mixer.FindMatchingGroups(name).FirstOrDefault() : null;
        }

        // ————————————————————————————— 结局分镜 —————————————————————————————

        static void FitSilhouette(Transform model, string person)
        {
            // 12-19 用户：这些人都被缩小了，要之前版本的身高比例。撤回按设定身高归一；恢复预制体原始尺寸，
            // 碰撞胶囊同步用回旧的 1.42/1.64/1.72/1.90，不再压扁人物。
            model.localScale = Vector3.one;
            model.localPosition = Vector3.zero;
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        }

        [MenuItem("Tools/Group 9/Alpha/Update Town Details")]
        public static void UpdateTownDetails()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            WireComic();
            foreach (var npc in UnityEngine.Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (npc.PersonId != "anthony" && npc.PersonId != "ivan") continue;
                FitSilhouette(npc.Animator.transform, npc.PersonId);
                PrefabUtility.RecordPrefabInstancePropertyModifications(npc.Animator.transform);
            }
            AlphaTownEdge.DetailFrontages(GameObject.Find(AlphaTownEdge.RootName).transform);
            P1TavernInterior.FitGlassRacks(GameObject.Find("TavernD").transform.Find("BarModule"));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            Debug.Log("[Town] DETAILS_SAVED");
        }

        static void WireComic()
        {
            var comic = UnityEngine.Object.FindAnyObjectByType<EndingComic>(FindObjectsInactive.Include);
            if (comic == null) return;
            comic.Captions = ComicCaptions.ToArray();
            comic.Pages = new Sprite[comic.Captions.Length];
            for (int i = 0; i < comic.Pages.Length; i++)
            {
                string path = $"Assets/MVD/Resources/UI/Vision/Panel{i}.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (!importer) throw new FileNotFoundException("缺少神明视角画稿", path);
                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                    importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.mipmapEnabled = false;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.SaveAndReimport();
                }
                comic.Pages[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (!comic.Pages[i]) throw new InvalidOperationException(path);
            }
            comic.PlaceholderPages = ComicCaptions.Length;
            comic.Title = "目之所及";
            if (PrefabUtility.IsPartOfPrefabInstance(comic)) PrefabUtility.RecordPrefabInstancePropertyModifications(comic);
            EditorUtility.SetDirty(comic);
        }

        // ————————————————————————————— 需求表视觉补强（R6 路牌 / R16·R17 室内暖光） —————————————————————————————

        static void WireSignpostAndAccents(AlphaMainlineFlow flow, Transform parent)
        {
            // TownCompact 3.3：独立指路牌取消（BuildFingerpost 已移除），方向引导交给环境与光尘。
            if (flow.Phone != null)
                AddWarmAccent(parent, "HomeWorkbenchLamp", flow.Phone.transform.position + new Vector3(.2f, .75f, -.1f), 4.2f, 2.2f);
            var house = GameObject.Find("Alpha_AnthonyHouse");
            if (house != null)
            {
                var bedroom = Find(house.transform, "Anchor_Bedroom");
                if (bedroom != null)
                    AddWarmAccent(parent, "AnthonyBedsideLamp", bedroom.position + new Vector3(.85f, 1.35f, .35f), 4.6f, 2.0f);
            }
        }


        static void AddWarmAccent(Transform parent, string name, Vector3 position, float range, float intensity)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = position;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .76f, .46f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }
    }
}
