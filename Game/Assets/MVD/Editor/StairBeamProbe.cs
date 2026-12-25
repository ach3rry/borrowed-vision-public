using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>梯井横梁残影排查：同一机位分别拍正常、关闭全部实时阴影、关闭法线贴图，判断它是网格还是阴影。</summary>
    public static class StairBeamProbe
    {
        const string Folder = "Game/Logs/VisualAudit/TavernStair";

        [MenuItem("Tools/Group 9/Tavern/Probe Stair Beam")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Folder);
            var camera = new GameObject("beam probe camera").AddComponent<Camera>();
            camera.fieldOfView = 62f;
            camera.nearClipPlane = .02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.02f, .02f, .03f);
            var from = new Vector3(10f, 2.1f, -4f);
            camera.transform.SetPositionAndRotation(from,
                Quaternion.LookRotation(new Vector3(10f, -1.5f, -6.2f) - from));
            var target = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.aspect = 1280f / 720f;
                var probes = new System.Collections.Generic.List<Collider>();
                foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!filter.sharedMesh) continue;
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = filter.sharedMesh;
                    probes.Add(collider);
                }
                Physics.SyncTransforms();
                foreach (var pixel in new[] { new Vector3(640f, 140f), new Vector3(640f, 170f), new Vector3(640f, 200f), new Vector3(640f, 230f) })
                {
                    var ray = camera.ScreenPointToRay(pixel);
                    Debug.Log(Physics.Raycast(ray, out var hit, 100f, ~0, QueryTriggerInteraction.Ignore)
                        ? $"[BeamRay] pixel={pixel} hit={hit.collider.name} point={hit.point} distance={hit.distance:F2}"
                        : $"[BeamRay] pixel={pixel} no hit");
                }
                foreach (var collider in probes) Object.DestroyImmediate(collider);
                Physics.SyncTransforms();
                Shoot("beam-0-normal.png");
                var quality = QualitySettings.shadows;
                QualitySettings.shadows = ShadowQuality.Disable;
                Shoot("beam-1-no-shadows.png");
                QualitySettings.shadows = quality;
                var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var states = new LightShadows[lights.Length];
                for (int i = 0; i < lights.Length; i++) { states[i] = lights[i].shadows; lights[i].shadows = LightShadows.None; }
                Shoot("beam-2-lights-no-shadow.png");
                for (int i = 0; i < lights.Length; i++) lights[i].shadows = states[i];
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = active;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
            }
            Debug.Log("[StairBeam] CAPTURED");

            void Shoot(string file)
            {
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, file), image.EncodeToPNG());
            }
        }
    }
}
