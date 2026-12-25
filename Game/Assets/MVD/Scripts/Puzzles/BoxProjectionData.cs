using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 一个积木盒的题面配置。纯数据（不含资产引用），所以 EditMode 可以直接构造并验证，
    /// 也方便策划换题面而不碰 prefab。
    ///
    /// 职责：只描述「格子多大、初始怎么摆、目标长什么样、给什么奖励、提示文字」。
    /// 判定、投影、移动合法性全在 BoxProjectionRules。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Box Projection", fileName = "BoxProjection")]
    public sealed class BoxProjectionData : ScriptableObject
    {
        [Tooltip("稳定 PuzzleId，如 box.anthony / box.church_key")]
        public string PuzzleId = "box.demo";
        [Tooltip("准星提示文字")]
        public string Label = "木盒";

        [Tooltip("格子数 (宽, 高, 深)，米制尺寸由 prefab 的 CellSize 决定")]
        public Vector3Int Size = new Vector3Int(4, 3, 3);

        [Tooltip("初始摆放的格子坐标。必须不悬空。")]
        public Vector3Int[] Initial = Array.Empty<Vector3Int>();

        [Tooltip("目标摆法的格子坐标。只用来算三面目标轮廓。")]
        public Vector3Int[] Target = Array.Empty<Vector3Int>();

        [Tooltip("开局就能看到目标轮廓（安东尼盒 = 是；教堂盒 = 否，要先读日记）")]
        public bool TargetVisibleFromStart = true;

        [Tooltip("发给玩家的物品 ID。教堂钥匙盒 = item.church_key")]
        public string RewardId = "";

        [Tooltip("目标还没揭示时，盒盖铭牌上显示的字（策划未定，先留占位）")]
        public string HiddenHint = "";

        [Tooltip("目标揭示后盒盖铭牌上显示的字（策划未定，先留占位）")]
        public string RevealedHint = "三面轮廓已经对上。";

        /// <summary>目标三面轮廓。判定与盒内壁覆盖图都用它，保证「看到的」和「判定的」是同一份。</summary>
        public bool[] TargetProjection(BoxProjectionFace face) =>
            BoxProjectionLayout.Project(Size, Target, face);

        /// <summary>题面自检：初始与目标都合法、且不能开局就是答案。</summary>
        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(PuzzleId)) { error = "缺 PuzzleId。"; return false; }
            if (!BoxProjectionLayout.Validate(Size, Initial, out error)) { error = "初始摆法：" + error; return false; }
            if (!BoxProjectionLayout.Validate(Size, Target, out error)) { error = "目标摆法：" + error; return false; }
            if (Target.Length == 0) { error = "目标摆法是空的。"; return false; }
            var rules = new BoxProjectionRules(Size, Initial);
            if (rules.Matches(TargetProjection(BoxProjectionFace.Front),
                    TargetProjection(BoxProjectionFace.Side),
                    TargetProjection(BoxProjectionFace.Top)))
            {
                error = "初始摆法已经满足目标轮廓，等于没有谜题。";
                return false;
            }
            error = "";
            return true;
        }
    }
}
