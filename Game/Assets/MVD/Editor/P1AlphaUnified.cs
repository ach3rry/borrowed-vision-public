using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Linq;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 统一试玩版的构建入口（#92）。按顺序重跑四步，产出一张可直接 Play 的 Town：
    /// 组装已导出的住宅、教堂、巨钟和其余内容。地形与玩法接线都完成后才保存正式图。
    ///
    /// 用户不需要点这些菜单：仓库里的场景已经是跑完这一步的结果。改了生成器才需要重跑。
    /// 每一步失败都会立刻中止并抛出，不会留下「看起来装好了」的半成品。
    /// </summary>
    public static class P1AlphaUnified
    {
        [MenuItem("Tools/Group 9/P1/Build Unified Playtest (LayoutB)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PuzzleContentBake.RebuildChurchKeyBox();
            StoryCastAssets.UpdateHood();
            Debug.Log("[AlphaUnified] Town Layout B + Clock square");
            P1TownLayoutB.Apply(true);
            Debug.Log("[AlphaUnified] Alpha Mainline + Content");
            P1AlphaMainline.Apply(scene);
            Debug.Log("[AlphaUnified] Town edge / street surface");
            AlphaTownEdge.Apply(scene);
            Debug.Log("[AlphaUnified] Story (three days, dialogue, people)");
            P1AlphaStory.Apply(scene);
            Debug.Log("[AlphaUnified] Full Art Upgrade (CC0 PolyHaven + architecture)");
            P1FullArtUpgrade.Apply(scene);
            var tavern = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (!tavern) throw new System.InvalidOperationException("统一试玩场景缺少酒馆，无法接入环境音。");
            TavernSceneBake.WireAmbience(tavern.transform);
            // A09：全图几何/灯光/屋顶/环境音都完成后，再烘一次酒馆反射，避免相机拿到中间状态。
            P1TavernInterior.BakeReflection(tavern.transform, P1TavernInterior.LayoutBCubemap);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("统一试玩场景保存失败。");
            AssetDatabase.SaveAssets();
            TitleSceneBuilder.ConfigureBuildScenes();
            // 正式构建入口自带收尾：IntegrationBatch 内部已含剧情烘焙 + 导航烘焙 + 引导组件落盘 + 验收截图，
            // 这里只调它一次，导航只烘一遍（审查意见：消除重复烘焙）。
            IntegrationBatch.RunAll();
            Debug.Log("[AlphaUnified] DONE 统一试玩版：Title → Town");
        }

        const string Playtest = "Tools/Group 9/试玩/";
        const string Scenes = "Assets/MVD/Scenes/";
        const string Examples = Scenes + "Examples/";

        [MenuItem("Tools/Group 9/P1/更新平面街道与教堂外围")]
        public static void RefreshFlatStreet()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var layout = roots.Single(item => item.name == BVBuilder.RootName).transform.Find("LayoutB");
            var art = roots.Single(item => item.name == P1FullArtUpgrade.RootName).transform;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            P1TownLayoutB.FitFlatStreet(layout);
            P1FullArtUpgrade.ClearChurchBackdrop(art.Find("Town_P0_Overhaul"));
            P1FullArtUpgrade.FinishChurchApproach(flow.transform.Find("AlphaContentRoot/Alpha_ChurchNave"),
                art.Find("Church_CC0_Upgrades"));
            AlphaStoryBake.UpdateFlatStreetHints();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException("平面街道更新保存失败。");
            Debug.Log("[AlphaUnified] 平面街道与教堂外围已更新。");
        }

        [MenuItem(Playtest + "标题页", false, 0)]
        static void Title() => Open(TitleSceneBuilder.TitleScenePath);
        [MenuItem(Playtest + "目之所及 · 平面小镇（维修师住宅出生）", false, 1)]
        static void Town() => Open(TitleSceneBuilder.TownScenePath);
        [MenuItem(Playtest + "巨钟广场", false, 20)]
        static void ClockSquare() => Open(Examples + "TownClockSquare.unity");
        [MenuItem(Playtest + "金匙酒馆", false, 21)]
        static void Tavern() => Open(Examples + "TavernAlpha.unity");
        [MenuItem(Playtest + "谜题合集", false, 22)]
        static void Puzzles() => Open(Examples + "PuzzleGallery.unity");
        [MenuItem(Playtest + "旋转电话与维修工位", false, 23)]
        static void Phone() => Open(RotaryPhoneBake.ScenePath);
        [MenuItem(Playtest + "机械连线", false, 24)]
        static void Grids() => Open(GridLineWorkshopBake.ScenePath);
        [MenuItem(Playtest + "钢琴补奏", false, 25)]
        static void Piano() => Open(UprightPianoAssetBake.BassScene);
        [MenuItem(Playtest + "安东尼住宅", false, 26)]
        static void House() => Open(P1AnthonyHouse.ScenePath);
        [MenuItem(Playtest + "教堂与内室", false, 27)]
        static void Church() => Open(P1ChurchNave.ScenePath);
        [MenuItem(Playtest + "环境资产", false, 28)]
        static void Environment() => Open(Examples + "EnvAssets_Demo.unity");
        [MenuItem(Playtest + "旧版 V03", false, 29)]
        static void OldTown() => Open(TitleSceneBuilder.GameScenePath);

        static void Open(string path)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.Log("停止 Play 后可从试玩菜单打开另一处场景。");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
    }
}
