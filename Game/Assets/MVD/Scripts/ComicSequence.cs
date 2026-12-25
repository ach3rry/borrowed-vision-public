using System;

namespace Group9.MVD
{
    /// <summary>
    /// 结局漫画的分镜播放状态（#78）。纯 C#，只管「第几格、放完没有」，
    /// 不管图、字幕和动画——播放器与画稿替换互不影响。
    /// 画稿槽位未填时播放器显示占位块，不生成也不写死任何对白。
    /// </summary>
    public sealed class ComicSequence
    {
        public int Count { get; }
        public int Page { get; private set; } = -1;
        /// <summary>放完最后一格之后置位；跳过也算。</summary>
        public bool Finished { get; private set; }
        public bool Started => Page >= 0;
        public bool IsLast => Count > 0 && Page >= Count - 1;

        public ComicSequence(int pageCount)
        {
            if (pageCount <= 0) throw new ArgumentOutOfRangeException(nameof(pageCount), "分镜数量必须大于 0。");
            Count = pageCount;
        }

        /// <summary>从头开始。重复调用不改变进度。</summary>
        public bool Begin()
        {
            if (Started) return false;
            Page = 0;
            Finished = false;
            return true;
        }

        /// <summary>下一格。已在最后一格时标记放完并返回 false（页面不变）。</summary>
        public bool Advance()
        {
            if (!Started) return Begin();
            if (Finished) return false;
            if (Page >= Count - 1) { Finished = true; return false; }
            Page++;
            return true;
        }

        /// <summary>上一格。若已标记放完，退回上一格后清除放完标记。</summary>
        public bool Back()
        {
            if (!Started || Page <= 0) return false;
            if (Finished) Finished = false;
            Page--;
            return true;
        }

        /// <summary>跳过 = 直接标记放完，不逐格翻。已放完时返回 false，避免结束事件重复触发。</summary>
        public bool Skip()
        {
            if (Finished) return false;
            Finished = true;
            return true;
        }

        /// <summary>读档恢复。finished=true 时视为已经看过，打开也不再触发结束事件。</summary>
        public void Restore(bool finished, int page = -1)
        {
            Finished = finished;
            if (page >= 0 && page < Count) Page = page;
            else if (finished) Page = Count - 1;
        }
    }
}
