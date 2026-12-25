using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class RotaryPhoneData : ScriptableObject
    {
        public string PuzzleId;
        public string[] Symbols;
        public int[] Indices;

        void OnEnable() => PuzzleId = AlphaPuzzleState.CanonicalPuzzleId(PuzzleId);

        public string DialNumber()
        {
            if (string.IsNullOrEmpty(PuzzleId) || Symbols == null || Indices == null || Symbols.Length == 0 ||
                Symbols.Length != Indices.Length || Array.Exists(Indices, i => i < 1 || i > 10))
                throw new InvalidOperationException("电话目录缺少谜题 ID、符号顺序或合法索引。");
            var number = new StringBuilder();
            foreach (int index in Indices)
                number.Append(index.ToString(CultureInfo.InvariantCulture));
            return number.ToString();
        }
    }
}
