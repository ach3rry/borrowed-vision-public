using UnityEditor;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>幕1 旅馆单间（开场候选，构图母题：Hopper《Morning Sun》床-窗-单人）。
    /// 主街南侧旅馆楼上：楼梯 (-35,0,-13) 起，房间中心 (-38,3.6,-18)，5×4m，窗朝北看主街。
    /// 全部构建物在 ArtOverrides/P0_HotelRoom 保护区内，幂等重建。</summary>
    public static class HotelRoomBuilder
    {
        [MenuItem("Tools/Group 9/P0/Act1 Build Hotel Room")]
        public static void Build()
        {
            var t = BVBuilder.Root("P0_HotelRoom");
            var wall = BVBuilder.PbrMat("#7B8589", 0.6f);   // 旧混凝土内墙
            var wood = BVBuilder.PbrMat("#6E4A35", 0.4f);   // 铁锈褐木地板/家具
            var glass = BVBuilder.PbrMat("#3D434B", 0.95f); // 铅灰冷雨玻璃

            // —— 壳：地板/天花/四墙（北墙两段夹 1.6m 窗洞；东墙敞开式入口，楼梯直上）——
            BVBuilder.Box("Floor", new Vector3(5, .1f, 4), new Vector3(-38, 3.55f, -18), wood, t);
            BVBuilder.Box("Ceiling", new Vector3(5, .1f, 4), new Vector3(-38, 7.2f, -18), wall, t);
            BVBuilder.Box("WallN_L", new Vector3(1.7f, 3.6f, .15f), new Vector3(-39.65f, 5.4f, -16.05f), wall, t);
            BVBuilder.Box("WallN_R", new Vector3(1.7f, 3.6f, .15f), new Vector3(-36.35f, 5.4f, -16.05f), wall, t);
            BVBuilder.Box("WallS", new Vector3(5, 3.6f, .15f), new Vector3(-38, 5.4f, -19.95f), wall, t);
            BVBuilder.Box("WallW", new Vector3(.15f, 3.6f, 4), new Vector3(-40.45f, 5.4f, -18), wall, t);
            BVBuilder.Box("WallE_Doorway", new Vector3(.15f, 1.6f, 4), new Vector3(-35.55f, 6.4f, -18), wall, t); // 门头上沿到天花

            // —— 窗（冷蓝玻璃，雨在外面）——
            BVBuilder.Box("Window", new Vector3(1.6f, 1.8f, .06f), new Vector3(-38, 5.2f, -16.02f), glass, t);

            // —— 家具：床 / 行李箱 / 床头柜 / 照片（E 检查）/ 暖灯 ——
            BVBuilder.Box("Bed", new Vector3(2f, .5f, 1.6f), new Vector3(-39.2f, 3.85f, -18.8f), wood, t);
            BVBuilder.Box("Suitcase", new Vector3(.7f, .28f, .45f), new Vector3(-36.5f, 3.74f, -19.2f),
                          BVBuilder.PbrMat("#4A3B26", 0.3f), t, rotY: 18f);
            BVBuilder.Box("Nightstand", new Vector3(.5f, .55f, .45f), new Vector3(-39.6f, 3.87f, -17.6f), wood, t);
            var photo = BVBuilder.Box("PhotoFrame", new Vector3(.34f, .26f, .03f), new Vector3(-39.92f, 4.9f, -17.6f),
                                      BVBuilder.PbrMat("#CFC4AE", 0.2f), t, rotY: 90f);
            photo.AddComponent<PhotoInspect>(); // 冒犯事件①：照片里的街道就是窗外这条

            var lamp = BVBuilder.PointLight("WarmLamp", new Vector3(-39.6f, 4.5f, -17.6f), "#D9A441", 4.5f, 1.1f, realtime: true);
            lamp.transform.SetParent(t, true); // 房间小，全屋一盏实时光（预算 1/6）

            // —— 楼梯：7 级 ×0.51m 从街面爬到 3.6m（贴东墙外侧）——
            for (int i = 0; i < 7; i++)
                BVBuilder.Box($"Stair{i}", new Vector3(1.2f, .51f, .3f),
                              new Vector3(-34.8f, 3.34f - i * .51f, -14.5f + i * .3f), wood, t);

            Debug.Log("[P0] 旅馆单间建好 (-38,3.6,-18)。注意：若与生成建筑穿插，在 Task 9 串联时微调；" +
                      "PhotoInspect 需玩家胶囊 Tag=Player。");
        }
    }
}
