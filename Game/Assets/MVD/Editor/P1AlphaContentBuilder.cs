using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// #78 内容样板间：把数独木盒、知识锁、可读报纸和结局漫画播放器装进一个可走、可交互、可截图的独立场景，
    /// 同时导出四个独立 Prefab 供正式地图引用。正式地图不在这里改——装配由 #64 负责。
    /// 幂等重建：每次运行都从空场景重建，重新导出同名 Prefab。
    /// 截图入口见 Tests/PlayMode/AlphaContentShotTests。
    /// </summary>
    public static class P1AlphaContentBuilder
    {
        public const string ScenePath = "Assets/MVD/Scenes/AlphaContentLab.unity";
        const string PrefabDir = "Assets/MVD/Prefabs/AlphaContent";
        public static readonly Vector3 Spawn = new Vector3(0f, .06f, .3f);
        public const float SpawnYaw = 0f;

        [MenuItem("Tools/Group 9/P1/Alpha Content Lab (Build Scene + Prefabs)")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("内容样板间保存失败：" + ScenePath);
                AssetDatabase.SaveAssets();
                AddToBuildSettings();
                Debug.Log("[AlphaContent] 完成：" + ScenePath);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void Apply()
        {
            var root = BVBuilder.Root("AlphaContentLab");
            var stone = BVBuilder.PbrMat("#4A4C4B", .30f);
            var floor = BVBuilder.PbrMat("#3B3A36", .35f);
            var wood = BVBuilder.PbrMat("#5A4432", .32f);
            var paper = BVBuilder.PbrMat("#CFC4AE", .12f);
            var brass = Metal("#8C6A3F", .55f);
            var dark = BVBuilder.PbrMat("#20211F", .40f);

            // —— 房间：12×3.6×12，地面就是碰撞面 ——
            BVBuilder.Box("Floor", new Vector3(12, .1f, 12), new Vector3(0, -.05f, 2), floor, root);
            BVBuilder.Box("Wall_N", new Vector3(12, 3.6f, .2f), new Vector3(0, 1.8f, 8.1f), stone, root);
            BVBuilder.Box("Wall_S", new Vector3(12, 3.6f, .2f), new Vector3(0, 1.8f, -4.1f), stone, root);
            BVBuilder.Box("Wall_W", new Vector3(.2f, 3.6f, 12), new Vector3(-6.1f, 1.8f, 2f), stone, root);
            BVBuilder.Box("Wall_E", new Vector3(.2f, 3.6f, 12), new Vector3(6.1f, 1.8f, 2f), stone, root);
            BVBuilder.Box("Ceiling", new Vector3(12, .1f, 12), new Vector3(0, 3.65f, 2f), dark, root, 0f, false);
            BVBuilder.PointLight("Lamp_Center", new Vector3(0, 3.1f, 1.2f), "#D9A441", 9f, 1.35f, realtime: true, parent: root);
            BVBuilder.PointLight("Lamp_West", new Vector3(-3.6f, 2.6f, 4.2f), "#C98E4A", 6f, .9f, realtime: true, parent: root);

            // 桌面 0.95m：数独盒与报纸都在一臂之内，玩家出生点正对。
            Table(root, new Vector3(-.9f, 0, 1.5f), 1.5f, 1.0f, wood);

            var sudoku = SudokuBox(root, new Vector3(-1.15f, .95f, 1.55f));
            var note = Newspaper(root, new Vector3(-.35f, .955f, 1.62f));
            var lectern = Lectern(root, new Vector3(1.9f, 0, 2.3f), wood, brass, paper);
            var comic = ComicFrame(root, new Vector3(5.95f, 1.75f, 3.6f), wood, brass);

            // —— Prefab 导出：实例保留在场景里，正式地图可直接拖入 ——
            ExportPrefab(sudoku.gameObject, "SudokuBox");
            ExportPrefab(note.gameObject, "ReadableNewspaper");
            ExportPrefab(lectern.gameObject, "KnowledgeLockLectern");
            ExportPrefab(comic.gameObject, "EndingComicFrame");

            Rig(root, sudoku.GetComponent<SudokuPuzzle>(), lectern.GetComponent<KnowledgeLock>(), comic.GetComponent<EndingComic>(), note.GetComponent<ReadableNote>());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        static void Table(Transform parent, Vector3 at, float width, float depth, Material wood)
        {
            BVBuilder.Box("Table_Top", new Vector3(width, .08f, depth), at + new Vector3(0, .91f, 0), wood, parent);
            // 腿要落在桌面轮廓里：桌宽 1.5 时老写法把腿摆到 ±0.975，会有一根腿戳在桌面外的空地上。
            float halfW = width * .5f - .12f, halfD = depth * .5f - .12f;
            foreach (var (dx, dz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                BVBuilder.Box("Table_Leg", new Vector3(.09f, .9f, .09f), at + new Vector3(dx * halfW, .45f, dz * halfD), wood, parent);
        }

        /// <summary>铜扣木盒：木盒体 + 盒盖 + 四角铜件 + 正面铜扣。碰撞由盒体提供，组件挂在根上。</summary>
        static GameObject SudokuBox(Transform parent, Vector3 at)
        {
            var root = new GameObject("Alpha_SudokuBox");
            root.transform.SetParent(parent, false);
            root.transform.position = at;

            var wood = BVBuilder.PbrMat("#5A4432", .32f);
            var brass = Metal("#8C6A3F", .55f);
            BVBuilder.Box("Body", new Vector3(.56f, .16f, .44f), at + new Vector3(0, .08f, 0), wood, root.transform);
            BVBuilder.Box("Lid", new Vector3(.58f, .035f, .46f), at + new Vector3(0, .178f, 0), wood, root.transform);
            foreach (var (dx, dz) in new[] { (-.255f, -.19f), (.255f, -.19f), (-.255f, .19f), (.255f, .19f) })
                BVBuilder.Box("Corner", new Vector3(.06f, .05f, .06f), at + new Vector3(dx, .19f, dz), brass, root.transform);
            BVBuilder.Box("Clasp", new Vector3(.10f, .06f, .02f), at + new Vector3(0, .12f, -.225f), brass, root.transform);

            var puzzle = root.AddComponent<SudokuPuzzle>();
            puzzle.PuzzleId = "sudoku.anthony";
            puzzle.PromptText = "打开铜扣木盒";
            return root;
        }

        static GameObject Newspaper(Transform parent, Vector3 at)
        {
            var root = new GameObject("Alpha_Newspaper");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            var paper = BVBuilder.PbrMat("#CFC4AE", .12f);
            var sheet = BVBuilder.Box("Sheet", new Vector3(.44f, .012f, .32f), at + new Vector3(0, .006f, 0), paper, root.transform, 14f);
            // 折痕：一道压下去的窄条，读起来像旧报纸而不是一张白板。
            BVBuilder.Box("Fold", new Vector3(.44f, .004f, .008f), at + new Vector3(0, .013f, .0f), paper, root.transform, 14f, false);
            var note = root.AddComponent<ReadableNote>();
            note.ContentId = "note.newspaper.1980";
            note.Title = "旧报纸（占位）";
            note.PromptText = "读报纸";
            note.Body = "（正文槽位：正式报纸文本由策划提供。）\n\n这一张留给 1980 年的镇报。折痕、纸色和版式已就位，文字不在这里写死。";
            return root;
        }

        /// <summary>斜面石板书页：书架 + 斜面 + 三块可点选项铜牌。选项文本是占位，不是正式题面。</summary>
        static GameObject Lectern(Transform parent, Vector3 at, Material wood, Material brass, Material paper)
        {
            var root = new GameObject("Alpha_KnowledgeLock");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            BVBuilder.Box("Pedestal", new Vector3(.62f, 1.0f, .5f), at + new Vector3(0, .5f, 0), wood, root.transform);
            BVBuilder.Box("Slope", new Vector3(.72f, .06f, .56f), at + new Vector3(0, 1.06f, 0), paper, root.transform, 0f);
            for (int i = 0; i < 3; i++)
                BVBuilder.Box("Plaque_" + i, new Vector3(.46f, .02f, .10f), at + new Vector3(0, 1.10f, -.16f + i * .16f), brass, root.transform);
            var plaque = BVBuilder.Box("LockFace", new Vector3(.5f, .04f, .5f), at + new Vector3(0, 1.12f, 0), brass, root.transform, 0f, false);
            plaque.GetComponent<Renderer>().enabled = false;   // 只是交互面，不参与外观

            var component = root.AddComponent<KnowledgeLock>();
            component.PuzzleId = "lock.job";
            component.PromptText = "翻开石板书页";
            return root;
        }

        static GameObject ComicFrame(Transform parent, Vector3 at, Material wood, Material brass)
        {
            var root = new GameObject("Alpha_EndingComicFrame");
            root.transform.SetParent(parent, false);
            root.transform.position = at;
            root.transform.rotation = Quaternion.Euler(0, -90f, 0);
            // 12-20 用户：分镜是屏幕 UI，内室墙上不再留那块空的木/铜板。
            var comic = root.AddComponent<EndingComic>();
            comic.ComicId = "comic.ending";
            comic.Title = "结局分镜（占位）";
            comic.PlaceholderPages = 4;
            return root;
        }

        static Material Metal(string hex, float smoothness)
        {
            string path = "Assets/Art/PBR/Proc/Proc_AlphaContent_" + hex.TrimStart('#') + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "AlphaContent_" + hex };
            if (ColorUtility.TryParseHtmlString(hex, out var color)) material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", .85f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void ExportPrefab(GameObject instance, string name)
        {
            if (!AssetDatabase.IsValidFolder("Assets/MVD/Prefabs")) AssetDatabase.CreateFolder("Assets/MVD", "Prefabs");
            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/MVD/Prefabs", "AlphaContent");
            string path = PrefabDir + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(instance, path, InteractionMode.AutomatedAction);
            Debug.Log("[AlphaContent] Prefab：" + path);
        }

        /// <summary>玩家装置与 P1TownLayoutB.Rig 同构；额外挂装配层 AlphaContentRoom。</summary>
        static void Rig(Transform worldRoot, SudokuPuzzle sudoku, KnowledgeLock knowledgeLock, EndingComic comic, ReadableNote note)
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
            cc.height = 1.75f;
            cc.radius = .3f;
            cc.center = new Vector3(0, .875f, 0);
            cc.stepOffset = .25f;
            cc.skinWidth = .03f;
            var player = go.AddComponent<FirstPersonController>();
            player.Game = game;
            game.Player = player;

            var cam = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(go.transform, false);
            cam.transform.localPosition = new Vector3(0, 1.5f, 0);
            cam.fieldOfView = 70;
            cam.nearClipPlane = .06f;
            cam.farClipPlane = 200;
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

            var room = managers.AddComponent<AlphaContentRoom>();
            room.Game = game;
            room.Player = player;
            room.Hud = hud;
            room.Sudoku = sudoku;
            room.Lock = knowledgeLock;
            room.Comic = comic;
            room.Note = note;

            RenderSettings.fog = false;
            RenderSettings.ambientLight = new Color(.26f, .27f, .29f);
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
}
