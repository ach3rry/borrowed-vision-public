using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Editor
{
    public static class CharacterAuditScene
    {
        public const string Path = "Assets/MVD/Scenes/Examples/Character_Test_Scene.unity";

        [MenuItem("Tools/Group 9/Characters/Build Character Test Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.45f, .45f, .45f);

            int index = 0;
            foreach (string name in new[] { "Anthony", "Ivan", "Bishop", "Ferryman" })
            {
                string path = StoryCastAssets.Root + name + "/" + name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) throw new FileNotFoundException("角色预制体缺失", path);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                model.transform.SetPositionAndRotation(new Vector3((index++ - 1.5f) * 1.18f, 0f, 0f),
                    Quaternion.Euler(0f, 194f, 0f));
            }

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Neutral studio floor";
            floor.transform.position = new Vector3(0, -.08f, .8f);
            floor.transform.localScale = new Vector3(14f, .16f, 10f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = BVBuilder.PbrMat("#656469", .17f);

            var camera = new GameObject("Cast camera").AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 1.12f, -6.3f);
            camera.orthographic = true;
            camera.orthographicSize = 1.42f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.28f, .28f, .30f);

            LightAt("Key", new Vector3(-3f, 4f, -4f), 1.15f, LightShadows.Soft);
            LightAt("Fill", new Vector3(4f, 3f, -3f), .55f, LightShadows.None);
            LightAt("Rim", new Vector3(2f, 4.4f, 3f), .75f, LightShadows.None);

            if (!EditorSceneManager.SaveScene(scene, Path)) throw new IOException("人物检查场景保存失败。");
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterAudit] CHARACTER_TEST_SCENE_SAVED");
        }

        static void LightAt(string name, Vector3 position, float intensity, LightShadows shadows)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.position = position;
            light.transform.rotation = Quaternion.LookRotation(Vector3.up - position, Vector3.up);
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.shadows = shadows;
        }

        /// <summary>
        /// REV-05 人物档案拍摄：每个角色正/侧/背/近脸四张，中性摄影棚光。证据只进 Game/Logs（不入库），
        /// 供审片对照发际线/颈/肩/手/鞋底与双头断颈等问题。
        /// -executeMethod Group9.MVD.Editor.CharacterAuditScene.CaptureRoster
        /// </summary>
        [MenuItem("Tools/Group 9/Characters/REV-05 拍人物档案")]
        public static void CaptureRoster()
        {
            Build();
            var scene = EditorSceneManager.OpenScene(Path, OpenSceneMode.Single);
            var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../Game/Logs/VisualAudit/rev05"));
            Directory.CreateDirectory(folder);
            var camera = Object.FindAnyObjectByType<Camera>();
            if (camera == null) throw new System.InvalidOperationException("检查场景缺相机。");
            // 批处理下相机必须关闭自动渲染（与 AlphaVisualAudit.Render 同款）：
            // 激活的 Camera 会被帧循环接管，Camera.Render() 里原生崩溃（ProductionNotes 同类教训）。
            camera.enabled = false;
            var listener = camera.GetComponent<AudioListener>();
            if (listener != null) Object.DestroyImmediate(listener);
            string[] names = { "Anthony", "Ivan", "Bishop", "Ferryman" };
            var angles = new (string id, float yawDeg, float distanceScale)[]
            {
                ("front", 194f, 1f), ("side", 194f - 90f, 1f), ("back", 194f + 180f, 1f), ("face", 194f, .45f),
            };
            const int W = 900, H = 1200;
            var rt = new RenderTexture(W, H, 24);
            foreach (var name in names)
            {
                var root = GameObject.Find(name);
                if (root == null) { Debug.LogWarning("[CharacterAudit] 缺 " + name); continue; }
                var bounds = BoundsOf(root.transform);
                var eye = bounds.center + Vector3.up * bounds.extents.y * .35f;
                foreach (var (id, yaw, scale) in angles)
                {
                    var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    float distance = bounds.extents.magnitude * 1.55f * scale;
                    camera.transform.position = eye - dir * distance;
                    camera.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    camera.orthographicSize = bounds.extents.magnitude * (scale < .9f ? .42f : .95f);
                    var previousActive = RenderTexture.active;
                    Texture2D image = null;
                    try
                    {
                        RenderTexture.active = rt;
                        camera.Render();
                        camera.Render();
                        image = new Texture2D(W, H, TextureFormat.RGB24, false);
                        image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(System.IO.Path.Combine(folder, name + "_" + id + ".png"), image.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.active = previousActive;
                        if (image != null) Object.DestroyImmediate(image);
                    }
                }
                Debug.Log("[CharacterAudit] 拍完 " + name + " 四机位 → " + folder);
            }
            Object.DestroyImmediate(rt);
            Debug.Log("[CharacterAudit] REV05_ROSTER_CAPTURED");
        }

        static Bounds BoundsOf(Transform root)
        {
            var bounds = new Bounds(root.position, Vector3.zero);
            bool has = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!has) bounds = new Bounds(root.position, Vector3.one);
            return bounds;
        }
    }
}
