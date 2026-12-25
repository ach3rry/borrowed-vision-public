using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>定位梯井里穿过镜头的悬空梁/残影，输出名称、父路径和包围盒。</summary>
    public static class TavernStairProbe
    {
        [MenuItem("Tools/Group 9/Tavern/Probe Stair Opening")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            var area = new Bounds(new Vector3(10f, -.9f, -5.1f), new Vector3(2.4f, .8f, 1.2f));
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!renderer.bounds.Intersects(area)) continue;
                var path = renderer.transform.name;
                var node = renderer.transform.parent;
                for (int i = 0; i < 4 && node != null; i++, node = node.parent) path = node.name + "/" + path;
                Debug.Log($"[StairProbe] {path} center={renderer.bounds.center} size={renderer.bounds.size}");
            }
            var cam = new GameObject("probe camera").AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.aspect = 1280f / 720f;
            var from = new Vector3(10f, 2.1f, -4.0f);
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(new Vector3(10f, -1.5f, -6.2f) - from));
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var view = cam.WorldToViewportPoint(renderer.bounds.center);
                if (view.z <= 0 || Mathf.Abs(view.x - .5f) > .09f || Mathf.Abs(view.y - .72f) > .12f) continue;
                Debug.Log($"[StairPixel] {renderer.name} mat={renderer.sharedMaterial?.name} viewport={view} bounds={renderer.bounds}");
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[StairProbe] DONE");
        }
    }
}
