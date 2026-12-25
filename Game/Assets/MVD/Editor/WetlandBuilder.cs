using UnityEditor;
using UnityEngine;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>幕5 雾中河岸湿地（倒影终幕）：X[95,130] Z[-30,30]。
    /// 题眼「水里有环、天上没有」= GhostRing 只放 ReflectionOnly 层（主相机剔除、镜像相机渲染）。
    /// 芦苇用固定随机种子保证幂等重建结果一致；雾改为 ZoneFog 触发区（全镇最厚，不污染其他幕）。</summary>
    public static class WetlandBuilder
    {
        [MenuItem("Tools/Group 9/P0/Act5 Build Wetland")]
        public static void Build()
        {
            var t = BVBuilder.Root("P0_Wetland");
            int ghostLayer = EnsureLayer("ReflectionOnly");
            if (ghostLayer < 0) { Debug.LogError("[P0] 无法创建 ReflectionOnly 层，湿地机关失效。"); return; }

            // 1) 静水面：R14 西扩到 x=84（吞掉剪影带前的干"铺装带"，水直抵楼基吃满倒影）
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "WaterPlane";
            Object.DestroyImmediate(water.GetComponent<MeshCollider>()); // 岸边巡游不被水面挡
            water.transform.SetPositionAndRotation(new Vector3(107f, -0.4f, 0), Quaternion.identity);
            water.transform.localScale = new Vector3(4.6f, 1, 6);          // x[84,130] z[-30,30]
            water.GetComponent<Renderer>().sharedMaterial = BVBuilder.PbrMat("#14161A", 1f);
            water.transform.SetParent(t, true);

            // 1a) R14 铺装带退场（审计 P0①）：ground_east 东缘 95→84，水直抵剪影楼基吃满倒影。
            //     世界 AABB 反推新中心/新宽（零旋转 Cube 安全）；已切过则比例 1:1 = 幂等 no-op。
            var east = GameObject.Find("ground_east");
            if (east != null)
            {
                var eb = east.GetComponent<Renderer>().bounds;
                const float newEastX = 84f;
                if (eb.max.x > newEastX + .01f)
                {
                    var ep = east.transform.position;
                    ep.x = (eb.min.x + newEastX) * .5f;
                    east.transform.position = ep;
                    var es = east.transform.localScale;
                    es.x *= (newEastX - eb.min.x) / eb.size.x;
                    east.transform.localScale = es;
                    Debug.Log($"[P0] ground_east 东缘 {eb.max.x:F0}→{newEastX:F0}（铺装带退场，水面接楼基）。");
                }
            }

            // 1b) R14b 贴水薄雾两层（审稿迭代史：竖墙→穹顶→本版）：
            //     · 板面必须低于眼高 0.95（穹顶教训：y1.5 在相机上方读成天花板）；
            //     · 板区必须不罩住相机（西移到 x[84.5,121.5]，机位 124.5 站在外面）；
            //     · 径向渐隐贴图消硬边。
            var mistTex = MistTex();
            // R14e 五审"雾层扁平、楼底无软融合"：加第三层高位雾带（y1.3 只铺远半场 x[84.5,110]，
            // 掠射角读作楼群脚跟的融合线——三段式里"一线余晖+雾"的那一线）。
            // R14e2 复盘：上一版雾色 #2A333E 在近黑水面上只抬 1.6%，等于没贴——夜雾要被天光"照"
            // 出来，色值必须亮一档半（#46505C），浓度同步 .18/.13/.09
            var mistMats = new[] { MistMat(.18f, mistTex), MistMat(.13f, mistTex), MistMat(.09f, mistTex) };
            float[] mistY = { .22f, .62f, 1.3f };
            for (int m = 0; m < 3; m++)
            {
                bool farOnly = m == 2;                                   // 高位雾带只铺远半场：近缘离机位 14.5m，不糊镜头
                var slab = GameObject.CreatePrimitive(PrimitiveType.Plane);
                slab.name = $"P1_MistSlab_{m}";
                Object.DestroyImmediate(slab.GetComponent<MeshCollider>());
                slab.transform.SetPositionAndRotation(new Vector3(farOnly ? 97.25f : 103f, mistY[m], 0), Quaternion.identity);
                slab.transform.localScale = new Vector3(farOnly ? 2.55f : 3.7f, 1, 5.4f);    // x[84.5,121.5] 或 x[84.5,110]
                slab.GetComponent<Renderer>().sharedMaterial = mistMats[m];
                slab.layer = LayerMask.NameToLayer("Ignore Raycast");      // R14c：镜像相机只收 Default+ReflectionOnly——雾板别进倒影
                slab.transform.SetParent(t, true);
            }

            // 2) 镜像相机（WaterReflectionRig：Default+ReflectionOnly → RT 512 → 水面 BaseMap）
            var mirrorGo = new GameObject("WaterMirrorCam");
            var mirrorCam = mirrorGo.AddComponent<Camera>();
            mirrorCam.enabled = false;
            var rig = mirrorGo.AddComponent<WaterReflectionRig>();
            rig.waterPlane = water.transform;
            rig.rtSize = 512;
            mirrorGo.transform.position = new Vector3(112, 1.6f, -6);
            mirrorGo.transform.SetParent(t, true);

            // 3) GhostRing：与真环同尺寸，水下，仅反射层可见；自发光与呼吸灯同 hex 同频率
            var ghost = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ghost.name = "GhostRing";
            ghost.transform.SetPositionAndRotation(new Vector3(112, -0.6f, 10), Quaternion.Euler(90, 0, 0));
            ghost.transform.localScale = new Vector3(30, 1.5f, 30);
            var gm = BVBuilder.PbrMat("#7FD4D8", 0.85f);
            gm.EnableKeyword("_EMISSION");
            if (ColorUtility.TryParseHtmlString("#7FD4D8", out var arc))
                gm.SetColor("_EmissionColor", arc * 0.6f);
            ghost.GetComponent<Renderer>().sharedMaterial = gm;
            ghost.layer = ghostLayer;
            ghost.transform.SetParent(t, true);

            // 4) 主相机剔除 ReflectionOnly（没有主相机时留给运行时/测试自备）
            var cam = Camera.main;
            if (cam != null) cam.cullingMask &= ~(1 << ghostLayer);
            else Debug.LogWarning("[P0] 场景无 MainCamera——主相机剔除 ReflectionOnly 未做，进 Play 前补。");

            // 5) 水线近景芦苇。窗位确定后由 P1 清出两条倒影视线。
            int reedClumps = WetlandReeds.BuildShore(t);

            // 6) 残骸：3 组锈金属盒（铁官褐），水边搁浅
            var rust = BVBuilder.PbrMat("#6E4A35", 0.4f);
            var wrecks = new GameObject("Wrecks").transform;
            wrecks.SetParent(t, false);
            var spots = new[] { new Vector3(105, 0, 8), new Vector3(107, 0, 4), new Vector3(103, 0, 12) };
            for (int i = 0; i < spots.Length; i++)
            {
                var c = new GameObject($"Wreck{i}").transform;
                c.SetParent(wrecks, false);
                c.position = spots[i];
                BVBuilder.Box("Hull", new Vector3(2.2f, .8f, 1.1f), Vector3.zero, rust, c, rotY: 20 * i);
                BVBuilder.Box("Plate", new Vector3(1.2f, .25f, .9f), new Vector3(.7f, .5f, .3f), rust, c, rotY: 45);
                BVBuilder.Box("Mast", new Vector3(.18f, 2.4f, .18f), new Vector3(-.6f, 1.2f, -.2f), rust, c, rotY: 10);
            }

            // 7) 湿地雾区：ZoneFog 触发器（全镇最厚 0.035；基线雾由 Task9 串联写入，避免全镇被浓雾覆盖）
            var fogZone = new GameObject("FogZone_Wetland");
            fogZone.transform.SetParent(t, false);
            fogZone.transform.position = new Vector3(112, 2, 2);
            var fogCol = fogZone.AddComponent<BoxCollider>();
            fogCol.size = new Vector3(42, 10, 52);
            fogCol.isTrigger = true;   // ZoneFog 靠 OnTriggerEnter/Exit，实体盒会卡住玩家
            var zone = fogZone.AddComponent<ZoneFog>();
            zone.density = 0.035f;
            ColorUtility.TryParseHtmlString("#3D434B", out zone.color);

            Debug.Log($"[P0] 湿地建好：水面 RT512 镜像 / GhostRing(ReflectionOnly) / 芦苇 {reedClumps} 簇 / 残骸 ×3 / 雾。" +
                      "题眼机位 (100,1.6,0) 朝水面看：反射里发光的环；抬头只有雾。");
        }

        /// <summary>R14a 贴水薄雾材质：URP Unlit 半透明，_BaseMap=径向渐隐贴图。
        /// R14e2 雾色 #2A333E→#46505C：雾的读感=与底面的值差，近黑水面上暗雾等于隐形。</summary>
        static Material MistMat(float alpha, Texture2D tex)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ColorUtility.TryParseHtmlString("#46505C", out var c);
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, alpha));
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);                       // Transparent
            m.SetFloat("_Blend", 0f);                         // Alpha
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        /// <summary>R14a 雾板径向渐隐贴图：128×128，中心不透明→边缘平滑归零（消薄板硬边）。
        /// rgb=白（让 _BaseColor 决定雾色），alpha=smoothstep 径向。幂等：存在即复用。</summary>
        static Texture2D MistTex()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_MistTex.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - S * .5f) / (S * .5f), dy = (y - S * .5f) / (S * .5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);           // 0 中心 → 1 角
                    float a = 1f - Mathf.SmoothStep(.35f, 1f, r);      // 内 35% 全浓，外平滑散开
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;   // 别让渐隐边缘在平铺时卷绕出方框
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>确保用户层存在（TagManager 序列化直写），返回层号；已存在则复用。</summary>
        private static int EnsureLayer(string layerName)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return -1;
            var tagManager = new SerializedObject(assets[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 0; i < 32; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == layerName) return i;
            for (int i = 8; i < 32; i++) // 0-7 为内置层
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(sp.stringValue))
                {
                    sp.stringValue = layerName;
                    tagManager.ApplyModifiedProperties();
                    return i;
                }
            }
            return -1;
        }
    }
}
