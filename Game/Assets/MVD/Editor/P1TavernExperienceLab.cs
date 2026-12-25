using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 独立可玩的地下酒馆试玩场景（TavernExperienceLab.unity）：
    /// - 复用最高质量酒馆结构（P1TavernInterior.PlaceAlpha）+ CC0 Poly Haven 高精资产（酒瓶、高脚杯、复古木柜、木桶、精装书、工业壁灯、暗红真皮 PBR、旧木地板、砖石承重柱、烫金圣经）；
    /// - 第一人称出生在酒馆入口，自由 WASD 走动、观察吧台/卡座/钢琴；
    /// - 走近钢琴按 E 平滑切入自然坐姿演奏视角（可自由弹奏或按 Space 开始《沉没的教堂》低音补奏），Esc 返回；
    /// - 支持 P → F2 自由飞行观察者模式，方便全场景美术验收。
    /// </summary>
    public static class P1TavernExperienceLab
    {
        public const string ScenePath = "Assets/MVD/Scenes/Examples/TavernExperienceLab.unity";

        [MenuItem("Tools/Group 9/P1/Build Tavern Experience Lab")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. 复用正式酒馆建筑、吧台、卡座、门与钢琴（可整体移动的根节点）
            //    顺序与 P1TavernInterior.RunAlpha 一致：先出壳体（BasementBarBuilder），再摆内部（PlaceAlpha）。
            P1TavernInterior.BakeAssets();
            BasementBarBuilder.Build();
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar").transform;
            hall.name = "Tavern_ModuleRoot";
            var joinery = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Props/RoomKit/Tavern/TavernOak.mat")
                ?? BVBuilder.PbrMat("#4A3526", .32f);
            string cubemapPath = "Assets/Art/Props/RoomKit/Tavern/Reflection/TavernLab.cubemap";
            P1TavernInterior.PlaceAlpha(hall, joinery, Vector3.zero, cubemapPath);
            P1TavernInterior.BuildAlphaApron(hall);
            P1TavernInterior.AlphaAtmosphere();

            // 2. 叠加 CC0 Poly Haven 高精度资产与砖石承重柱/横梁（与正式场景共享）
            P1FullArtUpgrade.Apply(scene);

            // 3. 环境光照：沿用正式酒馆样板已经调好的氛围（AlphaAtmosphere），Lab 不另调一套去掩盖材质问题。
            //    反射等环境光配好之后再烘（与 RunAlpha 同序）。
            P1TavernInterior.BakeReflection(hall, cubemapPath);

            // 4. 玩家与管理器（独立于 Tavern_ModuleRoot，不污染正式模块）
            var managers = new GameObject("LabManagers");
            var game = managers.AddComponent<PrototypeGameManager>();
            var playerGo = new GameObject("Player");
            playerGo.tag = "Player";
            playerGo.layer = 2;
            playerGo.transform.SetPositionAndRotation(new Vector3(-18f, .08f, -22.2f), Quaternion.Euler(0, 0, 0));
            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.72f;
            cc.radius = .22f;
            cc.center = new Vector3(0, .86f, 0);
            cc.stepOffset = .28f;
            cc.skinWidth = .02f;
            var player = playerGo.AddComponent<FirstPersonController>();
            player.Game = game;
            player.Speed = 2.8f;
            player.SprintSpeed = 4.6f;
            player.HeadBob = .15f;
            game.Player = player;
            game.RespawnPoint = playerGo.transform.position;
            game.RespawnYaw = 0f;

            var cam = new GameObject("FirstPersonCamera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.transform.SetParent(playerGo.transform, false);
            cam.transform.localPosition = new Vector3(0, 1.62f, 0);
            cam.fieldOfView = 66f;
            cam.nearClipPlane = .05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.gameObject.AddComponent<AudioListener>();
            player.View = cam;

            var interactor = playerGo.AddComponent<PlayerInteractor>();
            interactor.Game = game;
            interactor.View = cam;
            var hud = managers.AddComponent<MVDHUD>();
            hud.Game = game;
            hud.Interactor = interactor;
            var photo = managers.AddComponent<PhotoMode>();
            photo.Game = game;
            // 门只认显式接进来的游戏管理器：提示消息和「门口有人不关门」都靠它（同 RunAlpha）。
            foreach (var door in hall.GetComponentsInChildren<TavernDoor>()) door.Game = game;

            // 5. 接入钢琴第一人称交互站 + 《沉没的教堂》低音补奏
            var piano = UnityEngine.Object.FindAnyObjectByType<UprightPiano>();
            if (piano != null)
            {
                var practice = piano.gameObject.AddComponent<UprightPianoPractice>();
                practice.Piano = piano;
                practice.View = cam;
                practice.enabled = false;

                var challenge = piano.gameObject.AddComponent<PianoBassChallenge>();
                challenge.Piano = piano;
                challenge.Tolerance = .35f;
                challenge.Bass = new PianoBassChallenge.Target[]
                {
                    new(.72f, 48), new(1.70f, 53), new(2.66f, 55), new(3.68f, 48)
                };
                challenge.Accompaniment = new PianoBassChallenge.Note[]
                {
                    new(0, .59f, 64, .65f), new(.72f, .68f, 67, .64f), new(.72f, .71f, 72, .48f),
                    new(1.70f, .70f, 69, .63f), new(1.70f, .68f, 72, .46f),
                    new(2.66f, .72f, 67, .64f), new(2.66f, .74f, 71, .47f),
                    new(3.68f, .88f, 64, .51f), new(3.68f, .88f, 72, .43f)
                };
                practice.BassChallenge = challenge;

                var station = piano.gameObject.AddComponent<TavernPianoStation>();
                station.Piano = piano;
                station.Practice = practice;
                station.Challenge = challenge;
                station.Game = game;
                station.Player = player;
            }

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("无法保存 TavernExperienceLab.unity");
            AssetDatabase.SaveAssets();
            Debug.Log("[TavernExperienceLab] TAVERN_LAB_DONE");
        }

        [MenuItem("Tools/Group 9/P1/Capture Tavern Experience Lab")]
        public static void CaptureLab()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var camGo = new GameObject("LabCaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.nearClipPlane = .04f;
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Deliverables/Media/TavernExperienceLab"));
            Directory.CreateDirectory(outDir);

            void Snap(string file, Vector3 pos, Vector3 target, float fov)
            {
                cam.fieldOfView = fov;
                cam.transform.position = pos;
                cam.transform.LookAt(target);
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToPNG());
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Snap("01_entrance.png", new Vector3(-18f, 1.62f, -22.2f), new Vector3(-18f, 1.35f, -14f), 62f);
            Snap("02_hall_overview.png", new Vector3(-21.2f, 2.0f, -18.5f), new Vector3(-15.5f, 1.1f, -12.0f), 64f);
            var ivan = GameObject.Find("Anchor_Ivan");
            if (ivan != null)
            {
                var o = ivan.transform.position;
                Snap("03_bar_closeup.png", o + new Vector3(-1.3f, 1.45f, -2.0f), o + new Vector3(-0.6f, 1.12f, -0.7f), 50f);
                Snap("04_booths_dressing.png", o + new Vector3(-3.8f, 1.55f, -3.2f), o + new Vector3(-5.8f, 0.9f, -2.5f), 56f);
            }
            var piano = UnityEngine.Object.FindAnyObjectByType<UprightPiano>();
            if (piano != null)
            {
                var bench = piano.transform.Find("Model/Bench");
                float front = bench != null ? Mathf.Sign(piano.transform.InverseTransformPoint(bench.position).z) : -1f;
                Snap("05_piano_zone.png", piano.transform.TransformPoint(new Vector3(1.5f, 1.45f, front * 2.3f)), piano.transform.TransformPoint(new Vector3(0f, 0.85f, 0f)), 52f);
                Snap("06_piano_material.png", piano.transform.TransformPoint(new Vector3(0.55f, 1.15f, front * 0.95f)), piano.transform.TransformPoint(new Vector3(0.05f, 0.78f, front * 0.2f)), 42f);
                Snap("07_piano_play_view.png", piano.transform.TransformPoint(new Vector3(0f, 1.18f, front * 0.92f)), piano.transform.TransformPoint(new Vector3(0f, 0.80f, front * 0.22f)), 50f);
            }
            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log("[TavernExperienceLab] TAVERN_LAB_CAPTURE_DONE");
        }
    }
}
