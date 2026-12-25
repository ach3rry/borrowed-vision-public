using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// TownCompact 统一布局单源（开发包 §2.2/§5）：五处主线地点的语义坐标。
    /// 全部生成器（P1AlphaMainline/P1AlphaContent/P1TownLayoutB/ChurchStep12Layout）只允许引用此处，
    /// 禁止各自硬编码世界坐标。以巨钟为基准的紧凑布局：
    /// 住宅广场西南（门口↔巨钟 ~14m）、安东尼接住宅街、酒馆楼梯沿广场东侧、教堂北侧短街。
    /// 调整任何一处必须整表评审，道路/外壳/导航随重建统一跟随。
    /// </summary>
    public static class TownLayoutConfig
    {
        public static readonly Vector3 ResidenceEntry = new Vector3(24f, .10f, 10f);
        public static readonly Vector3 AnthonyDoor = new Vector3(26.3f, .10f, -7.6f);
        public static readonly Vector3 ClockStand = new Vector3(34f, .10f, 22f);
        public static readonly Vector3 ChurchEntrance = new Vector3(34f, .10f, 36f);
        public static readonly Vector3 TavernStairs = new Vector3(12f, .10f, -1f);
        public static readonly Vector3 TavernRoot = new Vector3(28f, 0f, 12.5f);
    }
}
