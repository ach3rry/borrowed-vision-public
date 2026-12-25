using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 随身资料与奖励的运行时集合（#8 的六类背包 / #71 的物品与事件条件）。
    ///
    /// 只保存「这次会话里拿到了什么」。写进正式存档由 #71 的存档负责：
    /// Export/Import 给的是纯字符串，不碰 ImmersiveSave，也不改公共存档格式。
    /// 奖励按 ID 去重——读档重复触发 OnReward 也不会发两份。
    /// </summary>
    public sealed class PuzzleInventory : MonoBehaviour
    {
        readonly List<string> rewards = new List<string>();
        readonly List<ItemDocumentData> documents = new List<ItemDocumentData>();
        readonly List<string> clues = new List<string>();

        public event Action Changed;
        public event Action<string, ItemDocumentData> ItemAcquired;
        public IReadOnlyList<string> Rewards => rewards;
        public IReadOnlyList<ItemDocumentData> Documents => documents;
        public IReadOnlyList<string> Clues => clues;

        /// <summary>发放物品。已有同名物品时返回 false（不发第二份）。</summary>
        public bool Grant(string rewardId)
        {
            if (string.IsNullOrWhiteSpace(rewardId) || rewards.Contains(rewardId)) return false;
            rewards.Add(rewardId);
            Changed?.Invoke();
            ItemAcquired?.Invoke(rewardId, null);
            return true;
        }

        public bool HasReward(string rewardId) => rewards.Contains(rewardId);

        public bool Record(ItemDocumentData document)
        {
            if (document == null || documents.Contains(document)) return false;
            documents.Add(document);
            Changed?.Invoke();
            ItemAcquired?.Invoke(null, document);
            return true;
        }

        public bool RememberClue(string clueId)
        {
            if (string.IsNullOrWhiteSpace(clueId) || clues.Contains(clueId)) return false;
            clues.Add(clueId);
            Changed?.Invoke();
            return true;
        }

        public bool HasClue(string clueId) => clues.Contains(clueId);

        public IReadOnlyList<ItemDocumentData> OfCategory(ItemCategory category)
        {
            var list = new List<ItemDocumentData>();
            foreach (var document in documents)
                if (document != null && document.Category == category) list.Add(document);
            return list;
        }

        public void Clear()
        {
            rewards.Clear();
            documents.Clear();
            clues.Clear();
            Changed?.Invoke();
        }

        public string[] Export() => rewards.ToArray();
        public string[] ExportClues() => clues.ToArray();

        /// <summary>已读资料的稳定 ID，供存档按 ID 恢复（不序列化 ScriptableObject 引用）。</summary>
        public string[] ExportDocuments()
        {
            var ids = new List<string>(documents.Count);
            foreach (var document in documents)
                if (document != null && !string.IsNullOrEmpty(document.Id)) ids.Add(document.Id);
            return ids.ToArray();
        }

        public void Import(IEnumerable<string> savedRewards, IEnumerable<string> savedClues)
        {
            rewards.Clear();
            clues.Clear();
            if (savedRewards != null) foreach (var id in savedRewards) if (!string.IsNullOrWhiteSpace(id)) rewards.Add(id);
            if (savedClues != null) foreach (var id in savedClues) if (!string.IsNullOrWhiteSpace(id)) clues.Add(id);
            Changed?.Invoke();
        }

        /// <summary>按稳定 ID 恢复已读资料；找不到资产的 ID 跳过（内容被移走时不崩）。</summary>
        public void ImportDocuments(IEnumerable<string> savedDocumentIds, IEnumerable<ItemDocumentData> catalog)
        {
            documents.Clear();
            if (savedDocumentIds == null) return;
            var byId = new Dictionary<string, ItemDocumentData>();
            if (catalog != null)
                foreach (var document in catalog)
                    if (document != null && !string.IsNullOrEmpty(document.Id)) byId[document.Id] = document;
            foreach (var id in savedDocumentIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (byId.TryGetValue(id, out var document) && !documents.Contains(document)) documents.Add(document);
            }
            Changed?.Invoke();
        }
    }
}
