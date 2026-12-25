using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 一个跟着时期开关的声源（工厂轰鸣、街道底噪、八点的钟）。挂了它的声源由 <see cref="AlphaWorldMood"/> 统一开关，
    /// 不自己 Play，免得两处各开各的。
    /// </summary>
    public sealed class AlphaPeriodSound : MonoBehaviour
    {
        public AudioSource Source;
        [Tooltip("巨钟正常走时的时候响。")]
        public bool InNormal = true;
        [Tooltip("停摆的时候还响。默认不响：机器停了，人也在睡。")]
        public bool InStalled;
        [Tooltip("修好之后响。")]
        public bool InRestored = true;

        public bool AudibleIn(AlphaWorldPeriod period)
        {
            switch (period)
            {
                case AlphaWorldPeriod.Normal: return InNormal;
                case AlphaWorldPeriod.Stalled: return InStalled;
                default: return InRestored;
            }
        }
    }
}
