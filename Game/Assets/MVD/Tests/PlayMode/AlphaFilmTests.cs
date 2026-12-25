using System.Collections;
using System.Collections.Generic;
using System.IO;
using Group9.MVD;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// 连续镜头的逐帧取证（#24/#30 交付要求：真实可玩的连续画面，而不是挑最好的固定机位）。
    /// 用真实角色控制走位，按约 10 fps 把相机画面写进 Deliverables/Media/Alpha01/film/&lt;clip&gt;/frame_####.png，
    /// 由 Tools/Media/EncodeFilm.ps1 用 ffmpeg 合成 mp4。测试本身不做断言以外的剪辑或加速。
    /// </summary>
    public sealed class AlphaFilmTests
    {
        const int Width = 1280, Height = 720;
        // 每帧都拍：批处理里的实际帧率远低于 60，按固定间隔跳帧会把镜头拍成快放。
        // 录制时长写进 meta.txt，编码时用「帧数 / 时长」还原真实速度。
        const int CaptureEvery = 1;

        AlphaMainlineFlow flow;
        PrototypeGameManager game;
        FirstPersonController player;
        string folder;
        int index;
        float startedAt;

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Deliverables/Media/Alpha01/film"));

        [UnitySetUp]
        public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.IsNotNull(flow, "正式图缺少 AlphaMainlineFlow");
            game = flow.Game;
            player = flow.Player;
            game.SetMode(GameplayMode.Explore);
        }

        [TearDown]
        public void Cleanup()
        {
            if (AlphaObserverMode.Active) AlphaObserverMode.LeaveToTitle();
        }

        [UnityTest]
        public IEnumerator WalkAndJump_OnTheLowerStreet()
        {
            Begin("walk_jump");
            // 下街已验收的直路段（G_WalkFromBedroomThroughTavernToChurch 走过同一条线）：
            // 从旅馆一侧走到酒馆雨棚前，中途原地短跳两次，再拐向梯口。
            player.Place(StandAt(new Vector3(-12f, 0f, -4.5f)), 90f);
            yield return null;
            yield return null;
            yield return WalkTo(new Vector3(2f, 0f, -4.5f), 9f, "沿下街向东");
            for (int jump = 0; jump < 2; jump++)
            {
                player.QueueJump();
                yield return For(1.2f, null);
            }
            yield return WalkTo(new Vector3(2f, 0f, -8.7f), 5f, "转向酒馆一侧");
            yield return WalkTo(new Vector3(9.6f, 0f, -8.7f), 7f, "走到雨棚前");
            EndClip();
            Assert.Greater(index, 80, "连续镜头帧数不足");
            Assert.Less(Vector3.Distance(player.transform.position, new Vector3(9.6f, 0f, -8.7f)), 1.2f,
                "应走到酒馆雨棚前");
        }

        [UnityTest]
        public IEnumerator ObserverWalksIntoTheTavern_WithoutSolvingAnything()
        {
            Begin("observer_tavern");
            flow.EnterObserver();
            yield return null;
            yield return null;
            game.SetMode(GameplayMode.Explore);
            // 街面就在 y=0：这里不能用向下射线找地，雨棚会先被命中，人会被放到棚顶上。
            player.Place(new Vector3(10f, .03f, -8.7f), 180f);
            yield return null;
            yield return WalkTo(new Vector3(10f, 0f, -8.1f), 4f, "到梯口");
            // 观察者里门已经解锁：沿石阶下到平台，按 E 推门即可，不需要解铜板锁。
            yield return WalkTo(new Vector3(10f, 0f, -4.9f), 9f, "下石阶到门前平台");
            player.View.transform.LookAt(flow.TavernDoor.transform.position);
            yield return null;
            flow.TavernDoor.Interact();
            yield return new WaitForSeconds(1.2f);
            if (!flow.TavernDoor.IsOpen)
            {
                Debug.LogWarning("[Film] 门没开（可能贴太近），退半步再推。");
                yield return WalkTo(new Vector3(10f, 0f, -5.6f), 3f, "退半步");
                player.View.transform.LookAt(flow.TavernDoor.transform.position);
                yield return null;
                flow.TavernDoor.Interact();
                yield return new WaitForSeconds(1.2f);
            }
            yield return WalkTo(new Vector3(10f, 0f, -4.2f), 4f, "跨过门槛进入酒馆");
            player.RestoreLook(2f);   // 进门后把视线抬平，别一直盯着地板
            // 真正走进厅里，再转向钢琴：停在门槛上不算「进来了」。
            yield return WalkTo(new Vector3(10.4f, 0f, -1.9f), 8f, "走进厅里");
            var piano = Object.FindAnyObjectByType<UprightPiano>();
            if (piano != null)
            {
                var toPiano = piano.transform.position - player.transform.position;
                player.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(toPiano.x, toPiano.z) * Mathf.Rad2Deg, 0f);
                player.RestoreLook(-3f);
            }
            yield return For(1.8f, null);   // 停一拍，看清钢琴、吧台与灯光
            EndClip();
            Assert.Greater(index, 40, "连续镜头帧数不足");
            Assert.Less(player.transform.position.y, -2f, "应已下到酒馆层");
            Assert.Greater(player.transform.position.z, -3f, "应已走进酒馆厅内");
        }

        [UnityTest]
        public IEnumerator PhotoMode_FreeFraming_OverTheSquare()
        {
            Begin("photo_square");
            player.Place(StandAt(new Vector3(29f, 0f, 19.4f)), 0f);
            yield return null;
            yield return null;
            var photo = game.GetComponent<PhotoMode>();
            Assert.IsNotNull(photo, "正式图应挂 PhotoMode");
            photo.Enter();
            yield return null;
            var cam = player.View.transform;
            // 沿广场上空慢慢升起并平移：按真实时间推进，编码后的速度才和录制时一致。
            var start = cam.position;
            float began = Time.realtimeSinceStartup;
            const float span = 5f;
            while (Time.realtimeSinceStartup - began < span)
            {
                float t = (Time.realtimeSinceStartup - began) / span;
                cam.position = start + new Vector3(Mathf.Sin(t * Mathf.PI) * 5f, t * 6f, -t * 3f);
                cam.rotation = Quaternion.Euler(12f - t * 10f, 20f + t * 40f, 0f);
                CaptureIfDue();
                yield return null;
            }
            photo.Exit();
            yield return null;
            EndClip();
            Assert.AreEqual(GameplayMode.Explore, game.Mode, "退出摄影应回到探索");
            Assert.Greater(index, 10, "取景帧数不足");
        }

        // ── 走位与录制 ────────────────────────────────────────────────

        void Begin(string clip)
        {
            folder = Path.Combine(Root, clip);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            index = 0;
            startedAt = Time.realtimeSinceStartup;
            Debug.Log("[Film] 开始录制 " + clip + " -> " + folder);
        }

        /// <summary>写入真实录制时长，编码脚本据此换算 fps，避免快放。</summary>
        void EndClip()
        {
            float seconds = Mathf.Max(.1f, Time.realtimeSinceStartup - startedAt);
            float fps = Mathf.Clamp(index / seconds, 4f, 60f);
            File.WriteAllText(Path.Combine(folder, "meta.txt"),
                $"frames={index}\nseconds={seconds:F2}\nfps={fps:F2}\n");
            Debug.Log($"[Film] {Path.GetFileName(folder)}：{index} 帧 / {seconds:F1} s → {fps:F1} fps");
        }

        IEnumerator WalkTo(Vector3 target, float timeout, string label)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < deadline)
            {
                var position = player.transform.position;
                var flat = new Vector2(target.x - position.x, target.z - position.z);
                if (flat.magnitude < .28f) break;
                player.transform.rotation = Quaternion.LookRotation(new Vector3(flat.x, 0f, flat.y));
                player.MoveInput(Vector2.up, Time.deltaTime);
                CaptureIfDue();
                yield return null;
            }
            Debug.Log($"[Film] {label}：{player.transform.position}（目标 {target}）");
        }

        IEnumerator For(float seconds, System.Action tick)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                player.MoveInput(Vector2.zero, Time.deltaTime);
                CaptureIfDue();
                tick?.Invoke();
                yield return null;
            }
        }

        void CaptureIfDue()
        {
            if (Time.frameCount % CaptureEvery != 0) return;
            Capture(Path.GetFileName(folder));
        }

        void Capture(string clip)
        {
            var camera = player.View;
            var target = new RenderTexture(Width, Height, 24);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            camera.targetTexture = target;
            camera.Render();
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            camera.targetTexture = null;
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(folder, $"frame_{index:0000}.png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
            index++;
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
