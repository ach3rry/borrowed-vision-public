using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>酒馆 D 布局一轮施工：建模型 prefab → 在 LayoutB 里就地重排 → 固定机位出图。一次批处理跑完。</summary>
    public static class TavernDLayout
    {
        [MenuItem("Tools/Group 9/Tavern/D Layout Round (build + apply + capture)")]
        public static void BuildAndCapture()
        {
            TavernAssets.BuildAll();
            P1TavernInterior.RunD();
            TavernProbe.Dump();
            TavernCapture.Run();
        }
    }
}
