using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class BishopAppearanceFix
    {
        [MenuItem("Tools/Group 9/Characters/Bishop Appearance")]
        public static void Apply()
        {
            StoryCastAssets.BuildOne("Bishop");
            AssetDatabase.SaveAssets();
            Debug.Log("[BishopAppearance] BISHOP_DRESSED");
        }
    }
}
