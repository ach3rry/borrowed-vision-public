using System.Collections;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>干雨圈运行时接线：RainyWeather 的雨粒子在运行时 Start 里才创建，
    /// 编辑期静态接线抓不到。本组件轮询等粒子出现后配置触发器（inside=Kill）——
    /// 雨到半空消失，环脚下有一圈「干的雨」。挂在带 SphereCollider 的 DryRainVolume 上。</summary>
    public sealed class DryRainZone : MonoBehaviour
    {
        private IEnumerator Start()
        {
            var col = GetComponent<Collider>();
            // 最多等 5 秒（RainyWeather.Start 一帧内创建粒子系统）
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                int wired = 0;
                foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                {
                    if (!ps.name.Contains("Rain")) continue;
                    var trig = ps.trigger;
                    trig.enabled = true;
                    trig.SetCollider(0, col);
                    trig.inside = ParticleSystemOverlapAction.Kill;
                    wired++;
                }
                if (wired > 0) yield break; // 接上就退（重进场景由重建流程负责）
            }
            Debug.LogWarning("[DryRainZone] 5 秒内没等到雨粒子——干雨圈未接线（雨系统没跑？）");
        }
    }
}
