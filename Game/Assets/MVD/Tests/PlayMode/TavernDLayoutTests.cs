using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>
    /// v10 D 布局的通行与站位（T1003/T1004）：进门口→吧台交谈点→钢琴→西墙卡座→回门口，全程真实角色行走；
    /// 另查琴位锚点、柜台交谈点、观察者站位（TavernDoor 门口）不被家具吞掉。
    /// 厅内坐标：原点在室内地面左前内角，X 向右、Z 深处；世界 = 厅内 + (4, −4.4)。
    /// </summary>
    public sealed class TavernDLayoutTests
    {
        const float BarY = -2.7f;
        const string Scene = "Town";
        static readonly List<string> Hits = new List<string>();

        static Vector3 W(float x, float y, float z) => new Vector3(x + 4f, BarY + y, z - 4.4f);

        sealed class HitReporter : MonoBehaviour
        {
            public void OnControllerColliderHit(ControllerColliderHit hit)
            {
                var p = hit.point;
                Hits.Add($"HIT {hit.collider.name} @ ({p.x:F2},{p.y:F2},{p.z:F2})");
                if (Hits.Count > 200) Hits.RemoveRange(0, 100);
            }
        }

        [UnitySetUp]
        public IEnumerator Enter()
        {
            Hits.Clear();
            yield return SceneManager.LoadSceneAsync(Scene);
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.That(game, Is.Not.Null, "RuntimeManagers 缺失");
            Assert.That(game.Player, Is.Not.Null, "Player 缺失");
            game.SetMode(GameplayMode.Explore);
            game.Player.enabled = false;                 // 只用 MoveInput 驱动
            game.Player.gameObject.AddComponent<HitReporter>();
        }

        [UnityTest]
        public IEnumerator WalksTheWholeTavernFloorPlan()
        {
            var player = Object.FindAnyObjectByType<PrototypeGameManager>().Player;
            Place(player, W(6f, 0f, 1.2f), W(6f, 0f, 4.4f));
            yield return null;
            Assert.That(player.transform.position.y, Is.EqualTo(BarY).Within(.15f), "放在酒馆地板上应站在 −2.7");

            // 路线与 Tools 里 route.py 在 colliders.csv 自由网格上算出来的一致（0.22 m 胶囊，格点留 0.1 m）。
            yield return Walk(player, W(6f, 0f, 2.8f));
            yield return Walk(player, W(7.7f, 0f, 4.5f));
            yield return Walk(player, W(8.0f, 0f, 5.1f));
            yield return Walk(player, W(8.56f, 0f, 5.26f));
            var talk = GameObject.Find("Anchor_CounterTalk");
            Assert.That(talk, Is.Not.Null, "缺柜台交谈锚点 Anchor_CounterTalk");
            Assert.That(Distance2(player.transform.position, talk.transform.position), Is.LessThan(.6f),
                "玩家应走到柜台交谈点");

            yield return Walk(player, W(8.6f, 0f, 6.8f));
            yield return Walk(player, W(8.5f, 0f, 7.15f));
            yield return Walk(player, W(7.1f, 0f, 7.2f));
            yield return Walk(player, W(5.5f, 0f, 5.6f));
            yield return Walk(player, W(3.9f, 0f, 5.4f));
            yield return Walk(player, W(2.3f, 0f, 4.4f));
            yield return Walk(player, W(4.0f, 0f, 2.7f));
            yield return Walk(player, W(5.6f, 0f, 1.6f));
            yield return Walk(player, W(6f, 0f, 1.2f));
            Assert.That(player.transform.position.y, Is.EqualTo(BarY).Within(.15f), "全程不应离开酒馆地面");
            Debug.Log($"[TavernD] 通行路线走完，记录碰撞 {Hits.Count} 条");
        }

        [UnityTest]
        public IEnumerator GlassFeetRestOnPairedRails()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaContentTests.FinishNarrative(flow);
            yield return new WaitForSecondsRealtime(flow.Story.FadeInSeconds * 1.3f + .2f);
            Assert.LessOrEqual(flow.Story.Dialogue.Hud.Fade, .001f);
            var view = flow.Player.View;
            foreach (var name in new[] { "GlassRackA", "GlassRackB" })
            {
                var rack = GameObject.Find(name).transform;
                var cups = rack.Cast<Transform>().Where(t => t.name == "pub_coupe" || t.name == "pub_wine_glass").ToArray();
                Assert.AreEqual(4, cups.Length);
                for (int i = 0; i < cups.Length; i++)
                {
                    var bounds = cups[i].GetComponent<Renderer>().bounds;
                    var a = rack.Find($"Stem guides/Runner {i} -1").GetComponent<Renderer>().bounds;
                    var b = rack.Find($"Stem guides/Runner {i} 1").GetComponent<Renderer>().bounds;
                    var delta = bounds.center - (a.center + b.center) * .5f;
                    Assert.That(Vector3.ProjectOnPlane(delta, Vector3.up).magnitude, Is.LessThan(.002f));
                    Assert.That(bounds.max.y - a.max.y, Is.InRange(.002f, .009f));
                    Assert.That(a.max.y, Is.EqualTo(b.max.y).Within(.001f));
                }
                var target = rack.position - Vector3.up * .095f;
                view.transform.SetPositionAndRotation(target - rack.forward * 1.03f - Vector3.up * .38f,
                    Quaternion.LookRotation(rack.forward * 1.03f + Vector3.up * .38f));
                RotaryPhonePlayTests.Capture(view, name + ".png");
            }
            var facades = GameObject.Find("AlphaTownEdge").transform.Cast<Transform>()
                .Where(t => t.Find("ShopFascia")).ToArray();
            Assert.AreEqual(14, facades.Length);
            foreach (var facade in facades)
            {
                var trim = facade.Find("Shop joinery");
                Assert.IsNotNull(trim.Find("Rainwater pipe"));
                Assert.IsEmpty(trim.GetComponentsInChildren<Collider>());
            }
            var door = facades.Single(t => t.name == "Edge_S3").Find("DoorLeaf");
            var eye = door.position + new Vector3(-2f, .46f, 3.8f);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(door.position + Vector3.up * .64f - eye));
            RotaryPhonePlayTests.Capture(view, "Shopfront.png");
        }

        [UnityTest]
        public IEnumerator DiningSeatsHaveEvenGapsAndARealAisle()
        {
            var player = Object.FindAnyObjectByType<PrototypeGameManager>().Player;
            var interior = GameObject.Find("P0_BasementBar").transform.Find("TavernInterior");
            var layout = interior.Find("TavernD");
            Bounds BoundsOf(Transform item)
            {
                var renderers = item.GetComponentsInChildren<MeshRenderer>().Where(renderer => renderer.enabled).ToArray();
                Assert.That(renderers, Is.Not.Empty, item.name);
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                return bounds;
            }
            float Gap(Bounds first, Bounds second) => Mathf.Max(
                Mathf.Max(first.min.x - second.max.x, second.min.x - first.max.x),
                Mathf.Max(first.min.z - second.max.z, second.min.z - first.max.z));

            var westChairs = interior.Cast<Transform>().Where(item => item.name == "pub_chair").Select(BoundsOf).ToArray();
            foreach (var name in new[] { "Booth_W_STable", "Booth_W_NTable" })
            {
                var table = BoundsOf(interior.Find(name));
                var oppositeChair = westChairs.OrderBy(chair => Mathf.Abs(chair.center.z - table.center.z)).First();
                Assert.That(Gap(table, oppositeChair), Is.EqualTo(.24f).Within(.015f), name);
            }

            var round = BoundsOf(layout.Find("Table TA03"));
            var square = BoundsOf(layout.Find("Table TA04"));
            var diningChairs = layout.Cast<Transform>().Where(item => item.name.StartsWith("Chair CH")).Select(BoundsOf).ToArray();
            Assert.That(diningChairs.Length, Is.EqualTo(7));
            foreach (var chair in diningChairs)
                Assert.That(Mathf.Min(Gap(round, chair), Gap(square, chair)), Is.EqualTo(.24f).Within(.015f), chair.center.ToString());

            var snug = BoundsOf(layout.Find("SnugTable"));
            var snugChair = BoundsOf(layout.Find("pub_chair"));
            Assert.That(westChairs.Min(chair => Gap(chair, snugChair)), Is.GreaterThanOrEqualTo(.12f),
                "僻座椅与西墙卡座椅之间须有间隔");
            var lounge = BoundsOf(layout.Find("Table TA01"));
            foreach (var table in new[] { round, square, snug, lounge })
                Assert.That(table.max.y - BarY, Is.InRange(.73f, .79f), table.center.ToString());
            var booth = layout.Find("BoothBO01");
            Assert.That(booth.GetComponent<BoxCollider>(), Is.Null, "卡座空隙不应被整块碰撞盒封住");
            Assert.That(booth.GetComponentsInChildren<MeshCollider>(), Is.Not.Empty);

            var besideSnug = diningChairs.Where(chair => chair.center.x < square.center.x)
                .OrderBy(chair => Mathf.Abs(chair.center.z - square.center.z)).First();
            float aisleWidth = besideSnug.min.x - snug.max.x;
            var capsule = player.GetComponent<CharacterController>();
            Assert.That(aisleWidth, Is.GreaterThanOrEqualTo(capsule.radius * 2f + .04f), "僻座桌与方桌西椅之间的净通道");
            Vector3 aisle = new Vector3((besideSnug.min.x + snug.max.x) * .5f, BarY, square.center.z);
            aisle.x = Mathf.Max(aisle.x, snug.max.x + capsule.radius + .01f);
            // 走这段前先把可能自动触发的剧情对话走完，否则模式是 Dialogue，MoveInput 不动。
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            yield return AlphaContentTests.FinishNarrative(flow);
            player.Game.SetMode(GameplayMode.Explore);
            Place(player, aisle + Vector3.forward * .55f, aisle);
            yield return null;
            yield return Walk(player, aisle);

            Place(player, W(2.38f, 0f, 3.20f), W(2.38f, 0f, 4.4f));
            yield return null;
            yield return Walk(player, W(2.38f, 0f, 4.4f));
            yield return Walk(player, W(1.92f, 0f, 4.4f));
            Assert.That(player.transform.position.y, Is.EqualTo(BarY).Within(.12f));
        }

        [UnityTest]
        public IEnumerator PianoAndPaperAnchorsAreUsable()
        {
            var piano = Object.FindObjectsByType<UprightPiano>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            Assert.That(piano, Is.Not.Null, "酒馆应有一架立式钢琴");
            var benchNode = piano.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Bench");
            Assert.That(benchNode, Is.Not.Null, "琴凳物体应叫 Bench");
            var bench = benchNode.GetComponentInChildren<Renderer>(true);
            Assert.That(bench, Is.Not.Null, "琴凳应有网格");
            foreach (var name in new[] { "Anchor_Piano", "Anchor_PianoExit" })
            {
                var anchor = piano.transform.Find(name) ?? GameObject.Find(name)?.transform;
                Assert.That(anchor, Is.Not.Null, "缺琴位锚点 " + name);
                AssertFree(anchor.position, name);
            }
            var seat = piano.transform.Find("Anchor_PianoSeat") ?? GameObject.Find("Anchor_PianoSeat")?.transform;
            Assert.That(seat, Is.Not.Null, "缺琴凳锚点 Anchor_PianoSeat");
            bool onBench = Physics.Raycast(seat.position + Vector3.up * .5f, Vector3.down, out var below, 1.2f, ~0, QueryTriggerInteraction.Ignore);
            Assert.That(onBench && below.collider.name == "Bench", Is.True,
                "琴凳锚点正下方应是琴凳，实际是 " + (onBench ? below.collider.name : "空"));
            // 坐着时只需要座位上方 0.95 m 净空（站着才是 1.6 m）；酒馆净高 2.5 m。
            AssertFree(seat.position + Vector3.up * .1f, "Anchor_PianoSeat（坐姿空间）", .95f);

            var paper = GameObject.Find("Anchor_Newspaper");
            Assert.That(paper, Is.Not.Null, "缺报纸锚点 Anchor_Newspaper");
            var sudoku = GameObject.Find("Alpha_NewspaperSudoku");
            Assert.That(sudoku, Is.Not.Null, "缺报纸数独交互体");
            Assert.That(Distance2(sudoku.transform.position, paper.transform.position), Is.LessThan(.05f),
                "数独交互体应贴在报纸锚点上");
            Assert.That(paper.transform.position.y, Is.InRange(BarY + 1.03f, BarY + 1.09f), "报纸应在吧台台面上（1.05 m）");
            var talk = GameObject.Find("Anchor_CounterTalk");
            Assert.That(talk, Is.Not.Null, "缺柜台交谈锚点");
            Assert.That(Distance2(talk.transform.position, paper.transform.position), Is.InRange(.8f, 2.2f),
                "交谈点应站在报纸可读的范围内");
            yield return null;
        }

        [UnityTest]
        public IEnumerator IntegratedPianoMapsAndPlaysAll88Keys()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            Assert.That(flow, Is.Not.Null);
            var piano = flow.PianoPractice.Piano;
            Assert.That(piano.IsReady, Is.True);
            var front = piano.transform.Find("Model/Bench").position - piano.transform.position;
            front = Vector3.ProjectOnPlane(front, Vector3.up).normalized;
            var keys = new HashSet<Transform>();
            var pressed = new List<int>();
            void Record(int midi, double dspTime) => pressed.Add(midi);
            piano.ManualNotePressed += Record;
            Physics.SyncTransforms();
            try
            {
                for (int midi = 21; midi <= 108; midi++)
                {
                    var key = piano.Key(midi);
                    Assert.That(keys.Add(key), Is.True, $"MIDI {midi} 重复指向同一琴键");
                    Assert.That(key.name, Is.EqualTo($"Key_{midi:000}"));
                    var collider = key.GetComponent<BoxCollider>();
                    Assert.That(collider.enabled, Is.True, key.name);
                    var bounds = collider.bounds;
                    bool black = midi % 12 is 1 or 3 or 6 or 8 or 10;
                    float halfDepth = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z)));
                    var tip = bounds.center + front * (black ? 0f : halfDepth * .7f);
                    tip.y = bounds.max.y + .2f;
                    Assert.That(piano.TryHit(new Ray(tip, Vector3.down), out int hit), Is.True, key.name);
                    Assert.That(hit, Is.EqualTo(midi), key.name);

                    piano.Press(hit, UprightPiano.InputSource.Pointer);
                    Assert.That(piano.IsPressed(midi), Is.True, key.name);
                    piano.Release(hit, UprightPiano.InputSource.Pointer);
                    Assert.That(piano.IsPressed(midi), Is.False, key.name);
                }
                Assert.That(pressed, Is.EqualTo(Enumerable.Range(21, 88)));
                Assert.That(() => piano.Key(20), Throws.TypeOf<System.ArgumentOutOfRangeException>());
                Assert.That(() => piano.Key(109), Throws.TypeOf<System.ArgumentOutOfRangeException>());
            }
            finally
            {
                piano.ManualNotePressed -= Record;
                piano.StopPerformance();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PianoViewSeatsTheCameraAndKeepsAll88KeysInFrame()
        {
            var flow = Object.FindAnyObjectByType<AlphaMainlineFlow>();
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var piano = flow.PianoPractice.Piano;
            var story = Object.FindAnyObjectByType<AlphaStoryDirector>();
            for (int frame = 0; frame < 240 && !story.Dialogue.IsPlaying; frame++) yield return null;
            if (story.Dialogue.IsPlaying) flow.Input.Pop();
            yield return new WaitForSecondsRealtime(.6f);
            game.SetMode(GameplayMode.Explore);
            float originalFov = game.Player.View.fieldOfView;
            Vector3 original = game.Player.View.transform.position;
            var otherVoices = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(s => !s.transform.IsChildOf(piano.transform) && !flow.PianoPractice.BassChallenge.OwnsAudio(s))
                .Select(s => new { Source = s, Muted = s.mute }).ToArray();
            Assert.That(otherVoices.Any(v => !v.Muted), Is.True, "钢琴外应有可用于验证的未静音声源");
            flow.UsePiano();
            yield return null;
            yield return null;
            Assert.That(flow.Input.TopOwner, Is.EqualTo("piano"), "E 入口应进入钢琴近景");
            Assert.That(otherVoices.All(v => v.Source == null || v.Source.mute), Is.True,
                "正式主线弹琴时所有非钢琴声源应被静音");
            yield return new WaitForSecondsRealtime(.55f);
            var view = game.Player.View;
            Assert.That(Physics.CheckSphere(view.transform.position, .075f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore), Is.False, "相机不应卡在琴体/家具/墙体里");
            int framed = 0;
            for (int midi = UprightPiano.FirstNote; midi < UprightPiano.FirstNote + UprightPiano.KeyCount; midi++)
            {
                Vector3 point = view.WorldToViewportPoint(piano.Key(midi).position);
                Assert.That(point.z, Is.GreaterThan(0f), $"MIDI {midi} 应在相机前方");
                if (point.x > .02f && point.x < .98f && point.y > .02f && point.y < .98f) framed++;
            }
            Assert.That(framed, Is.GreaterThanOrEqualTo(86), "88 个键应基本都在画面里（允许两端各 1 个在安全边内）");
            {
                var folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/VisualAudit/PianoView"));
                System.IO.Directory.CreateDirectory(folder);
                var target = RenderTexture.GetTemporary(1920, 1080, 24);
                var previous = view.targetTexture;
                var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                try
                {
                    view.targetTexture = target;
                    Canvas.ForceUpdateCanvases();
                    view.Render(); view.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    image.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "piano-view.png"), image.EncodeToPNG());
                }
                finally
                {
                    view.targetTexture = previous;
                    RenderTexture.active = null;
                    RenderTexture.ReleaseTemporary(target);
                    Object.Destroy(image);
                }
            }
            flow.Input.Pop();
            yield return null;
            Assert.That(otherVoices.All(v => v.Source == null || v.Source.mute == v.Muted), Is.True,
                "离开钢琴后应恢复各声源原来的静音状态");
            Assert.That(Vector3.Distance(original, view.transform.position), Is.LessThan(.001f), "退出后相机应回到原位");
            Assert.That(view.fieldOfView, Is.EqualTo(originalFov).Within(.01f));
        }

        [UnityTest]
        public IEnumerator BasementCeilingShieldsTheHallFromTheSky()
        {
            var hall = GameObject.Find("P0_BasementBar").transform;
            var leaking = new List<Vector3>();
            var roof = hall.GetComponentsInChildren<MeshRenderer>()
                .Where(renderer => renderer.name == "Ceiling" || renderer.name.StartsWith("CeilingSide"))
                .Where(renderer => renderer.enabled && renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off)
                .Select(renderer => renderer.GetComponent<Collider>()).Where(shape => shape).ToArray();
            Assert.That(roof.Length, Is.GreaterThan(0));
            float ceilingBottom = hall.Find("Ceiling").GetComponent<Collider>().bounds.min.y;
            foreach (var name in new[] { "Ground_SW", "Ground_SE", "Ground_ApronN" })
            {
                var slab = GameObject.Find(name).GetComponent<Collider>();
                Assert.That(slab.bounds.min.y, Is.GreaterThan(ceilingBottom), name + " 的底面穿进了酒馆");
                Assert.That(slab.bounds.max.y, Is.EqualTo(0f).Within(.01f), name + " 的街面高程不可变化");
            }
            for (int row = 0; row <= 32; row++)
            for (int column = 0; column <= 44; column++)
            {
                var point = W(.25f + column * .26f, 2.24f, .16f + row * .26f);
                // 梯井中轴是露天入口，室内顶板必须盖住梯井两侧及其后方。
                if (point.z < -3.46f && Mathf.Abs(point.x - 10f) < .91f) continue;
                var ray = new Ray(point, Vector3.up);
                if (!roof.Any(panel => panel.Raycast(ray, out _, 1f))) leaking.Add(point);
            }
            Assert.That(leaking, Is.Empty, $"顶板漏缝 {leaking.Count} 处，前八处：{string.Join(", ", leaking.Take(8))}");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ObserverSpotInFrontOfTheDoorIsClear()
        {
            var door = Object.FindAnyObjectByType<TavernDoor>();
            Assert.That(door, Is.Not.Null, "缺 TavernDoor");
            // 观察者站位：门口内 1.85 m、离地 4 cm（TavernDoor 本地坐标），与 AlphaObserverTests 用的是同一个点。
            var spot = door.transform.TransformPoint(new Vector3(0f, .04f, 1.85f));
            AssertFree(spot, "门口观察站位");
            yield return null;
        }

        /// <summary>胶囊 0.24 m 半径、从 footing 往上 1.6 m 不能碰到不透明碰撞（台面、家具、墙）。</summary>
        static void AssertFree(Vector3 footing, string what, float height = 1.6f)
        {
            var blocked = Physics.OverlapCapsule(footing + Vector3.up * .1f, footing + Vector3.up * height, .24f)
                .Where(c => !c.isTrigger && c.bounds.max.y > footing.y + .3f && c.bounds.min.y < footing.y + height + .1f)
                .Select(c => c.name).Distinct().ToArray();
            Assert.That(blocked, Is.Empty, what + " 站不进去：" + string.Join("; ", blocked));
        }

        static IEnumerator Walk(FirstPersonController player, Vector3 target)
        {
            const float step = 1f / 60f;
            var start = player.transform.position;
            var flat = new Vector2(target.x - start.x, target.z - start.z);
            if (flat.sqrMagnitude > .02f)
                player.transform.rotation = Quaternion.LookRotation(new Vector3(flat.x, 0f, flat.y));
            for (int frame = 0; frame < 900; frame++)
            {
                var position = player.transform.position;
                var delta = new Vector2(target.x - position.x, target.z - position.z);
                if (delta.magnitude <= .09f) yield break;
                var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                player.MoveInput(new Vector2(local.x, local.z), step);
                yield return null;
            }
            int take = Mathf.Min(4, Hits.Count);
            Assert.Fail($"未到达 ({target.x:F2},{target.z:F2})，实际脚点 {player.transform.position:F3}。最近碰撞：" +
                        string.Join("\n", Hits.Skip(Hits.Count - take)));
        }

        static void Place(FirstPersonController player, Vector3 position, Vector3 lookAt)
        {
            var eye = position + Vector3.up * 1.65f;
            var dir = lookAt - eye;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            player.Place(position, yaw);
            player.RestoreLook(pitch);
            Physics.SyncTransforms();
        }

        static float Distance2(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
