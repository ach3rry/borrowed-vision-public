using System;
using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 一行台词的呈现方式。旁白是黑底居中的卡；说话与独白走底部对话框；
    /// 电话在名字后面标出来；神明揭示真相时加黑边与冷色罩，和普通对话分开。
    /// </summary>
    public enum AlphaLineStyle { Narration, Speech, Monologue, Phone, Revelation }

    [Serializable]
    public enum AlphaDialogueChoiceKind { Decision, RepeatableQuestion, AnswerAttempt, Continue }

    [Serializable]
    public sealed class AlphaDialogueChoice
    {
        public string Text = "";
        [Tooltip("跳到的那一行的 Label；留空则接下一行。")]
        public string Goto = "";
        [Tooltip("跨对话、存读档稳定的选项 ID；不是显示文字，不按文案/下标生成。")]
        public string ChoiceId = "";
        [Tooltip("选项语义：决定、可重复问答、作答尝试、继续/离开。仅影响表现与完成记录。")]
        public AlphaDialogueChoiceKind Kind = AlphaDialogueChoiceKind.Decision;
    }

    [Serializable]
    public sealed class AlphaDialogueLine
    {
        [Tooltip("供选项跳转的标签。")]
        public string Label = "";
        [Tooltip("说话人的名字。旁白与独白不显示。")]
        public string Speaker = "";
        [TextArea(2, 8)] public string Text = "";
        public AlphaLineStyle Style = AlphaLineStyle.Speech;
        [Tooltip("这一行显示完后跳到的 Label；留空接下一行。分支的答话靠它跳到汇合处。")]
        public string Goto = "";
        [Tooltip("有选项时，正文显示完后列出它们；玩家选了才往下走。")]
        public AlphaDialogueChoice[] Choices;
        [Tooltip("显示这一行时放进背包的资料 ID（如 doc.bible）。")]
        public string GrantDocument = "";
        [Tooltip("显示这一行时记下的事件旗标。")]
        public string SetEvent = "";
[Tooltip("显示这一行时登记为已解的谜题 ID（如主教对话框里答对的 lock.job）。只有玩家真看到这一行才算：跳过对话时路过它不算解开。")]
        public string SolvePuzzle = "";
        [Tooltip("选项画面里独立的「继续」控件跳到的 Label。空 = 这个剧情节点不允许退出（不能跳过的必要问答/线索不显示它）。")]
        public string ContinueGoto = "";
        [Tooltip("独立「继续」控件的稳定 ChoiceId；只记历史，不占剧情选项。")]
        public string ContinueChoiceId = "";
        [Tooltip("这一句正常播完就整段结束。用于答对后的收尾：分支数据是线性的，不标就会跌进下一个未听的分支。")]
        public bool EndAfterLine;
    }

    /// <summary>
    /// 一段对话或旁白（#71）。内容是数据，表现归 <see cref="AlphaDialogueRunner"/>：
    /// 普通对话、主角独白、旁白、选项、道具赠予与事件旗标都在这里配。
    /// 对白按策划的《目之所及》主线剧情录入；来源不在主线剧情里的在 Note 里标明。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Alpha/Dialogue", fileName = "Dialogue")]
    public sealed class AlphaDialogueScript : ScriptableObject
    {
        public string Id = "";
        [TextArea] public string Note = "";
        [Tooltip("明确的完成 ID；旧档兼容用。生成时默认等于 Id。")]
        public string CompletionId = "";
        [Tooltip("仅用于旧档兼容的显式旧事件 ID，不代表新的完成判定。")]
        public string LegacyCompletionEvent = "";
        [Tooltip("为 true 时 LegacyCompletionEvent 是首次到达标记，不是整段完成标记（如主教首见）。")]
        public bool LegacyEventIsOpeningGate;
        public AlphaDialogueLine[] Lines = Array.Empty<AlphaDialogueLine>();

        /// <summary>没有新台词、只复用上一句对白和人物名来列选项的节点（不是旁白）。</summary>
        public bool IsChoicesOnly(AlphaDialogueLine line) => line != null && line.Choices != null && line.Choices.Length > 0 && string.IsNullOrWhiteSpace(line.Text);

        public const int Finished = -1;
        public const int AwaitingChoice = -2;
        public string EffectiveCompletionId => string.IsNullOrEmpty(CompletionId) ? Id : CompletionId;

        public int IndexOfLabel(string label)
        {
            if (string.IsNullOrEmpty(label) || Lines == null) return -1;
            for (int i = 0; i < Lines.Length; i++)
                if (Lines[i] != null && Lines[i].Label == label) return i;
            return -1;
        }

        /// <summary>
        /// 统一推进解析（REV-01）：给当前行下标与（选项行的）所选选项，返回下一行下标。
        /// -1 = 整段到此结束（EndAfterLine 优先于 Goto、或顺延出末尾）；-2 = 选项行等待玩家选择，禁止隐式顺延落分支。
        /// 运行器、跳过补发与测试共用这一个函数，不另写遍历。
        /// </summary>
        public int ResolveNext(int index, int choice = -1)
        {
            if (Lines == null || index < 0 || index >= Lines.Length) return -1;
            var line = Lines[index];
            if (line == null) return index + 1 < Lines.Length ? index + 1 : -1;
            if (line.Choices != null && line.Choices.Length > 0)
            {
                if (choice < 0 || choice >= line.Choices.Length) return -2;
                int target = IndexOfLabel(line.Choices[choice].Goto);
                if (target >= 0) return target;
                return index + 1 < Lines.Length ? index + 1 : -1;
            }
            if (line.EndAfterLine) return -1;
            int jump = IndexOfLabel(line.Goto);
            if (jump >= 0) return jump;
            return index + 1 < Lines.Length ? index + 1 : -1;
        }

        /// <summary>独立「继续」控件：只有本节点明写了 ContinueGoto 才能离开；-1 表示本节点不允许继续。</summary>
        public int ResolveContinue(int index)
        {
            if (Lines == null || index < 0 || index >= Lines.Length) return -1;
            var line = Lines[index];
            if (line == null || string.IsNullOrEmpty(line.ContinueGoto)) return -1;
            int target = IndexOfLabel(line.ContinueGoto);
            if (target >= 0) return target;
            return index + 1 < Lines.Length ? index + 1 : -1;
        }

        public bool Validate(out string error)
        {
            if (string.IsNullOrWhiteSpace(Id)) { error = "对话缺 Id。"; return false; }
            if (Lines == null || Lines.Length == 0) { error = Id + "：没有台词。"; return false; }
            var labels = new HashSet<string>();
            var choiceIds = new HashSet<string>();
            for (int i = 0; i < Lines.Length; i++)
            {
                var line = Lines[i];
                bool choicesOnly = IsChoicesOnly(line);
                if (line == null || (string.IsNullOrWhiteSpace(line.Text) && !choicesOnly)) { error = Id + "：第 " + (i + 1) + " 行是空的。"; return false; }
                if (!string.IsNullOrEmpty(line.Label) && !labels.Add(line.Label)) { error = Id + "：Label 重复：" + line.Label; return false; }
                if (!string.IsNullOrEmpty(line.ContinueGoto) && IndexOfLabel(line.ContinueGoto) < 0)
                { error = Id + "：第 " + (i + 1) + " 行 ContinueGoto 指向不存在的 Label " + line.ContinueGoto; return false; }
                if (!string.IsNullOrEmpty(line.ContinueGoto) && (line.Choices == null || line.Choices.Length == 0))
                { error = Id + "：第 " + (i + 1) + " 行 ContinueGoto 只能放在有选项的行。"; return false; }
                if (!string.IsNullOrWhiteSpace(line.ContinueChoiceId) && string.IsNullOrEmpty(line.ContinueGoto))
                { error = Id + "：第 " + (i + 1) + " 行有 ContinueChoiceId 却没有 ContinueGoto。"; return false; }
                if (!string.IsNullOrWhiteSpace(line.ContinueChoiceId) && !choiceIds.Add(line.ContinueChoiceId))
                { error = Id + "：选项 ID 重复：" + line.ContinueChoiceId; return false; }
                if (line.EndAfterLine && line.Choices != null && line.Choices.Length > 0)
                { error = Id + "：第 " + (i + 1) + " 行同时有选项和 EndAfterLine，出口含义冲突。"; return false; }
                if (!string.IsNullOrEmpty(line.Goto) && IndexOfLabel(line.Goto) < 0)
                { error = Id + "：第 " + (i + 1) + " 行 Goto 指向不存在的 Label " + line.Goto; return false; }
                if (line.Choices == null || line.Choices.Length == 0) continue;
                if (line.Choices.Length > 9) { error = Id + "：第 " + (i + 1) + " 行选项超过 9 个，数字键选不过来。"; return false; }
                for (int c = 0; c < line.Choices.Length; c++)
                {
                    var choice = line.Choices[c];
                    if (choice == null || string.IsNullOrWhiteSpace(choice.Text)) { error = Id + "：第 " + (i + 1) + " 行有空选项。"; return false; }
                    if (string.IsNullOrWhiteSpace(choice.ChoiceId))
                    { error = Id + "：第 " + (i + 1) + " 行第 " + (c + 1) + " 个选项缺稳定 ChoiceId。"; return false; }
                    if (!choiceIds.Add(choice.ChoiceId))
                    { error = Id + "：选项 ID 重复：" + choice.ChoiceId; return false; }
                    if (!string.IsNullOrEmpty(choice.Goto) && IndexOfLabel(choice.Goto) < 0)
                    { error = Id + "：选项指向不存在的 Label " + choice.Goto; return false; }
                }
            }
            // 从第 0 行出发检查可达性：正式剧情若有断线，不允许生成。
            var reach = new bool[Lines.Length];
            var pending = new Stack<int>();
            reach[0] = true; pending.Push(0);
            while (pending.Count > 0)
            {
                int i = pending.Pop();
                var line = Lines[i];
                if (line.Choices != null && line.Choices.Length > 0)
                {
                    for (int c = 0; c < line.Choices.Length; c++)
                    {
                        int next = ChoiceTarget(i, c);
                        if (next >= 0 && next < Lines.Length && !reach[next]) { reach[next] = true; pending.Push(next); }
                    }
                    if (!string.IsNullOrEmpty(line.ContinueGoto))
                    {
                        int next = IndexOfLabel(line.ContinueGoto);
                        if (next >= 0 && next < Lines.Length && !reach[next]) { reach[next] = true; pending.Push(next); }
                    }
                }
                else if (!line.EndAfterLine)
                {
                    int next = string.IsNullOrEmpty(line.Goto) ? i + 1 : IndexOfLabel(line.Goto);
                    if (next < 0 || next >= Lines.Length) next = i + 1;
                    if (next >= 0 && next < Lines.Length && !reach[next]) { reach[next] = true; pending.Push(next); }
                }
            }
            for (int i = 0; i < Lines.Length; i++)
                if (!reach[i] && !string.IsNullOrEmpty(Lines[i].Label))
                { error = Id + "：Label 不可达：" + Lines[i].Label; return false; }
            // 每个可达节点都必须存在合法出口，正常循环（带继续项）会自动通过。
            var canEnd = new bool[Lines.Length];
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < Lines.Length; i++)
                {
                    if (canEnd[i] || !reach[i]) continue;
                    var line = Lines[i];
                    bool good = false;
                    if (line.Choices != null && line.Choices.Length > 0)
                    {
                        for (int c = 0; c < line.Choices.Length; c++)
                        {
                            int next = ChoiceTarget(i, c);
                            if (next < 0 || next >= Lines.Length) good = true;
                            else if (canEnd[next]) good = true;
                            if (good) break;
                        }
                        if (!good && !string.IsNullOrEmpty(line.ContinueGoto))
                        {
                            int next = IndexOfLabel(line.ContinueGoto);
                            if (next < 0 || next >= Lines.Length || canEnd[next]) good = true;
                        }
                    }
                    else if (line.EndAfterLine) good = true;
                    else
                    {
                        int next = string.IsNullOrEmpty(line.Goto) ? i + 1 : IndexOfLabel(line.Goto);
                        if (next < 0 || next >= Lines.Length || canEnd[next]) good = true;
                    }
                    if (good) { canEnd[i] = true; changed = true; }
                }
            }
            for (int i = 0; i < Lines.Length; i++)
                if (reach[i] && !canEnd[i]) { error = Id + "：存在没有合法出口的循环（段 " + (Lines[i].Label ?? ("#" + i)) + "）。"; return false; }
            error = "";
            return true;
        }

        /// <summary>选项落点：空 Goto 接下一行；用于校验与完成可达性，不引入运行时分支语义。</summary>
        int ChoiceTarget(int lineIndex, int choiceIndex)
        {
            var choice = Lines[lineIndex].Choices[choiceIndex];
            int next = string.IsNullOrEmpty(choice.Goto) ? -1 : IndexOfLabel(choice.Goto);
            return next >= 0 ? next : lineIndex + 1 < Lines.Length ? lineIndex + 1 : -1;
        }

    }
}
