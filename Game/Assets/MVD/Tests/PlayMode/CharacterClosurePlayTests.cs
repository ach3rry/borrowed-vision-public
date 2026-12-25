using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>Character Mainline Closure 的行为收据：逐角色动捕控制器、剧情时段状态、内室出/现与完成事件恢复。</summary>
    public sealed class CharacterClosurePlayTests
    {
        const string SceneName = "Town";
        string previousSavePath;
        InputSettings.BackgroundBehavior previousBackground;
        InputSettings.EditorInputBehaviorInPlayMode previousInputRoute;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            previousBackground = InputSystem.settings.backgroundBehavior;
            previousInputRoute = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var directory = Path.Combine(Application.dataPath, "../Logs/CharacterClosure");
            Directory.CreateDirectory(directory);
            AlphaProgressFile.Path = Path.Combine(directory, "character_closure_" + System.Guid.NewGuid().ToString("N") + ".json");
            AlphaProgressFile.Delete();
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return null;
            yield return null;
        }

        [TearDown]
        public void Cleanup()
        {
            AlphaProgressFile.Delete();
            AlphaProgressFile.Path = previousSavePath;
            InputSystem.settings.backgroundBehavior = previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousInputRoute;
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator A_PerPersonControllers_UseImportedHumanoidMocap()
        {
            yield return null;
            var npcs = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(4, npcs.Length, "四名正式 NPC：主教只站中殿，其余各一");
            var controllers = new HashSet<RuntimeAnimatorController>();
            foreach (var person in new[] { "anthony", "ivan", "bishop", "ferryman" })
            {
                var matches = npcs.Where(n => n.PersonId == person).ToArray();
                Assert.GreaterOrEqual(matches.Length, 1, person + " NPC 实例");
                foreach (var npc in matches)
                {
                    Assert.IsNotNull(npc.Animator, npc.name);
                    Assert.IsTrue(npc.Animator.avatar != null && npc.Animator.avatar.isValid && npc.Animator.avatar.isHuman, npc.name + " 需要自己的有效 Humanoid Avatar");
                    Assert.IsFalse(npc.Animator.applyRootMotion, npc.name + " 的位移由演出/控制器拥有，动画不得带 root motion");
                    var ctrl = npc.Animator.runtimeAnimatorController;
                    Assert.IsNotNull(ctrl, npc.name + " 缺动作控制器");
                    var expected = "NPC_" + char.ToUpperInvariant(person[0]) + person.Substring(1);
                    Assert.AreEqual(expected, ctrl.name, person + " 必须用自己的 profile controller，不能共用 Anthony 的");
                    controllers.Add(ctrl);
                    var clips = ctrl.animationClips.Where(c => c != null).Distinct().ToDictionary(c => c.name, c => c);
                    var idle = person == "ferryman" ? "FerrymanIdle" : "Idle";
                    Assert.AreEqual(7, clips.Count, person + " 的动作片段数量不符");
                    foreach (var required in new[] { idle, "Walk", "TalkGesture", "Drowsy", "Recover", "Pray", "Turn" })
                        Assert.IsTrue(clips.ContainsKey(required), person + " 缺少 " + required);
                    Assert.IsTrue(clips.Values.All(c => c.humanMotion && c.length > .05f), person + " 的每个动作必须是实际 Humanoid 动画");
                    if (person == "ferryman") Assert.That(clips["FerrymanIdle"].length, Is.InRange(6.5f, 7.5f), "摆渡人长袍按 CMU Idle 参考帧绑定，Idle 仍用 7s CMU 站姿（正常循环）");
                    else Assert.That(clips["Idle"].length, Is.InRange(4.6f, 5.4f), "其他三人 Idle 回到旧 BV_Anthony 的 5s 自然站姿（非 CMU 首帧）");
                    Assert.That(clips["Walk"].isLooping, Is.True);
                    Assert.That(clips["Walk"].length, Is.EqualTo(1.03333f).Within(.002f), "Mixamo Walking 32帧@30fps");
                    Assert.That(InnerRoomTableau.WalkSpeed * clips["Walk"].length / 2f, Is.InRange(.48f, .52f), "50cm 步长（.50 × 1.033s × 116步/分）");
                    Assert.That(clips["TalkGesture"].length, Is.InRange(11.5f, 14f), "Talk 来自 CMU 18_08 conversation with hand gestures");
                    Assert.That(clips["Pray"].length, Is.InRange(2.6f, 3.4f), "Pray 来自 Mixamo Praying（3.23s，双手合十）");
                    Assert.That(clips["Turn"].length, Is.GreaterThan(7f), "Turn 来自 CMU 69_16 turn in place");
                }
            }
            Assert.AreEqual(4, controllers.Count, "四名人物必须各有独立控制器");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator B_AllCharactersStayCalmIdle_AcrossPeriods()
        {
            var mood = Object.FindAnyObjectByType<AlphaWorldMood>();
            var npc = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).First(n => n.PersonId == "ivan");
            var acting = npc.GetComponent<CharacterActing>();
            Assert.IsNotNull(mood); Assert.IsNotNull(acting);
            mood.Apply(AlphaWorldPeriod.Normal);
            yield return null; yield return null;
            Assert.AreEqual("Idle", npc.ActionState, "正常时期的待机应是 Idle");
            var head = npc.Animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 headStart = head.position;

            // 12-20：不要走动/困倦/恢复/手势切换；但 Idle 回到旧 BV_Anthony 自然站姿轻循环，不再冻首帧。
            foreach (var period in new[] { AlphaWorldPeriod.Stalled, AlphaWorldPeriod.Restored })
            {
                mood.Apply(period);
                yield return null; yield return null;
                Assert.AreEqual("Idle", npc.ActionState, period + " 仍应保持 Idle，不切换 Drowsy/Recover/TalkGesture");
                Assert.AreEqual("Idle", acting.State.ToString(), "表演层也不应切到多动状态");
                Assert.That(npc.Animator.speed, Is.GreaterThan(.5f), "旧 Idle 应以正常速度轻循环（不再 speed=0 冻帧）");
                Assert.IsTrue(npc.Animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "应始终停在自然站姿 Idle 状态");
                Assert.Less(Vector3.Distance(headStart, head.position), .12f, "站姿头部只应有自然 Idle 的轻微呼吸，不应被时段切换带动");
            }
            Assert.IsFalse(acting.Speaking, "没人说话时不应处于说话表演");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator C_Tableau_RequiresGate_StaysStanding_AndPersistsSeparately()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var director = Object.FindAnyObjectByType<AlphaStoryDirector>();
            yield return AlphaContentTests.AdvanceTo(flow, "church.inner");
            yield return null; yield return null;
            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau);
            Assert.AreEqual(director, tableau.Story, "正式构建必须给演出接上剧情导演");
            Assert.IsNotNull(tableau.InnerDoor, "正式构建必须给演出接上内室门锁");
            tableau.TriggerOnEnter = false;
            flow.Player.Place(flow.Game.RespawnPoint, flow.Game.RespawnYaw);
            yield return null;
            var state = AlphaPuzzleRuntime.Current;
            int eventsBefore = state.Events.Count;
            tableau.Begin();
            yield return null;
            Assert.IsFalse(tableau.Playing, "阶段对但没开门/不在合法区域时不得开始演出");
            Assert.IsFalse(tableau.Finished);
            Assert.AreEqual(eventsBefore, state.Events.Count, "被门控拒绝不得产生剧情事件");
            Assert.IsFalse(state.HasEvent(InnerRoomTableau.FinishedEventId));
            var door = tableau.InnerDoor;
            if (door.IsLocked) Keyring.Find().Add(door.KeyId);
            Assert.IsTrue(door.SetOpen(true), "内室门应可从钥匙开启");
            yield return new WaitForSecondsRealtime(.85f);
            var root = GameObject.Find("Alpha_ChurchNave").transform;
            flow.Player.Place(root.Find("Anchor_InnerRoom").position, 180f);
            Physics.SyncTransforms();
            yield return null;
            Vector3 bishopStart = tableau.Bishop.position;
            Quaternion bishopRot = tableau.Bishop.rotation;
            float ferryY = tableau.Ferryman.position.y;
            tableau.Begin();
            Assert.IsTrue(tableau.Playing, "合法区域+门开+church.inner 阶段必须开始");

            var phases = new List<InnerRoomTableau.TableauPhase>();
            bool moved = false, turned = false, ferryBelow = false;
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!tableau.Finished && Time.realtimeSinceStartup < deadline)
            {
                if (flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                if (flow.Story.Dialogue.WaitingChoice) flow.Story.Dialogue.ChooseContinue();
                if (phases.Count == 0 || phases[phases.Count - 1] != tableau.Phase) phases.Add(tableau.Phase);
                if (Vector3.Distance(bishopStart, tableau.Bishop.position) > .002f) moved = true;
                if (Quaternion.Angle(bishopRot, tableau.Bishop.rotation) > .5f) turned = true;
                if (tableau.Ferryman.gameObject.activeSelf && tableau.Ferryman.position.y < ferryY - .02f) ferryBelow = true;
                yield return null;
            }
            Assert.IsTrue(tableau.Finished, "演出应完整完成，而不是靠 RestoreFinished 代替");
            Assert.IsTrue(phases.Contains(InnerRoomTableau.TableauPhase.EndPrayer), "缺少祷告结束阶段");
            Assert.IsTrue(phases.Contains(InnerRoomTableau.TableauPhase.RevealFerryman), "缺少摆渡人显现阶段");
            Assert.IsFalse(phases.Contains(InnerRoomTableau.TableauPhase.WalkToExit), "用户 12-19 要求主教不走动");
            Assert.IsFalse(phases.Contains(InnerRoomTableau.TableauPhase.TurnToExit), "用户 12-19 要求主教不转身离场");
            Assert.IsFalse(moved, "主教不应发生根位移");
            Assert.IsFalse(turned, "主教不应转动根节点");
            Assert.IsFalse(ferryBelow, "摆渡人不得从地下穿出；显现时就在地面锚点");
            Assert.IsTrue(tableau.Bishop.gameObject.activeInHierarchy, "主教应站在祷告位，不再离场");
            Assert.IsTrue(tableau.Ferryman.gameObject.activeInHierarchy, "摆渡人已在地面显现");
            Assert.IsTrue(state.HasEvent(InnerRoomTableau.FinishedEventId), "演出完成要写入独立事件");
            Assert.IsFalse(state.HasEvent("seen.god"), "演出完成不得冒充神明对话事件");

            // 完成态存档恢复：主教仍站原地，摆渡人在场；不是靠整段重播或隐藏主教。
            Assert.IsTrue(flow.Save());
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var reloaded = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsTrue(reloaded.Finished, "重载应直接从完成事件恢复，不重播演出");
            Assert.IsTrue(reloaded.Bishop.gameObject.activeInHierarchy, "完成态主教应继续站在祷告位");
            Assert.IsTrue(reloaded.Ferryman.gameObject.activeInHierarchy, "演出完成但未 seen.god 时摆渡人应在场");
            Assert.IsFalse(AlphaPuzzleRuntime.Current.HasEvent("seen.god"));

            AlphaPuzzleRuntime.Current.AddEvent("seen.god");
            Assert.IsTrue(Object.FindAnyObjectByType<AlphaMainlineFlow>().Save());
            AlphaPuzzleRuntime.ResetSession();
            yield return SceneManager.LoadSceneAsync(SceneName);
            for (int i = 0; i < 5; i++) yield return null;
            var ended = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsTrue(ended.Finished);
            Assert.IsFalse(ended.Ferryman.gameObject.activeInHierarchy, "seen.god 后摆渡人应告别离场");
            Assert.IsTrue(ended.Bishop.gameObject.activeInHierarchy, "主教不因摆渡人离场而消失，仍站原地");
        }
    }
}
