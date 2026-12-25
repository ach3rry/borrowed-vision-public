using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class P1WindowDiagnostics
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlockGeometry.ArtPath + "Prefabs/Windows/SashWindow.prefab");
            Debug.Log("PREFAB " + Describe(prefab.transform));
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                Debug.Log($"PREFAB_PART {r.name} bounds={r.bounds} {Describe(r.transform)}");
            var room = GameObject.Find("P1_HotelFurnishings/InteriorSashWindow/HotelInteriorSash");
            if (room == null) throw new InvalidOperationException("旅馆窗实例缺失");
            Debug.Log("ROOM " + Describe(room.transform));
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
                Debug.Log($"PART {r.name} active={r.gameObject.activeSelf} bounds={r.bounds} {Describe(r.transform)}");
        }

        static string Describe(Transform root)
        {
            var s = $"{root.name} pos={root.position} local={root.localPosition} rot={root.eulerAngles} scale={root.lossyScale}";
            while (root.parent != null)
            {
                root = root.parent;
                s += $" <- {root.name} pos={root.position} rot={root.eulerAngles} scale={root.lossyScale}";
            }
            return s;
        }
    }
}
