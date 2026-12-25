using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>#78 要求的六类随身资料。</summary>
    public enum ItemCategory { Bible, PhoneBook, Diary, Newspaper, Toolbox, Key, Other }

    /// <summary>
    /// 一件可阅读/可检视的道具（圣经、电话簿、日记、报纸、工具箱、钥匙）。
    /// 内容是数据，不写在场景里：换文案、加页、挂线索 ID 都不碰 prefab。
    /// 原文未定的段落一律标「待策划确认」，不编造成定稿。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Item Document", fileName = "ItemDocument")]
    public sealed class ItemDocumentData : ScriptableObject
    {
        [Tooltip("稳定 ItemId，如 doc.diary / doc.newspaper")]
        public string Id = "doc.untitled";
        public string Title = "未命名";
        public string Source = "";
        public string Place = "";
        public ItemCategory Category = ItemCategory.Other;
        [Tooltip("准星提示")]
        public string Label = "查看";
        [Tooltip("每一页一段。可以只有一页。")]
        [TextArea] public string[] Pages = Array.Empty<string>();
        [Tooltip("可选：与 Pages 逐页对应的插图（日记里的盒样图等）。留空的页只有文字。")]
        public Sprite[] PageImages = Array.Empty<Sprite>();
        [Tooltip("读到这件东西时记下的线索 ID（#71 的事件条件用）")]
        public string[] RevealClueIds = Array.Empty<string>();
        [Tooltip("按页登记的线索：下标对齐 Pages，该页首次展示才记。填进这里的线索不要再放 RevealClueIds。多条用逗号分隔（BV-M03：知识随页揭示）。")]
        public string[] PageClueIds = Array.Empty<string>();
        [Tooltip("可选：检视时拿在手里的 3D 模型。留空则只有文字页。")]
        public GameObject InspectionModel;

        /// <summary>第 index 页登记的线索 ID（PageClueIds 逗号分隔展开）；越界/未填返回空。</summary>
        public string[] CluesAt(int index)
        {
            if (PageClueIds == null || index < 0 || index >= PageClueIds.Length || string.IsNullOrWhiteSpace(PageClueIds[index]))
                return Array.Empty<string>();
            return PageClueIds[index].Split(',', StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>是否登记为按页揭示的线索（这些不再随首次翻开全量发放）。</summary>
        public bool ClaimsPageClue(string clueId)
        {
            if (PageClueIds == null || string.IsNullOrWhiteSpace(clueId)) return false;
            for (int i = 0; i < Pages.Length; i++)
                foreach (var clue in CluesAt(i))
                    if (clue.Trim() == clueId) return true;
            return false;
        }

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id)) { error = "缺 ItemId。"; return false; }
            if (Pages == null || Pages.Length == 0) { error = "至少要有 1 页内容。"; return false; }
            for (int i = 0; i < Pages.Length; i++)
                if (string.IsNullOrEmpty(Pages[i])) { error = $"第 {i + 1} 页是空的。"; return false; }
            error = "";
            return true;
        }
    }

    public static class ItemCategoryNames
    {
        public static readonly ItemCategory[] All =
        {
            ItemCategory.Bible, ItemCategory.PhoneBook, ItemCategory.Diary,
            ItemCategory.Newspaper, ItemCategory.Toolbox, ItemCategory.Key,
        };

        public static string Of(ItemCategory category) => category switch
        {
            ItemCategory.Bible => "圣经",
            ItemCategory.PhoneBook => "电话簿",
            ItemCategory.Diary => "日记",
            ItemCategory.Newspaper => "报纸",
            ItemCategory.Toolbox => "工具箱",
            ItemCategory.Key => "钥匙",
            _ => "其他",
        };
    }
}
