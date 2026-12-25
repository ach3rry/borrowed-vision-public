using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>一键施工：打开可玩主场景（Town_MVD_V03），按幕顺序执行全部 P0 构建器并保存。
    /// 幂等——重复执行会清空各幕容器重建。雨街抛光也包含（V03 场景含 GeneratedEnvironment）。</summary>
    public static class P0BuildAll
    {
        [MenuItem("Tools/Group 9/P0/Build All Into Town_MVD_V03")]
        public static void Run()
        {
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            BuildOpenScene();
        }

        [MenuItem("Tools/Group 9/P0/Rebuild Industrial Night Town")]
        public static void RebuildNightTown()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            SceneCorrectionGenerator.GenerateInOpenScene(4);
            BuildOpenScene();
        }

        static void BuildOpenScene()
        {

            HotelRoomBuilder.Build();    // 幕1 旅馆单间
            RainyStreetPolish.Run();     // 幕2 雨夜主街升级
            BasementBarBuilder.Build();  // 幕3 地下酒馆
            MegastructureSkin.Run();     // 幕4 巨构三件套
            WetlandBuilder.Build();      // 幕5 雾中河岸湿地
            P0Task9Linkage.Run();        // 串联：天井开口/玩家tag/灯探针/后处理/分区雾
            P0QualityUpgrade.Run();      // 质感：贴图接线/店招落水管木箱/URP阴影HDR冷白平衡
            P1LightingSetup.Apply();     // P0 点灯（街灯升格/假窗光/橱窗/酒馆门口/巨构轮廓聚光）

            // —— P1 针剂（体检 R1-R4 后追加；顺序：湿化在 StreetPolish 写 0.12 之后反转，敷料依赖路灯/店门）——
            P1EmissiveRepair.Apply();    // P1：全镇自发光 GI 标志修复（Task1 发现的 P0 病根）
            P1WetnessSetup.Apply();      // P1：湿化修正（smoothness 反转 + 库材质压暗 + 探针转实时）
            P1Act45Setup.Apply();        // P1：幕4 支墩/锚点 + 幕5 剪影带/芦苇
            P1StreetDressing.Apply();    // P1：电缆/吊牌/道具敷料
            P1EraSetup.Apply();          // P1：E1 教区教堂（时代锚+天际线垂直锚）
            P1FacadeNightPass.Apply();   // P1：立面夜间通道（0.8 反照率白天材质→0.42 档克隆）
            P1FacadeCraft.Apply();
            P1WindowTrim.Apply();        // P1：R14 窗三件套+溅水带（立面近景可读性）
            P1StreetArchitecture.Apply();
            P1PostFXSetup.Apply();       // P1：后处理七件（R3 校准值）
            P1AtmosphereSetup.Apply();   // P1：月光/环境底光/雾/曝光/点光物理修正（最后跑，覆盖曝光值）
            P1FiveActFinishes.Apply();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[P0] 五幕已全部构建并保存进 " + TitleSceneBuilder.GameScenePath +
                      "。下一步：编辑器里打开该场景，按 Task 9 做穿行验收（酒馆天井开口、URP Planar Reflections、性能面板）。");
        }
    }
}
