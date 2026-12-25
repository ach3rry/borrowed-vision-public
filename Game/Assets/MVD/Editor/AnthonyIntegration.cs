using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>安东尼精细版接正式图的一次性准备：重建住宅 Prefab、实验室与教堂 Step12 几何。</summary>
    public static class AnthonyIntegration
    {
        [MenuItem("Tools/Group 9/Anthony/Prepare For Formal Map")]
        public static void Prepare()
        {
            AnthonyResidenceBuilder.BuildPrefab();
            AnthonyResidenceBuilder.BuildLab();
            RebuildChurchPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[AnthonyIntegration] PREPARED");
        }

        [MenuItem("Tools/Group 9/Anthony/Rebuild Church Only")]
        public static void RebuildChurchOnly()
        {
            RebuildChurchPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[AnthonyIntegration] CHURCH_ONLY");
        }

        /// <summary>只重建 ChurchNave.prefab 里的 Step12 建筑，不碰 LayoutB 场景。</summary>
        static void RebuildChurchPrefab()
        {
            var prefab = PrefabUtility.LoadPrefabContents(P1ChurchNave.PrefabPath);
            try
            {
                ChurchStep12Layout.Configure(prefab.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, P1ChurchNave.PrefabPath))
                    throw new System.IO.IOException("无法保存 " + P1ChurchNave.PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            Debug.Log("[AnthonyIntegration] CHURCH_PREFAB_REBUILT");
        }
    }
}
