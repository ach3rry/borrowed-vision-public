using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>质感针 R17f：雨与天际（视觉模型四机位审片的交叉判词 → 处方）。
    /// 本针五件事（全部幂等，ArtOverrides/P1_RainFX，零新增实时光）：
    /// 1) 剧院式雨幕×7：垂直于街轴的 additive 滚动条纹面片，背光显形黑幕隐没（EditMode 截图也有雨）；
    /// 2) 地平线光带×2（西/北）：暖灰钠灯渐变远卡，给屋顶留负剪影、给雨幕当背光；
    /// 3) 西端路灯：把旧场景的电弧青恢复为冷白配光，并保持灯头对位；
    /// 4) 门缝漏光 ×2：酒馆/书店（旅馆版 R17e 的推广）；
    /// 5) 屋面湿高光：Slate 系材质 smoothness 抬到 .55，窗光在湿瓦上留 3-8% 反射。</summary>
    public static class P1RainFX
    {
        const string ArtDir = TownMVDGenerator.Root + "Art/Dressing/";

        [MenuItem("Tools/Group 9/P1/Rain & Skyline FX (R17f)")]
        public static void Run()
        {
            if (!Application.isBatchMode)
            {
                Debug.Log("[P1RainFX] " + Apply());
                return;
            }

            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            Debug.Log("[P1RainFX] " + Apply());
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("未能保存雨夜场景。");
            Debug.Log($"[P1RainFX] 场景已保存：{scene.path}");
        }

        public static string Apply()
        {
            Directory.CreateDirectory(ArtDir);
            var root = BVBuilder.Root("P1_RainFX");
            int sheets = RainSheets(root);
            int cards = HorizonGlow(root);
            bool westLamp = RestoreWestStreetLamp();
            int doors = ExtraDoorGlows(root);
            int roofs = RoofWetSheen();
            string dormant = SetRainActive(false);   // R17L：无雨版是当前默认——任何链重建完雨资产后收尾休眠（资产保留可升级），防 T60 被重建链踩穿
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"雨与天际完成：雨幕 {sheets} 片 / 地平线光带 {cards} 面 / 西端冷白街灯 {(westLamp ? "就位" : "未找到配对灯具")} /" +
                   $"门缝漏光 {doors} 处 / 屋面湿高光材质 {roofs} 件；{dormant}";
        }

        /// <summary>无雨版开关（用户 2026-11-23 定调：先出无雨版本，雨系统资产保留待升级）。
        /// 只失活不删除：七层雨幕、运行时雨天（粒子/雨声/探针）整体 SetActive(false)，湿街倒影与天际光带不动。</summary>
        public static string SetRainActive(bool active)
        {
            int hidden = 0;
            var sheets = GameObject.Find("P1_RainFX")?.transform.Find("RainSheets");
            if (sheets != null && sheets.gameObject.activeSelf != active)
            {
                sheets.gameObject.SetActive(active);
                hidden += sheets.childCount;
            }
            int weather = 0;
            foreach (var w in Object.FindObjectsByType<RainyWeather>(FindObjectsSortMode.None))
                if (w.gameObject.activeSelf != active)
                {
                    w.gameObject.SetActive(active);
                    weather++;
                }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"雨系统 {(active ? "恢复" : "休眠")}：雨幕 {hidden} 片 / 运行时雨天 {weather} 组（湿街与光带保留）。";
        }

        [MenuItem("Tools/Group 9/P1/Rain OFF (no-rain build)")]
        public static void RunNoRain()
        {
            if (!Application.isBatchMode)
            {
                Debug.Log("[P1RainFX] " + SetRainActive(false));
                return;
            }
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            Debug.Log("[P1RainFX] " + SetRainActive(false));
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("未能保存无雨场景。");
            Debug.Log($"[P1RainFX] 无雨版已保存：{scene.path}");
        }

        [MenuItem("Tools/Group 9/P1/Rain ON (restore)")]
        public static void RunRainOn()
        {
            if (!Application.isBatchMode)
            {
                Debug.Log("[P1RainFX] " + SetRainActive(true));
                return;
            }
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            Debug.Log("[P1RainFX] " + SetRainActive(true));
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("未能保存场景。");
            Debug.Log($"[P1RainFX] 雨系统已恢复：{scene.path}");
        }

        // —— ① 雨幕：x = 常量的竖直面片串（面向西走廊主视线），additive 条纹滚动 ——

        static int RainSheets(Transform root)
        {
            var shader = Shader.Find("Group9/BV/RainSheet");
            if (shader == null) throw new FileNotFoundException("BV/RainSheet shader 未编译（Art/RainyTown/Shaders/RainSheet.shader）。");
            var holder = new GameObject("RainSheets").transform;
            holder.SetParent(root, false);
            float[] xs = { -20f, -27f, -34f, -41f, -48f, -55f, -62f };
            int[] densities = { 150, 170, 150, 190, 170, 210, 190 };
            float[] intensities = { .50f, .46f, .34f, .32f, .34f, .40f, .42f };
            const float height = 13f;
            for (int i = 0; i < xs.Length; i++)
            {
                string name = $"P1_RainSheet_{xs[i]:F0}";
                var mat = LoadOrCreate(name, () =>
                {
                    var created = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(created, ArtDir + name + ".mat");
                    return created;
                });
                mat.SetColor("_BaseColor", new Color(.62f, .68f, .74f, 1f));
                mat.SetFloat("_Intensity", intensities[i]);
                mat.SetFloat("_Speed", (6.8f + i * .38f) / height);  // 米/秒换为 UV/秒，层间保留速度差
                mat.SetFloat("_Density", densities[i]);
                EditorUtility.SetDirty(mat);

                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"RainSheet_{xs[i]:F0}";
                q.transform.SetParent(holder, false);
                q.transform.position = new Vector3(xs[i], height / 2f, 0);
                q.transform.rotation = Quaternion.Euler(0, 90, 0);  // 法线转向街轴：西望面正对
                q.transform.localScale = new Vector3(70f, height, 1);
                q.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return xs.Length;
        }

        // —— ② 地平线光带：远距渐变卡，底部暖灰（钠灯城光）→ 顶上消散 ——

        static int HorizonGlow(Transform root)
        {
            var mat = LoadOrCreate("P1_HorizonGlow", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.name = "P1_HorizonGlow";
                m.SetTexture("_BaseMap", Tex("HorizonRamp", 4, 128, (u, v) =>
                            new Color(1, 1, 1, Mathf.Pow(Mathf.SmoothStep(1f, 0f, v), 1.6f) * .8f)));
                ColorUtility.TryParseHtmlString("#2A2E36", out var sodium);   // 钠灯城光暖灰
                m.SetColor("_BaseColor", sodium * 1.35f);
                Transparent(m, additive: false);
                AssetDatabase.CreateAsset(m, ArtDir + "P1_HorizonGlow.mat");
                return m;
            });
            MakeCard(root, "HorizonGlow_West", new Vector3(-80f, 8f, 0), Quaternion.Euler(0, -90, 0), new Vector2(130f, 16f), mat);
            MakeCard(root, "HorizonGlow_North", new Vector3(-26f, 8f, 58), Quaternion.identity, new Vector2(150f, 16f), mat);
            return 2;
        }

        static void MakeCard(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 scale, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = rot;
            q.transform.localScale = new Vector3(scale.x, scale.y, 1);
            q.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // —— ③ 西端街灯：兼容仍带青光的旧场景，剧情电弧青留给借眼事件 ——

        static bool RestoreWestStreetLamp()
        {
            var lights = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
            if (lights == null) return false;
            Transform west = null;
            foreach (Transform l in lights)
            {
                if (!l.name.StartsWith("P1_StreetLight_Neutral_", StringComparison.Ordinal)) continue;
                if (west == null || l.position.x < west.position.x) west = l;
            }
            if (west == null) return false;
            var pl = west.GetComponent<Light>();
            if (pl == null) return false;
            pl.color = P1LightingSetup.NeutralStreetLampColor;
            var fen = GameObject.Find("P1_Fenestration");
            if (fen == null) return false;
            Transform fixture = null;
            Vector3 bulb = default;
            float nearest = 2.5f * 2.5f;
            foreach (Transform swap in fen.transform)
            {
                if (!swap.name.StartsWith("LampSwap_", StringComparison.Ordinal) ||
                    !P1Fenestration.TryGetSwapLampBulb(swap, out var candidate)) continue;
                var delta = candidate - west.position;
                float distance = delta.x * delta.x + delta.z * delta.z;
                if (distance >= nearest) continue;
                nearest = distance;
                fixture = swap;
                bulb = candidate;
            }
            if (fixture == null) return false;
            west.position = bulb + Vector3.down * .2f;
            P1Fenestration.SetSwapLampMaterials(fixture, P1Fenestration.SwapLampGlass());   // R17L 刀2：灯玻璃专用材质（ColdLampGlow 是无灯全亮面板材质，上 3D 玻璃会满亮违约）
            Debug.Log($"[P1RainFX] 西端冷白街灯 {fixture.name}，灯光高度 {west.position.y:F2}m。");
            return true;
        }

        // —— ④ 门缝漏光：酒馆 + 书店（旅馆版推广；门没关严，里面有灯——零灯耗） ——

        static int ExtraDoorGlows(Transform root)
        {
            var env = GameObject.Find("GeneratedEnvironment");
            if (env == null) return 0;
            int made = 0;
            foreach (var id in new[] { "Grocery", "Bookshop" })   // Bar 不在七栋主街楼（幕3 独立区，另轮处理）
            {
                var door = env.transform.Find(id)?.Find("RecessedDoor");
                if (door == null) { Debug.LogWarning($"[P1RainFX] {id} 门未找到，门缝漏光跳过。"); continue; }
                var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(glow.GetComponent<Collider>());
                glow.name = $"DoorGapGlow_{id}";
                glow.transform.SetParent(root, false);
                glow.transform.position = door.position + door.forward * 0.12f;
                glow.transform.rotation = Quaternion.LookRotation(-door.forward);
                glow.transform.localScale = new Vector3(1.34f, 2.72f, 1);
                var mat = LoadOrCreate("P1_DoorGapGlow", () =>
                {   // 独立资产：R17f 旧版 mutate 共享 Proc_D9A441_0.10，与旅馆门缝 3.2 后写者互踩（见经验录·共享材质）
                    var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_DoorGapGlow" };
                    ColorUtility.TryParseHtmlString("#D9A441", out var amber);
                    m.color = amber;
                    m.SetFloat("_Smoothness", .1f);
                    AssetDatabase.CreateAsset(m, ArtDir + "P1_DoorGapGlow.mat");
                    return m;
                });
                mat.EnableKeyword("_EMISSION");
                ColorUtility.TryParseHtmlString("#D9A441", out var amber2);
                mat.SetColor("_EmissionColor", amber2.linear * 2.6f);   // 比旅馆 3.2 低一档：两处陪衬不夺主
                glow.GetComponent<MeshRenderer>().sharedMaterial = mat;
                // 摘除旧轮写进共享资产的 emission 残留（防无关 #D9A441@0.1 使用者发亮）
                var legacy = BVBuilder.PbrMat("#D9A441", .1f);
                if (legacy.IsKeywordEnabled("_EMISSION"))
                {
                    legacy.DisableKeyword("_EMISSION");
                    legacy.SetColor("_EmissionColor", Color.black);
                    EditorUtility.SetDirty(legacy);
                }
                made++;
            }
            return made;
        }

        // —— ⑤ 屋面湿高光：Slate 材质抬 smoothness，窗光/天光在湿瓦上留镜面擦痕 ——

        static int RoofWetSheen()
        {
            int n = 0;
            foreach (var name in new[] { "RoofSlate", "Street_Slate" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{BlockGeometry.ArtPath}Materials/{name}.mat");
                if (m == null || !m.HasProperty("_Smoothness")) continue;
                if (m.GetFloat("_Smoothness") >= .55f) continue;
                m.SetFloat("_Smoothness", .55f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                n++;
            }
            if (n > 0) AssetDatabase.SaveAssets();
            return n;
        }

        // ———————————————————— 小工具（与敷料针同型，保持各针自包含） ————————————————————

        static Texture2D Tex(string name, int w, int h, Func<float, float, Color> f)
        {
            string path = ArtDir + "P1_RainFX_" + name + ".png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, f(x / (w - 1f), y / (h - 1f)));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 1 : 0);
            m.SetInt("_SrcBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetFloat("_Cull", 0);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static Material LoadOrCreate(string name, Func<Material> make)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(ArtDir + name + ".mat");
            if (m == null) { m = make(); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets(); }
            return m;
        }
    }
}
