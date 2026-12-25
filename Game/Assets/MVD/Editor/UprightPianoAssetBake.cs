using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class UprightPianoAssetBake
    {
        const string Folder = "Assets/Art/Props/RoomKit/UprightPiano/";
        public const string DemoScene = TownMVDGenerator.Root + "Scenes/Examples/UprightPianoPractice.unity";
        public const string BassScene = TownMVDGenerator.Root + "Scenes/Examples/PianoBassPractice.unity";

        [MenuItem("Tools/Group 9/Assets/Build Piano Bass Practice")]
        public static void BuildBassPractice()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(DemoScene, OpenSceneMode.Single);
            var practice = UnityEngine.Object.FindAnyObjectByType<UprightPianoPractice>();
            var challenge = practice.gameObject.AddComponent<PianoBassChallenge>();
            challenge.Piano = practice.Piano;
            practice.BassChallenge = challenge;
            challenge.Bass = new PianoBassChallenge.Target[] { new(.72f, 48), new(1.70f, 53), new(2.66f, 55), new(3.68f, 48) };
            challenge.Accompaniment = new PianoBassChallenge.Note[]
            {
                new(0, .59f, 64, .65f), new(.72f, .68f, 67, .64f), new(.72f, .71f, 72, .48f),
                new(1.70f, .70f, 69, .63f), new(1.70f, .68f, 72, .46f),
                new(2.66f, .72f, 67, .64f), new(2.66f, .74f, 71, .47f),
                new(3.68f, .88f, 64, .51f), new(3.68f, .88f, 72, .43f)
            };
            if (!EditorSceneManager.SaveScene(scene, BassScene))
                throw new IOException("无法保存低音补奏练习场景。");
            Debug.Log("[PianoBassPractice] Scene saved.");
        }

        [MenuItem("Tools/Group 9/Assets/Capture Piano Showcase")]
        public static void CaptureShowcase()
        {
            EditorSceneManager.OpenScene(BassScene, OpenSceneMode.Single);
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            if (!piano) throw new InvalidOperationException("场景中未找到 UprightPiano。");
            var camGo = new GameObject("PianoShowcaseCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.08f, .09f, .10f);
            cam.nearClipPlane = .02f;
            var p = piano.transform.position;
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Deliverables/Media/PianoSlice"));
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
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }

            Snap("01_piano_front.png", p + new Vector3(0f, 1.15f, -1.95f), p + new Vector3(0f, 0.78f, 0f), 45f);
            Snap("02_piano_angle45.png", p + new Vector3(1.35f, 1.25f, -1.55f), p + new Vector3(0f, 0.74f, 0f), 44f);
            Snap("03_keys_closeup.png", p + new Vector3(-0.32f, 1.02f, -0.58f), p + new Vector3(-0.18f, 0.74f, -0.18f), 40f);
            Snap("04_player_view.png", p + new Vector3(0f, 1.22f, -0.78f), p + new Vector3(0f, 0.74f, -0.15f), 54f);
            Object.DestroyImmediate(camGo);
            Debug.Log("[UprightPiano] PIANO_SHOWCASE_DONE");
        }

        [MenuItem("Tools/Group 9/Assets/Build Upright Piano and Practice Scene")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var walnut = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "UprightWalnut.png");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "UprightPiano.fbx");
            if (walnut == null || model == null) throw new InvalidOperationException("缺少琴体 FBX 或胡桃木底色。");

            var palette = new Dictionary<string, Material>
            {
                ["PianoWalnut"] = Finish("PianoWalnut", "#FFFFFF", .68f, texture: walnut),
                ["PianoEdge"] = Finish("PianoEdge", "#523526", .58f),
                ["PianoBrass"] = Finish("PianoBrass", "#C29A58", .66f, 1f),
                ["PianoIvory"] = Finish("PianoIvory", "#E4D8BE", .72f),
                ["PianoIvoryWarm"] = Finish("PianoIvoryWarm", "#DDD0B4", .66f),
                ["PianoEbony"] = Finish("PianoEbony", "#1F1C19", .62f),
                ["PianoFelt"] = Finish("PianoFelt", "#581F26", .16f),
                ["PianoSeat"] = Finish("PianoSeat", "#482226", .44f)
            };
            var seatNorm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/PBR/PolyHaven/leather_red_02/leather_red_02_nor_gl_1k.jpg");
            if (seatNorm != null)
            {
                palette["PianoSeat"].SetTexture("_BumpMap", seatNorm);
                palette["PianoSeat"].SetFloat("_BumpScale", .65f);
                palette["PianoSeat"].EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(palette["PianoSeat"]);
            }
            var root = new GameObject("UprightPiano");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = "Model";
            var transforms = visual.GetComponentsInChildren<Transform>(true);
            var bench = transforms.Single(t => t.name == "Bench");
            var cabinet = new List<MeshRenderer>();
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterials = renderer.sharedMaterials.Select(mat => palette[mat.name]).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                if (!renderer.transform.IsChildOf(bench)) cabinet.Add(renderer);
            }
            var cabinetBounds = BoundsOf(cabinet);
            var body = root.AddComponent<BoxCollider>();
            body.center = cabinetBounds.center;
            body.size = cabinetBounds.size;
            var benchCollider = bench.gameObject.AddComponent<BoxCollider>();
            var benchBounds = BoundsOf(bench.GetComponentsInChildren<MeshRenderer>());
            benchCollider.center = bench.InverseTransformPoint(benchBounds.center);
            var size = bench.InverseTransformVector(benchBounds.size);
            benchCollider.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            BindInstrument(root, transforms, bench);
            if (PrefabUtility.SaveAsPrefabAsset(root, Folder + "UprightPiano.prefab") == null)
                throw new IOException("无法保存立式钢琴 Prefab。");
            AssetDatabase.SaveAssets();

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(.8f, 1, .8f);
            var ground = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            ground.color = new Color(.18f, .18f, .18f);
            floor.GetComponent<Renderer>().sharedMaterial = ground;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .42f, .42f);
            var key = new GameObject("Neutral Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.35f;
            float front = Mathf.Sign(bench.position.z);
            key.transform.rotation = Quaternion.LookRotation(new Vector3(.52f, -.72f, -front * .45f));
            var fill = new GameObject("Neutral Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = .64f;
            fill.transform.rotation = Quaternion.LookRotation(new Vector3(-.5f, -.4f, -front * .5f));
            var camera = new GameObject("Neutral Camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.backgroundColor = new Color(.13f, .15f, .165f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 41f;
            camera.transform.position = new Vector3(1.83f, 1.38f, front * 2.78f);
            camera.transform.LookAt(new Vector3(0, .62f, front * .32f));
            Capture(camera, "01-upright.png");
            camera.transform.position = new Vector3(.61f, 1.30f, front * 1.04f);
            camera.transform.LookAt(new Vector3(.04f, .76f, front * .21f));
            Capture(camera, "02-keys.png");
            BuildPractice(front);
            Debug.Log($"[UprightPiano] Prefab 已保存，外壳 {cabinetBounds.size:F3} 米，正面 Z 符号 {front}");
        }

        static void BindInstrument(GameObject root, Transform[] transforms, Transform bench)
        {
            var keys = new Transform[UprightPiano.KeyCount];
            var colliders = new BoxCollider[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                string keyName = $"Key_{i + UprightPiano.FirstNote:000}";
                var key = transforms.Single(t => t.name == keyName);
                var shape = key.GetComponent<MeshFilter>().sharedMesh.bounds;
                var collider = key.gameObject.AddComponent<BoxCollider>();
                collider.center = shape.center;
                collider.size = shape.size;
                keys[i] = key;
                colliders[i] = collider;
            }
            var assets = AssetDatabase.FindAssets("t:AudioClip", new[] { Folder + "Notes" });
            var recordings = assets.Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                .Select(path =>
                {
                    var audio = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    return new UprightPiano.Sample { Midi = int.Parse(audio.name.Substring(5)), Clip = audio };
                }).ToArray();
            if (recordings.Length != 25 || recordings[0].Midi != 24 || recordings[^1].Midi != 107)
                throw new InvalidOperationException("应导入 25 个跨琴域的钢琴单音。");
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(
                ImmersiveAudioAssets.DirectoryPath + "/TownSoundscape.mixer");
            root.AddComponent<UprightPiano>().Configure(keys, colliders,
                transforms.Single(t => t.name == "SoundOrigin"), bench, recordings,
                mixer.FindMatchingGroups("Music").Single());
        }

        static void BuildPractice(float front)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pianoAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "UprightPiano.prefab");
            var piano = (GameObject)PrefabUtility.InstantiatePrefab(pianoAsset);

            var plaster = Finish("PracticePlaster", "#3F413B", .21f);
            var stone = Finish("PracticeFloor", "#3B332A", .26f);
            BVBuilder.Box("Piano wall", new Vector3(5f, 3.1f, .16f),
                new Vector3(0, 1.51f, -front * .48f), plaster);
            BVBuilder.Box("Floor", new Vector3(6f, .14f, 6f), new Vector3(0, -.073f, 0), stone);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.38f, .36f, .32f);
            var warm = BVBuilder.PointLight("Warm side light", new Vector3(-1.18f, 1.95f, front * .87f),
                "#F2CCA0", 5.0f, 3.15f, realtime: true);
            warm.shadows = LightShadows.Soft;
            var fill = BVBuilder.PointLight("Cool room fill", new Vector3(1.85f, 1.89f, front * 1.23f),
                "#ADBCD0", 4.7f, 1.16f, realtime: true);
            fill.shadowStrength = .35f;

            var camera = new GameObject("Practice view").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.transform.position = new Vector3(0f, 1.18f, front * 0.96f);
            camera.transform.LookAt(new Vector3(0f, .82f, front * .22f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.06f, .07f, .066f);
            camera.fieldOfView = 50f;
            var controls = camera.gameObject.AddComponent<UprightPianoPractice>();
            controls.Piano = piano.GetComponent<UprightPiano>();
            controls.View = camera;
            if (!AssetDatabase.IsValidFolder(TownMVDGenerator.Root + "Scenes/Examples"))
                AssetDatabase.CreateFolder(TownMVDGenerator.Root + "Scenes", "Examples");
            if (!EditorSceneManager.SaveScene(scene, DemoScene))
                throw new IOException("无法保存立式琴试玩场景。");
            AssetDatabase.SaveAssets();
        }

        static Bounds BoundsOf(IEnumerable<MeshRenderer> renderers)
        {
            var array = renderers.ToArray();
            var bounds = array.First().bounds;
            foreach (var renderer in array.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static Material Finish(string name, string color, float smoothness, float metallic = 0, Texture texture = null)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            if (!ColorUtility.TryParseHtmlString(color, out var parsed)) throw new ArgumentException(color);
            material.SetColor("_BaseColor", parsed);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Capture(Camera camera, string file)
        {
            var folder = Path.Combine(Application.dataPath, "../Logs/VisualAudit/UprightPianoNeutral");
            Directory.CreateDirectory(folder);
            var target = new RenderTexture(1600, 1000, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }
    }
}
