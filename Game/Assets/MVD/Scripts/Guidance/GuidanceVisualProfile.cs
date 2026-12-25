using UnityEngine;

namespace Group9.MVD.Guidance
{
    /// <summary>
    /// 光尘引导的全部可调参数（TownCompact 开发包 4.5 参数表）。集中一处，不散落运行时脚本。
    /// 数值是初始验收目标，按场景 A/B 调参后更新。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Guidance/Visual Profile", fileName = "GuidanceVisualProfile")]
    public sealed class GuidanceVisualProfile : ScriptableObject
    {
        [Header("颜色（sRGB：暖象牙，区别于环境火焰）")]
        public Color MoteColor = new Color(.894f, .835f, .702f, 1f);   // #E4D5B3
        [Range(0f, 1f)] public float CoreAlpha = .8f;
        [Range(0f, 1f)] public float EdgeAlpha = .085f;

        [Header("尺寸（米）")]
        public float CoreDiameter = .043f;
        public float SoftDiameter = .21f;

        [Header("路径")]
        public float GroundOffset = .42f;
        public float Spacing = .58f;
        public int MaxMotes = 21;
        public float VisibleAhead = 12f;

        [Header("呼吸亮度（低动态模式仅保留淡入淡出）")]
        public float BreathSeconds = 4.8f;
        public float FadeInSeconds = .45f;
        public float FadeOutSeconds = .6f;
        public float CameraFadeNear = .4f;
        public float CameraFadeFull = .8f;
        public bool ReducedMotion = false;

        [Header("行为")]
        public float RequestSeconds = 8f;
        public float ReplanInterval = 1f;
        public float ReplanOffPathDistance = 1f;
        public float ArriveRadius = 2.2f;
        public float SampleRadius = .6f;
        public float TargetEndTolerance = 1.5f;
    }
}
