#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>正式住宅里的椭圆镜必须由玩家相机驱动，并存下运行中的反射画面。</summary>
    public sealed class PlanarMirrorPlayTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator AnthonyMirrorReflectsTheRoom()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/MVD/Scenes/Examples/AnthonyResidenceLab.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            var mirror = Object.FindAnyObjectByType<PlanarReflectionSurface>();
            Assert.IsNotNull(player, "实验室缺玩家");
            Assert.IsNotNull(mirror, "椭圆镜缺平面反射组件");
            var view = player.View;
            Assert.IsNotNull(view);

            // 站到玄关，正对立镜。
            var target = mirror.transform.position + Vector3.up * .25f;
            Vector3 feet = new Vector3(2.95f, .05f, 1.45f);
            Vector3 delta = target - feet;
            player.Place(feet, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            var sight = target - view.transform.position;
            player.RestoreLook(-Mathf.Atan2(sight.y, new Vector2(sight.x, sight.z).magnitude) * Mathf.Rad2Deg);
            Physics.SyncTransforms();
            for (int i = 0; i < 30; i++) yield return null;

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/AnthonyCapture"));
            Directory.CreateDirectory(folder);
            const int width = 1920, height = 1080;
            var render = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = view.targetTexture;
            var active = RenderTexture.active;
            try
            {
                view.targetTexture = render;
                view.Render();
                view.Render();
                RenderTexture.active = render;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, "15-mirror-runtime.png"), image.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = previous;
                RenderTexture.active = active;
                Object.Destroy(image);
                Object.Destroy(render);
            }
        }
    }
}
#endif
