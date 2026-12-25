using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    /// <summary>UI 截图巡检：把 uGUI 界面用玩家相机拍成 1920×1080，落 Logs/UIAudit/&lt;轮次&gt;/。
    /// uGUI 画布走 Screen Space - Camera，会进相机 RT——这是 IMGUI 做不到的（经验录 #40）。
    /// 相机→RenderTexture→ReadPixels，不用 ScreenCapture / WaitForEndOfFrame（批处理下会挂，经验录 #39）。
    /// 轮次：-uiAuditRound &lt;名&gt;（缺省 UIAudit_Dev）。</summary>
    public sealed class UIAuditCaptureTests
    {
        static string Arg(string name, string fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && System.Text.RegularExpressions.Regex.IsMatch(args[i + 1], @"\A[A-Za-z0-9_][A-Za-z0-9_-]*\z")
                ? args[i + 1] : fallback;
        }
        static string Round => Arg("-uiAuditRound", "UIAudit_Dev");
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/UIAudit", Round));

        [UnityTest, Timeout(180000)]
        public IEnumerator A_UIAudit_ArchivePages()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(10);
            var hud = game.GetComponent<ImmersiveHUD>();
            Assert.IsNotNull(hud.Pages, "档案界面尚未接 uGUI");
            game.SetMode(GameplayMode.Pause);
            yield return Settle(8);
            Snap(game.Player.View, "01_pause_dossier");
            game.SetMode(GameplayMode.Journal);
            yield return Settle(8);
            Snap(game.Player.View, "02_journal_empty");
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.UnlockPerspective(PerspectiveId.Archivist);
            game.SetMode(GameplayMode.VisionSelect);
            yield return Settle(8);
            Snap(game.Player.View, "03_vision_select");
            game.SetMode(GameplayMode.Explore);
            game.BeginDialogue("station_master");
            yield return Settle(8);
            Snap(game.Player.View, "04_dialogue");
            var dialogue = GameObject.Find("DialogueLine").GetComponent<Text>();
            string introduction = dialogue.text;
            Click(game.Player.View, "ContinueDialogue");
            yield return null;
            Assert.AreNotEqual(introduction, dialogue.text);
            Click(game.Player.View, "ContinueDialogue");
            yield return Settle(8);
            Assert.IsTrue(game.Experience.CanBorrow);
            Assert.AreEqual(game.Experience.DialogueLine, dialogue.text);
            Assert.IsNull(GameObject.Find("ContinueDialogue"), "授权时隐藏继续键");
            Snap(game.Player.View, "05_dialogue_consent");
            Click(game.Player.View, "Borrow");
            Assert.AreEqual(GameplayMode.Explore, game.Mode);

            var record = game.Experience.FindRecord("notice");
            game.Experience.AddEvidence(record);
            game.SetMode(GameplayMode.Journal);
            yield return Settle();
            Click(game.Player.View, "Tab_资料");
            yield return Settle();
            Assert.AreEqual(record.Body, GameObject.Find("RecordBody").GetComponent<Text>().text);
            Snap(game.Player.View, "06_journal_record");
        }

        static void Click(Camera camera, string name)
        {
            var control = GameObject.Find(name);
            Assert.IsNotNull(control, name);
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, control.transform.position),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, name);
            var target = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.AreSame(control, target, name);
        }

        static IEnumerator Settle(int frames = 8)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                if (Time.realtimeSinceStartup > deadline) break;
            }
        }

        static void Snap(Camera camera, string id)
        {
            Directory.CreateDirectory(Folder);
            bool compact = Arg("-uiAuditHeight", "1080") == "720";
            int width = compact ? 1280 : 1920;
            int height = compact ? 720 : 1080;
            var target = new RenderTexture(width, height, 24);
            var before = RenderTexture.active;
            var previousTarget = camera.targetTexture;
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
                camera.targetTexture = previousTarget;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
            File.WriteAllText(Path.Combine(Folder, id + ".txt"),
                "UI round " + Round + "\nScene " + SceneManager.GetActiveScene().name + "\nUnity " + Application.unityVersion +
                $"\n{width}x{height}, FOV " + camera.fieldOfView.ToString("F0") + "\nPlayer camera -> RenderTexture (uGUI ScreenSpace-Camera canvas included).");
            Debug.Log("[UIAudit] CAPTURED " + id + " -> " + Folder);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Z_UIAudit_ExploreHud()
        {
            const string scene = "Town_MVD_V03";
            Assert.IsTrue(Application.CanStreamedLevelBeLoaded(scene), "构建场景列表缺 " + scene);
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game, "找不到 PrototypeGameManager");
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(20);

            var hud = game.GetComponent<ImmersiveHUD>();
            Assert.IsNotNull(hud, "V03 缺 ImmersiveHUD（先跑 Wire Gameplay）");
            var explore = hud.Explore;
            Assert.IsNotNull(explore, "V03 的 ImmersiveHUD.Explore 为空（先跑 Tools/Group 9/P1/Wire UI）");
            var camera = game.Player.View;
            Assert.IsNotNull(camera, "玩家相机未连");

            var canvas = explore.transform.Find("ExploreHud");
            var identity = canvas.Find("PlateText").GetComponent<Text>();
            Assert.That(identity.font.name, Does.Contain("NotoSerifSC"), "探索界面应使用随工程交付的字体");
            // ① 开局：自己的视野与系统消息。
            game.SetMode(GameplayMode.Explore);
            yield return Settle();
            Assert.IsFalse(identity.gameObject.activeSelf, "常态无需显示身份铭牌");
            Snap(camera, "10_explore_own");

            // ② 借眼态：换成站长的眼睛 → 准星重影 + 铭牌电弧青
            game.UnlockPerspective(PerspectiveId.StationMaster);
            game.CommitPerspective(PerspectiveId.StationMaster);
            yield return Settle();
            Assert.IsTrue(identity.gameObject.activeSelf);
            StringAssert.Contains("老站长", identity.text);
            Snap(camera, "11_explore_borrowed");

            // ③ 交互提示条：先确认玩家确实瞄准了可交互的书店门，再拍提示完全显示的画面。
            game.CommitPerspective(PerspectiveId.Reality);
            var interactor = explore.Experience.Interactor;
            var leaf = explore.Experience.BookDoor.LeafCollider;
            var door = leaf.GetComponent<SceneInteraction>();
            Assert.IsNotNull(door, "书店门缺少交互组件");
            Vector3 center = leaf.bounds.center;
            game.Player.Place(new Vector3(center.x, 0, center.z - 2.5f), 0f);
            Vector3 direction = center - camera.transform.position;
            game.Player.RestoreLook(-Mathf.Atan2(direction.y, direction.z) * Mathf.Rad2Deg);
            yield return null;
            Assert.IsTrue(interactor.Scan(), "巡检机位必须在交互距离内并瞄准书店门");
            Assert.AreSame(door, interactor.Target, "巡检机位瞄准的对象应为书店门");
            var prompt = explore.transform.Find("ExploreHud/PromptText").GetComponent<Text>();
            yield return new WaitForSecondsRealtime(.35f);
            StringAssert.Contains(door.Prompt, prompt.text);
            foreach (char glyph in door.Prompt)
                Assert.IsTrue(prompt.font.HasCharacter(glyph), "随工程交付的字体缺少提示字形 " + glyph);
            Assert.GreaterOrEqual(prompt.color.a, .95f, "交互提示应已完全淡入");
            Snap(camera, "12_explore_prompt");

            // ④ 站台：看向老站长（现在是真人形）——顺便验"空壳站长"已解决
            game.Player.Place(new Vector3(-64f, 0, 4.5f), 0f);
            yield return Settle(30);
            Snap(camera, "13_station_master");

            // ⑤ 使用固定街对面机位对照书店雨棚、铺地和道具，复拍同机位借眼状态。
            game.Player.Place(new Vector3(-47.5f, 0, 5.6f), 0f);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.LessOrEqual(prompt.color.a, .05f, "离开交互范围后，提示应淡出");
            Snap(camera, "14_bookshop_street");
            game.CommitPerspective(PerspectiveId.StationMaster);
            yield return Settle(30);
            Snap(camera, "15_bookshop_borrowed");

            game.CommitPerspective(PerspectiveId.Reality);
            game.Player.Place(new Vector3(-44.8f, 0, 7.2f), -52f);
            game.Player.RestoreLook(-4f);
            yield return new WaitForSecondsRealtime(.35f);
            Snap(camera, "16_bookshop_oblique");

            // 旅馆保持裸眼，从进门侧和床边各看一次。用实际玩家相机复查定机位首帧的材质异常。
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, game.MessageUntil - Time.unscaledTime));
            foreach (var shot in new[]
            {
                (id: "17_hotel_room", feet: new Vector3(-36.30f, 3.6f, -19.00f), target: new Vector3(-39.3f, 4.75f, -17.2f)),
                (id: "18_hotel_bedside", feet: new Vector3(-36.85f, 3.6f, -17.05f), target: new Vector3(-39.6f, 4.21f, -18.05f))
            })
            {
                Vector3 directionToRoom = shot.target - shot.feet;
                float yaw = Mathf.Atan2(directionToRoom.x, directionToRoom.z) * Mathf.Rad2Deg;
                game.Player.Place(shot.feet, yaw);
                game.Player.RestoreLook(-Mathf.Atan2(shot.target.y - camera.transform.position.y,
                    new Vector2(directionToRoom.x, directionToRoom.z).magnitude) * Mathf.Rad2Deg);
                yield return Settle(20);
                Snap(camera, shot.id);
            }
        }
    }
}
