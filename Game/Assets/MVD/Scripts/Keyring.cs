using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 一个场景里玩家身上的钥匙串（#77 内室门用）。正式背包/道具栏归 #8，
    /// 这里只保存「拿到了哪些 keyId」，接口小到可以整体替换：
    /// <see cref="Has"/> 判有、<see cref="Add"/> 拾取、<see cref="RestoreHeld"/> 读档。
    /// 不消耗钥匙——内室那把是旧黄铜的，开完还在身上。
    /// </summary>
    public sealed class Keyring : MonoBehaviour
    {
        /// <summary>
        /// 公共背包（#8/#78 的 PuzzleInventory）。正式图里钥匙是背包里的一件物品，
        /// 钥匙串只做「按 KeyId 查有没有」的适配，不再另存第二份钥匙状态。
        /// </summary>
        public PuzzleInventory Inventory;

        public static Keyring Instance { get; private set; }

        readonly HashSet<string> held = new HashSet<string>();

        /// <summary>新拿到一把钥匙（读档恢复不触发）。</summary>
        public event Action<string> Added;

        public int Count => held.Count;

        void Awake()
        {
            if (Instance == null) Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>取当前场景的钥匙串；没有就返回 null（门按「没钥匙」处理）。</summary>
        public static Keyring Find()
        {
            if (Instance != null) return Instance;
            return FindAnyObjectByType<Keyring>();
        }

        /// <summary>
        /// 有这把钥匙吗。先查公共背包里的物品 ID（正式来源），再查本组件直接收下的 KeyId
        /// （旧样板 KeyItem 仍按 KeyId 工作，不破坏已有场景）。
        /// </summary>
        public bool Has(string keyId)
        {
            if (string.IsNullOrEmpty(keyId)) return false;
            if (Inventory == null) Inventory = FindAnyObjectByType<PuzzleInventory>();
            if (Inventory != null && Inventory.HasReward(keyId)) return true;
            return held.Contains(keyId);
        }

        public bool Add(string keyId)
        {
            if (string.IsNullOrEmpty(keyId) || !held.Add(keyId)) return false;
            Added?.Invoke(keyId);
            return true;
        }

        public string[] Held
        {
            get
            {
                var keys = new string[held.Count];
                held.CopyTo(keys);
                Array.Sort(keys, StringComparer.Ordinal);
                return keys;
            }
        }

        /// <summary>读档：整体替换，不发 Added。</summary>
        public void RestoreHeld(string[] keys)
        {
            held.Clear();
            if (keys == null) return;
            foreach (var key in keys)
                if (!string.IsNullOrEmpty(key)) held.Add(key);
        }
    }
}
