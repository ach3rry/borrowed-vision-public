using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    public sealed class CorrectionCaptureTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator CaptureCurrentCorrectionStageInPlayMode()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            game.SetMode(GameplayMode.Explore);
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.UnlockPerspective(PerspectiveId.Archivist);
            var root = GameObject.Find("GeneratedEnvironment").transform;
            string phase = root.Find("Stage_2") != null ? "GateB" : root.Find("Stage_3") != null ? "GateC" : "Final";
            string directory = "Documentation/SceneCorrectionV03/" + phase + "/";
            Directory.CreateDirectory(directory);
            game.GetComponent<MVDHUD>().enabled = false;
            for (int i = 1; i <= 7; i++)
            {
                string id = i switch
                {
                    1 => "01_StationToStreet", 2 => "02_SquareToObservatory", 3 => "03_EastBankToArchive",
                    4 => "04_Bridge_Reality", 5 => "05_Bridge_StationMaster", 6 => "06_Alcove_Reality", _ => "07_Alcove_Archivist"
                };
                var marker = root.Find("CameraMarker_" + id);
                Assert.IsNotNull(marker);
                game.Player.Place(marker.position - Vector3.up * 1.65f, marker.eulerAngles.y);
                var perspective = i == 5 ? PerspectiveId.StationMaster : i == 7 ? PerspectiveId.Archivist : PerspectiveId.Reality;
                Assert.IsTrue(game.Perspectives.RequestSwitch(perspective), "截图机位必须有目标世界合法支撑：" + id);
                game.Player.View.transform.rotation = marker.rotation;
                yield return null;
                yield return null;
                Save(game.Player.View, directory + id + ".png");
                File.WriteAllText(directory + id + ".txt", $"Unity {Application.unityVersion}\nPlayMode={Application.isPlaying}\nView={perspective}\n1920x1080, FOV={game.Player.View.fieldOfView}\nCameraPosition={game.Player.View.transform.position}\nRotation={game.Player.View.transform.eulerAngles}\nSun={game.Perspectives.Sun.transform.eulerAngles}\nFogDensity={RenderSettings.fogDensity}\nScreenshot camera is the actual player camera; HUD disabled; markers used only for visual capture, not gameplay completion.");
            }
            var top = new GameObject("TopPlanCapture").AddComponent<Camera>();
            top.transform.SetPositionAndRotation(new Vector3(0, 180, 8), Quaternion.Euler(90, 0, 0));
            top.orthographic = true;
            top.orthographicSize = 65;
            top.farClipPlane = 400;
            top.clearFlags = CameraClearFlags.SolidColor;
            top.backgroundColor = new Color(.36f, .43f, .44f);
            yield return null;
            Save(top, directory + "08_TownTop.png");
            Object.Destroy(top.gameObject);
            Assert.IsTrue(Application.isPlaying);
        }
        static void Save(Camera camera, string path)
        {
            var target = new RenderTexture(1920, 1080, 24);
            var before = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = before;
            Object.Destroy(image);
            Object.Destroy(target);
        }
    }
}
