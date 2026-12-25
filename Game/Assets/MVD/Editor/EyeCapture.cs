using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Group9.MVD.Editor
{
    public static class EyeCapture
    {
        [MenuItem("Tools/Group 9/Characters/Capture Eyes")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Characters/Anthony/Anthony.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var anim = go.GetComponentInChildren<Animator>();
            const string matPath = "Assets/MVD/Resources/CharacterEye.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/MVD/Resources"))
                    AssetDatabase.CreateFolder("Assets/MVD", "Resources");
                var mat = new Material(Shader.Find("MVD/Character Eye"));
                AssetDatabase.CreateAsset(mat, matPath);
                AssetDatabase.SaveAssets();
            }
            var irisComp = go.AddComponent<CharacterEyeIris>(); irisComp.Apply();
            SkinnedMeshRenderer eye = null;
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.name.Contains("high-poly")) eye = s;
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            Debug.Log($"[EC] eye mesh={eye.sharedMesh.name} bounds={eye.bounds.center} size={eye.bounds.size} head={head.position} fwd={head.forward}");
            var key = new GameObject("key").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 2.5f; key.color = Color.white;
            key.transform.rotation = Quaternion.LookRotation(-head.forward, Vector3.up);
            var camGo = new GameObject("eye camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 18f; cam.nearClipPlane = .005f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f,.05f,.06f);
            var c = eye.bounds.center;
            var from = c + head.forward * .22f;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(c - from, Vector3.up));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../Logs/VisualAudit/CharacterFace"));
            const int w=512,h=512;
            var rt=new RenderTexture(w,h,24); var img=new Texture2D(w,h,TextureFormat.RGB24,false);
            var active=RenderTexture.active; var prev=cam.targetTexture;
            try { cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,w,h),0,0); img.Apply();
                  File.WriteAllBytes(Path.Combine(Application.dataPath,"../Logs/VisualAudit/CharacterFace/eyes_closeup.png"),img.EncodeToPNG()); }
            finally { cam.targetTexture=prev; RenderTexture.active=active; }
            var uv = eye.sharedMesh.uv; var min = uv[0]; var max = uv[0];
            foreach (var u in uv) { min = Vector2.Min(min,u); max = Vector2.Max(max,u); }
            Debug.Log($"[EC] uv bounds {min}..{max}");
            var tex = eye.sharedMaterial.mainTexture;
            var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            unlit.SetTexture("_BaseMap", tex); unlit.mainTexture = tex; unlit.SetColor("_BaseColor", Color.white);
            eye.sharedMaterial = unlit;
            try { cam.targetTexture=rt; cam.Render(); RenderTexture.active=rt; img.ReadPixels(new Rect(0,0,w,h),0,0); img.Apply();
                  File.WriteAllBytes(Path.Combine(Application.dataPath,"../Logs/VisualAudit/CharacterFace/eyes_unlit.png"),img.EncodeToPNG()); }
            finally { cam.targetTexture=prev; RenderTexture.active=active; Object.DestroyImmediate(img); Object.DestroyImmediate(rt); }
            Debug.Log("[EC] DONE");
        }
    }
}
