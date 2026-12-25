using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>阶段性验收的定点实拍：题面石板、钥匙盒、玄关镜。</summary>
    public static class StageAuditCapture
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/StageAudit"));

        [MenuItem("Tools/Group 9/Stage/Capture Audit Views")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(Folder);
            var camera = new GameObject("stage audit camera").AddComponent<Camera>();
            camera.fieldOfView = 46f;
            camera.nearClipPlane = .02f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.03f, .03f, .035f);
            var target = new RenderTexture(1600, 1000, 24);
            var image = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            try
            {
                Shot("RiddlePlaque", new Vector3(0f, 0f, -1.35f), "01-riddle.png");
                Shot("Alpha_ChurchKeyBox", new Vector3(-1.15f, .28f, -.05f), "02-keybox.png");
                var piano = GameObject.Find("Piano");
                if (piano) ShotObject(piano, new Vector3(0f, .95f, -2.15f), "07-piano.png");
                var booth = GameObject.Find("BoothBO01");
                if (booth) ShotObject(booth, new Vector3(2.1f, 1.25f, -1.7f), "05-booth.png");
                var backBar = GameObject.Find("BackBarA");
                if (backBar) ShotObject(backBar, new Vector3(-2.1f, .45f, 0f), "11-back-bar.png");
                var altar = GameObject.Find("Anchor_Altar");
                if (altar) ShotObject(altar, new Vector3(0f, 1.35f, -3.1f), "09-altar.png");
                var statue = GameObject.Find("Gothic statue") ?? GameObject.Find("Statue");
                if (statue) ShotObject(statue, new Vector3(0f, .15f, -3.2f), "10-inner-room.png");
                var ivan = GameObject.Find("Alpha_Ivan");
                if (ivan) ShotObject(ivan, new Vector3(0f, .35f, 2.6f), "13-ivan-front.png");
                if (ivan) ShotObject(ivan, new Vector3(2.5f, .35f, 0f), "14-ivan-side.png");
                var sign = GameObject.Find("金匙酒馆  ·  绕至雨棚后");
                if (sign) ShotObject(sign, new Vector3(0f, 0f, -3.2f), "08-tavern-sign.png");
                var paper = GameObject.Find("Anchor_Newspaper");
                if (paper) ShotObject(paper, new Vector3(.12f, .52f, -.38f), "04-newspaper.png");
                var mirror = GameObject.Find("Alpha_AnthonyHouse");
                if (mirror)
                {
                    var frame = mirror.transform.Find("Dressing/Mirror frame");
                    if (frame) ShotObject(frame.gameObject, new Vector3(0f, 0f, -1.3f), "03-anthony-mirror.png");
                }
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = active;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(camera.gameObject);
            }
            Debug.Log("[StageAudit] CAPTURED");

            void Shot(string name, Vector3 offset, string file) => ShotObject(GameObject.Find(name), offset, file);

            void ShotObject(GameObject node, Vector3 offset, string file)
            {
                if (!node) { Debug.LogWarning("[StageAudit] missing"); return; }
                var bounds = new Bounds(node.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                camera.transform.position = bounds.center + offset;
                camera.transform.LookAt(bounds.center);
                // 批量截图没有 Camera.main，SignFace 不会自己选正读面；把临时相机交给它。
                foreach (var face in Object.FindObjectsByType<SignFace>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    face.View = camera.transform;
                    face.Orient(camera.transform);
                }
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, file), image.EncodeToPNG());
            }
        }
    }
}
