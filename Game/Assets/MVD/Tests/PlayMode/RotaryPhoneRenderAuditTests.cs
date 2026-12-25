#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class RotaryPhoneRenderAuditTests
    {
        [UnityTest]
        public IEnumerator WorkshopReferenceCameraRendersAndMeasuresItsLights()
        {
            const string scene = "Assets/MVD/Scenes/Examples/RotaryPhoneWorkshop.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var camera = Camera.main;
            Assert.IsNotNull(camera);
            camera.transform.position = new Vector3(0, 1.49f, -1.18f);
            camera.transform.LookAt(new Vector3(0, .990f, .04f));
            camera.fieldOfView = 45;
            const int width = 1440, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var originalTarget = camera.targetTexture;
            var originalActive = RenderTexture.active;
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var lights = Object.FindObjectsByType<Light>().Where(light => light.enabled).ToArray();
            var materials = Object.FindObjectsByType<MeshRenderer>()
                .SelectMany(renderer => renderer.sharedMaterials).Where(material => material).Distinct().ToArray();
            var textures = materials.SelectMany(material => material.GetTexturePropertyNames().Select(material.GetTexture))
                .Where(texture => texture).Distinct().ToArray();
            long memory = textures.Sum(Profiler.GetRuntimeMemorySizeLong);
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Total Batches Count");
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            try
            {
                camera.targetTexture = target;
                for (int i = 0; i < 18; i++) { Render(); yield return null; }
                float lit = 0;
                for (int i = 0; i < 30; i++) { lit += Render(); yield return null; }
                long drawBatches = batches.LastValue, drawTriangles = triangles.LastValue, drawSetPass = setPass.LastValue;
                foreach (var light in lights) light.enabled = false;
                for (int i = 0; i < 8; i++) { Render(); yield return null; }
                float unlit = 0;
                for (int i = 0; i < 30; i++) { unlit += Render(); yield return null; }
                Debug.Log($"[RotaryRender] Unity {Application.unityVersion} / {SystemInfo.graphicsDeviceName} / {width}x{height}" +
                          $" · lights {lights.Length} · lit {lit / 30:F2} ms · lights disabled {unlit / 30:F2} ms" +
                          $" · {drawTriangles} rendered triangles · {drawBatches} batches · {drawSetPass} SetPass" +
                          $" · {materials.Length} materials · {textures.Length} textures / {memory / 1048576f:F2} MiB");
                Assert.That(drawTriangles, Is.GreaterThan(0), "性能采样必须执行真实渲染");
            }
            finally
            {
                foreach (var light in lights) light.enabled = true;
                RenderTexture.active = originalActive;
                camera.targetTexture = originalTarget;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixel);
            }

            float Render()
            {
                float began = Time.realtimeSinceStartup;
                camera.Render();
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0);
                RenderTexture.active = originalActive;
                return (Time.realtimeSinceStartup - began) * 1000f;
            }
        }
    }
}
#endif
