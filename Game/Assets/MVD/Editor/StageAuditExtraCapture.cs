using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>玻璃环绕与人物四向取证（TAV-05/06、NPC-01..04）。</summary>
    public static class StageAuditExtraCapture
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/StageAudit"));

        [MenuItem("Tools/Group 9/Stage/Capture Glass And Cast")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Folder);
            var camera = new GameObject("extra audit camera").AddComponent<Camera>();
            camera.fieldOfView = 38f;
            camera.nearClipPlane = .02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.03f, .03f, .035f);
            var target = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                HalfOrbit(GameObject.Find("cocktail-glass") ?? GameObject.Find("pub_tumbler"), 5, .45f, .06f, "15-glass");
                foreach (var name in new[] { "Alpha_Ivan", "Alpha_Bishop", "Alpha_Ferryman", "Alpha_Anthony" })
                    Orbit(GameObject.Find(name), 4, 2.4f, .15f, "16-" + name.Replace("Alpha_", "").ToLowerInvariant());
                GlassOrbitVideo(GameObject.Find("cocktail-glass"));
                Look(new Vector3(-13.55f, 1.55f, -11.05f), new Vector3(-15.65f, .85f, -10.75f), "17-workbench");
                Look(new Vector3(-15.90f, 1.55f, -14.55f), new Vector3(-15.90f, 1.00f, -15.78f), "18-apron");
                Look(new Vector3(25.0f, 1.65f, -8.30f), new Vector3(23.05f, .85f, -11.95f), "19-anthony-living");
                Look(new Vector3(19.45f, 1.65f, -8.60f), new Vector3(21.20f, .65f, -12.25f), "20-anthony-bed");
                Look(new Vector3(11.85f, .05f, -.50f), new Vector3(13.00f, -.90f, -.40f), "22-hang-0");
                Look(new Vector3(11.85f, .05f, -1.15f), new Vector3(13.00f, -.90f, -.40f), "22-hang-1");
                Look(new Vector3(11.85f, .05f, .15f), new Vector3(13.00f, -.90f, -.40f), "22-hang-2");
                Look(new Vector3(14.05f, -1.15f, .10f), new Vector3(15.55f, -1.55f, .05f), "23-bar-0");
                Look(new Vector3(14.05f, -1.15f, .65f), new Vector3(15.55f, -1.55f, .05f), "23-bar-1");
                Look(new Vector3(14.05f, -1.15f, -.45f), new Vector3(15.55f, -1.55f, .05f), "23-bar-2");
                var panel = System.Linq.Enumerable.FirstOrDefault(
                    Object.FindObjectsByType<GridLinePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None),
                    p => p.name == "Alpha Clock Panel");
                if (panel != null && panel.Face != null)
                    Look(panel.Face.position - panel.Face.forward * 1.15f + Vector3.up * .02f, panel.Face.position, "21-gridpanel");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = active;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
            }
            Debug.Log("[StageAuditExtra] CAPTURED");

            void Look(Vector3 eye, Vector3 at, string prefix)
            {
                camera.transform.position = eye;
                camera.transform.LookAt(at);
                camera.targetTexture = target;
                camera.Render(); camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, prefix + ".png"), image.EncodeToPNG());
            }

            void GlassOrbitVideo(GameObject node)
            {
                if (!node) return;
                var folder = Path.Combine(Folder, "glass-orbit");
                Directory.CreateDirectory(folder);
                var bounds = new Bounds(node.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                const int frames = 36;
                for (int i = 0; i < frames; i++)
                {
                    float a = Mathf.PI + i * Mathf.PI / (frames - 1);
                    camera.transform.position = bounds.center + new Vector3(Mathf.Sin(a) * .48f, .06f, Mathf.Cos(a) * .48f);
                    camera.transform.LookAt(bounds.center);
                    camera.targetTexture = target;
                    camera.Render(); camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder, "frame_" + i.ToString("000") + ".png"), image.EncodeToPNG());
                }
                Debug.Log("[StageAuditExtra] GLASS_ORBIT_FRAMES");
            }

            void HalfOrbit(GameObject node, int count, float distance, float height, string prefix)
            {
                if (!node) { Debug.LogWarning("[StageAuditExtra] missing " + prefix); return; }
                var bounds = new Bounds(node.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                for (int i = 0; i < count; i++)
                {
                    float a = Mathf.PI + i * Mathf.PI / (count - 1);   // 只从厅内一侧绕
                    camera.transform.position = bounds.center + new Vector3(Mathf.Sin(a) * distance, height, Mathf.Cos(a) * distance);
                    camera.transform.LookAt(bounds.center);
                    camera.targetTexture = target;
                    camera.Render(); camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(Folder, prefix + "-" + i + ".png"), image.EncodeToPNG());
                }
            }

            void Orbit(GameObject node, int count, float distance, float height, string prefix)
            {
                if (!node) { Debug.LogWarning("[StageAuditExtra] missing " + prefix); return; }
                var bounds = new Bounds(node.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                for (int i = 0; i < count; i++)
                {
                    float a = i * Mathf.PI * 2f / count;
                    camera.transform.position = bounds.center + new Vector3(Mathf.Sin(a) * distance, height, Mathf.Cos(a) * distance);
                    camera.transform.LookAt(bounds.center);
                    camera.targetTexture = target;
                    camera.Render();
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(Folder, prefix + "-" + i + ".png"), image.EncodeToPNG());
                }
            }
        }
    }
}
