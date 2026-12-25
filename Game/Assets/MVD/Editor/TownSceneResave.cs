using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 【保留的抢救工具】把 Town.unity 里无路径/内嵌的 NavMeshData 抽成独立 asset 并重存场景。
    /// 背景：BuildNavMesh 后若 NavMeshData 没落成独立 asset，SaveScene 会把它内嵌进场景，
    /// NavMeshData 只能二进制序列化 → 整个场景被存成 binary（2026-12-16 实际发生过）。
    /// 正常烘焙请走 TownGuidanceBake.Run（已内置落盘修复）；本工具只在场景已被写坏时用于恢复。
    /// 验证：head -c 12 Town.unity 应为 %YAML。
    /// </summary>
    public static class TownSceneResave
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/MVD/Scenes/Town.unity", OpenSceneMode.Single);
            Debug.Log($"[Resave] 打开场景 roots={scene.rootCount}，guidance={GameObject.Find("TownGuidanceRoot") != null}");

            foreach (var surface in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var data = surface.navMeshData;
                if (data == null) { Debug.Log("[Resave] 该 surface 无 NavMeshData。"); continue; }
                string where = AssetDatabase.GetAssetPath(data);
                Debug.Log($"[Resave] NavMeshData 所在文件：「{where}」");
                if (string.IsNullOrEmpty(where))
                {
                    // 内嵌/无路径的 NavMeshData 会让整个场景存成二进制：抽成独立 asset 再重连引用。
                    AssetDatabase.CreateAsset(data, "Assets/MVD/Scenes/Town_NavMeshData.asset");
                    surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>("Assets/MVD/Scenes/Town_NavMeshData.asset");
                    EditorUtility.SetDirty(surface);
                    Debug.Log("[Resave] NavMeshData 已落成独立 asset Town_NavMeshData.asset。");
                }
            }

            bool saved = EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Resave] 保存={saved}");
        }
    }
}
