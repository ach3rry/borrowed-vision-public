using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Group9.MVD;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>幕 3 地下酒馆。由广场侧绕进梯井，经底部平台进入酒馆。</summary>
    public static class BasementBarBuilder
    {
        private const float FloorY = -2.7f;
        private const float CeilY = -0.2f;  // 地下厅天花板，留在地面之下
        internal const float HallWest = -24f, HallEast = -12f, HallSouth = -16.9f, HallNorth = -7.9f;
        internal const float ApproachEnd = -15.96f;
        internal const float ThresholdDepth = .12f;
        const float CenterX = -18f;
        const int StepCount = 15;
        const float Going = .245f;
        internal const float DoorZ = -16.10f;

        [MenuItem("Tools/Group 9/P0/Rebuild Tavern Access")]
        public static void RebuildAccess()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (hall == null || hall.transform.Find("Stair0") == null)
                throw new InvalidOperationException("V03 缺酒馆壳体或楼梯。");
            var stone = hall.transform.Find("Stair0").GetComponent<MeshRenderer>().sharedMaterial;
            BuildAccess(hall.transform, stone);
            if (!P0Task9Linkage.BuildPlazaFloor()) throw new InvalidOperationException("V03 缺广场地板。");
            P1LightingSetup.FitBarEntry(GameObject.Find("P1_Lighting/BarEntry")?.transform);
            P1StreetDressing.FitBarrels(GameObject.Find("P1_Dressing")?.transform);
            P1Fenestration.FitTavernApproachLamp(GameObject.Find("P1_Fenestration/LampSwap_-19_-19")?.transform);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存酒馆入口。");
            Debug.Log("[TavernAccess] 已保存酒馆入口与广场盖板。");
        }

        [MenuItem("Tools/Group 9/P0/Act3 Build Basement Bar")]
        public static void Build()
        {
            var t = BVBuilder.Root("P0_BasementBar");
            var wall = BVBuilder.PbrMat("#3D434B", 0.55f); // 铅灰石墙
            var wood = BVBuilder.PbrMat("#6E4A35", 0.05f); // 锯末地面/深木，近似无光泽
            var dark = BVBuilder.PbrMat("#14161A", 0.3f);  // 煤黑（点唱机/深景）

            BuildAccess(t, wall);

            // —— 厅壳：南墙(带门洞)/北墙/东西墙/地/顶。厅 z[-16.9,-7.9] x[-24,-12] ——
            BVBuilder.Box("Floor", new Vector3(12, .15f, 9), new Vector3(-18, FloorY - .075f, -12.4f), wood, t);
            // 墙端和顶板端面藏进梯井侧墙 2 cm，避免与内壁共面。
            BVBuilder.Box("WallS_L", new Vector3(5.08f, 2.5f, .2f), new Vector3(-21.46f, -1.45f, -16.95f), wall, t);
            BVBuilder.Box("WallS_R", new Vector3(5.08f, 2.5f, .2f), new Vector3(-14.54f, -1.45f, -16.95f), wall, t);
            BVBuilder.Box("WallN", new Vector3(12, 2.5f, .2f), new Vector3(-18, -1.45f, -7.95f), wall, t);
            BVBuilder.Box("WallW", new Vector3(.2f, 2.5f, 9), new Vector3(-23.95f, -1.45f, -12.4f), wall, t);
            BVBuilder.Box("WallE", new Vector3(.2f, 2.5f, 9), new Vector3(-12.05f, -1.45f, -12.4f), wall, t);

            // —— 吧台 + 6 组桌椅 ——
            BVBuilder.Box("Counter", new Vector3(4, 1.1f, .7f), new Vector3(-18, FloorY + .55f, -8.7f), wood, t);
            int n = 0;
            foreach (var z in new[] { -14.5f, -11.5f })
                foreach (var x in new[] { -21.5f, -18f, -14.5f })
                {
                    var table = BVBuilder.Box($"Table{n}", new Vector3(1.1f, .75f, 1.1f),
                                              new Vector3(x, FloorY + .375f, z), wood, t);
                    var chairA = BVBuilder.Box("ChairA", new Vector3(.45f, .9f, .45f),
                                  new Vector3(x - .85f, FloorY + .45f, z), dark, table.transform);
                    var chairB = BVBuilder.Box("ChairB", new Vector3(.45f, .9f, .45f),
                                  new Vector3(x + .85f, FloorY + .45f, z), dark, table.transform);
                    // 椅子可以坐（非任务性交互）：朝向桌心，按 E 坐下 / 起身。
                    chairA.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    chairB.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    chairA.AddComponent<SitSpot>();
                    chairB.AddComponent<SitSpot>();
                    n++;
                }

            // —— 点唱机（曲目 = 可替换插槽，clip 留空也有事件日志）——
            var jukebox = BVBuilder.Box("Jukebox", new Vector3(.9f, 1.8f, .6f),
                                        new Vector3(-23.2f, FloorY + .9f, -14.5f), dark, t, rotY: 90f);
            jukebox.AddComponent<AudioSource>();
            jukebox.AddComponent<JukeboxEvent>(); // 冒犯事件②：没人点的歌，只有玩家听见

            // —— 烛金三点位（全部实时、range≤5）+ 门缝冷蓝 ——
            var lc = BVBuilder.PointLight("Lamp_Ceiling", new Vector3(-18, CeilY - .15f, -12.4f), "#D9A441", 5f, 1.4f, realtime: true);
            lc.transform.SetParent(t, true);
            var lb = BVBuilder.PointLight("Lamp_Bar", new Vector3(-18, FloorY + 1.4f, -9.4f), "#D9A441", 4f, 1f, realtime: true);
            lb.transform.SetParent(t, true);
            var lw = BVBuilder.PointLight("Lamp_Wall", new Vector3(-23.8f, FloorY + 1f, -12.4f), "#D9A441", 3.5f, .8f, realtime: true);
            lw.transform.SetParent(t, true);
            var dg = BVBuilder.PointLight("DoorGapLight", new Vector3(-18, FloorY + .1f, -17.1f), "#3D434B", 2.5f, .7f, realtime: true);
            dg.transform.SetParent(t, true); // 实时 4/6

            // —— 烟：看得见光柱，数不清灰尘 ——
            var smokeGo = new GameObject("Smoke");
            var sys = smokeGo.AddComponent<ParticleSystem>();
            var main = sys.main; main.loop = true; main.startLifetime = 8f; main.startSpeed = .05f;
            main.startSize = .6f; main.gravityModifier = 0f; main.maxParticles = 64;
            ColorUtility.TryParseHtmlString("#3D434B", out var smokeCol);
            main.startColor = new Color(smokeCol.r, smokeCol.g, smokeCol.b, .12f);
            var em = sys.emission; em.rateOverTime = .2f;
            var shape = sys.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(6, .2f, 4);
            smokeGo.transform.position = new Vector3(-18, CeilY - .3f, -12.4f);
            smokeGo.transform.SetParent(t, true);

            Debug.Log("[P0] 地下酒馆建好（入口天井 -18,-20 露天）。已知边界：广场地面生成物若盖住天井入口，" +
                      "玩家走不下去——Task 9 串联时在该点开口；点唱机 clip 待音频资产到位后挂上。");
        }

        static void BuildAccess(Transform hall, Material stone)
        {
            // 顶板顶面在天井口会被街面平视看到，高反射石材读作过亮白板（#9 探针归因）；
            // 换深色低反射哑光，室内天棚同步变深，符合地下厅幽暗向。
            var ceilingMat = BVBuilder.PbrMat("#23262B", 0.12f);
            const float riser = -FloorY / StepCount;
            // 厅地板 Floor 是 12×9 的整盒，一直铺到最后一级踏步与梯底平台下面：两者顶面原本都在 FloorY，
            // 与 Floor 顶面共面（y=-2.70）→ 下梯时那一带 z-fighting。把最后一级和平台抬 4mm：
            // 石踏步/石平台的面仍在木地板之上可见，深度上也不再与 Floor 抢同一平面。
            const float StairLift = .004f;
            const float start = P0Task9Linkage.HoleZ0 + ThresholdDepth;
            const float end = start + StepCount * Going;
            for (int i = 0; i < StepCount; i++)
            {
                float top = -(i + 1) * riser;
                if (i == StepCount - 1) top += StairLift;
                Box(hall, $"Stair{i}", new Vector3(1.8f, riser, Going),
                    new Vector3(CenterX, top - riser * .5f, start + (i + .5f) * Going), stone);
            }
            Box(hall, "StairLanding", new Vector3(1.8f, .12f, ApproachEnd - end),
                new Vector3(CenterX, FloorY - .06f + StairLift, (end + ApproachEnd) * .5f), stone);

            var iron = BVBuilder.PbrMat("#14161A", .3f);
            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "W" : "E";
                float x = CenterX + side * 1.02f;
                float wallDepth = ApproachEnd - start;
                float middle = (start + ApproachEnd) * .5f;
                Box(hall, "StairWall" + suffix, new Vector3(.24f, 2.85f, wallDepth),
                    new Vector3(x, -1.33f, middle), stone);
                Box(hall, "StairGuardTop" + suffix, new Vector3(.065f, .065f, wallDepth),
                    new Vector3(x, .84f, middle), iron);
                for (int i = 0; i < 10; i++)
                    Box(hall, $"StairGuard{suffix}{i}", new Vector3(.035f, .78f, .035f),
                        new Vector3(x, .45f, Mathf.Lerp(start + .08f, ApproachEnd - .08f, i / 9f)), iron);
                Box(hall, "StairGuardInfill" + suffix, new Vector3(.037f, .72f, wallDepth),
                    new Vector3(x, .45f, middle), iron).GetComponent<MeshRenderer>().enabled = false;

                float sideWidth = HallEast - CenterX - .92f;
                Box(hall, "CeilingSide" + suffix, new Vector3(sideWidth, .15f, ApproachEnd - HallSouth),
                    new Vector3(CenterX + side * (.92f + sideWidth * .5f), CeilY + .075f, (HallSouth + ApproachEnd) * .5f), ceilingMat);
            }
            Box(hall, "Ceiling", new Vector3(HallEast - HallWest, .15f, HallNorth - ApproachEnd),
                new Vector3(CenterX, CeilY + .075f, (HallNorth + ApproachEnd) * .5f), ceilingMat);
            Box(hall, "DoorHeader", new Vector3(1.8f, .30f, .20f),
                new Vector3(CenterX, -.35f, DoorZ), stone);
        }

        internal static GameObject Box(Transform parent, string name, Vector3 size, Vector3 position, Material material)
        {
            var part = parent.Find(name);
            if (part == null) return BVBuilder.Box(name, size, position, material, parent);
            part.position = position;
            part.localScale = size;
            return part.gameObject;
        }
    }
}
