using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    // 临时：一轮里先重烘安东尼住宅（皮面日记），再把 Town 场景里悬空的书排挪回桌面。跑完即删。
    public static class BvRoundBoxDesk
    {
        public static void Run()
        {
            AnthonyResidenceBuilder.BuildPrefab();
            P1FullArtUpgrade.RefitDeskBooks();
            AssetDatabase.SaveAssets();
            Debug.Log("BV_ROUND_BOX_DESK_DONE");
        }
    }
}
