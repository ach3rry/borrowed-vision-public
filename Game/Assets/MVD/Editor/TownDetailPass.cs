using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace Group9.MVD.Editor
{
    public static class TownDetailPass
    {
        public static void Inspect()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath);
            var root=GameObject.Find("Alpha_ChurchNave").transform;
            foreach(Transform group in new[]{root,root.Find("Step12 architecture"),root.Find("Step12 furnishings")})
                foreach(Transform t in group)
                {
                    var p=root.InverseTransformPoint(t.position);
                    if(p.z>19.9f || t.name.Contains("roof") || t.name.Contains("Foundation") || t.name.Contains("eave") || t.name.Contains("wall rear"))
                        Debug.Log($"ROOM {group.name} {t.name} {p:F3} {t.localScale:F2} {(PrefabUtility.IsAddedGameObjectOverride(t.gameObject)?"added":"")}");
                }
            var home=Object.FindAnyObjectByType<RepairmanResidence>();
            var pane=home.GetComponentsInChildren<Renderer>().Single(r=>r.name=="WW1_LowerGlass");
            for(var t=pane.transform;t!=home.transform;t=t.parent) Debug.Log($"GLASS {t.name} {t.lossyScale} {t.rotation}");
            Debug.Log("DETAIL_DONE");
        }
    }
}
