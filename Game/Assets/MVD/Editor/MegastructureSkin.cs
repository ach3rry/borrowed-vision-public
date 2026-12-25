using UnityEditor;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>幕4 巨构三件套：环（icon/瞳孔隐喻）+ 碟殿（仪式核心外壳）+ 塔阵（雾中剪影）。
    /// 皮肤：Buzludzha 粗野混凝土。环若已由生成器存在则只换材质不移动（保护生成物归属），
    /// 新增件全部进 ArtOverrides/P0_Megastructure。呼吸灯 60bpm = 静息心率。</summary>
    public static class MegastructureSkin
    {
        [MenuItem("Tools/Group 9/P0/Act4 Megastructure Skin")]
        public static void Run()
        {
            var t = BVBuilder.Root("P0_Megastructure");
            var concrete = BVBuilder.PbrMat("#7B8589", 0.35f);  // 粗野混凝土
            var silhouette = BVBuilder.PbrMat("#303E45", 0.2f); // 塔阵雾中剪影

            // 1) 环：找到现有观测所环体只换皮肤；找不到则按坐标契约新建（面朝南=面向小镇）
            var ring = GameObject.Find("ObservatoryRing");
            if (ring == null)
            {
                ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "ObservatoryRing";
                ring.transform.SetPositionAndRotation(new Vector3(18, 20, 85), Quaternion.Euler(90, 0, 0));
                ring.transform.localScale = new Vector3(30, 1.5f, 30);
                ring.transform.SetParent(t, true);
            }
            if (ring.GetComponent<Renderer>()) ring.GetComponent<Renderer>().sharedMaterial = concrete;

            // 2) 呼吸点：环顶一点电弧青，60bpm 正弦（PulseLight 驱动）
            var breath = BVBuilder.PointLight("ArcBreath", new Vector3(18, 22, 85), "#7FD4D8", 14f, 1.2f, realtime: true);
            breath.gameObject.AddComponent<PulseLight>();
            breath.transform.SetParent(t, true); // 实时 1/6

            // 3) 碟殿：扁碟 + 柱芯 + 门厅（首版不可进入，门厅内有朝圣残迹）
            var saucer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            saucer.name = "SaucerHall";
            saucer.transform.SetPositionAndRotation(new Vector3(18, 6, 85), Quaternion.identity);
            saucer.transform.localScale = new Vector3(16, 2, 16);
            saucer.GetComponent<Renderer>().sharedMaterial = concrete;
            saucer.transform.SetParent(t, true);
            BuildSaucerJoints(t, saucer.GetComponent<Renderer>().bounds);
            BVBuilder.Box("CoreColumn", new Vector3(4, 6, 4), new Vector3(18, 3, 85), concrete, t);

            var doorHall = BVBuilder.Box("DoorHall", new Vector3(3, 3, 2), new Vector3(18, 1.5f, 76), concrete, t);
            BVBuilder.Box("BlackDoor", new Vector3(1.8f, 2.6f, .2f), new Vector3(18, 1.3f, 75f),
                          BVBuilder.PbrMat("#14161A", 0.1f), doorHall.transform);
            var chair = BVBuilder.Box("OverturnedChair", new Vector3(.5f, .9f, .5f), new Vector3(18.6f, .45f, 76.6f),
                                      BVBuilder.PbrMat("#6E4A35", 0.3f), doorHall.transform, rotY: 30f);
            chair.transform.rotation = Quaternion.Euler(0, 30, 180); // 倒放：仪式中断的残迹
            BVBuilder.Box("CandleBase", new Vector3(.3f, .5f, .3f), new Vector3(18.0f, .25f, 76.7f),
                          BVBuilder.PbrMat("#14161A", 0.3f), doorHall.transform);
            var candle = BVBuilder.PointLight("CandleGlow", new Vector3(18.1f, .6f, 76.6f), "#D9A441", 2.5f, .5f, realtime: true);
            candle.transform.SetParent(doorHall.transform, true); // 实时 2/6

            // 4) 塔阵：北侧山脊 5 根天线，永远在雾里只给剪影和视差
            for (int i = 0; i < 5; i++)
            {
                float h = 22 + (i % 2) * 4;
                BVBuilder.Box($"Antenna{i}", new Vector3(.6f, h, .6f),
                              new Vector3(-30 + i * 22, h / 2f, 110), silhouette, t);
            }

            // 5) 朝圣路：广场北缘到碟殿门厅的湿石路（8 段，铅灰高光滑）
            var from = new Vector3(21, 0.01f, 28);
            var to = new Vector3(18, 0.01f, 74.5f);
            var stone = BVBuilder.PbrMat("#3D434B", 0.5f);
            for (int i = 0; i < 8; i++)
            {
                float k0 = i / 8f, k1 = (i + 1) / 8f;
                var a = Vector3.Lerp(from, to, k0);
                var b = Vector3.Lerp(from, to, k1);
                var mid = (a + b) / 2f;
                var dir = b - a;
                BVBuilder.Box($"Path{i}", new Vector3(3, .08f, dir.magnitude + .1f), mid, stone, t,
                              rotY: Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            }

            // 6) 干雨圈：环脚下雨到半空化雾（DryRainZone 在运行时给 RainyWeather 的粒子接 Kill 触发器）
            var dryGo = new GameObject("DryRainVolume");
            var sphere = dryGo.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 18;
            sphere.center = Vector3.zero;
            dryGo.transform.position = new Vector3(18, 8, 85);
            dryGo.transform.SetParent(t, true);
            dryGo.AddComponent<DryRainZone>(); // 雨粒子运行时才创建，编辑期接线抓不到
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (!ps.name.Contains("Rain")) continue;
                var trig = ps.trigger;
                trig.enabled = true;
                trig.SetCollider(0, sphere);
                trig.inside = ParticleSystemOverlapAction.Kill;
                EditorUtility.SetDirty(ps);
            }

            Debug.Log("[P0] 巨构三件套换装完成：环混凝土 + 呼吸 60bpm + 碟殿门厅 + 塔阵剪影 + 朝圣路 + 干雨圈。" +
                      "从主街看三者必须读作「同一座设施」。");
        }

        static void BuildSaucerJoints(Transform parent, Bounds shell)
        {
            var joints = new GameObject("PanelJoints").transform;
            joints.SetParent(parent, false);
            float radius = Mathf.Min(shell.extents.x, shell.extents.z);
            int count = Mathf.RoundToInt(2f * Mathf.PI * radius / 7f);
            var sealant = BVBuilder.PbrMat("#14161A", .35f);
            const float coreRadius = 2.8f;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + .5f) * 360f / count;
                var direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                var center = shell.center + direction * ((radius + coreRadius) * .5f);
                center.y = shell.min.y - .008f;
                BVBuilder.Box($"Joint_{i:D2}", new Vector3(.045f, .018f, radius - coreRadius - .08f),
                              center, sealant, joints, rotY: angle, collision: false);
            }
        }
    }
}
