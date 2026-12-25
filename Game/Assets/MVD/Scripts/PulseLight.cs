using UnityEngine;

namespace Group9.MVD
{
    /// <summary>电弧青呼吸灯：60bpm ≈ 静息心率（巨构环 / 湿地倒影共用一个脉搏）。
    /// 挂在任何 Light 上即可；不配置颜色时保持光源原色，只做强度正弦摆动。</summary>
    public class PulseLight : MonoBehaviour
    {
        public float bpm = 60f;
        public float baseIntensity = 1.2f;
        public float swing = 0.6f;

        private Light l;

        private void Awake()
        {
            l = GetComponent<Light>();
        }

        private void Update()
        {
            if (!l) return;
            // 0.5+0.5*sin(...) 映射到 [0,1]，从最暗起搏，周期 = 60/bpm 秒
            l.intensity = baseIntensity + swing * (0.5f + 0.5f * Mathf.Sin(Time.time * bpm / 60f * 2f * Mathf.PI));
        }
    }
}
