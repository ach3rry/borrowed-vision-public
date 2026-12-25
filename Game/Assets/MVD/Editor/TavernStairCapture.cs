using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Group9.MVD.Editor
{
    public static class TavernStairCapture
    {
        [MenuItem("Tools/Group 9/Tavern/Capture Stairs")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var camGo = new GameObject("stair camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f; cam.nearClipPlane = .02f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.02f,.02f,.03f);
            var from = new Vector3(10f, 2.1f, -4.0f);
            var look = new Vector3(10f, -1.5f, -6.2f);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
            Directory.CreateDirectory(Path.Combine(Application.dataPath,"../Logs/VisualAudit/TavernStair"));
            const int w=1280,h=720;
            var rt=new RenderTexture(w,h,24); var img=new Texture2D(w,h,TextureFormat.RGB24,false);
            var active=RenderTexture.active; var prev=cam.targetTexture;
            try{ cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,w,h),0,0); img.Apply();
                 File.WriteAllBytes(Path.Combine(Application.dataPath,"../Logs/VisualAudit/TavernStair/stairs.png"),img.EncodeToPNG()); }
            finally{ cam.targetTexture=prev; RenderTexture.active=active; Object.DestroyImmediate(img); Object.DestroyImmediate(rt); }
            Debug.Log("[TSC] DONE");
        }
    }
}
