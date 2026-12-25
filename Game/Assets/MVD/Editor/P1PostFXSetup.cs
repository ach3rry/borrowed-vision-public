using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 质感急救包 Phase 0：给 BV_GlobalVolume 补齐四项缺失的 Volume 覆盖（幂等，可重复运行）。
    /// 参数出处：调研/AAA感技术栈调研.md（雨夜冷调参数包）。
    /// 本入口重建 ACES、Bloom、对比度与颗粒；曝光、饱和度、色散使用 P1 大气的统一定案。
    /// SSAO 已存在于 PC_Renderer（Intensity .4 Radius .3），本脚本不动它。
    /// </summary>
    public static class P1PostFXSetup
    {
        const string ProfilePath = TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset";

        public static void Run()
        {
            try
            {
                Apply();
                Debug.Log("[P1PostFXSetup] 后处理四件套已确保到位。");
            }
            catch (System.Exception e)
            { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Apply()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null) throw new System.IO.FileNotFoundException(ProfilePath);

            Replace<Tonemapping>(profile, tm =>
            {
                tm.mode.value = TonemappingMode.ACES;
                tm.mode.overrideState = true;
            });
            Replace<Bloom>(profile, bl =>
            {
                bl.threshold.Override(0.82f);   // R10：湿地审稿"Bloom晕到窗框就停"，放宽阈值
                bl.intensity.Override(0.65f);
                bl.scatter.Override(0.7f);
            });
            Replace<ColorAdjustments>(profile, ca => ca.contrast.Override(12f));
            Replace<FilmGrain>(profile, fg =>
            {
                fg.type.Override(FilmGrainLookup.Medium1);
                fg.intensity.Override(0.13f);      // R2 审稿：暗场放大噪感，回落
            });
            Replace<ChromaticAberration>(profile, _ => { });
            P1AtmosphereSetup.ApplyColorGrade(profile);
            AssetDatabase.SaveAssets();
        }

        /// <summary>房规（P0Task9Linkage.Replace）：销毁旧组件→新建→AddObjectToAsset 挂进资产→入列。</summary>
        static void Replace<T>(VolumeProfile profile, System.Action<T> configure) where T : VolumeComponent, new()
        {
            if (profile.TryGet<T>(out var old))
            {
                profile.components.Remove(old);
                Object.DestroyImmediate(old, true);
            }
            var comp = new T();
            configure(comp);
            comp.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(comp, profile);
            profile.components.Add(comp);
        }
    }
}
