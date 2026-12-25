using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Group9.MVD.Editor
{
    public static class ChurchGateCapture
    {
        [MenuItem("Tools/Group 9/Church/Capture Gate")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            Transform gate = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "Carved Gate") { gate = t; break; }
            if (!gate) { Debug.LogError("[CGC] no gate"); return; }
            var barrier = gate.GetComponentInParent<ChurchBarrier>();
            var b = Bounds(gate.gameObject);
            Debug.Log($"[CGC] gate bounds {b} barrier={barrier?.name}");
            var camGo = new GameObject("gate camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f; cam.nearClipPlane = .02f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.03f,.03f,.04f);
            var from = new Vector3(b.center.x, b.center.y + .3f, b.center.z - 3.4f);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(b.center - from, Vector3.up));
            Shoot(cam, "closed");
            if (barrier && barrier.Grate)
            {
                barrier.Grate.position += Vector3.up * 2.92f;
                Shoot(cam, "open");
                barrier.Grate.position -= Vector3.up * 2.92f;
            }
            Debug.Log("[CGC] DONE");
        }
        static Bounds Bounds(GameObject go)
        { var b=new Bounds(go.transform.position,Vector3.zero); bool f=true;
          foreach(var r in go.GetComponentsInChildren<Renderer>(true)){ if(!r.enabled)continue; if(f){b=r.bounds;f=false;}else b.Encapsulate(r.bounds);} return b; }
        static void Shoot(Camera cam,string id)
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath,"../Logs/VisualAudit/ChurchGate"));
            const int w=1280,h=720;
            var rt=new RenderTexture(w,h,24); var img=new Texture2D(w,h,TextureFormat.RGB24,false);
            var active=RenderTexture.active; var prev=cam.targetTexture;
            try{ cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,w,h),0,0); img.Apply();
                 File.WriteAllBytes(Path.Combine(Application.dataPath,"../Logs/VisualAudit/ChurchGate/"+id+".png"),img.EncodeToPNG()); }
            finally{ cam.targetTexture=prev; RenderTexture.active=active; Object.DestroyImmediate(img); Object.DestroyImmediate(rt); }
        }
    }
}
