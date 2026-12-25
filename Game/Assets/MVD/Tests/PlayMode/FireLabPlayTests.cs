using System.Collections;
using System.IO;
using Group9.MVD.ProceduralFire;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>干净体积里单独看 Hearth Profile 的火舌形状，排除炉膛/燃料/灯光的遮挡。</summary>
    public sealed class FireLabPlayTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/FireV14"));

        [UnityTest, Timeout(120000)]
        public IEnumerator HearthProfileRendersTonguesInIsolation()
        {
            var profile = AssetDatabase.LoadAssetAtPath<ProceduralFireProfile>("Assets/MVD/ProceduralFire/Hearth.asset");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/ProceduralFire/Volume.mat");
            Assert.IsNotNull(profile); Assert.IsNotNull(material);

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Fire test volume";
            cube.transform.position = new Vector3(0f, .23f, 0f);
            cube.transform.localScale = new Vector3(.58f, .46f, .32f);
            Object.Destroy(cube.GetComponent<Collider>());
            var renderer = cube.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            var fire = cube.AddComponent<ProceduralFireController>();
            fire.Profile = profile;
            fire.Volume = renderer;
            fire.StartLit = true;
            fire.Seed = 26;
            fire.SetBurning(true, false);
            fire.RefreshProfile();

            var camGo = new GameObject("lab camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f; cam.nearClipPlane = .01f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.02f, .02f, .03f);
            yield return new WaitForSeconds(1.2f);

            Shoot(cam, "lab_front", new Vector3(0f, .25f, -1.15f), new Vector3(0f, .22f, 0f));
            Shoot(cam, "lab_side", new Vector3(1.15f, .25f, 0f), new Vector3(0f, .22f, 0f));
            Object.Destroy(cube);
            Object.Destroy(camGo);
        }

        static void Shoot(Camera cam, string id, Vector3 from, Vector3 look)
        {
            Directory.CreateDirectory(Folder);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation((look - from).normalized, Vector3.up));
            const int w = 640, h = 640;
            var target = new RenderTexture(w, h, 24);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active; var prev = cam.targetTexture;
            try
            {
                cam.targetTexture = target; cam.Render();
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, w, h), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
                Debug.Log("[FLAB] SNAP " + id);
            }
            finally { cam.targetTexture = prev; RenderTexture.active = active; Object.DestroyImmediate(image); Object.DestroyImmediate(target); }
        }
    }
}
