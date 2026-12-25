using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 主线的一步。第一级帮助（方向性提示）就是「当前这一步的提示 + 目标方位」，
    /// 第二级帮助（主动跳过）就是这一步的 <see cref="Skip"/>。两件事共用同一张步骤表，
    /// 避免 HUD 上写的目标和实际能玩到的东西各说一套。
    /// </summary>
    public sealed class AlphaStep
    {
        public string Id;
        public string Title;
        public Func<string> Hint;
        public Func<Vector3?> Target;
        public Func<bool> Done;
        public Action Skip;

        public bool IsDone => Done != null && Done();
    }

    /// <summary>
    /// 步骤表的纯逻辑部分：当前步骤、罗盘方位、距离措辞。不引用场景，EditMode 可直接验。
    /// </summary>
    public static class AlphaHelpSteps
    {
        /// <summary>第一个没做完的步骤；全部做完返回 null。</summary>
        public static AlphaStep Current(List<AlphaStep> steps)
        {
            if (steps == null) return null;
            foreach (var step in steps)
                if (step != null && !step.IsDone) return step;
            return null;
        }

        /// <summary>八向罗盘：世界 +Z 为北、+X 为东。</summary>
        public static string Compass(Vector3 delta)
        {
            float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;   // 北为 0，顺时针为正
            if (angle < 0f) angle += 360f;
            string[] names = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };
            int index = Mathf.RoundToInt(angle / 45f) % 8;
            return names[index];
        }

        /// <summary>「在东北方向，直线约 42 米。」——距离取水平距离，不把楼层高度算进去。</summary>
        public static string Bearing(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            if (distance < 1.2f) return "就在你站的地方。";
            return "在" + Compass(new Vector3(dx, 0f, dz)) + "方向，直线约 " + Mathf.RoundToInt(distance) + " 米。";
        }
    }
}
