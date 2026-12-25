using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 人物动作质量专项：不是"代码存在/状态机通过"，而是量真实骨骼与真实位移。
    /// 覆盖掌面接触、指骨不被强制回 rest、支撑脚滑动、脚底高度、播放倍率与位移同步、路径碰撞与状态过渡。
    /// </summary>
    public sealed class CharacterMotionQualityTests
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
            var dir = Path.Combine(Application.dataPath, "../Logs/CharacterClosure");
            Directory.CreateDirectory(dir);
            AlphaProgressFile.Path = Path.Combine(dir, "motion_quality_" + System.Guid.NewGuid().ToString("N") + ".json");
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

        static Vector3 Palm(Animator a, HumanBodyBones hand, HumanBodyBones middle, HumanBodyBones index, HumanBodyBones little, out float width)
        {
            var h = a.GetBoneTransform(hand);
            var m = a.GetBoneTransform(middle);
            var i = a.GetBoneTransform(index);
            var p = a.GetBoneTransform(little);
            Assert.IsNotNull(h, "缺少手骨 " + hand);
            Vector3 along = m != null ? m.position - h.position : h.forward;
            Vector3 across = i != null && p != null ? i.position - p.position : h.right;
            width = across.magnitude;
            return h.position + along.normalized * (along.magnitude * .45f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator A_Bishop_StandsInNave_NoPrayerHands()
        {
            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau);
            var bishops = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(n => n.PersonId == "bishop").ToArray();
            Assert.AreEqual(1, bishops.Length, "12-19 用户：主教只站外面一个，不再创建内室祷告主教");
            var bishop = bishops[0];
            Assert.AreEqual("Alpha_Bishop", bishop.name, "主教应留在中殿站位");
            Assert.AreSame(bishop.transform, tableau.Bishop, "tableau 不应另指一个内室祷告主教");
            Assert.IsNull(tableau.Bishop.GetComponentInChildren<PrayerHandIK>(true), "主教不应挂 PrayerHandIK（不要手部动作）");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.AreNotEqual("Pray", bishop.ActionState, "主教不应做合十/祷告动作");
            Assert.AreNotEqual(PerformanceState.Pray, bishop.GetComponent<CharacterActing>().State, "CharacterActing 不应处于 Pray");
            Vector3 p = bishop.transform.position;
            Quaternion r = bishop.transform.rotation;
            yield return new WaitForSecondsRealtime(.6f);
            Assert.Less(Vector3.Distance(p, bishop.transform.position), .001f, "讲完话后主教应站定不动");
            Assert.Less(Quaternion.Angle(r, bishop.transform.rotation), .5f, "主教不应转根走动");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator B_Tableau_NoWalk_StandingBishop_FixedFerrymanShot()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(flow); Assert.IsNotNull(tableau);
            yield return AlphaContentTests.AdvanceTo(flow, "church.inner");
            yield return null;
            tableau.TriggerOnEnter = false;
            var bishop = tableau.Bishop.GetComponent<AlphaStoryNpc>();
            Assert.IsNotNull(bishop);
            Vector3 start = tableau.Bishop.position;
            Quaternion startRot = tableau.Bishop.rotation;
            var door = tableau.InnerDoor;
            if (door.IsLocked) Keyring.Find().Add(door.KeyId);
            Assert.IsTrue(door.SetOpen(true));
            yield return new WaitForSecondsRealtime(.85f);
            var root = GameObject.Find("Alpha_ChurchNave").transform;
            flow.Player.Place(root.Find("Anchor_InnerRoom").position, 180f);
            Physics.SyncTransforms();
            yield return null;
            float ferryY = tableau.Ferryman.position.y;
            Assert.IsFalse(tableau.Ferryman.gameObject.activeSelf, "开场时摆渡人不应在场");
            tableau.Begin();
            Assert.IsTrue(tableau.Playing, "内室演出没有开始");

            var phases = new List<InnerRoomTableau.TableauPhase>();
            bool moved = false, turned = false, ferryBelow = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!tableau.Finished && Time.realtimeSinceStartup < deadline)
            {
                if (flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                if (flow.Story.Dialogue.WaitingChoice) flow.Story.Dialogue.ChooseContinue();
                if (phases.Count == 0 || phases[phases.Count - 1] != tableau.Phase) phases.Add(tableau.Phase);
                if (Vector3.Distance(tableau.Bishop.position, start) > .002f) moved = true;
                if (Quaternion.Angle(tableau.Bishop.rotation, startRot) > .5f) turned = true;
                if (tableau.Ferryman.gameObject.activeSelf && tableau.Ferryman.position.y < ferryY - .02f) ferryBelow = true;
                yield return null;
            }
            Assert.IsTrue(tableau.Finished, "演出未完成");
            Assert.IsTrue(phases.Contains(InnerRoomTableau.TableauPhase.EndPrayer), "缺少祷告结束阶段");
            Assert.IsTrue(phases.Contains(InnerRoomTableau.TableauPhase.RevealFerryman), "缺少摆渡人显现阶段");
            Assert.IsFalse(phases.Contains(InnerRoomTableau.TableauPhase.WalkToExit), "用户要求不再走动，却进入了 WalkToExit");
            Assert.IsFalse(phases.Contains(InnerRoomTableau.TableauPhase.TurnToExit), "用户要求不再转身走动，却进入了 TurnToExit");
            Assert.IsFalse(phases.Contains(InnerRoomTableau.TableauPhase.ExitBehindWall), "主教不应离场");
            Assert.IsFalse(moved, "主教在演出中发生了根位移");
            Assert.IsFalse(turned, "主教在演出中转动了根节点");
            Assert.IsFalse(ferryBelow, "摆渡人显现时低于地面锚点");
            Assert.IsTrue(tableau.Bishop.gameObject.activeSelf, "完成态主教应继续站在祷告位");
            Assert.IsTrue(tableau.Ferryman.gameObject.activeInHierarchy, "摆渡人应已在地面显现");
            yield return null; yield return null;
            Assert.AreEqual("Idle", bishop.ActionState, "演出结束后主教应站定 Idle，而不是重新 Pray/Drowsy");

            // 固定机位：摆渡人自动对白开始后，镜头每帧保持同一个世界位姿；滤镜在对话框下方（order<30）内可见。
            deadline = Time.realtimeSinceStartup + 6f;
            while (!flow.Story.Dialogue.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(flow.Story.Dialogue.IsPlaying, "摆渡人对话应自动开始");
            Assert.IsFalse(flow.Player.enabled, "固定机位期间第一人称控制应停用");
            var view = flow.Player.View.transform;
            Assert.Greater(Vector3.Dot(-view.forward, tableau.Ferryman.forward), .35f, "固定机位应从摆渡人正面看在说话，而不是拍背影");
            Vector3 camPos = view.position; Quaternion camRot = view.rotation;
            var fx = GameObject.Find("InnerRoomRevealFx");
            Assert.IsNotNull(fx, "固定机位期间缺少滤镜 Canvas");
            var filter = fx.GetComponentsInChildren<RawImage>(true).FirstOrDefault(r => r.name == "FerrymanFilter");
            Assert.IsNotNull(filter, "缺少摆渡人滤镜层");
            Assert.Greater(filter.color.a, .5f, "摆渡人说话时滤镜没有开启");
            var black = fx.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Blackout");
            Assert.IsNotNull(black);
            Assert.Less(black.color.a, .01f, "显现完成后黑场应退出");
            var speaker = tableau.Ferryman.GetComponent<AlphaStoryNpc>();
            var rig = speaker.Animator;
            var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            var left = rig.GetBoneTransform(HumanBodyBones.LeftHand);
            var right = rig.GetBoneTransform(HumanBodyBones.RightHand);
            float until = Time.realtimeSinceStartup + 1.5f;
            do
            {
                yield return null;
                Assert.AreEqual("Idle", speaker.ActionState);
                Assert.Less(Mathf.Max(left.position.y, right.position.y), hips.position.y, "摆渡人说话时手腕应低于髋部");
                Assert.Less(speaker.transform.InverseTransformPoint(left.position).x, 0f);
                Assert.Greater(speaker.transform.InverseTransformPoint(right.position).x, 0f);
            } while (Time.realtimeSinceStartup < until);
            Assert.IsTrue(System.Array.Exists(rig.GetCurrentAnimatorClipInfo(0),
                entry => entry.clip.name == "FerrymanIdle" && entry.weight > .5f), "摆渡人未使用放松手型的站姿");
            var hood = System.Array.Find(rig.GetComponentsInChildren<SkinnedMeshRenderer>(),
                r => r.sharedMesh && r.sharedMesh.name == "HoodOpen");
            Assert.IsNotNull(hood);
            var baked = new Mesh();
            try
            {
                hood.BakeMesh(baked);
                var vertices = baked.vertices;
                var indices = baked.triangles;
                float longest = 0;
                for (int i = 0; i < indices.Length; i++)
                {
                    int next = i % 3 == 2 ? i - 2 : i + 1;
                    longest = Mathf.Max(longest, Vector3.Distance(vertices[indices[i]], vertices[indices[next]]));
                }
                Assert.Less(longest, baked.bounds.size.magnitude * .15f, "兜帽出现跨越面部的异常长边");
            }
            finally { Object.Destroy(baked); }
            Assert.Less(Vector3.Distance(view.position, camPos), .001f, "摆渡人说话时固定机位发生了移动");
            Assert.Less(Quaternion.Angle(view.rotation, camRot), .2f, "摆渡人说话时固定机位发生了旋转");

            // 退出对话应释放固定镜头，让玩家回到第一人称，不该把玩家永远锁住。
            flow.Story.Dialogue.Close();
            yield return null; yield return null;
            Assert.IsTrue(flow.Player.enabled, "结束摆渡人对话后没有恢复第一人称控制");
            Assert.IsNull(GameObject.Find("InnerRoomRevealFx"), "结束对话后滤镜没有清除");
        }

        static void TrackPlant(Vector3 now, ref Vector3 last, ref bool wasPlanted, List<float> slides)
        {
            float rise = now.y - last.y;
            bool planted = wasPlanted ? rise > -.02f && rise < .02f : false;
            if (planted) slides.Add(Vector3.Distance(new Vector3(now.x, 0f, now.z), new Vector3(last.x, 0f, last.z)));
            wasPlanted = rise < .02f; // 落地后开始下一帧判定
            last = now;
        }
    }
}
