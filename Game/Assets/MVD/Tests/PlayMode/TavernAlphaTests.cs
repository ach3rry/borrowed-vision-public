#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>《目之所及》α0.1 酒馆样板（Scenes/Examples/TavernAlpha）。两条走查：
    /// <see cref="WalksStreetToBarAndPianoAndBack"/> 用 MoveInput 直接驱动 CharacterController（几何通行验证）；
    /// <see cref="KeyboardWalksTheStairsAndInteractKeyWorksTheDoor"/> 走真实的键盘输入链路（FirstPersonController / PlayerInteractor 自己的 Update）。</summary>
    public sealed class TavernAlphaTests
    {
        const string ScenePath = "Assets/MVD/Scenes/Examples/TavernAlpha.unity";
        const string HallPath = "ArtOverrides/P0_BasementBar";
        const float FloorY = -2.7f;
        const float StreetY = .06f;
        InputSettings.BackgroundBehavior background;
        InputSettings.EditorInputBehaviorInPlayMode editorInput;

        [SetUp]
        public void DirectInputToThePlayView()
        {
            // 批处理的 Game View 没有窗口焦点，键盘事件仍要经过正常的 Player Input 更新（写法同 UprightPianoPlayTests）。
            background = InputSystem.settings.backgroundBehavior;
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [TearDown]
        public void RestoreEditorInput()
        {
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
            InputSystem.settings.backgroundBehavior = background;
        }

        [UnityTest]
        public IEnumerator WalksStreetToBarAndPianoAndBack()
        {
            // 样板场景不在构建列表里（那份文件由 #85 维护），用编辑器接口按路径加载。
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.That(game, Is.Not.Null, "样板场景缺 RuntimeManagers");
            var player = game.Player;
            Assert.That(player, Is.Not.Null, "样板场景缺玩家装置");
            game.SetMode(GameplayMode.Explore);
            player.enabled = false;
            // 人物尺寸是通行验证的前提：不许缩人、不许调大 stepOffset 来掩盖楼梯问题（#19/#24 评审）。
            Assert.That(player.Body.height, Is.EqualTo(1.75f).Within(.001f), "人物身高应是原型的 1.75 m");
            Assert.That(player.Body.radius, Is.EqualTo(.3f).Within(.001f), "人物半径应是原型的 0.3 m");
            Assert.That(player.Body.stepOffset, Is.EqualTo(.25f).Within(.001f), "stepOffset 应是原型的 0.25 m");

            string evidence = EvidenceFolder("TavernAlpha");

            // —— 街面出生：梯口正南 ——
            Assert.That(Vector3.Distance(player.transform.position, game.RespawnPoint), Is.LessThan(.01f), "出生位应是场景配置的出生点");
            Assert.That(player.transform.position.y, Is.EqualTo(StreetY).Within(.05f), "出生在街面");
            Snap(player.View, evidence, "01-street-entrance.png", new Vector3(-18f, -1.5f, -16.5f));
            yield return Walk(player, new Vector2(-18f, -20.7f));
            Snap(player.View, evidence, "02-stair-top.png", new Vector3(-18f, -2.2f, -16.4f));

            // —— 门闩着：推不开，人被挡在门外 ——
            var door = Object.FindAnyObjectByType<TavernDoor>();
            Assert.That(door, Is.Not.Null, "样板场景缺酒馆门");
            Assert.That(door.Hinges, Has.Length.EqualTo(2), "应是双扇门");
            // 两扇各由一块扇体和一块搭接舌头组成，四块都要有实体碰撞。
            Assert.That(door.GetComponentsInChildren<Collider>(), Has.Length.EqualTo(4), "两扇门的扇体和搭接舌头都要有实体碰撞");
            // 两扇在中线搭接：沿门洞中线从外、从内各打一条射线，都要打在这扇门上。
            // 人正是沿着梯道中线走下来的，这条线后面不许有缝。
            foreach (int side in new[] { -1, 1 })
            {
                var origin = new Vector3(-18f, -1.6f, -15.94f + side * .8f);
                Assert.That(Physics.Raycast(origin, Vector3.forward * -side, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore),
                    Is.True, side < 0 ? "在门外沿中线看，应打到门扇" : "在厅内沿中线看，应打到门扇");
                Assert.That(hit.collider.GetComponentInParent<TavernDoor>(), Is.SameAs(door), "中线上的射线应落在这扇门上");
            }
            door.Restore(true, false);
            door.Interact();
            Assert.That(door.IsOpen, Is.False, "闩着的门，交互后不应打开");
            yield return Push(player, new Vector2(-18f, -15f), 5f);
            Assert.That(player.transform.position.y, Is.EqualTo(FloorY).Within(.12f), "下梯后应站在厅内地面标高");
            Assert.That(player.transform.position.z, Is.LessThan(-16.1f), "闩着的门应把人挡在门外");
            Snap(player.View, evidence, "03-door-locked.png", new Vector3(-18f, -1.6f, -16f));

            // —— 解锁 → 推开：两扇都转到门线以北的厅内 ——
            door.Unlock();
            door.Interact();
            yield return Settle(door);
            Assert.That(door.IsOpen, Is.True, "解锁后交互应开门");
            // 开到位的门扇贴着铰链指向厅内（北），门洞本身让空。
            foreach (Transform hinge in door.Hinges)
            {
                var leaf = hinge.GetChild(0);
                Assert.That(leaf.position.z, Is.GreaterThan(hinge.position.z + .35f), "开着的门扇应转到门线以北的厅内");
                Assert.That(Mathf.Abs(leaf.position.x - hinge.position.x), Is.LessThan(.08f), "开着的门扇应贴着铰链一侧，不堵门洞");
            }
            Snap(player.View, evidence, "04-door-open.png", new Vector3(-18f, -1.6f, -16f));

            // —— 人站在门洞里时不许关门；退开后再关、再开 ——
            yield return Walk(player, new Vector2(-18f, -15.9f));
            door.Interact();
            Assert.That(door.IsOpen, Is.True, "人站在门扇合拢范围内时不应关门");
            yield return Walk(player, new Vector2(-18f, -14.5f));
            door.Interact();
            yield return Settle(door);
            Assert.That(door.IsOpen, Is.False, "退开后应能带上门");
            Assert.That(door.Lock(), Is.True, "关着的门可以闩上");
            door.Unlock();
            door.Interact();
            yield return Settle(door);
            Assert.That(door.IsOpen, Is.True, "厅内一侧也应能推开门");

            // —— 进厅第一眼：琴区、吧台、卡座。这两眼不许是大片纯黑（#20：暗部可辨、不用纯黑掩盖几何）——
            // 共用的 ACES 分级暗部压得很狠：灯值一回退到没对分级的时候，这两眼里有五六成像素掉到 8/255 以下。
            Assert.That(Snap(player.View, evidence, "05-hall-piano-zone.png", new Vector3(-20.9f, -1.6f, -9.2f)),
                Is.LessThan(.25f), "进厅第一眼朝琴区：纯黑像素占比过大");
            Assert.That(Snap(player.View, evidence, "06-hall-bar.png", new Vector3(-15.4f, -1.5f, -9.3f)),
                Is.LessThan(.25f), "进厅第一眼朝吧台：纯黑像素占比过大");
            Snap(player.View, evidence, "07-hall-booths.png", new Vector3(-20.6f, -1.7f, -14.3f));

            // —— 吧台前：真实家具的实体碰撞把人挡在台外 ——
            yield return Walk(player, new Vector2(-16.2f, -12.3f));
            yield return Push(player, new Vector2(-15.4f, -8.9f), 3f);
            Assert.That(player.transform.position.z, Is.LessThan(-10.45f), "玩家应被挡在吧台外侧，不能穿进工作区");
            Snap(player.View, evidence, "08-bar-counter.png", new Vector3(-15.4f, -1.75f, -9.2f));
            Snap(player.View, evidence, "08b-bar-close.png", new Vector3(-14.6f, -1.72f, -9.6f));

            // —— 吧台背侧：从东端的工作人员进出口走进台后的工作通道，再原路出来（#20 的验收写了「吧台背侧」）。
            // 进出口在台体东端（x = -13.36）和东墙（-12.15）之间，净宽 1.21 m；通道在台体背面和背柜之间，深 0.88 m。
            yield return Walk(player, new Vector2(-12.77f, -10.9f));
            yield return Walk(player, new Vector2(-12.77f, -8.86f));
            yield return Walk(player, new Vector2(-14.6f, -8.86f));
            Assert.That(player.transform.position.z, Is.GreaterThan(-9.3f), "人应能走进吧台背后的工作通道");
            Snap(player.View, evidence, "08c-behind-bar.png", new Vector3(-17f, -1.5f, -8.9f));
            Snap(player.View, evidence, "08d-behind-bar-to-hall.png", new Vector3(-15f, -1.9f, -13f));
            yield return Walk(player, new Vector2(-12.77f, -8.86f));
            yield return Walk(player, new Vector2(-12.77f, -10.9f));

            // —— 琴区：走到琴凳前，被琴凳挡住 ——
            yield return Walk(player, new Vector2(-18.6f, -12.6f));
            Snap(player.View, evidence, "05b-north-arches.png", new Vector3(-19.7f, -1.15f, -8.05f));
            yield return Walk(player, new Vector2(-20.9f, -11.3f));
            yield return Push(player, new Vector2(-20.9f, -8.8f), 3f);
            Assert.That(player.transform.position.z, Is.LessThan(-9.3f), "玩家应停在琴凳前");
            Snap(player.View, evidence, "09-piano.png", new Vector3(-20.9f, -1.95f, -8.75f));

            // —— 两侧卡座之间都能走到 ——
            yield return Walk(player, new Vector2(-20.3f, -12.9f));
            yield return Walk(player, new Vector2(-21.6f, -13.3f));
            Snap(player.View, evidence, "10-west-booths.png", new Vector3(-22.6f, -1.9f, -14.2f));
            Snap(player.View, evidence, "10b-west-arch.png", new Vector3(-23.6f, -1.2f, -14.2f));
            Snap(player.View, evidence, "10c-alcove-west.png", new Vector3(-21.4f, -1.5f, -16.5f));
            yield return Walk(player, new Vector2(-14.9f, -12.3f));
            Snap(player.View, evidence, "11-east-booths.png", new Vector3(-13.7f, -1.9f, -13f));
            Snap(player.View, evidence, "11b-east-arch.png", new Vector3(-12.4f, -1.2f, -15f));
            Snap(player.View, evidence, "11c-alcove-east.png", new Vector3(-14.6f, -1.5f, -16.5f));

            // —— 原路返回：出门洞 → 上 15 级 0.18 m 石阶 → 街面 ——
            yield return Walk(player, new Vector2(-18f, -14.3f));
            yield return Walk(player, new Vector2(-18f, -16.7f));
            yield return Walk(player, new Vector2(-18f, -20.7f));
            yield return Walk(player, new Vector2(-18f, -22.4f));
            Assert.That(player.transform.position.y, Is.EqualTo(0f).Within(.05f), "上梯后应回到街面标高（街面板顶 y=0）");
            Snap(player.View, evidence, "12-back-on-street.png", new Vector3(-18f, 1.2f, -20.4f));

            // —— 结构与接线 ——
            var hall = GameObject.Find(HallPath).transform;
            foreach (string anchor in new[] { "Anchor_Ivan", "Anchor_Newspaper", "Anchor_Piano", "Anchor_DoorLock" })
            {
                var found = Find(hall, anchor);
                Assert.That(found, Is.Not.Null, "缺锚点 " + anchor);
                var local = hall.InverseTransformPoint(found.position);
                Assert.That(local.x, Is.InRange(-24f, -12f), anchor + " 应在厅内");
                Assert.That(local.z, Is.InRange(-17f, -7.5f), anchor + " 应在厅内");
            }
            var piano = hall.GetComponentInChildren<UprightPiano>();
            Assert.That(piano && piano.IsReady, Is.True, "琴区应有一架可用的立式钢琴");
            // 样板要带着共用的后处理（BV_GlobalVolume），玩家相机也要打开后处理开关——
            // 否则在样板里看到的亮度搬进带后处理的场景就对不上。
            // PlayTests 程序集没有引用渲染管线运行时，体积和相机数据都按类型名、成员名读。
            var gradeObject = GameObject.Find("GlobalVolume");
            Assert.That(gradeObject, Is.Not.Null, "样板场景缺全局后处理体积");
            var grade = gradeObject.GetComponent("Volume");
            Assert.That(grade, Is.Not.Null, "GlobalVolume 上应有 Volume 组件");
            Assert.That(Member(grade, "isGlobal"), Is.True, "后处理体积应是全局的");
            Assert.That(AssetDatabase.GetAssetPath((UnityEngine.Object)Member(grade, "sharedProfile")),
                Is.EqualTo("Assets/MVD/Art/PostFX/BV_GlobalVolume.asset"), "后处理应读共用配置，不另存一份");
            var cameraData = player.View.GetComponent("UniversalAdditionalCameraData");
            Assert.That(cameraData, Is.Not.Null, "玩家相机应有 URP 的相机数据组件");
            Assert.That(Member(cameraData, "renderPostProcessing"), Is.True, "玩家相机应打开后处理");
            var probe = hall.GetComponentInChildren<ReflectionProbe>();
            Assert.That(probe, Is.Not.Null, "缺反射探针");
            Assert.That(probe.mode, Is.EqualTo(ReflectionProbeMode.Custom), "探针应读烘焙好的立方图，不实时渲染");
            // 运行时的 bakedTexture 不对外暴露，资产引用要看序列化的那一个。
            Assert.That(AssetDatabase.GetAssetPath(probe.customBakedTexture), Is.EqualTo("Assets/Art/Props/RoomKit/Tavern/Reflection/Alpha_Tavern.cubemap"),
                "探针应绑 α 平面自己的反射，不借用 V03 / LayoutB 的");

            // —— 壁灯：墙板贴墙，灯泡在玻璃罩里（#20：光源与灯罩实际匹配）——
            // pub_wall_lantern 是按包围盒中心落位的，直接拿墙面坐标去摆，墙板会离墙悬空、灯泡落到罩子外。
            var lanternLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            var glasses = System.Array.FindAll(Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include), r => r.name == "GEO-LanternGlass");
            Assert.That(glasses, Has.Length.EqualTo(5), "应是五盏壁灯：厅内四盏，门外梯道一盏");
            foreach (var glass in glasses)
            {
                var lantern = glass.transform;
                while (lantern != null && lantern.name != "pub_wall_lantern") lantern = lantern.parent;
                Assert.That(lantern, Is.Not.Null, "玻璃罩应挂在 pub_wall_lantern 底下");
                var forward = lantern.forward;
                forward.y = 0f;
                forward.Normalize();
                Vector3 center = glass.bounds.center;
                Light bulb = null;
                foreach (var candidate in lanternLights)
                    if (bulb == null || Vector3.Distance(candidate.transform.position, center) < Vector3.Distance(bulb.transform.position, center))
                        bulb = candidate;
                Assert.That(glass.bounds.Contains(bulb.transform.position), Is.True,
                    $"{lantern.name}（{lantern.position:F2}）的灯泡 {bulb.name} 应在玻璃罩里，实际在 {bulb.transform.position:F3}");

                // 从灯体包围盒中心朝墙打射线：灯体靠墙的一面要么嵌进墙里（至多 2 cm），要么离墙（碰撞面）不超过 6 cm。
                // 厅内的墙贴着 4 cm 厚的砖皮、灯板嵌进砖皮 5 mm，所以贴好的灯读数是 3.5 cm；梯道那面墙没有砖皮，读数是负的半厘米。
                var lanternBounds = WorldBounds(lantern.gameObject);
                float halfDepth = Vector3.Dot(lanternBounds.extents, new Vector3(Mathf.Abs(forward.x), 0f, Mathf.Abs(forward.z)));
                RaycastHit wallHit = default;
                bool foundWall = false;
                foreach (var hit in Physics.RaycastAll(lanternBounds.center, -forward, 1f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(lantern)) continue;
                    if (!foundWall || hit.distance < wallHit.distance) { wallHit = hit; foundWall = true; }
                }
                Assert.That(foundWall, Is.True, $"{lantern.name} 背后应有墙");
                Assert.That(wallHit.distance - halfDepth, Is.InRange(-.02f, .06f),
                    $"{lantern.name}（{lantern.position:F2}）的墙板应贴墙，实际离墙 {wallHit.distance - halfDepth:F3} m");
            }

            // —— 吊灯：灯在灯罩里、在灯泡网格下方（#20 点名要核对吊灯的灯泡与 Light 位置）——
            var pendants = System.Array.FindAll(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include), t => t.name == "pub_pendant");
            Assert.That(pendants, Has.Length.EqualTo(4), "应是四盏吊灯：桌面上方三盏，吧台上方一盏");
            foreach (var pendant in pendants)
            {
                var bulb = Find(pendant, "GEO-PendantBulb");
                Assert.That(bulb, Is.Not.Null, pendant.name + " 缺灯泡网格");
                Light lamp = null;
                foreach (var candidate in lanternLights)
                    if (candidate.type == LightType.Spot
                        && (lamp == null || Vector3.Distance(candidate.transform.position, bulb.position) < Vector3.Distance(lamp.transform.position, bulb.position)))
                        lamp = candidate;
                Assert.That(lamp, Is.Not.Null, pendant.name + " 附近没有吊灯的聚光灯");
                var bounds = WorldBounds(pendant.gameObject);
                Assert.That(bounds.Contains(lamp.transform.position), Is.True,
                    $"{pendant.name}（{pendant.position:F2}）的灯应在灯罩的包围盒里，灯在 {lamp.transform.position:F3}，包围盒 {bounds.min:F3} 到 {bounds.max:F3}");
                Assert.That(lamp.transform.position.y, Is.LessThan(bulb.GetComponent<Renderer>().bounds.min.y),
                    $"{pendant.name} 的灯应在灯泡网格下方，灯在 {lamp.transform.position:F3}，灯泡底沿在 {bulb.GetComponent<Renderer>().bounds.min.y:F3}");
            }

            // —— 陈设的几何约束 ——
            // 门旁挂衣处的长凳有实体碰撞，但整条留在凹墙里，不占厅内 z > -15.96 的通行带。
            foreach (string name in new[] { "Alcove_WBench", "Alcove_EBench" })
            {
                var bench = Find(hall, name);
                Assert.That(bench, Is.Not.Null, "缺挂衣处长凳 " + name);
                var solid = bench.GetComponent<BoxCollider>();
                Assert.That(solid, Is.Not.Null, name + " 要有实体碰撞");
                Assert.That(solid.bounds.max.z, Is.LessThanOrEqualTo(-15.96f), name + " 不应伸进厅内通行带");
            }
            // 长凳模型的正面是本地 +Z：六条长凳（四组卡座 + 两处挂衣处）都要面朝厅心。背朝厅的话座面贴着墙。
            int benches = 0;
            foreach (Transform seat in hall.GetComponentsInChildren<Transform>())
            {
                bool alcove = seat.name == "Alcove_WBench" || seat.name == "Alcove_EBench";
                if (!alcove && !seat.name.StartsWith("pub_wall_bench")) continue;
                benches++;
                Assert.That(Vector3.Dot(seat.forward, new Vector3(-18f, seat.position.y, -12.4f) - seat.position),
                    Is.GreaterThan(.5f), seat.name + " 应面朝厅心");
            }
            Assert.That(benches, Is.EqualTo(6), "应有六条长凳");
            var newspaper = Find(hall, "Newspaper");
            Assert.That(newspaper, Is.Not.Null, "报纸锚点处应有报纸实物");
            Assert.That(Vector3.Distance(newspaper.position, Find(hall, "Anchor_Newspaper").position), Is.LessThan(.05f),
                "报纸实物应落在锚点上");
            // 钢琴拱的门柱让开琴身：两根门柱各自整个在琴的包围盒之外。
            var pianoBounds = new Bounds(piano.transform.position, Vector3.zero);
            foreach (var skin in piano.GetComponentsInChildren<Renderer>()) pianoBounds.Encapsulate(skin.bounds);
            int jambs = 0;
            foreach (Transform stone in Find(hall, "Arch_Piano"))
            {
                if (!stone.name.EndsWith("Jamb")) continue;
                jambs++;
                var pillar = stone.GetComponent<Renderer>().bounds;
                Assert.That(pillar.max.x < pianoBounds.min.x || pillar.min.x > pianoBounds.max.x, Is.True,
                    "钢琴拱的门柱不应插进琴身：" + stone.position);
            }
            Assert.That(jambs, Is.EqualTo(2), "钢琴拱应有左右两根门柱");
            foreach (string name in new[] { "Arch_Hall", "Arch_West", "Arch_East" })
                Assert.That(Find(hall, name), Is.Not.Null, "缺拱 " + name);

            Debug.Log("[TavernAlpha] 走查完成。截图：" + evidence);
        }

        /// <summary>门的阻挡和锁态。门往厅内开，合拢时两扇各扫过四分之一个圆：站在那个范围里的人（连胶囊半径一起算）
        /// 门扇都不许穿过；门扇没关严就不算关着、不能闩；闩着的门只有 Unlock 和读档恢复能开。</summary>
        [UnityTest]
        public IEnumerator DoorNeverSweepsThroughThePlayerAndLocksOnlyWhenShut()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            var player = game.Player;
            var body = player.Body;
            game.SetMode(GameplayMode.Explore);
            player.enabled = false;
            var door = Object.FindAnyObjectByType<TavernDoor>();
            var west = door.Hinges[0];
            var east = door.Hinges[1];
            // 下面每个站位都是对着这组门在世界坐标里的位置算的（样板场景的壳体在原点）：
            // 门线中点 (-18, -2.7, -15.94)，铰链在 x = -18.85 / -17.15，门扇长 0.86 m，开时向北转 95°。
            Assert.That(door.transform.position.x, Is.EqualTo(-18f).Within(.01f), "门的位置变了，这条走查的站位要重算");
            Assert.That(door.transform.position.z, Is.EqualTo(-15.94f).Within(.01f), "门的位置变了，这条走查的站位要重算");
            Assert.That(west.localPosition.x, Is.EqualTo(-.85f).Within(.01f), "铰链的位置变了，这条走查的站位要重算");

            // —— 人站在厅内、西扇合拢要扫过的位置上（离门线 0.69 m，不在门洞里）：不许关门 ——
            door.Restore(false, true);
            player.Place(new Vector3(-18.35f, FloorY, -15.25f), 0f);
            yield return null;
            door.Interact();
            Assert.That(door.IsOpen, Is.True, "人站在西扇合拢要扫过的位置上，不应开始关门");

            // —— 人站在门洞正前 0.64 m 处：中心在门洞外，胶囊半径（0.3 m）伸进了扫掠区，也不许关门 ——
            door.Restore(false, true);
            player.Place(new Vector3(-18f, FloorY, -15.30f), 0f);
            yield return null;
            door.Interact();
            Assert.That(door.IsOpen, Is.True, "人站在门洞正前、肩膀伸进了门扇扫过的范围，不应关门");

            // 人退开到两扇都扫不到的地方，就能关上。
            player.Place(new Vector3(-18f, FloorY, -14.2f), 0f);
            yield return null;
            door.Interact();
            yield return Settle(door);
            Assert.That(door.IsOpen, Is.False, "人退开后应能带上门");
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.5f), "退开后门应关严");

            // —— 往厅内开门，人正站在西扇要扫到的地方：东扇开到位，西扇停在人前不穿过；人一让开，西扇接着开完 ——
            door.Restore(false, false);
            player.Place(new Vector3(-18.35f, FloorY, -15.25f), 0f);
            yield return null;
            door.Interact();
            yield return Wait(1.5f);
            Assert.That(door.IsOpen, Is.True, "开门的目标不变");
            Assert.That(Turn(east), Is.EqualTo(95f).Within(1f), "东扇扫不到人，应开到位");
            float westHeld = Turn(west);
            Assert.That(westHeld, Is.InRange(-70f, -15f), "西扇要扫到人，应停在人前");
            Assert.That(Clips(body, west) || Clips(body, east), Is.False, "门扇不应穿进人物胶囊");
            yield return Wait(.5f);
            Assert.That(Turn(west), Is.EqualTo(westHeld).Within(.01f), "人不让开，西扇就一直停着");
            Assert.That(door.Moving, Is.True, "门还没开完");
            player.Place(new Vector3(-18f, FloorY, -14.2f), 0f);
            yield return Wait(1.5f);
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(1f), "人让开后西扇应接着开到位");
            Assert.That(door.Moving, Is.False, "开到位后门应停稳");

            // —— 关门关到一半，人走进门洞：两扇都停在人前；人退出去以后关完 ——
            door.Restore(false, true);
            player.Place(new Vector3(-20f, FloorY, -13f), 0f);
            yield return null;
            door.Interact();
            yield return Wait(.2f);
            Assert.That(door.Moving, Is.True, "人不在旁边，门应在关");
            player.Place(new Vector3(-18f, FloorY, -15.6f), 0f);
            yield return Wait(1.5f);
            westHeld = Turn(west);
            float eastHeld = Turn(east);
            Assert.That(westHeld, Is.InRange(-60f, -15f), "人走进门洞后，西扇应停在人前");
            Assert.That(eastHeld, Is.InRange(15f, 60f), "人走进门洞后，东扇应停在人前");
            Assert.That(Clips(body, west) || Clips(body, east), Is.False, "关门途中门扇也不应穿进人物胶囊");
            yield return Wait(.4f);
            Assert.That(Turn(west), Is.EqualTo(westHeld).Within(.01f), "人站在门洞里，门扇就一直停着");
            Assert.That(door.IsOpen, Is.False, "门的目标仍是关上");
            player.Place(new Vector3(-18f, FloorY, -18.2f), 0f);
            yield return Wait(1.5f);
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.5f), "人退出去后西扇应关严");
            Assert.That(Turn(east), Is.EqualTo(0f).Within(.5f), "人退出去后东扇应关严");
            Assert.That(door.Moving, Is.False);

            // —— 连续按 E：开、关、开、关，每次都从当前角度折返，最后的状态和最后一次操作一致 ——
            door.Restore(false, false);
            player.Place(new Vector3(-18f, FloorY, -13.6f), 0f);
            yield return null;
            door.Interact();
            yield return Wait(.2f);
            door.Interact();
            yield return Wait(.12f);
            door.Interact();
            yield return Wait(.12f);
            door.Interact();
            yield return Settle(door);
            Assert.That(door.IsOpen, Is.False, "按了四次，最后应是关");
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.5f), "折返几次之后门扇应回到关严的位置");
            door.Interact();
            yield return Settle(door);
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(1f), "再按一次应开到位");

            // —— 关门途中不能闩：门扇没关严就不算关着 ——
            door.Restore(false, true);
            door.Interact();
            Assert.That(door.Lock(), Is.False, "门扇还在关，不应闩上");
            Assert.That(door.Locked, Is.False, "关门途中不应变成闩着");
            yield return Settle(door);
            Assert.That(door.Lock(), Is.True, "关严之后才能闩上");

            // —— 闩着的门，除了 Unlock 和读档恢复，没有别的公开入口能打开 ——
            var backDoor = typeof(TavernDoor).GetMethod("SetOpen", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            if (backDoor != null)
            {
                backDoor.Invoke(door, new object[] { true, false });
                yield return Settle(door);
            }
            Assert.That(door.IsOpen, Is.False, "闩着的门被公开的 SetOpen 打开了——开锁只能走 Unlock 或读档恢复");
            door.Interact();
            Assert.That(door.IsOpen, Is.False, "闩着的门按 E 不开");
            door.Unlock();
            door.Interact();
            yield return Settle(door);
            Assert.That(door.Locked, Is.False, "Unlock 之后应是没闩");
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(1f), "Unlock 之后按 E 应开到位");

            // —— 读档恢复是强制的：门在动、闩没闩都不管，立刻落到存档里的状态 ——
            door.Interact();
            yield return Wait(.15f);
            Assert.That(door.Moving, Is.True, "门应在关");
            Assert.Throws<System.InvalidOperationException>(() => door.Restore(true, true));
            door.Restore(false, true);
            Assert.That(!door.Locked && door.IsOpen && !door.Moving, Is.True, "读档恢复应立刻落到存档里的状态");
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(.5f), "恢复成开着，门扇应立刻在开的位置");
            door.Restore(false, false);
            Assert.That(!door.Locked && !door.IsOpen && !door.Moving, Is.True, "恢复成关着没闩");
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.5f), "恢复成关着，门扇应立刻在关的位置");

            // —— 人正对着门、贴在门后站在厅内一侧：两扇都开不动，要说一声，而不是门扇穿身而过 ——
            game.Notify("");
            door.Restore(false, false);
            player.Place(new Vector3(-18f, FloorY, -15.6f), 0f);
            yield return null;
            door.Interact();
            Assert.That(door.IsOpen, Is.False, "人贴在门后，门扇推不开");
            Assert.That(game.Message, Is.EqualTo(door.CrowdedMessage), "推不开时要告诉玩家为什么");
            yield return Wait(.5f);
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.01f), "人贴在门后，门扇不应动");

            // —— 人只偏在西扇背后（离中线 0.45 m，胶囊够不到东扇扫过的角）：东扇照常开到位；西扇留在原地，人一让开再接着开 ——
            door.Restore(false, false);
            player.Place(new Vector3(-18.45f, FloorY, -15.6f), 0f);
            yield return null;
            door.Interact();
            yield return Wait(1.5f);
            Assert.That(door.IsOpen, Is.True, "只有西扇被挡，门照样算开");
            Assert.That(Turn(east), Is.EqualTo(95f).Within(1f), "东扇扫不到人，应开到位");
            Assert.That(Turn(west), Is.EqualTo(0f).Within(.01f), "西扇开不动，应留在原地等");
            Assert.That(door.Held, Is.True, "西扇在等人让开");
            player.Place(new Vector3(-18f, FloorY, -13.6f), 0f);
            yield return Wait(1.5f);
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(1f), "人让开后西扇应接着开到位");
            Assert.That(door.Held || door.Moving, Is.False, "开到位后门应停稳");

            // —— 人从外面顶着关着的门（胶囊离门扇 1 cm，在留空之内）：门往厅内转、离人越来越远，照常开 ——
            door.Restore(false, false);
            player.Place(new Vector3(-18f, FloorY, -16.31f), 0f);
            yield return null;
            door.Interact();
            yield return Settle(door);
            Assert.That(Turn(west), Is.EqualTo(-95f).Within(1f), "门往远离人的方向转，不该因为人贴得近就开不了");
            Assert.That(Turn(east), Is.EqualTo(95f).Within(1f), "东扇同理");
        }

        /// <summary>真实的输入链路：键盘事件 → FirstPersonController.Update → 自己下石阶 → E 键 →
        /// PlayerInteractor 射线 → TavernDoor → 提示写进 PrototypeGameManager。控制器和交互器都保持启用，
        /// 测试不调 MoveInput。转视角由测试直接设朝向——鼠标不在覆盖范围内。</summary>
        [UnityTest]
        public IEnumerator KeyboardWalksTheStairsAndInteractKeyWorksTheDoor()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.That(game, Is.Not.Null, "样板场景缺 RuntimeManagers");
            var player = game.Player;
            var interactor = player.GetComponent<PlayerInteractor>();
            Assert.That(interactor, Is.Not.Null, "玩家身上应有 PlayerInteractor");
            var door = Object.FindAnyObjectByType<TavernDoor>();
            Assert.That(door, Is.Not.Null, "样板场景缺酒馆门");
            door.Restore(true, false);
            game.SetMode(GameplayMode.Explore);
            Assert.That(player.enabled, Is.True, "这条走查要求控制器处于启用状态");

            string evidence = EvidenceFolder("TavernAlphaInput");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // 出生在梯口正南、面朝北。按住 W：自己走下 15 级石阶，被闩着的门挡住。
                Hold(keyboard, Key.W);
                yield return Reach(() => player.transform.position.z > -16.65f, 20f, player, "按住 W 应自己走下石阶来到门前");
                yield return new WaitForSecondsRealtime(.5f);
                Assert.That(player.transform.position.y, Is.EqualTo(FloorY).Within(.12f), "下梯后应站在厅内地面标高");
                Assert.That(player.transform.position.z, Is.LessThan(-16.1f), "闩着的门应把人挡在门外");
                Assert.That(door.IsOpen, Is.False, "没人交互，门不应自己打开");

                // 视线水平朝北，正对门扇：交互目标是门，提示写的是「闩着」。
                yield return Reach(() => AimedAt(interactor, door), 2f, player, "瞄准门时交互目标应是门");
                Assert.That(door.Prompt, Is.EqualTo("推门（闩着）"), "闩着的门应给出闩着的提示");
                game.Notify("");
                Hold(keyboard, Key.W, Key.E);
                yield return Reach(() => game.Message == door.LockedMessage, 2f, player, "对闩着的门按 E，应看到门从里面闩住的提示");
                Hold(keyboard, Key.W);
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(door.IsOpen, Is.False, "闩着的门，按 E 也不应打开");
                Assert.That(player.transform.position.z, Is.LessThan(-16.1f), "闩着的门应把人挡在门外");
                Snap(player.View, evidence, "k1-door-locked.png", new Vector3(-18f, -1.2f, -16f));

                // 解锁（正式流程是 #72 的面板解开后由 #71 调 Unlock），再按 E：开门，人跟着走进厅。
                door.Unlock();
                Hold(keyboard, Key.W, Key.E);
                yield return Reach(() => door.IsOpen, 2f, player, "解锁后按 E 应开门");
                Hold(keyboard, Key.W);
                yield return Settle(door);
                yield return Reach(() => player.transform.position.z > -15.3f, 10f, player, "门开着按住 W，应走进厅内");
                Hold(keyboard);

                // 人站进西扇合拢要扫过的位置再按 E：门不动，提示先退开。阻挡按门扇实际扫过的范围算，不只看门洞。
                player.Place(new Vector3(-18.35f, FloorY, -15.25f), 0f);
                Aim(player, door.Hinges[0].GetChild(0).position);
                yield return Reach(() => AimedAt(interactor, door), 2f, player, "厅内瞄准开着的西扇，交互目标应是门");
                game.Notify("");
                Hold(keyboard, Key.E);
                yield return Reach(() => game.Message == door.ClearingMessage, 2f, player, "人站在门扇要扫过的位置按 E，应提示先退开");
                Hold(keyboard);
                Assert.That(door.IsOpen, Is.True, "人挡在门扇的扫掠范围里，按 E 也不应关门");
                Assert.That(door.Moving, Is.False, "被拒绝的关门不应让门扇动起来");

                // 站到两扇都扫不到的地方（离两侧铰链都超过 0.86 + 0.3 + 0.05 m），瞄准开着的西扇：按 E 带上门。
                player.Place(new Vector3(-18f, FloorY, -14.8f), 0f);
                Aim(player, door.Hinges[0].GetChild(0).position);
                yield return Reach(() => AimedAt(interactor, door), 2f, player, "厅内瞄准开着的门扇，交互目标应是门");
                Assert.That(door.Prompt, Is.EqualTo("带上门"), "开着的门应提示带上");
                Hold(keyboard, Key.E);
                yield return Reach(() => !door.IsOpen, 2f, player, "厅内按 E 应带上门");
                Hold(keyboard);
                yield return Settle(door);
                Snap(player.View, evidence, "k2-door-closed-from-inside.png", new Vector3(-18.4f, -1.4f, -16.1f));

                // 站在门洞正中瞄准合拢的门再按 E：重新打开。门洞中线是两扇搭接的地方，这条射线也要落在门上。
                Aim(player, door.transform.position);
                yield return Reach(() => AimedAt(interactor, door), 2f, player, "瞄准合拢的门，交互目标应是门");
                Hold(keyboard, Key.E);
                yield return Reach(() => door.IsOpen, 2f, player, "关着的门再按 E 应重新打开");
                Hold(keyboard);
                yield return Settle(door);
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                Hold(keyboard, Key.W);
                yield return Reach(() => player.transform.position.z > -20.9f && player.transform.position.y > -.05f, 20f, player,
                    "出门后按住 W，应自己走上石阶回到街面");
                Hold(keyboard);
                Snap(player.View, evidence, "k3-back-on-street.png", new Vector3(-18f, -1f, -17f));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        // 接口对具体类直接写 == 会被编译器当成可疑的引用比较（CS0252），这里把意图写明。
        static bool AimedAt(PlayerInteractor interactor, TavernDoor door) => ReferenceEquals(interactor.Target, door);

        /// <summary>铰链当前的本地转角，归到 [-180,180]。</summary>
        static float Turn(Transform hinge)
        {
            float y = hinge.localEulerAngles.y;
            return y > 180f ? y - 360f : y;
        }

        /// <summary>人物胶囊和这扇门扇的碰撞体有没有互相嵌进去。用物理引擎自己的穿插计算，和门里的判据各算各的。</summary>
        static bool Clips(CharacterController body, Transform hinge)
        {
            foreach (var box in hinge.GetComponentsInChildren<BoxCollider>())
                if (Physics.ComputePenetration(box, box.transform.position, box.transform.rotation,
                        body, body.transform.position, body.transform.rotation, out _, out _))
                    return true;
            return false;
        }

        /// <summary>按墙钟等一段时间，让门扇有机会动。</summary>
        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>把键盘置成「正按着这几个键」，其余全松开。</summary>
        static void Hold(Keyboard keyboard, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        /// <summary>只转身体，不动位置、不动俯仰。</summary>
        static void Aim(FirstPersonController player, Vector3 point)
        {
            var flat = new Vector3(point.x, player.transform.position.y, point.z) - player.transform.position;
            player.transform.rotation = Quaternion.LookRotation(flat);
        }

        /// <summary>等条件成立；超时带着人物的实际位置报错。按墙钟时间等。</summary>
        static IEnumerator Reach(System.Func<bool> arrived, float seconds, FirstPersonController player, string what)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!arrived() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(arrived(), Is.True, what + $"（实际脚点 {player.transform.position:F3}）");
        }

        /// <summary>按名字读一个公开成员，先当属性、再当字段。PlayTests 程序集没有引用渲染管线运行时，
        /// URP 的 Volume 和相机数据只能这样按名字读，调用方不用管它是属性还是字段。</summary>
        static object Member(object target, string name)
        {
            var type = target.GetType();
            var property = type.GetProperty(name);
            if (property != null) return property.GetValue(target);
            var field = type.GetField(name);
            Assert.That(field, Is.Not.Null, type.Name + " 上没有公开成员 " + name);
            return field.GetValue(target);
        }

        static string EvidenceFolder(string name)
        {
            string folder = Path.Combine(Application.dataPath, "../Logs/VisualAudit/" + name,
                System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == name) return item;
            return null;
        }

        static Bounds WorldBounds(GameObject model)
        {
            var bounds = new Bounds(model.transform.position, Vector3.zero);
            bool first = true;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }

        /// <summary>等门扇动画停稳。按墙钟时间等，不按帧数——批处理下帧长不固定。</summary>
        static IEnumerator Settle(TavernDoor door)
        {
            yield return null;
            float until = Time.time + 6f;
            while (door.Moving && Time.time < until) yield return null;
            Assert.That(door.Moving, Is.False, "门扇应在 6 秒内停稳");
        }

        static IEnumerator Walk(FirstPersonController player, Vector2 target)
        {
            const float step = 1f / 60f;
            var start = player.transform.position;
            var heading = target - new Vector2(start.x, start.z);
            if (heading.sqrMagnitude > .02f)
                player.transform.rotation = Quaternion.LookRotation(new Vector3(heading.x, 0, heading.y));
            for (int frame = 0; frame < 900; frame++)
            {
                var delta = target - new Vector2(player.transform.position.x, player.transform.position.z);
                if (delta.magnitude <= .09f) yield break;
                var local = player.transform.InverseTransformDirection(new Vector3(delta.x, 0f, delta.y));
                player.MoveInput(new Vector2(local.x, local.z), step);
                yield return null;
            }
            Assert.Fail($"未走到 {target:F2}，实际脚点 {player.transform.position:F3}。");
        }

        /// <summary>朝目标连续走固定秒数，不要求到达——用来证明「被挡住」。</summary>
        static IEnumerator Push(FirstPersonController player, Vector2 target, float seconds)
        {
            const float step = 1f / 60f;
            var heading = target - new Vector2(player.transform.position.x, player.transform.position.z);
            player.transform.rotation = Quaternion.LookRotation(new Vector3(heading.x, 0, heading.y));
            for (int frame = 0; frame < seconds * 60f; frame++)
            {
                player.MoveInput(Vector2.up, step);
                yield return null;
            }
        }

        /// <summary>从玩家相机拍一张 1600×900 存盘。返回画面里亮度低于 8/255 的像素占比，用来断言「暗部还读得出」。</summary>
        static float Snap(Camera view, string folder, string file, Vector3 look)
        {
            const int width = 1600, height = 900;
            var previousTarget = view.targetTexture;
            var previousActive = RenderTexture.active;
            var previousRotation = view.transform.localRotation;
            var target = new RenderTexture(width, height, 24);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            int crushed = 0;
            try
            {
                view.transform.LookAt(look);
                view.targetTexture = target;
                view.Render();
                view.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, file), image.EncodeToPNG());
                foreach (var pixel in image.GetPixels32())
                    if (54 * pixel.r + 183 * pixel.g + 19 * pixel.b < 8 << 8) crushed++;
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
            return crushed / (float)(width * height);
        }
    }
}
#endif
