using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static partial class P1TavernInterior
    {
        const string Kit = "Assets/Art/Props/RoomKit/Tavern/";
        const string Timber = TownMVDGenerator.Root + "Art/Materials/P1_Night_FacadeTimber.mat";
        const string BarJoinery = TownMVDGenerator.Root + "Art/Materials/P1_Finish_BarJoinery.mat";
        const float Floor = -2.7f;
        const float CounterZ = -9.75f;
        const float BackbarZ = -8.18f;
        const string Claret = "pub_bottle_claret";
        const string Round = "pub_bottle_round";
        const string Clear = "pub_bottle_clear";
        const string Glass = "pub_tumbler";
        const string Highball = "pub_highball";
        const string Wine = "pub_wine_glass";
        const string Coupe = "pub_coupe";
        const string Mug = "pub_beer_mug";
        const string Bitters = "pub_bottle_bitters";
        const string Syrup = "pub_bottle_syrup";
        const string Square = "pub_bottle_square";
        const string Longneck = "pub_bottle_longneck";
        const string Ale = "pub_bottle_ale";
        const string Flask = "pub_bottle_flask";
        const string Stoneware = "pub_bottle_stoneware";

        static readonly string[] Models =
        {
            "pub_service_counter", "pub_back_cabinet", "pub_wall_bench", Claret, Round, Clear, Glass,
            "pub_counter_return", "pub_bar_canopy", "pub_rinse_station", Square, Longneck, Ale, Flask, Stoneware,
            "pub_glasswash", "pub_mix_station", "pub_pass_tray", "pub_service_wear",
            Highball, Wine, Coupe, Mug, Bitters, Syrup
        };

        [MenuItem("Tools/Group 9/P1/Import New Tavern Models")]
        public static void BakeAssets()
        {
            foreach (string model in new[] { Claret, Round, Clear })
                StabilizeLiquid(Surface(model + "_spirit"));
            foreach (var id in Models)
            {
                string path = Kit + id + ".prefab";
                string sourcePath = Kit + id + ".fbx";
                var savedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool isNew = savedPrefab == null;
                if (!isNew && !Array.Exists(savedPrefab.GetComponentsInChildren<MeshRenderer>(),
                    renderer => Array.Exists(renderer.sharedMaterials, slot => AssetDatabase.GetAssetPath(slot) == sourcePath)))
                    continue;
                var prefab = isNew
                    ? (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(sourcePath))
                    : PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>())
                        renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, slot =>
                            isNew || AssetDatabase.GetAssetPath(slot) == sourcePath ? Surface(slot.name) : slot);
                    PrefabUtility.SaveAsPrefabAsset(prefab, path, out bool saved);
                    if (!saved) throw new IOException(path);
                }
                finally
                {
                    if (isNew) UnityEngine.Object.DestroyImmediate(prefab);
                    else PrefabUtility.UnloadPrefabContents(prefab);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[TavernAssets] 吧台、背柜、卡座、瓶具 Prefab 已就绪。");
        }

        static void StabilizeLiquid(Material liquid)
        {
            if (liquid.GetFloat("_Surface") == 0f) return;
            // 液面参加不透明深度，瓶壳保留单层透明高光。分开瓶体和液体的绘制，避免相机转动时交换顺序。
            liquid.SetFloat("_Surface", 0f);
            liquid.SetFloat("_ZWrite", 1f);
            liquid.SetFloat("_SrcBlend", (float)BlendMode.One);
            liquid.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            liquid.SetFloat("_DstBlend", (float)BlendMode.Zero);
            liquid.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            liquid.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            liquid.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            liquid.SetOverrideTag("RenderType", "Opaque");
            var color = liquid.color;
            color.a = 1f;
            liquid.color = color;
            liquid.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(liquid);
        }

        [MenuItem("Tools/Group 9/P1/Rebuild Tavern Interior")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BakeAssets();
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var hall = GameObject.Find(BVBuilder.RootName + "/P0_BasementBar");
            if (hall == null) throw new InvalidOperationException("V03 缺酒馆壳体。");
            Place(hall.transform, Load<Material>(BarJoinery), Vector3.zero, V03Cubemap);
            // 本入口打开的是已保存的 V03，环境光/雾随场景载入即为终态，可直接烘。
            BakeReflection(hall.transform, V03Cubemap);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存酒馆室内。");
            Debug.Log("[TavernInterior] 酒馆室内已保存。");
        }

        /// <summary>旧图布置坐标原点偏移（V03 = 零；LayoutB = 酒馆壳体世界位）。所有内部
        /// 坐标沿用 V03 旧值，写入时统一加 O，保证同一套布置可落到任意容器位置（#20）。
        /// 只支持平移，不支持旋转的壳体。仅在 Place 执行期间有效（try/finally 复位）。</summary>
        static Vector3 O;

        /// <summary>各场景专属的反射 Cubemap 资产（#20）。V03 与 LayoutB 各一份，互不写对方。</summary>
        public const string V03Cubemap = "Assets/Art/Props/RoomKit/Tavern/Reflection/V03_Tavern.cubemap";
        public const string LayoutBCubemap = "Assets/Art/Props/RoomKit/Tavern/Reflection/LayoutB_Tavern.cubemap";

        /// <summary>陈设根与反射探针在酒馆壳体下的相对层级（BakeReflection 按此找回探针）。</summary>
        public const string InteriorRootName = "TavernInterior";
        const string ProbePath = InteriorRootName + "/TavernReflection";

        /// <summary>旧图坐标常量 → 当前场景世界坐标。只能传字面旧坐标，不能传已含偏移的动态值
        /// （如 renderer.bounds、transform.position），否则二次偏移。</summary>
        static Vector3 At(float x, float y, float z) => new Vector3(x + O.x, y + O.y, z + O.z);

        /// <summary>摆放酒馆精细陈设（纯布置，**不烘反射**）。反射必须等场景的环境光、月光、雾
        /// 全部配好之后再调 <see cref="BakeReflection"/>——否则玻璃/酒瓶/金属反射到的是未完成的环境
        /// （#20 审查）。</summary>
        /// <param name="origin">布置原点偏移（V03 传零）。</param>
        internal static void Place(Transform hall, Material joinery, Vector3 origin, string cubemapAssetPath)
        {
            O = origin;
            try { Build(hall, joinery, cubemapAssetPath); }
            finally { O = Vector3.zero; }
        }

        /// <summary>烘酒馆反射并落独立 Cubemap 资产。在场景光照/雾配置完成后调用；可重复调用，
        /// 每次按当前环境重新烘（原位更新保 GUID）。烘焙失败保留资产里的旧反射并抛异常。</summary>
        public static void BakeReflection(Transform hall, string cubemapAssetPath)
        {
            var probeTransform = hall.Find(ProbePath);
            var probe = probeTransform != null ? probeTransform.GetComponent<ReflectionProbe>() : null;
            if (probe == null) throw new InvalidOperationException("酒馆缺反射探针——先调 P1TavernInterior.Place。");
            BakeCubemap(probe, cubemapAssetPath);
        }

        static void Build(Transform hall, Material joinery, string cubemapAssetPath)
        {
            // 白盒锚点保留给幕三契约。新碰撞跟随实际可见资产。
            hall.Find("Counter").gameObject.SetActive(false);
            for (int i = 0; i < 6; i++) hall.Find("Table" + i).gameObject.SetActive(false);
            foreach (string oldName in new[] { "P1_BarFurniture", "P1_BarJoineryAndLife", "P1_BarLightFittings" })
            {
                var old = hall.parent.Find(oldName);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            var root = hall.Find(InteriorRootName);
            if (root == null)
            {
                root = new GameObject(InteriorRootName).transform;
                root.SetParent(hall, false);
            }
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);

            var counter = Model(root, "pub_service_counter", -18f, Floor, CounterZ, 180f);
            Collision(counter, new Vector3(4.08f, 1.07f, .91f), At(-18f, Floor + .535f, CounterZ));
            var backbar = Model(root, "pub_back_cabinet", -18f, Floor, BackbarZ, 180f);
            Collision(backbar, new Vector3(4.10f, 2.2f, .47f), At(-18f, Floor + 1.1f, BackbarZ));
            Stock(backbar);
            var wing = Model(root, "pub_counter_return", -19.72f, Floor, -8.86f);
            Face(wing, "GEO-GuestPanel", Vector3.left);
            Collision(wing, new Vector3(.65f, 1.07f, 1.06f), At(-19.72f, Floor + .535f, -8.86f));
            var canopy = Model(root, "pub_bar_canopy", -18f, Floor, -8.85f, 180f);
            Face(canopy, "GEO-Frieze", Vector3.back);
            HangGlasses(canopy);
            ServiceStations(counter, backbar, wing);

            var bench = Model(root, "pub_wall_bench", -23.47f, Floor, -11.00f, -90f);
            Collision(bench, new Vector3(.58f, .98f, 1.84f), At(-23.47f, Floor + .49f, -11f));
            Table(root, -22.32f, -11.02f, "BoothTable");
            Seat(root, -21.47f, -10.94f, 78f);
            Model(root, Glass, -22.26f, Floor + .775f, -11.20f);
            Model(root, Glass, -22.41f, Floor + .775f, -11.11f);

            Table(root, -20.35f, -13.53f, "SharedTable");
            Seat(root, -21.17f, -13.48f, -73f);
            Seat(root, -20.18f, -12.72f, -13f);
            Model(root, Round, -20.53f, Floor + .775f, -13.46f, 155f);
            Model(root, Glass, -20.19f, Floor + .775f, -13.78f);
            Table(root, -14.08f, -13.55f, "EastTable");
            Seat(root, -14.64f, -14.16f, -135f);
            Seat(root, -13.45f, -13.04f, 41f);
            // 东北空出靠墙的 2.5 m，供独立钢琴及琴凳之后试摆。

            foreach (float x in new[] { -20f, -16f })
                BVBuilder.Box("CeilingBeam", new Vector3(.18f, .20f, 8.7f),
                    At(x, -.28f, -12.4f), joinery, root, collision: false);
            BVBuilder.Box("BoothWainscot", new Vector3(.055f, 1.18f, 4.37f),
                At(-23.830f, Floor + .59f, -11.24f), joinery, root, collision: false);
            BVBuilder.Box("BoothCapping", new Vector3(.092f, .071f, 4.47f),
                At(-23.811f, Floor + 1.181f, -11.24f), joinery, root, collision: false);
            BVBuilder.Box("BoothSkirting", new Vector3(.084f, .136f, 4.42f),
                At(-23.818f, Floor + .069f, -11.24f), joinery, root, collision: false);
            for (int panel = -3; panel <= 3; panel++)
                BVBuilder.Box("BoothStile", new Vector3(.071f, 1.07f, .045f),
                    At(-23.816f, Floor + .59f, -11.24f + panel * .62f), joinery, root, collision: false);
            var rail = Surface("TavernBrass");
            BVBuilder.Box("BoothCoatRail", new Vector3(.060f, .12f, 1.17f),
                At(-23.82f, -1.04f, -12.83f), joinery, root, collision: false);
            foreach (float z in new[] { -13.14f, -12.66f, -12.39f })
            {
                BVBuilder.Box("BoothHookNeck", new Vector3(.087f, .028f, .027f),
                    At(-23.75f, -1.045f, z), rail, root, collision: false);
                BVBuilder.Box("BoothHookTip", new Vector3(.027f, .057f, .028f),
                    At(-23.712f, -1.027f, z), rail, root, collision: false);
            }

            var barLight = hall.Find("Lamp_Bar").GetComponent<Light>();
            // 吊灯灯罩距台面约半米：142 度 1.42 强度会把锌面照成过曝白斑，收窄放暗。
            Pendant(root, barLight, -18.20f, -9.73f, 0.95f, 3.4f);
            barLight.spotAngle = 112f;
            barLight.innerSpotAngle = 60f;
            barLight.shadows = LightShadows.Soft;
            barLight.shadowStrength = .54f;
            BVBuilder.Box("ServiceSconce", new Vector3(.28f, .044f, .052f),
                At(-17.64f, -.523f, -9.23f), Surface("TavernServiceSteel"), canopy.transform, collision: false);
            BVBuilder.Box("ServiceSconceDiffuser", new Vector3(.22f, .006f, .028f),
                At(-17.64f, -.547f, -9.23f), Surface("TavernBulbSconce"), canopy.transform, collision: false);
            // 复用原厅灯照亮工作面、中央瓶架和出杯端，保留入口的灯光预算。
            var serviceLamp = hall.Find("Lamp_Ceiling").GetComponent<Light>();
            serviceLamp.transform.position = At(-17.64f, -.57f, -9.23f);
            serviceLamp.type = LightType.Spot;
            serviceLamp.color = Html("#E8D3B1");
            serviceLamp.range = 3.3f;
            serviceLamp.intensity = 2.65f;
            serviceLamp.spotAngle = 151f;
            serviceLamp.innerSpotAngle = 102f;
            serviceLamp.transform.LookAt(At(-17.82f, -1.68f, -8.69f));
            P1RoomAssets.Place(root, "pub_wall_lantern", At(-23.60f, -1.45f, -10.65f), 90f);
            var wall = hall.Find("Lamp_Wall").GetComponent<Light>();
            wall.transform.position = At(-23.32f, -1.25f, -10.65f);
            wall.color = Html("#E4BA8E");
            wall.intensity = 2.1f;
            wall.range = 4.75f;

            // 工位聚光收窄放远：原 151 度 2.65 强度在 1.1 米外直照锌面，形成过曝白斑。
            serviceLamp.intensity = 1.95f;
            serviceLamp.range = 3.8f;
            serviceLamp.spotAngle = 118f;
            serviceLamp.innerSpotAngle = 70f;

            // 入口门缝灯原是冷环境补光，半径拉大让梯段与门厅可辨。
            var doorGap = Array.Find(hall.GetComponentsInChildren<Light>(true), l => l.name == "DoorGapLight");
            if (doorGap != null)
            {
                doorGap.range = 3.2f;
                doorGap.intensity = 1f;
            }

            // 两张客桌各挂一盏小吊灯、东墙一盏壁灯：灯具实物作光源，恢复座位区可辨度而不全厅提亮。
            FillPendant(root, -20.35f, -13.53f);
            FillPendant(root, -14.08f, -13.55f);
            P1RoomAssets.Place(root, "pub_wall_lantern", At(-12.35f, -1.45f, -12.30f), -90f);
            var eastGo = new GameObject("Lamp_East");
            eastGo.transform.SetParent(root, false);
            eastGo.transform.position = At(-12.63f, -1.25f, -12.30f);
            var east = eastGo.AddComponent<Light>();
            east.type = LightType.Point;
            east.color = Html("#E4BA8E");
            east.intensity = 1.55f;
            east.range = 4.2f;

            // 暗部反弹（PR57 复审方向：柔和局部间接光过渡，非均匀提亮、非强聚光）：
            // 两盏无阴影低强度暖灰点光，把座位区与背柜区从近黑里抬出来。
            foreach (var bounce in new[] { (-20f, -13f, .40f, 9f), (-18f, -6.5f, .35f, 7f) })
            {
                var bounceGo = new GameObject("TavernAmbient");
                bounceGo.transform.SetParent(root, false);
                bounceGo.transform.position = At(bounce.Item1, -1.1f, bounce.Item2);
                var bounceLight = bounceGo.AddComponent<Light>();
                bounceLight.type = LightType.Point;
                bounceLight.color = Html("#8A7A66");
                bounceLight.intensity = bounce.Item3;
                bounceLight.range = bounce.Item4;
                bounceLight.shadows = LightShadows.None;
            }

            // 金属与玻璃没有环境回填时只剩窄高光边；一张盒投影探针罩住整个厅。
            // 这里只建探针，不烘——烘焙见 BakeReflection（必须等场景光照/雾配好之后）。
            // 若该场景的反射资产已存在，先绑上，避免重建期间出现「探针无反射」的窗口。
            var probeGo = new GameObject("TavernReflection");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.position = At(-18f, -1.48f, -12.35f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.boxProjection = true;
            probe.size = new Vector3(11.4f, 2.3f, 8.6f);
            probe.center = Vector3.zero;
            probe.intensity = 1f;
            var previous = AssetDatabase.LoadAssetAtPath<Cubemap>(cubemapAssetPath);
            if (previous != null)
            {
                probe.customBakedTexture = previous;
                probe.bakedTexture = previous;
            }
        }

        /// <summary>用临时相机在探针位置烘一张立方体贴图并落独立资产（#20）。
        /// 批量模式里 Baked/Custom 的 RenderProbe 都产不出烘焙纹理（空纹理会让盒内采样出错成品红块），
        /// 所以手动烘。每个场景各自一份资产、GUID 稳定；重建只更新内容，不往场景文件里塞子资产。
        ///
        /// 落盘走 CPU 像素路径（RenderToCubemap → 逐面 ReadPixels → SetPixels → Apply），依据 Unity 官方
        /// 「从编辑器脚本创建 Cubemap 并存为资产」的写法。不用 Graphics.CopyTexture：官方文档写明它是 GPU
        /// 拷贝、仅双方 isReadable 时才「尝试」同步 CPU，之后盲目 Apply 还可能把旧数据拷回 GPU。
        ///
        /// 尚未实测（#20）：像素是否真写进磁盘、关开编辑器后是否还在。验证法：记下日志里的平均亮度，
        /// 改一盏灯重建（数值应变），关开编辑器再读（数值应保持），并看玻璃/金属的实际反射而非仅非 null。</summary>
        static void BakeCubemap(ReflectionProbe probe, string cubemapAssetPath)
        {
            const int faceSize = 256;
            var format = TextureFormat.RGBAHalf;
            Color[][] faces = null;
            var bakeGo = new GameObject("TavernProbeBakeCamera");
            var cube = new RenderTexture(faceSize, faceSize, 24, RenderTextureFormat.ARGBHalf)
            { dimension = TextureDimension.Cube, name = "TavernProbeBake" };
            var readback = new Texture2D(faceSize, faceSize, format, false, true);
            var previousActive = RenderTexture.active;
            try
            {
                bakeGo.transform.SetPositionAndRotation(probe.transform.position, Quaternion.identity);
                var bakeCamera = bakeGo.AddComponent<Camera>();
                bakeCamera.cullingMask = ~0;
                bakeCamera.nearClipPlane = .05f;
                bakeCamera.farClipPlane = 40f;
                bakeCamera.clearFlags = CameraClearFlags.SolidColor;
                bakeCamera.backgroundColor = new Color(.045f, .038f, .032f, 1f);
                bakeCamera.fieldOfView = 90f;
                bakeCamera.allowHDR = true;
                if (!bakeCamera.RenderToCubemap(cube))
                    throw new IOException("反射探针烘焙失败（RenderToCubemap 返回 false）。");

                // 六面全部读回 CPU 后才允许动资产——任何一面失败都不会留下部分覆盖的旧资产。
                faces = new Color[6][];
                for (int face = 0; face < 6; face++)
                {
                    // Graphics.SetRenderTarget 设置的就是当前渲染目标，ReadPixels 会从该目标读取。
                    // 不要再 RenderTexture.active = cube——那会重置到默认面（+X），六面读成同一面（#20 复审）。
                    Graphics.SetRenderTarget(cube, 0, (CubemapFace)face);
                    readback.ReadPixels(new Rect(0, 0, faceSize, faceSize), 0, 0, false);
                    readback.Apply(false, false);
                    faces[face] = readback.GetPixels();
                }
            }
            finally
            {
                RenderTexture.active = previousActive;
                UnityEngine.Object.DestroyImmediate(bakeGo);
                cube.Release();
                UnityEngine.Object.DestroyImmediate(cube);
                UnityEngine.Object.DestroyImmediate(readback);
            }

            // 自检：空烘焙纹理正是「成品红块」的来源。烘出来一片死黑说明渲染没发生，宁可报错也不落盘。
            float sum = 0f;
            foreach (var facePixels in faces) foreach (var c in facePixels) sum += c.r + c.g + c.b;
            float mean = sum / (faces.Length * faces[0].Length * 3f);
            if (mean < .002f)
                throw new IOException($"反射烘焙结果近乎全黑（平均亮度 {mean:F4}），已放弃落盘，保留旧反射。");
            // 像素校验和：写进日志。两次重建 hash 相同 = 环境没变；改灯后 hash 应变——
            // 这是判断「资产是否真被重写」的量化依据（#20），不能只看日志说成功。
            string bakedHash = Checksum(faces);
            RequireDistinctFaces(faces, cubemapAssetPath);

            Directory.CreateDirectory(Path.GetDirectoryName(cubemapAssetPath));
            Cubemap asset = AssetDatabase.LoadAssetAtPath<Cubemap>(cubemapAssetPath);
            if (asset != null && (asset.width != faceSize || asset.format != format))
            {
                // 旧 LDR 128 资产升级到 HDR 256：先确认本轮烘焙有效，再替换；旧资产不再被引用。
                AssetDatabase.DeleteAsset(cubemapAssetPath);
                asset = null;
            }
            bool fresh = asset == null;
            if (fresh)
            {
                asset = new Cubemap(faceSize, format, true) { name = Path.GetFileNameWithoutExtension(cubemapAssetPath) };
                AssetDatabase.CreateAsset(asset, cubemapAssetPath);
            }
            for (int face = 0; face < 6; face++) asset.SetPixels(faces[face], (CubemapFace)face);
            asset.Apply(true);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            // 写入后从资产读回像素核对：CPU 侧确实换成了本轮内容，而不是只改了 GPU。
            var readBack = new Color[6][];
            for (int face = 0; face < 6; face++) readBack[face] = asset.GetPixels((CubemapFace)face);
            string storedHash = Checksum(readBack);

            probe.customBakedTexture = asset;
            probe.bakedTexture = asset;
            EditorUtility.SetDirty(probe);
            if (probe.customBakedTexture == null) throw new IOException("反射探针未绑定烘焙纹理。");
            if (storedHash != bakedHash)
                throw new IOException($"反射写入后读回不一致：烘出 {bakedHash}，资产内 {storedHash}。资产可能未被真正更新。");
            // 哈希写进日志：同环境两次重建应相同、改灯后应变化——判断资产是否真被重写的量化依据（#20）。
            Debug.Log($"[TavernInterior] 反射已烘并落盘 {cubemapAssetPath}（{faceSize}x{faceSize} {format}，{(fresh ? "新建" : "原位更新保 GUID")}，" +
                       $"平均亮度 {mean:F4}，像素哈希 {bakedHash}，位置 {probe.transform.position}）。");
        }

        /// <summary>六面里任意两面逐像素相同 = 立方体被读成了同一个面。必须在写资产之前拦下。</summary>
        public static void RequireDistinctFaces(Color[][] faces, string what)
        {
            for (int a = 0; a < faces.Length; a++)
                for (int b = a + 1; b < faces.Length; b++)
                    if (SamePixels(faces[a], faces[b]))
                        throw new IOException(
                            $"{what} 的 {(CubemapFace)a} 面与 {(CubemapFace)b} 面像素完全相同——立方体六面被读成了同一面，已放弃落盘。");
        }

        static bool SamePixels(Color[] first, Color[] second)
        {
            if (first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++)
            {
                if ((uint)(first[i].r * 255f + .5f) != (uint)(second[i].r * 255f + .5f)) return false;
                if ((uint)(first[i].g * 255f + .5f) != (uint)(second[i].g * 255f + .5f)) return false;
                if ((uint)(first[i].b * 255f + .5f) != (uint)(second[i].b * 255f + .5f)) return false;
            }
            return true;
        }

        /// <summary>六面像素的稳定校验和。只取各通道高 8 位，避免浮点末位差异造成假报警。</summary>
        static string Checksum(Color[][] faces)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (var facePixels in faces)
                    foreach (var c in facePixels)
                    {
                        h = (h ^ (uint)(c.r * 255f + .5f)) * 16777619u;
                        h = (h ^ (uint)(c.g * 255f + .5f)) * 16777619u;
                        h = (h ^ (uint)(c.b * 255f + .5f)) * 16777619u;
                    }
                return h.ToString("X8");
            }
        }

        static void FillPendant(Transform root, float x, float z)
        {
            var go = new GameObject("TavernTablePendant");
            go.transform.SetParent(root, false);
            var light = go.AddComponent<Light>();
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .6f;
            Pendant(root, light, x, z, 1.12f, 3.3f);
        }

        static void ServiceStations(GameObject counter, GameObject backbar, GameObject wing)
        {
            var wash = Model(backbar.transform, "pub_glasswash", -17.97f, Floor + .970f, -8.24f, 180f);
            Face(wash, "GEO-Splashback", Vector3.forward);
            var drainer = Part(wash, "GEO-DrainRackArch").bounds;
            var drainRail = Part(wash, "GEO-DrainRackRail").bounds;
            Model(wash.transform, Highball, drainRail.center.x, drainer.max.y, drainer.center.z, -39f, worldTarget: true);

            // 台面高度取自世界 bounds，转回旧图坐标系（Model 内会再加 O）。
            float workY = Part(counter, "GEO-ZincCountertop").bounds.max.y - O.y;
            Model(counter.transform, "pub_mix_station", -18.10f, workY, CounterZ + .104f, 180f);
            Model(counter.transform, Bitters, -17.58f, workY, CounterZ + .17f, 168f);
            Model(counter.transform, Syrup, -17.48f, workY, CounterZ + .28f, 195f);
            var pass = Model(counter.transform, "pub_pass_tray", -16.50f, workY, CounterZ + .02f, 180f);
            var coaster = Part(pass, "GEO-CorkCoaster").bounds;
            Model(pass.transform, Highball, coaster.center.x, coaster.max.y, coaster.center.z, worldTarget: true);
            var ledger = P1RoomAssets.Place(counter.transform, "hotel_book",
                At(-17.08f, workY, CounterZ - .20f), 14f);
            ledger.name = "ServiceLedger";
            Model(wing.transform, Stoneware, -19.70f, Floor + 1.072f, -8.70f, 18f);

            Model(counter.transform, "pub_service_wear", -16.80f, workY + .0006f, CounterZ - .235f);
            Model(counter.transform, "pub_service_wear", -18.47f, workY + .0006f, CounterZ - .070f, 182f);
        }

        static void HangGlasses(GameObject canopy)
        {
            var rack = Array.FindAll(canopy.GetComponentsInChildren<MeshRenderer>(),
                mesh => mesh.name.StartsWith("GEO-CupRackChannel", StringComparison.Ordinal));
            Array.Sort(rack, (first, second) => first.bounds.center.x.CompareTo(second.bounds.center.x));
            if (rack.Length != 4) throw new InvalidOperationException("吊杯架缺少四根导轨。");
            string[] stems = { Wine, Coupe, Wine };
            for (int i = 0; i < stems.Length; i++)
            {
                Vector3 slot = (rack[i].bounds.center + rack[i + 1].bounds.center) * .5f;
                if (i == 2) slot.z += .038f;
                foreach (float side in new[] { -.028f, .028f })
                    BVBuilder.Box("StemGuide", new Vector3(.021f, .012f, .235f),
                        slot + new Vector3(side, -.009f, 0), Surface("TavernServiceSteel"),
                        canopy.transform, collision: false);
                var cup = Model(canopy.transform, stems[i], slot.x, slot.y, slot.z, worldTarget: true);
                var bounds = P1RoomAssets.Bounds(cup);
                cup.transform.RotateAround(bounds.center, Vector3.right, 180f);
                cup.transform.position -= Vector3.up * bounds.size.y;
            }
        }

        static void Stock(GameObject backbar)
        {
            // 按取用习惯分三格：左格陈酒与高瓶、中格常用烈酒与苦精、右格杯具集群，保留右侧出杯操作位。
            // 左格下层（葡萄酒与长颈酒）
            Model(backbar.transform, Claret, -19.74f, Floor + 1.306f, BackbarZ - .053f, 173f);
            Model(backbar.transform, Claret, -19.62f, Floor + 1.306f, BackbarZ + .028f, 192f);
            Model(backbar.transform, Longneck, -19.47f, Floor + 1.306f, BackbarZ - .059f, 164f);
            Model(backbar.transform, Longneck, -19.34f, Floor + 1.306f, BackbarZ + .035f, 186f);
            Model(backbar.transform, Bitters, -19.16f, Floor + 1.306f, BackbarZ - .062f, 155f);
            Model(backbar.transform, Round, -19.01f, Floor + 1.306f, BackbarZ + .018f, 198f);
            // 左格上层（陈年烈酒与陶壶）
            Model(backbar.transform, Stoneware, -19.68f, Floor + 1.706f, BackbarZ - .015f, 176f);
            Model(backbar.transform, Clear, -19.49f, Floor + 1.706f, BackbarZ + .038f, 165f);
            Model(backbar.transform, Round, -19.28f, Floor + 1.706f, BackbarZ + .032f, 191f);
            Model(backbar.transform, Square, -19.10f, Floor + 1.706f, BackbarZ - .019f, 170f);
            // 中格下层（常用基酒与艾尔）
            Model(backbar.transform, Ale, -18.54f, Floor + 1.306f, BackbarZ - .043f, 179f);
            Model(backbar.transform, Ale, -18.43f, Floor + 1.306f, BackbarZ + .034f, 200f);
            Model(backbar.transform, Ale, -18.31f, Floor + 1.306f, BackbarZ - .048f, 168f);
            Model(backbar.transform, Flask, -18.08f, Floor + 1.306f, BackbarZ - .049f, 160f);
            Model(backbar.transform, Square, -17.90f, Floor + 1.306f, BackbarZ + .038f, 185f);
            Model(backbar.transform, Bitters, -17.74f, Floor + 1.306f, BackbarZ - .054f, 208f);
            // 中格上层（糖浆、陶壶、清酒、威士忌）
            Model(backbar.transform, Claret, -18.48f, Floor + 1.706f, BackbarZ + .020f, 184f);
            Model(backbar.transform, Syrup, -18.21f, Floor + 1.706f, BackbarZ + .058f, 182f);
            Model(backbar.transform, Stoneware, -17.94f, Floor + 1.706f, BackbarZ - .055f, 193f);
            Model(backbar.transform, Clear, -17.75f, Floor + 1.706f, BackbarZ + .026f, 168f);
            // 右格下层（常用杯具成组）
            Model(backbar.transform, Mug, -16.92f, Floor + 1.306f, BackbarZ - .048f, 28f);
            Model(backbar.transform, Mug, -16.74f, Floor + 1.306f, BackbarZ + .024f, 64f);
            Model(backbar.transform, Mug, -16.56f, Floor + 1.306f, BackbarZ - .052f, 98f);
            Model(backbar.transform, Highball, -16.36f, Floor + 1.306f, BackbarZ - .068f);
            Model(backbar.transform, Highball, -16.26f, Floor + 1.306f, BackbarZ + .018f);
            Model(backbar.transform, Glass, -16.14f, Floor + 1.306f, BackbarZ - .042f);
            Model(backbar.transform, Glass, -16.03f, Floor + 1.306f, BackbarZ + .012f);
            // 右格上层（高脚杯与蝶形杯成组）
            Model(backbar.transform, Coupe, -16.86f, Floor + 1.706f, BackbarZ - .028f);
            Model(backbar.transform, Coupe, -16.70f, Floor + 1.706f, BackbarZ + .024f);
            Model(backbar.transform, Wine, -16.46f, Floor + 1.706f, BackbarZ - .030f);
            Model(backbar.transform, Wine, -16.31f, Floor + 1.706f, BackbarZ + .022f);
            // 操作台面备杯（保留伊万取用空位）
            Model(backbar.transform, Glass, -16.51f, Floor + .970f, BackbarZ - .084f);
            Model(backbar.transform, Wine, -16.35f, Floor + .970f, BackbarZ - .071f);
        }

        static void Pendant(Transform root, Light light, float x, float z, float intensity, float range)
        {
            var pendant = P1RoomAssets.Place(root, "pub_pendant", At(x, -1.147f, z));
            var bulb = Array.Find(pendant.GetComponentsInChildren<MeshRenderer>(), r => r.name == "GEO-PendantBulb");
            if (bulb == null) throw new InvalidOperationException("酒馆吊灯缺灯泡网格。");
            bulb.sharedMaterial = Surface("TavernBulb");
            light.transform.position = new Vector3(x + O.x, bulb.bounds.min.y - .073f, z + O.z);
            light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            light.type = LightType.Spot;
            light.spotAngle = 142f;
            light.innerSpotAngle = 94f;
            light.color = Html("#F4CE9B");
            light.intensity = intensity;
            light.range = range;
        }

        static void Table(Transform root, float x, float z, string name)
        {
            var table = P1RoomAssets.Place(root, "pub_table", At(x, Floor, z));
            table.name = name;
            var edge = table.AddComponent<CapsuleCollider>();
            edge.radius = .55f;
            edge.height = 1.1f;
            edge.center = table.transform.InverseTransformPoint(At(x, Floor + .48f, z));
        }

        static void Seat(Transform root, float x, float z, float yaw)
        {
            var chair = P1RoomAssets.Place(root, "pub_chair", At(x, Floor, z), yaw);
            var shape = P1RoomAssets.Bounds(chair);
            var box = chair.AddComponent<BoxCollider>();
            box.center = chair.transform.InverseTransformPoint(shape.center);
            box.size = new Vector3(.43f, shape.size.y, .44f);
        }

        static void Collision(GameObject target, Vector3 worldSize, Vector3 center)
        {
            var box = target.AddComponent<BoxCollider>();
            box.center = target.transform.InverseTransformPoint(center);
            Vector3 size = target.transform.InverseTransformVector(worldSize);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }

        /// <param name="worldTarget">true = (x,y,z) 已是世界坐标（如取自其他物件 bounds），不再加 O。</param>
        static GameObject Model(Transform root, string id, float x, float y, float z, float yaw = 0f, bool worldTarget = false)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Kit + id + ".prefab"), root);
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.rotation;
            var bounds = P1RoomAssets.Bounds(model);
            float ox = worldTarget ? 0f : O.x, oy = worldTarget ? 0f : O.y, oz = worldTarget ? 0f : O.z;
            model.transform.position += new Vector3(x + ox - bounds.center.x, y + oy - bounds.min.y, z + oz - bounds.center.z);
            if (id.StartsWith("pub_bottle_", StringComparison.Ordinal))
            {
                var label = Array.Find(model.GetComponentsInChildren<MeshRenderer>(),
                    mesh => mesh.name == "GEO-PaperPlaque" || mesh.name == "GEO-InkStamp");
                if (label != null) Face(model, label.name, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            }
            return model;
        }

        static void Face(GameObject model, string part, Vector3 direction)
        {
            var marker = Part(model, part);
            var pivot = P1RoomAssets.Bounds(model).center;
            var normal = Vector3.ProjectOnPlane(marker.bounds.center - pivot, Vector3.up);
            model.transform.RotateAround(pivot, Vector3.up, Vector3.SignedAngle(normal, direction, Vector3.up));
        }

        static MeshRenderer Part(GameObject model, string name)
        {
            return Array.Find(model.GetComponentsInChildren<MeshRenderer>(), renderer => renderer.name == name)
                ?? throw new InvalidOperationException(model.name + " 缺部件 " + name);
        }

        static Material Surface(string key)
        {
            string path = Kit + key + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);

            var properties = key switch
            {
                "TavernOak" => ("#B99679", .26f, 0f, 1f),
                "TavernPanel" => ("#896950", .19f, 0f, 1f),
                "TavernBrass" => ("#D4B07A", .66f, .92f, 1f),
                "TavernZinc" => ("#9BA3A8", .62f, .86f, 1f),
                "TavernLeather" => ("#633B34", .32f, 0f, 1f),
                "TavernPaper" => ("#FFFFFF", .16f, 0f, 1f),
                "TavernWarmPaper" => ("#FFFFFF", .16f, 0f, 1f),
                "TavernSlatePaper" => ("#FFFFFF", .16f, 0f, 1f),
                "TavernInk" => ("#3A241B", .18f, 0f, 1f),
                "TavernCork" => ("#FFFFFF", .14f, 0f, 1f),
                "TavernCap" => ("#7D5436", .52f, .82f, 1f),
                "TavernStoneware" => ("#6C4B32", .56f, 0f, 1f),
                "TavernEnamel" => ("#5A6365", .56f, .08f, 1f),
                "TavernCloth" => ("#7A634C", .08f, 0f, 1f),
                "TavernBulb" => ("#FFDEAA", .25f, 0f, 1f),
                "TavernBulbSconce" => ("#FFDFA9", .25f, 0f, 1f),
                "TavernServiceSteel" => ("#A0A8AD", .78f, .94f, 1f),
                "TavernRubber" => ("#2B2E30", .18f, 0f, 1f),
                "TavernPeel" => ("#D2A238", .32f, 0f, 1f),
                "TavernPith" => ("#DCC57E", .34f, 0f, 1f),
                "TavernIce" => ("#D4EEF2", .95f, 0f, .38f),
                "TavernWetMark" => ("#262E30", .84f, 0f, .24f),
                "TavernZincScratch" => ("#9EA39E", .52f, .25f, .24f),
                "pub_bottle_claret_glass" => ("#184E37", .96f, 0f, .34f),
                "pub_bottle_round_glass" => ("#7A3B14", .96f, 0f, .36f),
                "pub_bottle_clear_glass" => ("#C8DED8", .97f, 0f, .15f),
                "TavernClearGlass" => ("#DCEAE6", .97f, 0f, .16f),
                "pub_bottle_claret_spirit" => ("#3D1118", .92f, 0f, .84f),
                "pub_bottle_round_spirit" => ("#7D3B10", .92f, 0f, .78f),
                "pub_bottle_clear_spirit" => ("#A86D20", .92f, 0f, .70f),
                "pub_bottle_square_glass" => ("#2C5A46", .96f, 0f, .24f),
                "pub_bottle_longneck_glass" => ("#3B5428", .96f, 0f, .28f),
                "pub_bottle_ale_glass" => ("#5E2C18", .95f, 0f, .52f),
                "pub_bottle_flask_glass" => ("#C4D8D2", .97f, 0f, .15f),
                "pub_bottle_square_spirit" => ("#5C3B12", .92f, 0f, 1f),
                "pub_bottle_longneck_spirit" => ("#8A4F1C", .92f, 0f, 1f),
                "pub_bottle_ale_spirit" => ("#4F2812", .90f, 0f, 1f),
                "pub_bottle_flask_spirit" => ("#9B6824", .92f, 0f, 1f),
                "pub_bottle_bitters_glass" => ("#5E281B", .96f, 0f, .32f),
                "pub_bottle_bitters_spirit" => ("#522316", .92f, 0f, 1f),
                "pub_bottle_syrup_glass" => ("#C8E0D8", .97f, 0f, .15f),
                "pub_bottle_syrup_spirit" => ("#9E5D20", .93f, 0f, 1f),
                _ => throw new InvalidOperationException("未识别的酒馆材质 " + key)
            };
            var material = existing != null
                ? existing
                : key is "TavernOak" or "TavernPanel"
                    ? new Material(Load<Material>(Timber))
                    : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Color color = Html(properties.Item1);
            color.a = properties.Item4;
            material.color = color;
            material.SetFloat("_Smoothness", properties.Item2);
            material.SetFloat("_Metallic", properties.Item3);
            WireTavernTexture(material, key);
            if (key is "TavernOak" or "TavernPanel")
            {
                material.SetTextureScale("_BaseMap", Vector2.one);
                material.SetTextureScale("_BumpMap", Vector2.one);
                material.SetFloat("_BumpScale", .33f);
            }
            if (color.a < 1f)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.renderQueue = (int)RenderQueue.Transparent + (key.EndsWith("_spirit", StringComparison.Ordinal) ? 0 : 1);
                if (key is "TavernWetMark" or "TavernZincScratch")
                {
                    material.SetFloat("_Cull", (float)CullMode.Off);
                    material.SetFloat("_QueueOffset", -3f);
                    material.renderQueue = (int)RenderQueue.Transparent - 3;
                }
            }
            if (key is "TavernBulb" or "TavernBulbSconce")
            {
                float glow = key == "TavernBulb" ? 2.1f : 0.8f;
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * glow);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (existing == null) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        static void WireTavernTexture(Material material, string key)
        {
            const string texDir = Kit + "Textures/";
            string baseTex = key switch
            {
                "TavernZinc" => "Tavern_Zinc_Base.png",
                "TavernBrass" => "Tavern_Brass_Base.png",
                "TavernCork" => "Tavern_Cork_Base.png",
                "TavernPaper" => "Tavern_Label_Claret.png",
                "TavernWarmPaper" => "Tavern_Label_Whisky.png",
                "TavernSlatePaper" => "Tavern_Label_Herbal.png",
                _ => null
            };
            string normTex = key switch
            {
                "TavernZinc" => "Tavern_Zinc_Normal.png",
                "TavernBrass" => "Tavern_Brass_Normal.png",
                "TavernCork" => "Tavern_Cork_Normal.png",
                _ => null
            };
            if (baseTex != null)
            {
                var map = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + baseTex);
                if (map != null)
                {
                    material.SetTexture("_BaseMap", map);
                    material.SetTextureScale("_BaseMap", key == "TavernZinc" ? new Vector2(2f, 2f) : Vector2.one);
                }
            }
            if (normTex != null)
            {
                string normPath = texDir + normTex;
                if (AssetImporter.GetAtPath(normPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                var bump = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
                if (bump != null)
                {
                    material.SetTexture("_BumpMap", bump);
                    material.SetTextureScale("_BumpMap", key == "TavernZinc" ? new Vector2(2f, 2f) : Vector2.one);
                    material.SetFloat("_BumpScale", key == "TavernCork" ? .85f : .45f);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
        }

        static Color Html(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var color))
                throw new InvalidOperationException(hex);
            return color;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
        }
    }
}
