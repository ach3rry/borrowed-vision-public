using System.Collections.Generic;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>分区雾：玩家进入 Trigger 后把全局雾过渡到本区目标值，全部离开后回落基线。
    /// 全局雾的**唯一运行时写手**（#23）：借眼等外部系统经 <see cref="SetBase"/> 写视角基准，
    /// 不直接碰 RenderSettings；每真实帧最多写一次（<see cref="Time.frameCount"/> 门禁，N 个实例不叠加插值）。
    /// 优先序 = 区栈顶 &gt; 视角基准 &gt; 场景基线。基线 = 首个实例 Awake 时的 RenderSettings（由 P0Task9Linkage 写入）。
    /// 生命周期（#23 审查）：静态残留只在最后一个实例离场（场景卸载/重建）时复位——不能挂
    /// sceneLoaded（它在 Awake 之后触发，会把本场景刚注册的实例清掉）；实例禁用/销毁时写手移交，
    /// 借眼基准在无存活实例时只暂存，等下一个实例出现即生效（有借眼的场景须至少带一个 ZoneFog）。</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ZoneFog : MonoBehaviour
    {
        public float density = .02f;
        public Color color = new Color(.24f, .26f, .29f);
        [Range(.2f, 8f)] public float lerp = 1.5f; // 过渡速率（指数趋近）

        private static readonly List<ZoneFog> stack = new List<ZoneFog>();
        private static readonly List<ZoneFog> live = new List<ZoneFog>();   // 存活实例表：写手移交用（栈里只有玩家所在区）
        private static bool hasBase;
        private static float baseDensity = .008f;
        private static Color baseColor = new Color(.43f, .49f, .52f);
        private static ZoneFog driver;              // 唯一每帧写手；失能/销毁时移交
        private static float visionDensity = -1f;   // 视角基准（SetBase 写入）；&lt;0 = 未设定
        private static Color visionColor;
        private static int writtenFrame = -1;       // 每真实帧一次的门禁

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            if (!hasBase)
            {
                // 第一个实例锁定场景基线（镇子默认雾），离开所有区后回到这里
                baseDensity = RenderSettings.fogDensity;
                baseColor = RenderSettings.fogColor;
                hasBase = true;
            }
            RenderSettings.fog = true;                      // 模式只在Awake设一次（#23：不再每帧写）
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (!live.Contains(this)) live.Add(this);
            EnsureDriver();
        }

        private void OnEnable() => EnsureDriver();

        private void OnDisable()
        {
            if (driver == this)
            {
                driver = null;
                EnsureDriver();
            }
        }

        private void OnDestroy()
        {
            stack.Remove(this);
            bool wasDriver = driver == this;
            live.Remove(this);
            if (live.Count == 0)
            {
                ResetStatics();   // 最后一实例离场 = 场景卸载/重建：跨场景静态残留全部复位
            }
            else if (wasDriver)
            {
                driver = null;
                EnsureDriver();
            }
        }

        private static void ResetStatics()
        {
            stack.Clear();
            live.Clear();
            hasBase = false;
            driver = null;
            visionDensity = -1f;
            writtenFrame = -1;
        }

        private static void EnsureDriver()
        {
            if (driver != null && driver.isActiveAndEnabled) return;
            driver = live.Find(l => l != null && l.isActiveAndEnabled);
        }

        /// <summary>借眼等外部系统的视角基准入口：写这里，不直接写 RenderSettings（#23 雾单一写入者）。
        /// 当前无存活实例时只暂存，下一个实例 Awake 即接管（借眼场景须至少带一个 ZoneFog）。</summary>
        public static void SetBase(float density, Color color)
        {
            visionDensity = density;
            visionColor = color;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (!stack.Contains(this)) stack.Add(this);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            stack.Remove(this);
        }

        private void Update()
        {
            if (writtenFrame == Time.frameCount) return;   // N 个实例同帧只写一次
            writtenFrame = Time.frameCount;
            Tick();
        }

        /// <summary>Tick 执行计数（测试观测 Update 路径是否在跑）。</summary>
        public static int TickCalls;

        /// <summary>每帧写入逻辑（公开供测试；EditMode 也能驱动，不受帧门禁限制）。</summary>
        public static void Tick()
        {
            TickCalls++;
            if (driver == null) return;
            var targetDensity = stack.Count > 0 ? stack[stack.Count - 1].density
                : visionDensity >= 0f ? visionDensity : baseDensity;
            var targetColor = stack.Count > 0 ? stack[stack.Count - 1].color
                : visionDensity >= 0f ? visionColor : baseColor;
            float k = 1f - Mathf.Exp(-driver.lerp * Time.deltaTime);
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetDensity, k);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetColor, k);
        }
    }
}
