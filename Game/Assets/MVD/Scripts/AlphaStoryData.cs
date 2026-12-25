using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>小镇的三段时期：巨钟正常走时、停摆、修复之后。灯光、声音、窗光与居民都跟着它走。</summary>
    public enum AlphaWorldPeriod { Normal, Stalled, Restored }

    /// <summary>一个剧情阶段靠什么算完成。</summary>
    public enum AlphaStoryKind { Puzzle, Event, Read, Narrative }

    [Serializable]
    public sealed class AlphaStoryRequire
    {
        public AlphaStoryKind Kind = AlphaStoryKind.Puzzle;
        [Tooltip("稳定 ID：谜题 grid.day1 / phone.19810，事件 talk.ivan.1，资料 doc.diary")]
        public string Id = "";

        public bool Satisfied(AlphaPuzzleState state)
        {
            if (state == null || string.IsNullOrEmpty(Id)) return false;
            switch (Kind)
            {
                case AlphaStoryKind.Event: return state.HasEvent(Id);
                case AlphaStoryKind.Read: return state.HasRead(Id) && state.HasEvent("read.done." + Id);
                // 兼容已完成旧版检修面板的存档。
                case AlphaStoryKind.Narrative: return state.HasEvent(Id) || state.IsSolved(Id);
                default: return state.IsSolved(Id);
            }
        }
    }

    /// <summary>
    /// 剧情的一个阶段。表按顺序排，当前阶段是「第一个要求还没达成的」；
    /// 玩家提前解开后面的谜题也不会卡住，轮到那一段时直接跳过。
    /// </summary>
    [Serializable]
    public sealed class AlphaStoryStage
    {
        public string Id = "";
        [Tooltip("章节卡上的标题，如「第一天」「镇中心」。")]
        public string Title = "";
        [Tooltip("帮助面板里的目标名，如「巨钟的检修面板」。留空则沿用自由探索里原来的名字，再没有就用 Title。")]
        public string StepTitle = "";
        [TextArea(2, 5)]
        [Tooltip("当前目标。HUD 底部那一行与 H 帮助读的是同一句。")]
        public string Hint = "";
        [Tooltip("这一段的要求。谜题从它当要求的这一段起才开放。")]
        public AlphaStoryRequire Require = new AlphaStoryRequire();
        public AlphaWorldPeriod Period = AlphaWorldPeriod.Stalled;
        [Tooltip("进入这一段时角色在住所醒来（新的一天）。")]
        public bool StartAtHome;
        [Tooltip("第一次进入时播放。中途存档再读回来不重播。")]
        public AlphaDialogueScript Intro;
        [Tooltip("要求达成后播放一次。最后一段没有要求，它的 Outro 在进入时播。")]
        public AlphaDialogueScript Outro;
        [Tooltip("进入这一段后自动打开的谜题站（结局分镜）。留空不打开。")]
        public string OpenOnEnter = "";
        [Tooltip("进入这一段时把巨钟拨到这个钟点；-1 表示不动。")]
        public int ClockHour = -1;
        public int ClockMinute;
        [Tooltip("要求达成时巨钟敲八点的三响（每天修好之后）。停摆那天不勾：接通了也不响。")]
        public bool ChimeOnComplete;
        [Tooltip("要求还没轮到时，玩家去碰相关机关看到的一句话。留空用通用说法。")]
        [TextArea]
        public string LockedLine = "";
        [Tooltip("要求达成、收尾播完之后的全屏故事页，按顺序翻。留空不显示。")]
        public AlphaStoryPage[] Pages = Array.Empty<AlphaStoryPage>();
        [Tooltip("开场旁白不在这一段开始时播，等内室演出一开始再播（主教的祝愿）。")]
        public bool IntroAtTableau;
    }

    /// <summary>一页全屏故事页：深色纸面上的一段字，右下角翻页。位置是 1920×1080 画面里文字框的上沿和高度。</summary>
    [Serializable]
    public sealed class AlphaStoryPage
    {
        [TextArea(3, 10)] public string Text = "";
        public float Top = 157f;
        public float Height = 854f;
    }

    /// <summary>
    /// 《目之所及》的主线日程表（#71）。内容是数据：改顺序、改提示、换一段对话都只动这份资产，
    /// 不碰 AlphaMainlineFlow。对白按策划的《目之所及》主线剧情录入。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Alpha/Story", fileName = "AlphaStory")]
    public sealed class AlphaStoryData : ScriptableObject
    {
        [Tooltip("按发生顺序排列。最后一段不设要求，作为「通关后自由探索」。")]
        public AlphaStoryStage[] Stages = Array.Empty<AlphaStoryStage>();

        public int IndexOf(string stageId)
        {
            for (int i = 0; i < Stages.Length; i++)
                if (Stages[i] != null && Stages[i].Id == stageId) return i;
            return -1;
        }

        public bool Validate(out string error)
        {
            if (Stages == null || Stages.Length == 0) { error = "没有任何阶段。"; return false; }
            var ids = new HashSet<string>();
            var requirements = new HashSet<string>();
            for (int i = 0; i < Stages.Length; i++)
            {
                var stage = Stages[i];
                if (stage == null || string.IsNullOrWhiteSpace(stage.Id)) { error = $"第 {i + 1} 段缺 Id。"; return false; }
                if (!ids.Add(stage.Id)) { error = "阶段 Id 重复：" + stage.Id; return false; }
                if (string.IsNullOrWhiteSpace(stage.Hint)) { error = stage.Id + " 缺目标提示。"; return false; }
                if (i == Stages.Length - 1) break;   // 最后一段是终点，不设要求
                if (string.IsNullOrWhiteSpace(stage.Require.Id)) { error = stage.Id + " 缺完成条件。"; return false; }
                stage.Require.Id = AlphaPuzzleState.CanonicalPuzzleId(stage.Require.Id);
                if (!requirements.Add(stage.Require.Id)) { error = "同一个 ID 被两段当成要求：" + stage.Require.Id; return false; }
            }
            error = "";
            return true;
        }
    }

    /// <summary>日程表的纯逻辑：当前阶段、机关开放与否、帮助步骤。不引用场景，EditMode 可直接验。</summary>
    public static class AlphaStoryRules
    {
        public static AlphaPuzzleState State => AlphaPuzzleRuntime.Current;

        /// <summary>第一个要求还没达成的阶段下标；全部达成返回阶段总数。</summary>
        public static int Current(AlphaStoryData story, AlphaPuzzleState state)
        {
            if (story == null || story.Stages == null) return 0;
            for (int i = 0; i < story.Stages.Length; i++)
            {
                var stage = story.Stages[i];
                if (stage == null || stage.Require == null || !stage.Require.Satisfied(state)) return i;
            }
            return story.Stages.Length;
        }

        /// <summary>某个谜题/机关第一次被当成要求的阶段下标；不是主线里的东西返回 -1。</summary>
        public static int GateOf(AlphaStoryData story, string id)
        {
            if (story == null || story.Stages == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < story.Stages.Length - 1; i++)
            {
                var stage = story.Stages[i];
                if (stage != null && stage.Require != null && stage.Require.Kind == AlphaStoryKind.Puzzle &&
                    AlphaPuzzleState.CanonicalPuzzleId(stage.Require.Id) == AlphaPuzzleState.CanonicalPuzzleId(id)) return i;
            }
            return -1;
        }

        /// <summary>轮到它所在的阶段才开放；不是主线里的东西（阅读、坐下等）一律开放。</summary>
        public static bool StationOpen(AlphaStoryData story, int current, string id)
        {
            int gate = GateOf(story, id);
            return gate < 0 || current >= gate;
        }

        /// <summary>主线里排在 id 后面的谜题（用来决定哪些面板该收起来）。</summary>
        public static bool ComesAfter(AlphaStoryData story, string id, string other)
        {
            int a = GateOf(story, id), b = GateOf(story, other);
            return a >= 0 && b >= 0 && b > a;
        }
    }
}
