using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>把横穿梯井的四根通长拱梁收到东侧厅内，左端落在梯井墙外。</summary>
    public static class TavernBeamFix
    {
        [MenuItem("Tools/Group 9/Tavern/Fix Beams Over Stairwell")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            int n = 0;
            foreach (var node in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!node.name.StartsWith("TavernVaultBeam_") || node.name == "TavernVaultBeam_D") continue;
                var scale = node.localScale;
                node.localScale = new Vector3(4.8f, scale.y, scale.z);
                // 左端固定在梯井东墙 x=10.95，不随旧中心漂移。
                var position = node.position;
                position.x = 10.95f + 4.8f * .5f;
                node.position = position;
                n++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TavernBeamFix] BEAMS_TRIMMED " + n);
        }
    }
}
