using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>P1 针剂总入口（批处理单次 Unity 启动，省冷启动）：
    /// 打开主场景 → 自发光修复 → 湿化修正 → 幕4/5 专项 → 街道敷料 → 保存。
    /// 顺序依赖：湿化必须在 RainyStreetPolish 之后（反转其 0.12 哑光）；敷料依赖路灯/店门存在。
    /// 之后单独跑 EditMode 测试与 QAVisualAudit -round QA_R5。</summary>
    public static class P1Batch
    {
        [MenuItem("Tools/Group 9/P1/Refresh Street Light Hierarchy")]
        public static void RefreshStreetLighting()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            P1LightingSetup.Apply();
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.IO.IOException("无法保存主街灯光。");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Group 9/P1/P1 Batch (All Needles)")]
        public static void Run()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
                Debug.Log("[P1Batch] 场景已打开：" + scene.path);
                P1Fenestration.RebuildShopBuildings();   // R17b⓪ 七楼分格纪律重铺（须先于一切依赖楼体的针剂）
                P1LightingSetup.Apply();     // ⓪ P0 点灯（街灯升格/假窗光/橱窗/门口灯/巨构轮廓）——必须先于大气针，其灯值随后被抬
                Debug.Log("[P1Batch] ① " + P1EmissiveRepair.Apply());
                Debug.Log("[P1Batch] ② " + P1WetnessSetup.Apply());
                WetlandBuilder.Build();    // ②b R14 湿地重建：水面西扩 x84+切铺装带+贴水雾三层（Root 幂等）
                Debug.Log("[P1Batch] ③ " + P1Act45Setup.Apply());
                Debug.Log("[P1Batch] ⑤ " + P1EraSetup.Apply());
                Debug.Log("[P1Batch] ⑤b " + P1RailhouseSetup.Apply());   // PR63：巡检所成品（含旧占位残壳清除与开门）
                P1FacadeNightPass.Apply();   // ⑤b 立面夜间通道（R11a 黄墙定罪处方：0.8 反照率抹灰→0.42 档克隆）
                P1FacadeCraft.Apply();
                Debug.Log("[P1Batch] ⑤c " + P1WindowTrim.Apply());   // R14 窗三件套+溅水带（立面近景可读性）
                P1StreetArchitecture.Apply();
                P1StreetKitSwap.Apply();   // R17a 主街实模换装（试点：书店/旅馆；原件失活可回滚）
                P1Fenestration.Apply();    // R17b 假室内窗+路灯置换+门缝漏光（点光迁移须在灯光针之后）
                Debug.Log("[P1Batch] ④ " + P1StreetDressing.Apply());
                Debug.Log("[P1Batch] ⑥ " + P1AtmosphereSetup.Apply());
                Debug.Log("[P1Batch] ⑥b " + P1PuddleBasin.Apply());   // #22 水坑凹陷试作（须在敷料后：退役盘内旧水片）
                Debug.Log("[P1Batch] ⑦ " + P1RainFX.Apply());
                P1GameplayWire.RepairAfterRebuild();   // 全量链与窗户链使用同一书店门恢复入口
                P1FiveActFinishes.Apply();
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene))
                    throw new System.IO.IOException("无法保存 P1 总链场景。");
                Debug.Log($"[P1Batch] 场景已保存：{scene.path}");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
