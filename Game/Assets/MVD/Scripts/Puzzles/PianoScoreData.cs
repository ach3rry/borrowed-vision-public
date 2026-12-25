using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>一个音符事件。时间以「拍」为单位（四分音符 = 1 拍），与歌曲速度解耦。</summary>
    [Serializable]
    public struct PianoScoreNote
    {
        public int Midi;
        public float Beat;
        public float Beats;
        public int Velocity;
        [Tooltip("0 = 右手/主声部，1 = 左手/低音声部")]
        public int Voice;
    }

    /// <summary>
    /// 《沉没的教堂》的曲谱数据（#27 的「低音目标事件」部分）。
    ///
    /// 只提供数据与校验，不碰 #26/#85 的琴与挑战逻辑：那边的 PianoBassChallenge 负责演奏与判定，
    /// 这里按 Voice 导出目标事件（时间/音高/时长/力度），由装配层交给它。
    ///
    /// 版权：德彪西 1918 年去世，作品本身已进入公有领域；本文件里的音符是自制打谱数据，
    /// 不使用任何现成录音或商业乐谱。正式采用前仍要按 #27 核对来源并在台账登记。
    /// </summary>
    [CreateAssetMenu(menuName = "Group 9/Puzzles/Piano Score", fileName = "PianoScore")]
    public sealed class PianoScoreData : ScriptableObject
    {
        public string Title = "沉没的教堂（低音补奏片段）";
        public string Composer = "Claude Debussy";
        [Tooltip("这份谱的来源与校订状态。未校订时明确写出来，不要当成定稿。")]
        public string Edition = "自制打谱 · 试作，待按合法乐谱校订";
        public string License = "原作已进入公有领域；本数据为自制，不含任何录音";
        [Tooltip("每分钟四分音符数")]
        public int Tempo = 52;
        public int BeatsPerBar = 6;
        public PianoScoreNote[] Notes = Array.Empty<PianoScoreNote>();

        public PianoScoreNote[] Voice(int voice)
        {
            var list = new List<PianoScoreNote>();
            if (Notes != null)
                foreach (var note in Notes)
                    if (note.Voice == voice) list.Add(note);
            return list.ToArray();
        }

        /// <summary>低音目标事件：交给 #26 的补奏挑战用。</summary>
        public PianoScoreNote[] BassTargets() => Voice(1);

        public float DurationBeats
        {
            get
            {
                float end = 0f;
                if (Notes != null)
                    foreach (var note in Notes) end = Mathf.Max(end, note.Beat + note.Beats);
                return end;
            }
        }

        public bool Validate(out string error)
        {
            if (Tempo <= 0) { error = "速度必须为正。"; return false; }
            if (BeatsPerBar <= 0) { error = "每小节拍数必须为正。"; return false; }
            if (Notes == null || Notes.Length == 0) { error = "没有任何音符。"; return false; }
            float previous = -1f;
            foreach (var note in Notes)
            {
                if (note.Midi < 21 || note.Midi > 108) { error = $"音高 {note.Midi} 超出 88 键范围。"; return false; }
                if (note.Beat < 0f) { error = "音符时间是负数。"; return false; }
                if (note.Beats <= 0f) { error = "音符时长为 0。"; return false; }
                if (note.Velocity < 1 || note.Velocity > 127) { error = $"力度 {note.Velocity} 越界。"; return false; }
                if (note.Voice != 0 && note.Voice != 1) { error = $"声部 {note.Voice} 未定义。"; return false; }
                if (note.Beat < previous) { error = "音符没有按时间排序。"; return false; }
                previous = note.Beat;
            }
            // 同一时刻同一音高在同一只手重复按下，多半是手误。
            for (int i = 0; i < Notes.Length; i++)
            for (int j = i + 1; j < Notes.Length; j++)
            {
                if (Notes[j].Beat > Notes[i].Beat + .0001f) break;
                if (Notes[i].Voice == Notes[j].Voice && Notes[i].Midi == Notes[j].Midi)
                {
                    error = $"第 {i} 与第 {j} 个音符重复。";
                    return false;
                }
            }
            error = "";
            return true;
        }

        /// <summary>
        /// 从可评审的纯文本打谱导入：每行 `拍,音高,时值,力度,声部`，# 开头是注释。
        /// 纯文本随仓库走，方便对谱和校订；生成的 .asset 由烘焙脚本产出。
        /// </summary>
        public static PianoScoreData Parse(string text)
        {
            var score = CreateInstance<PianoScoreData>();
            var notes = new List<PianoScoreNote>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//")) continue;
                if (line.StartsWith("@"))
                {
                    int equals = line.IndexOf('=');
                    if (equals <= 1) continue;
                    var key = line.Substring(1, equals - 1).Trim();
                    var value = line.Substring(equals + 1).Trim();
                    if (key == "tempo" && int.TryParse(value, out int tempo)) score.Tempo = tempo;
                    else if (key == "beatsPerBar" && int.TryParse(value, out int bar)) score.BeatsPerBar = bar;
                    else if (key == "title") score.Title = value;
                    else if (key == "edition") score.Edition = value;
                    continue;
                }
                var parts = line.Split(',');
                if (parts.Length < 5) throw new FormatException("音符行需要 5 列：" + line);
                notes.Add(new PianoScoreNote
                {
                    Beat = float.Parse(parts[0], CultureInfo.InvariantCulture),
                    Midi = int.Parse(parts[1], CultureInfo.InvariantCulture),
                    Beats = float.Parse(parts[2], CultureInfo.InvariantCulture),
                    Velocity = int.Parse(parts[3], CultureInfo.InvariantCulture),
                    Voice = int.Parse(parts[4], CultureInfo.InvariantCulture),
                });
            }
            notes.Sort((a, b) => a.Beat.CompareTo(b.Beat));
            score.Notes = notes.ToArray();
            return score;
        }
    }
}
