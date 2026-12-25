using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>#15/#9：LayoutB 开局与恢复验证。坐标不在此硬编码——以场景里 <see cref="PrototypeGameManager"/>
    /// 的配置为准（生成器写入），这样同时验证了「生成器确实把锚点写进了场景」。
    /// 走动用真实 CharacterController（不只断言 Position）。</summary>
    public sealed class LayoutBRecoveryTests
    {
        const float Step = 1f / 60f;
        static readonly System.Collections.Generic.List<string> HitLog = new System.Collections.Generic.List<string>();

        sealed class HitReporter : MonoBehaviour
        {
            public void OnControllerColliderHit(ControllerColliderHit hit)
            {
                var p = hit.point;
                string line = $"HIT {hit.collider.name} @ ({p.x:F2},{p.y:F2},{p.z:F2})";
                if (HitLog.Count == 0 || HitLog[HitLog.Count - 1] != line) HitLog.Add(line);
            }
        }

        [UnityTest]
        public IEnumerator LoadsAtConfiguredSpawnAndRecoversInsideMap()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.That(game, Is.Not.Null, "RuntimeManagers 缺失");
            Assert.That(game.WorldOnly, Is.True, "LayoutB 必须是 WorldOnly 场景");

            var player = game.Player;
            Assert.That(player, Is.Not.Null);
            var spawn = game.RespawnPoint;
            var fallSafe = game.FallSafePoint;

            // 配置本身的合理性：两个锚点都必须在本图地面范围内（旧灰盒默认值 -230/-160 是图外）。
            foreach (var (name, point) in new[] { ("RespawnPoint", spawn), ("FallSafePoint", fallSafe) })
            {
                Assert.That(point.x, Is.InRange(-45f, 65f), name + ".x 应在本图范围内");
                Assert.That(point.z, Is.InRange(-20f, 50f), name + ".z 应在本图范围内");
            }
            Assert.That(spawn.y, Is.EqualTo(3.6f).Within(.3f), "出生点应在旅馆二楼地板高度");

            // 正常加载后玩家就在出生位（Start 不调用 Place）。
            Assert.That(Vector3.Distance(player.transform.position, spawn), Is.LessThan(0.01f),
                "正常加载后玩家应在配置的出生位");

            // 出生视角实拍：不经 LookAt，就是玩家睁眼看到的第一帧。
            var evidence = System.IO.Path.Combine(Application.dataPath, "../Logs/VisualAudit/LayoutB",
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-recovery");
            System.IO.Directory.CreateDirectory(evidence);
            Snap(player.GetComponentInChildren<Camera>(), evidence, "01-spawn-view.png");
            var window = GameObject.Find("ArtOverrides/LayoutB/Hotel_S_Window");
            var sash = GameObject.Find("Hotel room sash assembly/HotelInteriorSash");
            Assert.That(sash, Is.Not.Null, "LayoutB 房内应复用可独立编辑的提拉窗");
            Assert.That(sash.GetComponentsInChildren<Renderer>().Length, Is.GreaterThan(5));
            var upperGlass = System.Array.Find(sash.GetComponentsInChildren<Renderer>(),
                part => part.name == "GEO-UpperGlass");
            Assert.That(upperGlass.sharedMaterial.name,
                Is.EqualTo("P1_LayoutB_HotelGlass"), "新窗的玻璃调校应局限在 LayoutB");
            Assert.That(window.GetComponent<MeshRenderer>().enabled, Is.False, "由真正窗扇接替玻璃占位");
            Assert.That(window.GetComponent<Collider>().enabled, Is.True, "原窗洞碰撞保持有效");
            var frontage = window.transform.parent.Find("HotelFrontage");
            Assert.That(frontage, Is.Not.Null);
            Assert.That(frontage.GetComponentsInChildren<Collider>(), Is.Empty, "立面沿用旧墙和洞口的碰撞");
            var surfaces = frontage.GetComponentsInChildren<MeshRenderer>();
            foreach (string part in new[] { "GEO-Brick", "GEO-Stone" })
            {
                var surface = System.Array.Find(surfaces, renderer => renderer.name == part).sharedMaterial;
                var mask = (Texture2D)surface.GetTexture("_MetallicGlossMap");
                Assert.That(mask, Is.Not.Null);
                Assert.That(mask.isDataSRGB, Is.False, "数值贴图使用线性采样");
                Assert.That(surface.GetTexture("_OcclusionMap"), Is.SameAs(mask));
                Assert.That(surface.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), Is.True);
                Assert.That(surface.IsKeywordEnabled("_OCCLUSIONMAP"), Is.True);
            }
            var roof = System.Array.Find(surfaces, renderer => renderer.name == "GEO-Zinc").sharedMaterial;
            Assert.That(roof.GetFloat("_Metallic"), Is.EqualTo(1f));
            Assert.That(roof.GetTexture("_BumpMap"), Is.Null, "锌屋面不采样墙体法线");
            var lamp = window.transform.parent.Find("Hotel door street lantern");
            var lampCollision = lamp.GetComponentsInChildren<MeshCollider>();
            Assert.That(lampCollision, Is.Not.Empty);
            foreach (var element in lampCollision)
                Assert.That(element.sharedMesh, Is.SameAs(element.GetComponent<MeshFilter>().sharedMesh));
            var oldPole = window.transform.parent.Find("Lamp_HotelDoor_Pole");
            Assert.That(oldPole.GetComponent<Collider>().enabled, Is.False);
            var outside = window.transform.position + Vector3.back * .8f;
            Assert.That(Physics.Raycast(outside, Vector3.forward, out var hit, 1f), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(window), "从街上对准窗洞时应先碰到同一扇窗");
            Assert.That(Physics.Raycast(new Vector3(-10.61f, outside.y, outside.z), Vector3.forward, out hit, 1f), Is.True);
            Assert.That(hit.collider.gameObject, Is.SameAs(window), "原门楣不应挡住窗洞的左侧");
            Assert.That(Physics.Raycast(new Vector3(-10.55f, 1f, outside.z), Vector3.forward, 1.2f), Is.False,
                "入口右侧的净宽不能被原占位墙占用");
            Assert.That(GameObject.Find("Hotel window surround/Timber window stool"), Is.Not.Null);
            var southWall = GameObject.Find("ArtOverrides/LayoutB/Hotel_RoomS_W").GetComponent<Renderer>();
            var lining = GameObject.Find("Wainscot_South_W/RaisedPanel").GetComponent<Renderer>();
            Assert.That(lining.bounds.center.z, Is.GreaterThan(southWall.bounds.max.z), "板心应露出在墙面内侧");
            var runner = GameObject.Find("Bedside wool runner");
            Assert.That(runner.GetComponentsInChildren<Collider>(), Is.Empty, "织毯不应绊住玩家");
            Snap(player.GetComponentInChildren<Camera>(), evidence, "04-window-from-room.png",
                window.transform.position + Vector3.up * .10f);

            // 真实走动：出生 → 房门 → 西走道 → 折返回出生点（#9：别只断言 Position）。
            game.SetMode(GameplayMode.Explore);
            // 隔离驱动（PR65 复审）：禁用 FirstPersonController.Update 的输入处理。
            player.enabled = false;
            player.gameObject.AddComponent<HitReporter>();
            HitLog.Clear();
            yield return Walk(player, new Vector2(-8.4f, 1.6f));
            yield return Walk(player, new Vector2(-6.6f, 1.6f));
            Assert.That(player.transform.position.y, Is.EqualTo(spawn.y).Within(.15f), "穿门到走道后仍在二楼，没有掉下梯井");
            Snap(player.GetComponentInChildren<Camera>(), evidence, "02-corridor-view.png");
            yield return Walk(player, new Vector2(-9.8f, 1.65f));
            Assert.That(Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z), new Vector2(spawn.x, spawn.z)),
                Is.LessThan(0.15f), "应能折返回出生点");
            Snap(player.GetComponentInChildren<Camera>(), evidence, "03-back-in-room.png");

            // 主动跌落：Update 检测 y < -6 触发 FallReset，必须落到配置的 FallSafePoint。
            player.transform.position = new Vector3(20f, -7f, 10f);
            yield return null;
            yield return null;
            Assert.That(player.transform.position.y, Is.GreaterThan(0f), "跌落后必须恢复到安全地面之上");
            Assert.That(Vector3.Distance(player.transform.position, fallSafe), Is.LessThan(0.05f),
                "跌落恢复点 = 场景配置的 FallSafePoint");
            Assert.That(Physics.Raycast(new Vector3(fallSafe.x, fallSafe.y + .5f, fallSafe.z), Vector3.down, 2f), Is.True,
                "FallSafePoint 脚下必须有实地——否则恢复后会再次跌落");

            // 重新开始：ResetDemo 落回出生点。
            game.ResetDemo();
            yield return null;
            Assert.That(Vector3.Distance(player.transform.position, spawn), Is.LessThan(0.01f),
                "重新开始 = 房内出生（RespawnPoint）");
        }

        static IEnumerator Walk(FirstPersonController player, Vector2 target)
        {
            var start = player.transform.position;
            var dir0 = target - new Vector2(start.x, start.z);
            if (dir0.sqrMagnitude > .02f)
                player.transform.rotation = Quaternion.LookRotation(new Vector3(dir0.x, 0, dir0.y));
            for (int frame = 0; frame < 900; frame++)
            {
                var position = player.transform.position;
                var delta = target - new Vector2(position.x, position.z);
                if (delta.magnitude <= .12f) yield break;
                var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                player.MoveInput(new Vector2(local.x, local.z), Step);
                yield return null;
            }
            int take = System.Math.Min(4, HitLog.Count);
            var recent = take > 0 ? HitLog.GetRange(HitLog.Count - take, take) : new System.Collections.Generic.List<string> { "（无）" };
            Assert.Fail($"未到达 {target:F2}，实际脚点 {player.transform.position:F3}。最近碰撞：" + System.Environment.NewLine +
                        string.Join(System.Environment.NewLine, recent));
        }

        /// <summary>拍玩家当前视角，不转动相机（真实第一帧）。</summary>
        static void Snap(Camera view, string folder, string file) => Snap(view, folder, file, view.transform.position + view.transform.forward);

        static void Snap(Camera view, string folder, string file, Vector3 look)
        {
            var previousTarget = view.targetTexture;
            var previousActive = RenderTexture.active;
            var previousRotation = view.transform.localRotation;
            var target = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                view.transform.LookAt(look);
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, file), image.EncodeToPNG());
            }
            finally
            {
                view.transform.localRotation = previousRotation;
                view.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                Object.Destroy(image);
                target.Release();
                Object.Destroy(target);
            }
        }
    }
}
