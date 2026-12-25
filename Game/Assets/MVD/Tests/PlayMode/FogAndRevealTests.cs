using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#23 借眼显现与分区雾的定向回归：视角基准经 SetBase 流入唯一写手、每真实帧至多写一次
    /// （TickCalls 增量=帧数，不靠手动 Tick 冒充）、真实场景加载后注册存活（sceneLoaded 时序缺陷回归）、
    /// 写手销毁后移交、场景卸载静态复位、借眼显隐不误开启原本禁用的碰撞且正常碰撞显→隐→恢复。</summary>
    public sealed class FogAndRevealTests
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
        const float TargetHi = .08f, Gate = .06f;

        static IEnumerator YieldFrames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        static object Static(string name) => typeof(ZoneFog).GetField(name, Hidden)?.GetValue(null);

        [UnityTest, Timeout(240000)]
        public IEnumerator A_ZoneFog_SingleWriter_Lifecycle_And_Handover()
        {
            var scene = SceneManager.CreateScene("FogTest");
            SceneManager.SetActiveScene(scene);
            RenderSettings.fogDensity = .01f;   // 场景基线（首个 ZoneFog.Awake 锁定它）
            RenderSettings.fogColor = new Color(.4f, .5f, .5f);

            var zoneA = new GameObject("ZoneA", typeof(BoxCollider), typeof(ZoneFog));
            var zoneB = new GameObject("ZoneB", typeof(BoxCollider), typeof(ZoneFog));
            // UnityTest 帧推进的 deltaTime≈0.0001：过渡速率调大，真实帧收敛才在时限内可达。
            zoneA.GetComponent<ZoneFog>().lerp = 60f;
            zoneB.GetComponent<ZoneFog>().lerp = 60f;
            yield return YieldFrames(2);

            // ① 场景加载（sceneLoaded 已触发）后注册必须存活：正式场景时序缺陷的回归断言。
            Assert.IsNotNull(Static("driver") as ZoneFog, "sceneLoaded 回调触发后写手注册丢失");
            Assert.Greater(((List<ZoneFog>)Static("live")).Count, 0, "存活实例表为空");

            // ② SetBase 流入：一次手动 Tick 向基准移动（手动入口保持可用）。
            float probeBefore = RenderSettings.fogDensity;
            ZoneFog.SetBase(TargetHi, new Color(.1f, .1f, .1f));
            ZoneFog.Tick();
            Assert.Greater(RenderSettings.fogDensity, probeBefore,
                $"单次 Tick 未向基准移动（before={probeBefore:0.0000} after={RenderSettings.fogDensity:0.0000}）");

            // ③ 每真实帧至多一次写入：N=2 实例同帧 TickCalls 增量必须等于帧数（单写手证据）。
            int frames = 12, before = ZoneFog.TickCalls;
            yield return YieldFrames(frames);
            Assert.AreEqual(frames, ZoneFog.TickCalls - before,
                $"两实例同帧各自 Tick（增量 {ZoneFog.TickCalls - before} ≠ 帧数 {frames}）——单写手失效");

            // ④ 真实 Update 路径收敛到新基准（不靠手动 Tick 循环）。
            for (int i = 0; i < 500 && RenderSettings.fogDensity <= Gate; i++) yield return null;
            Assert.Greater(RenderSettings.fogDensity, Gate,
                $"Update 路径未收敛（密度 {RenderSettings.fogDensity:0.000}，TickCalls={ZoneFog.TickCalls}）");

            // ⑤ 写手销毁后移交存活实例：真实帧继续写并跟随新基准。
            Object.Destroy(zoneA);
            yield return YieldFrames(2);
            before = ZoneFog.TickCalls;
            yield return YieldFrames(8);
            Assert.Greater(ZoneFog.TickCalls - before, 0, "写手移交后写入中断");
            ZoneFog.SetBase(.01f, new Color(.4f, .5f, .5f));
            for (int i = 0; i < 500 && RenderSettings.fogDensity >= Gate; i++) yield return null;
            Assert.Less(RenderSettings.fogDensity, Gate,
                $"移交后未跟随新基准（密度 {RenderSettings.fogDensity:0.000}）");

            // ⑥ 场景卸载 = 最后一实例离场：静态残留全部复位。
            yield return SceneManager.UnloadSceneAsync(scene);
            Assert.IsNull(Static("driver"), "场景卸载后写手未复位");
            Assert.AreEqual(0, ((List<ZoneFog>)Static("live")).Count, "场景卸载后存活表未清");
            Assert.IsFalse((bool)Static("hasBase"), "场景卸载后基线锁未清");
            Assert.Less((float)Static("visionDensity"), 0f, "场景卸载后借眼基准未清");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator B_Reveal_NormalCollidersRestore_DisabledStayDisabled()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return null;
            // 正式场景加载路径（sceneLoaded 已触发）后注册必须存活：时序缺陷回归。
            Assert.IsNotNull(Static("driver") as ZoneFog, "正式场景加载后写手注册丢失（sceneLoaded 时序缺陷）");
            var vision = game.Perspectives.Immersion;
            Assert.IsNotNull(vision, "ImmersiveVision 未接线");
            var bridge = game.Perspectives.Bridge;
            Assert.IsNotNull(bridge);

            // Cache 在 Start 已按未动过碰撞的初始状态记录（colliderWas 无污染）。
            var type = typeof(ImmersiveVision);
            const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
            var colliders = (Dictionary<GameObject, Collider[]>)type.GetField("colliders", Inst).GetValue(vision);
            var colliderWas = (Dictionary<GameObject, bool[]>)type.GetField("colliderWas", Inst).GetValue(vision);
            var cols = colliders[bridge];
            var was = colliderWas[bridge];
            int normal = -1;
            for (int i = 0; i < cols.Length; i++)
                if (was[i] && cols[i] != null) { normal = i; break; }
            Assert.GreaterOrEqual(normal, 0, "Bridge 上没有原始启用的碰撞体可断言");
            var normalCol = cols[normal];

            // 显→隐→恢复：正常碰撞跟视角走（站长可见=开、现实=隐）。
            vision.ApplyPhysics(PerspectiveId.StationMaster);
            Assert.IsTrue(normalCol.enabled, "正常桥碰撞在可见视角未开启");
            vision.ApplyPhysics(PerspectiveId.Reality);
            Assert.IsFalse(normalCol.enabled, "正常桥碰撞在隐藏视角未关闭");
            vision.ApplyPhysics(PerspectiveId.StationMaster);
            Assert.IsTrue(normalCol.enabled, "正常桥碰撞回到可见视角未恢复");

            // 原本禁用的碰撞：以真实原态（false）追加进缓存，不得被显隐误开启。
            var probe = new GameObject("DisabledColliderProbe", typeof(BoxCollider));
            probe.transform.SetParent(bridge.transform, false);
            probe.GetComponent<BoxCollider>().enabled = false;
            var newCols = new Collider[cols.Length + 1];
            var newWas = new bool[cols.Length + 1];
            cols.CopyTo(newCols, 0); was.CopyTo(newWas, 0);
            newCols[cols.Length] = probe.GetComponent<BoxCollider>();
            newWas[cols.Length] = false;
            colliders[bridge] = newCols;
            colliderWas[bridge] = newWas;

            vision.ApplyPhysics(PerspectiveId.StationMaster);
            Assert.IsFalse(probe.GetComponent<BoxCollider>().enabled,
                "原本禁用的碰撞体被借眼显隐误开启（colliderWas 原态未生效）");
            Assert.IsTrue(normalCol.enabled, "追加探针破坏了正常碰撞的显隐");
            Object.Destroy(probe);
        }
    }
}
