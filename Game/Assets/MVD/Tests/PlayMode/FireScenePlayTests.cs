using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Group9.MVD.ProceduralFire;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>v1.4 正式场景验证：Hearth 必须走 LuminousTongues 且有发射源；实拍炉口前后两面。</summary>
    public sealed class FireScenePlayTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/FireV14"));

        [UnityTest, Timeout(180000)]
        public IEnumerator HearthUsesLuminousTonguesAndRenders()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return new WaitForSeconds(1.5f);

            var fires = Object.FindObjectsByType<ProceduralFireController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var fire in fires)
                Debug.Log($"[FV14] fire={fire.name} profile={(fire.Profile ? fire.Profile.name : "null")} " +
                          $"shape={(fire.Profile ? fire.Profile.Shape.ToString() : "-")} anchors={fire.FuelAnchors?.Length} " +
                          $"burning={fire.Burning} heat={fire.FlameHeat:F2} volume={(fire.Volume ? fire.Volume.name : "null")}");

            var hearth = fires.FirstOrDefault(f => f.Profile && f.Profile.name == "Hearth");
            Assert.IsNotNull(hearth, "正式图里没有 Hearth 控制器");
            Assert.AreEqual(FireShape.LuminousTongues, hearth.Profile.Shape, "Hearth 仍在旧 LegacyFuelBed 路径");
            Assert.GreaterOrEqual(hearth.FuelAnchors?.Length ?? 0, 5, "Hearth 燃烧源不足 5 个");
            Assert.IsNotNull(hearth.Volume);

            var block = new MaterialPropertyBlock();
            hearth.Volume.GetPropertyBlock(block);
            float emitterCount = block.GetFloat("_EmitterCount");
            float shapeProp = block.GetFloat("_Shape");
            Debug.Log($"[FV14] hearth MPB emitterCount={emitterCount} shape={shapeProp} heat={hearth.FlameHeat:F2}");
            Assert.Greater(emitterCount, 0f, "Hearth 的 MPB 没有发射源");
            Assert.Greater(shapeProp, .5f, "Hearth 的 MPB 没有切到 tongues");

            var center = hearth.Volume.bounds.center;
            var forward = hearth.Volume.transform.forward.normalized;
            var camGo = new GameObject("fire camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f; cam.nearClipPlane = .01f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.04f, .04f, .05f);
            var right = hearth.Volume.transform.right.normalized;
            Shoot(cam, "hearth_front", center + forward * 1.35f, center);
            Shoot(cam, "hearth_back", center - forward * 1.35f, center);
            Shoot(cam, "hearth_left", center - right * 1.1f, center);
            Shoot(cam, "hearth_right", center + right * 1.1f, center);
            Shoot(cam, "hearth_close", center + forward * .8f, center);

            var emitters = new List<Vector4>();
            var params8 = new List<Vector4>();
            block.GetVectorArray("_Emitters", emitters);
            block.GetVectorArray("_EmitterParams", params8);
            for (int i = 0; i < Mathf.Min(emitters.Count, params8.Count); i++)
                if (emitters[i] != Vector4.zero || params8[i] != Vector4.zero)
                    Debug.Log($"[FV14] emitter[{i}] e={emitters[i]} p={params8[i]}");
            var scale = block.GetVector("_ProxyScale");
            Debug.Log($"[FV14] proxyScale={scale} heat={hearth.FlameHeat:F2}");

            foreach (var r in hearth.Fuel) if (r) r.enabled = false;
            if (hearth.Glow) hearth.Glow.enabled = false;
            if (hearth.SmokeVolume) hearth.SmokeVolume.enabled = false;
            Shoot(cam, "hearth_no_fuel", center - right * 1.1f, center);
            foreach (var r in hearth.Fuel) if (r) r.enabled = true;
            if (hearth.Glow) hearth.Glow.enabled = true;
            if (hearth.SmokeVolume) hearth.SmokeVolume.enabled = true;
            Object.Destroy(camGo);
        }

        static void Shoot(Camera cam, string id, Vector3 from, Vector3 look)
        {
            Directory.CreateDirectory(Folder);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation((look - from).normalized, Vector3.up));
            const int w = 720, h = 540;
            var target = new RenderTexture(w, h, 24);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active; var prev = cam.targetTexture;
            try
            {
                cam.targetTexture = target; cam.Render();
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, w, h), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
                Debug.Log("[FV14] SNAP " + id);
            }
            finally { cam.targetTexture = prev; RenderTexture.active = active; Object.DestroyImmediate(image); Object.DestroyImmediate(target); }
        }
    }
}
