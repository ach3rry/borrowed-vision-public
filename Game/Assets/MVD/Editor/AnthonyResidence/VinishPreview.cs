using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>离屏渲染 vinish prefab 的检查图：中性光、灰底、斜 35° 机位，每件一张 PNG。</summary>
    public static class VinishPreview
    {
        [MenuItem("Tools/Group 9/Anthony/Capture Vinish Previews")]
        public static void Capture()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = Color.white;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = .35f;
            fill.transform.rotation = Quaternion.Euler(20f, -60f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.5f, .5f, .52f);
            RenderSettings.ambientEquatorColor = new Color(.35f, .35f, .35f);
            RenderSettings.ambientGroundColor = new Color(.2f, .2f, .2f);
            RenderSettings.skybox = null;
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.22f, .22f, .23f);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = .01f;

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VinishPreview"));
            Directory.CreateDirectory(folder);
            var target = new RenderTexture(640, 640, 24);
            var image = new Texture2D(640, 640, TextureFormat.RGB24, false);
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { VinishAssets.PrefabRoot })
                .Select(AssetDatabase.GUIDToAssetPath).Where(path => path.EndsWith(".prefab")).OrderBy(path => path).ToArray();
            foreach (var path in prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var renderers = instance.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) { Object.DestroyImmediate(instance); continue; }
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                instance.transform.position -= bounds.center;
                bounds = new Bounds(Vector3.zero, bounds.size);
                float radius = Mathf.Max(.05f, bounds.extents.magnitude);
                var direction = new Vector3(.55f, .45f, -.7f).normalized;
                camera.transform.position = direction * radius * 2.6f + Vector3.up * radius * .15f;
                camera.transform.rotation = Quaternion.LookRotation(-camera.transform.position);
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, Path.GetFileNameWithoutExtension(path) + ".png"), image.EncodeToPNG());
                Object.DestroyImmediate(instance);
            }
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(camera.gameObject);
            Debug.Log("[Vinish] PREVIEWS " + folder + " count " + prefabs.Length);
        }
    }
}
