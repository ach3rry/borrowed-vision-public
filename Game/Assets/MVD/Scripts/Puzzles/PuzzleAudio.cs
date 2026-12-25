using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 谜题的临时反馈音。正式音效由 #16/#86 的 foley 接管：AudioClip 字段非空时优先用它们，
    /// 为空时退化成这一次程序合成的短音，保证试玩有可听反馈、也不把占位音频写进仓库。
    /// </summary>
    public static class PuzzleAudio
    {
        static AudioClip click, thud, reject, chime;

        public static AudioClip Click => click ? click : (click = Tone("PuzzleClick", .05f, 1450f, .12f, 42f, .35f));
        public static AudioClip Thud => thud ? thud : (thud = Tone("PuzzleThud", .16f, 150f, .30f, 16f, .55f));
        public static AudioClip Reject => reject ? reject : (reject = Tone("PuzzleReject", .18f, 96f, .22f, 13f, .45f));
        public static AudioClip Chime => chime ? chime : (chime = Tone("PuzzleChime", .55f, 660f, .02f, 3.4f, .40f));

        public static void Play(AudioSource source, AudioClip clip, float volume)
        {
            if (source == null) return;
            if (clip != null)
            {
                source.PlayOneShot(clip, volume);
                return;
            }
            if (!source.isPlaying) source.PlayOneShot(Click, volume * .7f);
        }

        /// <summary>衰减正弦 + 一点噪声。只用来做机械咔哒/落块的占位反馈，不是成品音色。</summary>
        static AudioClip Tone(string name, float seconds, float frequency, float noise, float decay, float gain)
        {
            const int rate = 44100;
            int samples = Mathf.Max(16, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            uint seed = (uint)(name.Length * 2654435761u + samples);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                seed = seed * 1664525u + 1013904223u;
                float hiss = ((seed >> 8) / 16777216f - .5f) * noise;
                float body = Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-decay * t);
                data[i] = (body + hiss) * gain;
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
