using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 按需录制正式 Town 的人物演出：主教中殿站姿正面/侧面/斜侧面近景，以及站定→黑场固定机位显现摆渡人的连续帧（12-19 起不再走动、不做手部动作）。
    /// 只在命令行带 -characterPerfCapture 时执行；产出的帧序列由 Tools/Media/EncodeFilm.ps1 编码。
    /// </summary>
    public sealed class CharacterPerformanceCaptureTests
    {
        const string SceneName = "Town";
        string previousSavePath;

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousSavePath = AlphaProgressFile.Path;
            var dir = Path.Combine(Application.dataPath, "../Logs/CharacterClosure");
            Directory.CreateDirectory(dir);
            AlphaProgressFile.Path = Path.Combine(dir, "perf_capture_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            AlphaPuzzleRuntime.ResetSession();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator CaptureBishopAndFullTableau()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-characterPerfCapture") < 0)
                Assert.Ignore("按需录制正式演出：需要 -characterPerfCapture。");

            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(flow); Assert.IsNotNull(tableau);
            // 录制只关心演出本身，显式授权跳过剧情推进（日记翻页的键盘输入在批处理里偶发丢帧）。
            tableau.AuthorizePreview();
            tableau.TriggerOnEnter = false;
            var bishop = tableau.Bishop.GetComponent<AlphaStoryNpc>();
            var head = bishop.Head;
            Assert.IsNotNull(head);

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/CharacterPerformance"));
            string closeups = Path.Combine(root, "PrayerCloseups");
            string frames = Path.Combine(root, "PerformanceFrames");
            Directory.CreateDirectory(closeups);
            Directory.CreateDirectory(frames);
            foreach (var stale in Directory.GetFiles(closeups, "bishop_*.png")) File.Delete(stale);
            foreach (var stale in Directory.GetFiles(frames, "perf-*.jpg")) File.Delete(stale);
            var meta = Path.Combine(root, "meta.txt");
            if (File.Exists(meta)) File.Delete(meta);

            // 等中殿站姿稳定后再取近景。
            yield return new WaitForSecondsRealtime(.7f);

            var camObj = new GameObject("Performance audit camera");
            var cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 36f;
            cam.nearClipPlane = .03f;
            var target = new RenderTexture(960, 720, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var oldFramerate = Time.captureFramerate;
            const int fps = 15;
            Time.captureFramerate = fps;
            try
            {
                cam.targetTexture = target;
                // 12-19 起主教不做合十/手部动作，只在中殿站着；近景改拍站姿（头胸），不再拍双手。
                var anim = bishop.Animator;
                Vector3 upper = head.position - Vector3.up * .19f;
                Vector3[] dirs =
                {
                    bishop.transform.forward,
                    bishop.transform.right,
                    (bishop.transform.forward + bishop.transform.right).normalized
                };
                string[] names = { "front", "side", "oblique" };
                for (int i = 0; i < dirs.Length; i++)
                {
                    cam.transform.position = upper + dirs[i] * .95f + Vector3.up * .08f;
                    cam.transform.rotation = Quaternion.LookRotation(upper - cam.transform.position);
                    Shot(cam, target, image, previous, Path.Combine(closeups, "bishop_stand_" + names[i] + ".png"));
                }

                // 正式演出全程：开门、玩家入内、Begin，然后固定机位逐帧录制。
                var door = tableau.InnerDoor;
                // 预览授权跳过剧情推进，但仍补齐这段剧情本应已经发出的两个门禁条件。
                if (!string.IsNullOrEmpty(door.RequiredEvent)) AlphaPuzzleRuntime.Current.AddEvent(door.RequiredEvent);
                if (door.IsLocked) Keyring.Find().Add(door.KeyId);
                Assert.IsFalse(door.IsLocked, "录制前内室门应已解锁");
                Assert.IsTrue(door.SetOpen(true), "录制前内室门应能由钥匙开启");
                yield return new WaitForSecondsRealtime(.85f);
                var nave = GameObject.Find("Alpha_ChurchNave").transform;
                flow.Player.Place(nave.Find("Anchor_InnerRoom").position, 180f);
                Physics.SyncTransforms();
                yield return null;
                tableau.Begin();
                Assert.IsTrue(tableau.Playing);

                // 12-19 起主教不再走动：祷告段用主教正面中景，摆渡人显现段切到与游戏内一致的固定机位；
                // 此审计机位不带 HUD/滤镜（滤镜另见日志截图），只记录人物全过程。
                Vector3 bishopFocus = tableau.Bishop.position + Vector3.up * 1.15f;
                Vector3 ferryFocus = tableau.Ferryman.position + Vector3.up * 1.16f;
                Vector3 ferryCam = ferryFocus + tableau.Ferryman.forward * 2.40f + tableau.Ferryman.right * .20f + Vector3.up * .12f;
                Vector3 bishopDir = ChooseClearCameraDir(tableau.Bishop, bishopFocus - Vector3.up * .46f, tableau.Bishop.forward);
                cam.transform.position = bishopFocus + bishopDir * 2.35f;
                cam.transform.rotation = Quaternion.LookRotation(bishopFocus - cam.transform.position);
                cam.fieldOfView = 46f;
                Debug.Log("[Capture] bishop clear camera dir=" + bishopDir);
                int index = 0;
                float deadline = Time.realtimeSinceStartup + 60f;
                while (!tableau.Finished && Time.realtimeSinceStartup < deadline)
                {
                    if (flow.Story.Dialogue.IsPlaying) flow.Story.Dialogue.Advance();
                    if (flow.Story.Dialogue.WaitingChoice) flow.Story.Dialogue.ChooseContinue();
                    if (tableau.Phase == InnerRoomTableau.TableauPhase.RevealFerryman || tableau.Finished)
                    {
                        cam.transform.position = ferryCam;
                        cam.transform.rotation = Quaternion.LookRotation(ferryFocus - ferryCam);
                        cam.fieldOfView = 42f;
                    }
                    Shot(cam, target, image, previous, Path.Combine(frames, $"perf-{index:D4}.jpg"), true);
                    index++;
                    yield return null;
                }
                File.WriteAllText(Path.Combine(root, "meta.txt"),
                    $"frames={index}\nfps={fps}\nseconds={index / (float)fps:F2}\n");
                Debug.Log($"[Capture] bishop idle + full tableau frames={index}");
                Assert.Greater(index, 40, "演出录制帧数不足");
            }
            finally
            {
                Time.captureFramerate = oldFramerate;
                cam.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(camObj);
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator CaptureOtherCharacterStates()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-characterPerfCapture") < 0)
                Assert.Ignore("按需录制其他人物：需要 -characterPerfCapture。");

            var tableau = Object.FindAnyObjectByType<InnerRoomTableau>();
            Assert.IsNotNull(tableau);
            if (tableau.Ferryman != null)
            {
                tableau.Ferryman.gameObject.SetActive(true);
                tableau.Ferryman.localScale = Vector3.one;
            }
            var people = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(n => n.PersonId != "bishop" && n.Animator != null && n.Animator.isHuman)
                .OrderBy(n => n.PersonId).ToArray();
            Assert.Greater(people.Length, 0, "正式 Town 里没有可录制的人物");

            string root = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../Logs/VisualAudit/CharacterPerformance/OtherCharacters"));
            Directory.CreateDirectory(root);
            const int fps = 15, perState = 18;
            var oldFramerate = Time.captureFramerate;
            Time.captureFramerate = fps;

            var camObj = new GameObject("Character state audit camera");
            var cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = .03f;
            var target = new RenderTexture(720, 720, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            cam.targetTexture = target;
            try
            {
                foreach (var npc in people)
                {
                    string folder = Path.Combine(root, npc.PersonId);
                    Directory.CreateDirectory(folder);
                    foreach (var stale in Directory.GetFiles(folder, "frame_*.jpg")) File.Delete(stale);
                    npc.gameObject.SetActive(true);
                    npc.Animator.gameObject.SetActive(true);
                    var driver = npc.GetComponent<AlphaStoryNpc>();
                    bool wasEnabled = driver.enabled;
                    driver.enabled = false; // 让测试独占 Animator 状态，不被剧情 Update 改回 Idle/Drowsy。
                    yield return null;
                    yield return null;

                    Vector3 chest = npc.Animator.GetBoneTransform(HumanBodyBones.Chest) != null
                        ? npc.Animator.GetBoneTransform(HumanBodyBones.Chest).position
                        : npc.transform.position + Vector3.up * 1.2f;
                    Vector3 baseDir = npc.transform.forward.sqrMagnitude > .01f ? npc.transform.forward : Vector3.forward;
                    Vector3 chosenDir = ChooseClearCameraDir(npc.transform, chest, baseDir);
                    Debug.Log($"[Capture] {npc.PersonId} clear camera dir={chosenDir} (base={baseDir})");
                    // 主教以外只录实际使用的站姿/说话/失忆/恢复，不再强迫他们走 Turn/Walk：
                    // 用户明确"安东尼不要走动""摆渡人就站着"；视频也只呈现站立动作。
                    string[] states = npc.PersonId == "ferryman"
                        ? new[] { "Idle", "TalkGesture" }
                        : new[] { "Idle", "TalkGesture", "Drowsy", "Recover" };
                    int index = 0;
                    foreach (string state in states)
                    {
                        if (!npc.Animator.HasState(0, Animator.StringToHash("Base Layer." + state))) continue;
                        npc.Animator.speed = 1f;
                        npc.Animator.CrossFadeInFixedTime("Base Layer." + state, .18f, 0);
                        yield return new WaitForSecondsRealtime(.35f);
                        for (int f = 0; f < perState; f++)
                        {
                            // 机位已从全向候选里选到无遮挡的方向；不在墙边做大幅横移环绕（Anthony 曾因此进入墙内拍成空镜）。
                            Vector3 dir = Quaternion.AngleAxis(Mathf.Lerp(-5f, 5f, f / (float)(perState - 1)), Vector3.up) * chosenDir;
                            cam.transform.position = chest + dir * 2.35f;
                            cam.transform.rotation = Quaternion.LookRotation(chest - cam.transform.position);
                            Shot(cam, target, image, previous, Path.Combine(folder, $"frame_{index:D4}.jpg"), true);
                            index++;
                            yield return null;
                        }
                    }
                    driver.enabled = wasEnabled;
                    File.WriteAllText(Path.Combine(folder, "meta.txt"),
                        $"frames={index}\nfps={fps}\nseconds={index / (float)fps:F2}\nstates={string.Join(",", states)}\n");
                    Assert.AreEqual(states.Length * perState, index, npc.PersonId + " 录制帧数不足");
                    Debug.Log($"[Capture] {npc.PersonId} frames={index}");
                }
            }
            finally
            {
                Time.captureFramerate = oldFramerate;
                cam.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(camObj);
            }
        }

        /// <summary>检查相机机位是否被非本人几何体挡住（墙、吧台、家具）。</summary>
        static bool ClearView(Transform self, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < .01f) return true;
            var hits = Physics.RaycastAll(from, d / dist, dist + .02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
                if (hit.collider != null && !hit.collider.transform.IsChildOf(self)) return false;
            return true;
        }

        static Vector3 ChooseClearCameraDir(Transform npc, Vector3 chest, Vector3 baseDir)
        {
            float[] yawOffsets = { 0f, 25f, -25f, 45f, -45f, 65f, -65f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };
            float[] lifts = { .22f, .5f, .8f };
            foreach (float lift in lifts)
                foreach (float yaw in yawOffsets)
                {
                    Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * baseDir;
                    Vector3 pos = chest + dir * 2.35f + Vector3.up * lift;
                    if (ClearView(npc, chest + Vector3.up * .15f, pos))
                        return dir.normalized + Vector3.up * (lift / 2.35f);
                }
            return baseDir;
        }

        static void Shot(Camera cam, RenderTexture target, Texture2D image, RenderTexture previous, string path, bool jpg = false)
        {
            cam.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply(false);
            File.WriteAllBytes(path, jpg ? image.EncodeToJPG(88) : image.EncodeToPNG());
            RenderTexture.active = previous;
        }
    }
}
