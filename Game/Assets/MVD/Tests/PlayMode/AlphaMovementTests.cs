using System.Collections;
using System.Collections.Generic;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 第一人称手感与跳跃（#24）在正式图上的实测。全部走 MoveInput 这条玩家真实走路的路径：
    /// 不直接改 transform、不调用完成接口。数值断言给出区间而不是精确值——
    /// 帧时间在批处理里会有抖动，固定值断言会变成脆测试。
    /// </summary>
    public sealed class AlphaMovementTests
    {
        FirstPersonController player;
        PrototypeGameManager game;

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "正式图缺少 AlphaMainlineFlow");
            player = flow.Player;
            game = flow.Game;
            // 正式图现在从「第一天开场」起步：先让主线把开场旁白/黑场走完，
            // 否则 EnterStage 的回家转场会把刚摆好的测试位置挪走，并把模式压在 Inspect。
            yield return AlphaContentTests.FinishNarrative(flow);
            game.SetMode(GameplayMode.Explore);
            player.Place(StandAt(new Vector3(4f, 0f, -2.5f)), 0f);
            yield return null;
            // 落位后推进几帧：CharacterController.isGrounded 只在 Move 之后才为真，
            // 生成器把脚底放在地面上方 8 cm，要落这一小段。
            for (int i = 0; i < 12 && !player.IsGrounded; i++)
            {
                player.MoveInput(Vector2.zero, 1f / 60f);
                yield return null;
            }
        }

        [TearDown]
        public void StopObserver()
        {
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
        }

        [Test]
        public void WalkSpeed_IsInComfortRange()
        {
            Assert.That(player.Speed, Is.InRange(1.8f, 2.4f), "正常步速应在 1.8–2.4 m/s");
            Assert.That(player.SprintSpeed, Is.InRange(3.6f, 4.6f), "快走/跑应在 3.6–4.5 m/s");
            Assert.That(player.JumpHeight, Is.InRange(.35f, .52f), "短跳高度应在 .35–.5 m");
        }

        [UnityTest]
        public IEnumerator Walk_RampsUpThenStopsWithoutSliding()
        {
            var start = player.transform.position;
            float dt = 1f / 60f;
            for (int i = 0; i < 60; i++)
            {
                player.MoveInput(Vector2.up, dt);
                yield return null;
            }
            float distance = Vector3.Distance(start, player.transform.position);
            Assert.That(distance, Is.InRange(1.6f, 2.4f), $"一秒走出的距离应接近步速，实测 {distance:F2} m");

            var stopAt = player.transform.position;
            for (int i = 0; i < 15; i++)   // 0.25 s 不给输入
            {
                player.MoveInput(Vector2.zero, dt);
                yield return null;
            }
            float slide = Vector3.Distance(stopAt, player.transform.position);
            Debug.Log($"[Move] 一秒行走 {distance:F2} m（步速 {player.Speed:F2} m/s）；松键后滑行 {slide:F3} m");
            Assert.That(slide, Is.LessThan(.12f), $"松键后不该继续滑，实测滑行 {slide:F3} m");
        }

        [UnityTest]
        public IEnumerator Jump_ReachesExpectedHeightAndLandsOnce()
        {
            int landings = 0;
            float impact = 0f;
            void OnLanded(float value) { landings++; impact = value; }
            player.Landed += OnLanded;
            try
            {
                yield return null;
                float startY = player.transform.position.y;
                float apex = startY;
                Assert.IsTrue(player.IsGrounded, "起跳前应站在地面上");
                player.QueueJump();
                player.MoveInput(Vector2.zero, 1f / 60f);
                for (int i = 0; i < 120; i++)
                {
                    player.MoveInput(Vector2.zero, 1f / 60f);
                    apex = Mathf.Max(apex, player.transform.position.y);
                    yield return null;
                    if (i > 10 && player.IsGrounded) break;
                }
                float height = apex - startY;
                Debug.Log($"[Move] 跳高 {height:F2} m（设定 {player.JumpHeight:F2}）；落地冲击 {impact:F1} m/s；落地次数 {landings}");
                Assert.That(height, Is.InRange(.33f, .62f), $"跳高应接近设定值，实测 {height:F2} m");
                Assert.AreEqual(1, landings, "一次跳跃只应产生一次落地反馈");
                Assert.Greater(impact, 2f, "落地冲击应大于轻微贴地，用于分级反馈");
                Assert.IsTrue(player.IsGrounded, "落地后应重新接地");
            }
            finally { player.Landed -= OnLanded; }
        }

        [UnityTest]
        public IEnumerator Jump_UnderLowCeiling_IsRefused()
        {
            yield return null;
            var ceiling = new GameObject("TestLowCeiling");
            var box = ceiling.AddComponent<BoxCollider>();
            box.size = new Vector3(3f, .2f, 3f);
            ceiling.transform.position = player.transform.position + Vector3.up * 2.0f;
            Physics.SyncTransforms();
            try
            {
                float startY = player.transform.position.y;
                float apex = startY;
                player.QueueJump();
                for (int i = 0; i < 40; i++)
                {
                    player.MoveInput(Vector2.zero, 1f / 60f);
                    apex = Mathf.Max(apex, player.transform.position.y);
                    yield return null;
                }
                Assert.That(apex - startY, Is.LessThan(.08f), "头顶没有空间时不应起跳");
            }
            finally { Object.Destroy(ceiling); }
        }

        [UnityTest]
        public IEnumerator DiagonalInput_IsNotFasterThanForward()
        {
            float dt = 1f / 60f;
            var forwardStart = player.transform.position;
            for (int i = 0; i < 40; i++) { player.MoveInput(Vector2.up, dt); yield return null; }
            float forward = Vector3.Distance(forwardStart, player.transform.position);

            player.Place(StandAt(new Vector3(4f, 0f, -2.5f)), 0f);
            yield return null;
            var diagonalStart = player.transform.position;
            var diagonal = new Vector2(1f, 1f).normalized;
            for (int i = 0; i < 40; i++) { player.MoveInput(diagonal, dt); yield return null; }
            float slanted = Vector3.Distance(diagonalStart, player.transform.position);
            Assert.That(slanted, Is.LessThan(forward * 1.08f), $"斜走不应比直走快：直 {forward:F2} / 斜 {slanted:F2}");
        }

        [UnityTest]
        public IEnumerator FrameRate_DoesNotChangeDistanceTraveled()
        {
            // 同一段 1 秒的输入，30 Hz 与 120 Hz 推进出来的距离应基本一致；
            // 不一致就说明加速度/重力按帧而不是按时间积分。
            var start = player.transform.position;
            for (int i = 0; i < 30; i++) player.MoveInput(Vector2.up, 1f / 30f);
            float slow = Vector3.Distance(start, player.transform.position);

            player.Place(StandAt(new Vector3(4f, 0f, -2.5f)), 0f);
            Physics.SyncTransforms();
            var startFast = player.transform.position;
            for (int i = 0; i < 120; i++) player.MoveInput(Vector2.up, 1f / 120f);
            float fast = Vector3.Distance(startFast, player.transform.position);

            Debug.Log($"[Move] 1 秒行走：30 Hz {slow:F2} m / 120 Hz {fast:F2} m");
            Assert.That(fast, Is.EqualTo(slow).Within(Mathf.Max(.12f, slow * .12f)),
                $"帧率不应改变位移量：30 Hz {slow:F2} m，120 Hz {fast:F2} m");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WestRoute_StaysFlatAndDoesNotHop()
        {
            // 现行正式图是平面主街（H12：保留平面主街，不恢复上下街）。
            // 这条路线只验证长距离行走时不反复离地、不凭坡度抖动，不再断言旧西侧斜坡的落差。
            player.Place(StandAt(new Vector3(16.3f, 0f, 13.7f)), 180f);
            yield return null;
            player.MoveInput(Vector2.zero, 1f / 60f);
            yield return null;
            float startY = player.transform.position.y;
            float startZ = player.transform.position.z;
            Assert.Less(startY, 1.2f, "现行主街应接近街面高度");
            int airborne = 0, frames = 0;
            for (; frames < 700; frames++)
            {
                player.MoveInput(Vector2.up, 1f / 60f);
                yield return null;
                if (!player.IsGrounded) airborne++;
                if (player.transform.position.z < startZ - 4f) break;
            }
            Assert.Less(player.transform.position.z, startZ - 3f, "应沿街面走出至少 3 m");
            Debug.Log($"[Move] 西侧街面：{frames} 帧、离地 {airborne} 帧、高差 {Mathf.Abs(player.transform.position.y - startY):F2} m");
            Assert.Less(Mathf.Abs(player.transform.position.y - startY), .35f, "平面主街不应出现陈旧斜坡的大落差");
            Assert.Less(airborne, frames / 4, $"平路行走不该反复离地（离地帧 {airborne}/{frames}）");
        }

        static Vector3 StandAt(Vector3 planar)
        {
            if (Physics.Raycast(new Vector3(planar.x, 12f, planar.z), Vector3.down, out var hit, 40f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f)
                return hit.point + Vector3.up * .08f;
            return planar + Vector3.up * .08f;
        }
    }
}
