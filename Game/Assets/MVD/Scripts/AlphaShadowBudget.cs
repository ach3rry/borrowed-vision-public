using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD
{
    /// <summary>
    /// 附加光实时阴影的运行时预算。URP 把所有点光/聚光的阴影塞进同一张图集（2048²），
    /// 超过就自动把分辨率往下砍并报 Error：「Reduced additional punctual light shadows resolution…」。
    /// 一盏点光是 6 张图（立方体六面），所以十几盏灯就能把图集顶爆；而 α 的小镇本来就在
    /// 街灯、窗灯、酒馆烛光上层层加灯，靠人工数灯不可持续。
    ///
    /// 生成器 <c>AlphaTownEdge.CapShadowMaps</c> 只在编辑期整理存进场景的那批灯；
    /// 这个组件补运行期：Awake/Start 各扫一次，把「室内优先、强度×范围次之」的额度算清，
    /// 保留的灯降到 256 档（图集正好 64 格），超出的关实时阴影。这样以后再加灯也不会重新溢出。
    /// </summary>
    [DefaultExecutionOrder(-480)]
    public sealed class AlphaShadowBudget : MonoBehaviour
    {
        /// <summary>2048² 图集在 256 档下可容 64 格，留 8 格余量给运行期新增灯。</summary>
        public const int MapBudget = 56;

        /// <summary>最近一次整理保留下来的灯数，供测试与巡检读取。</summary>
        public static int Kept { get; private set; }

        void Awake() => Apply();

        void Start() => Apply();

        /// <summary>返回本次保留下来的投阴影灯数。重复调用是幂等的。</summary>
        public static int Apply()
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            var shadowed = new List<Light>();
            foreach (var light in lights)
                if (light.type != LightType.Directional && light.shadows != LightShadows.None) shadowed.Add(light);

            shadowed.Sort((a, b) =>
            {
                bool indoorA = a.transform.position.y < .2f, indoorB = b.transform.position.y < .2f;
                if (indoorA != indoorB) return indoorA ? -1 : 1;
                return (b.intensity * b.range).CompareTo(a.intensity * a.range);
            });

            int used = 0, kept = 0, dropped = 0;
            foreach (var light in shadowed)
            {
                int cost = light.type == LightType.Point ? 6 : 1;
                var data = light.GetComponent<UniversalAdditionalLightData>();
                if (data != null && used + cost <= MapBudget)
                {
                    used += cost;
                    kept++;
                    data.additionalLightsShadowResolutionTier =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
                }
                else
                {
                    light.shadows = LightShadows.None;
                    dropped++;
                }
            }

            Kept = kept;
            if (dropped > 0 && Time.frameCount <= 2)
                Debug.Log($"[AlphaShadowBudget] 附加光 {shadowed.Count} 盏：保留 {kept} 盏占 {used}/{MapBudget} 张图（256 档），"
                    + $"关 {dropped} 盏实时阴影。");
            return kept;
        }
    }
}
