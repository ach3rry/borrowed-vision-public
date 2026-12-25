using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#78 内容样板间的真实画面取证。只有带 -alphaShots 才执行，避免普通回归里跑渲染。
    /// 输出：Game/Logs/VisualAudit/AlphaContent/&lt;轮次&gt;/（不入库）。
    /// 用玩家相机 → RenderTexture → ReadPixels（与 UIAudit 同法，批处理下不依赖 ScreenCapture）。</summary>
    public sealed class AlphaContentShotTests
    {
        const string Scene = "AlphaContentLab";

        static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-alphaShots") >= 0;
        static string Round
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-alphaShotsRound");
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : "AlphaContent_Dev";
            }
        }
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/AlphaContent", Round));

        [UnityTest, Timeout(300000)]
        public IEnumerator Z_AlphaContent_Shots()
        {
            if (!Requested) { Assert.Ignore("未带 -alphaShots，跳过取证。"); yield break; }
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(Scene), "构建列表缺 " + Scene + "（先跑 Tools/Group 9/P1/Alpha Content Lab）");
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null; yield return null;
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            var room = UnityEngine.Object.FindAnyObjectByType<AlphaContentRoom>();
            Assert.IsNotNull(room, "样板间缺装配层");
            var camera = game.Player.View;
            game.SetMode(GameplayMode.Explore);
            yield return Settle(8);

            // 01 房间全景：出生点正常眼高，能读到桌、书页台、放映匣。
            Snap(camera, "01_room_spawn");

            // 02 数独盒打开：玩家实际距离 1m，正常眼高。
            Pose(game, new Vector3(-1.15f, .06f, .55f), 0f, new Vector3(-1.15f, 1.06f, 1.55f));
            room.OpenSudoku();
            yield return Settle(8);
            Assert.IsTrue(room.Sudoku.IsOpen, "数独面板未打开");
            Snap(camera, "02_sudoku_open");
            Fill(room.Sudoku);
            yield return Settle(4);
            Assert.IsTrue(room.Sudoku.Solved);
            Snap(camera, "03_sudoku_solved");
            room.Sudoku.Close();
            yield return Settle(4);

            // 04 知识锁：三选一选项面。
            Pose(game, new Vector3(1.9f, .06f, 1.35f), 0f, new Vector3(1.9f, 1.1f, 2.3f));
            room.OpenLock();
            yield return Settle(8);
            Assert.IsTrue(room.Lock.IsOpen);
            Snap(camera, "04_knowledge_lock");
            room.Lock.Close();
            yield return Settle(4);

            // 05 可读报纸：纸面正文与滚动槽。
            Pose(game, new Vector3(-.35f, .06f, .7f), 0f, new Vector3(-.35f, .95f, 1.62f));
            room.OpenNote();
            yield return Settle(8);
            Assert.IsTrue(room.Note.IsOpen);
            Snap(camera, "05_readable_note");
            room.Note.Close();
            yield return Settle(4);

            // 06 结局漫画：分镜占位与字幕槽。播放器有 0.45s 淡入，批处理下按帧等只走了几十毫秒，要按真实时间等。
            Pose(game, new Vector3(4.35f, .06f, 3.6f), 90f, new Vector3(5.95f, 1.75f, 3.6f));
            room.OpenComic();
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(room.Comic.IsOpen);
            Snap(camera, "06_comic_page1");
            room.Comic.Next();
            room.Comic.Next();
            yield return new WaitForSecondsRealtime(.6f);
            Snap(camera, "07_comic_page3");
            room.Comic.Close();
            yield return Settle(4);

            Assert.IsTrue(game.Mode == GameplayMode.Explore, "关闭后应回到探索模式，实际 " + game.Mode);
            Debug.Log("[AlphaContent] shots -> " + Folder);
        }

        static void Fill(SudokuPuzzle puzzle)
        {
            const string answer = "1234341221434321";
            for (int i = 0; i < SudokuBoard.CellCount; i++)
            {
                if (puzzle.Board.IsGiven(i)) continue;
                puzzle.Select(i);
                puzzle.EnterDigit(answer[i] - '0');
            }
        }

        static void Pose(PrototypeGameManager game, Vector3 position, float yaw, Vector3 lookAt)
        {
            game.Player.Place(position, yaw);
            var view = game.Player.View.transform;
            Vector3 direction = lookAt - view.position;
            game.Player.RestoreLook(-Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg);
        }

        static IEnumerator Settle(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
        }

        static void Snap(Camera camera, string id)
        {
            Directory.CreateDirectory(Folder);
            const int width = 1920, height = 1080;
            var target = new RenderTexture(width, height, 24);
            var before = RenderTexture.active;
            var previous = camera.targetTexture;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = before;
                camera.targetTexture = previous;
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(target);
            }
            File.WriteAllText(Path.Combine(Folder, id + ".txt"),
                "AlphaContent shot " + id + "\nScene " + Scene + "\nUnity " + Application.unityVersion +
                "\n" + width + "x" + height + ", FOV " + camera.fieldOfView.ToString("F0") + ", eye height 1.5m, 暖点光 2 盏，无后期" + "\n" +
                "Player camera -> RenderTexture (uGUI ScreenSpace-Camera canvas included).");
            Debug.Log("[AlphaContent] CAPTURED " + id);
        }
    }
}
