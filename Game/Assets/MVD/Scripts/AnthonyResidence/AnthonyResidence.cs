using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>安东尼住宅根标记：出生点、槽位清单与实验室取景锚点。生成器写入，运行时只读。</summary>
    public sealed class AnthonyResidence : MonoBehaviour
    {
        [Serializable]
        public sealed class SlotRecord
        {
            public string Id;
            public string Asset;
            public string Placed;
        }

        public Transform Spawn;
        public List<SlotRecord> Slots = new();
    }
}
