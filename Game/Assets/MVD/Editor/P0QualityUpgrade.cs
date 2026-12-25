using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>质感升级三合一（对当前打开的 Town_MVD_V03 执行，幂等）：
    /// ① PbrUpgrade：自动发现 Assets/Art/PBR/ambientCG/&lt;ID&gt;/ 里的贴图包（_col/_nrm），
    ///    建 URP Lit 并接线对应表面——包不在就回退程序化材质，零风险。
    /// ② Details：店招（木框+羊皮纸微光，Bloom 替它发光，不占实时光预算）+ 落水管 + 酒馆门口木箱。
    /// ③ Pipeline：URP 资产（阴影距离/级联/软影/HDR/MSAA2x）+ 全局 WhiteBalance 冷偏。
    /// SSAO 需在 Renderer 资产手动勾一次（Render Features → Add → SSAO），见质感升级文档。</summary>
    public static class P0QualityUpgrade
    {
        private const string CgRoot = "Assets/Art/PBR/ambientCG";
        private const string ProfilePath = TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset";

        [MenuItem("Tools/Group 9/P0/Quality & Detail Upgrade")]
        public static void Run()
        {
            PbrUpgrade();
            Details();
            Pipeline();
            Debug.Log("[P0] 质感升级完成：贴图接线（有则吃无则回退）/ 店招+落水管+木箱 / URP 阴影·HDR·冷白平衡。" +
                      "SSAO 请在 Renderer 资产手动添加一次（Render Features → Add → SSAO）。");
        }

        // —— ① 贴图自动接线 ——————————————————————————————

        private static void PbrUpgrade()
        {
            var paving = BuildIfPresent("PavingStones006", .35f, 1.15f);
            var asphalt = BuildIfPresent("Asphalt007", .12f, 1f) ?? BuildIfPresent("Asphalt014", .12f, 1f);
            if (paving != null) ApplyTo(new[] { "PlazaHole_", "Sidewalk", "Pavement", "Paving",
                                                "ground_station", "ground_east" }, paving, "石板");
            if (asphalt != null) ApplyTo(new[] { "Asphalt", "street_link" }, asphalt, "湿沥青");
        }

        private static Material BuildIfPresent(string id, float smoothness, float bumpScale)
        {
            var dir = CgRoot + "/" + id;
            if (!Directory.Exists(dir)) return null;
            Texture2D col = null, nrm = null;
            foreach (var f in Directory.GetFiles(dir, "*.jpg"))
            {
                var path = f.Replace('\\', '/');
                var lower = Path.GetFileName(path).ToLowerInvariant();
                // ambientCG 双命名都认：官方 zip 是 XXX_1K-JPG_Color/_NormalGL，旧入库是 _col/_nrm
                bool isColor = lower.EndsWith("_color.jpg") || lower.EndsWith("_col.jpg");
                bool isNormal = lower.EndsWith("_normalgl.jpg") || lower.EndsWith("_nrm.jpg");
                if (isNormal && AssetImporter.GetAtPath(path) is TextureImporter imp
                    && imp.textureType != TextureImporterType.NormalMap)
                { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (t == null) continue;
                if (isColor) col = t;
                else if (isNormal) nrm = t;
            }
            if (col == null) return null;

            Directory.CreateDirectory(CgRoot + "/Generated");
            var matPath = CgRoot + "/Generated/" + id + "_Auto.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.name = id + "_Auto";
            m.SetTexture("_BaseMap", col);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", bumpScale); }
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ApplyTo(string[] tokens, Material mat, string label)
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                foreach (var tok in tokens)
                    if (r.name.Contains(tok))
                    {
                        r.sharedMaterial = Tiled(mat, r.bounds.size);
                        n++;
                        break;
                    }
            if (n > 0) Debug.Log($"[P0] {label}贴图接线 {n} 面（{mat.name}，按世界尺寸自适应平铺）。");
        }

        /// 1K 贴图 1:1 铺几十米的路面/框板会糊成泥——按渲染器世界尺寸选 2 的幂平铺变体
        /// （≈每 2.5m 重复一次）。变体持久化为独立 .mat（MPB 不进场景存档，运行时方案不取）。
        private static Material Tiled(Material baseMat, Vector3 size)
        {
            int tx = Mathf.ClosestPowerOfTwo(Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(size.x, 1f) / 2.5f)));
            int tz = Mathf.ClosestPowerOfTwo(Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(size.z, 1f) / 2.5f)));
            if (tx == 1 && tz == 1) return baseMat;
            var path = CgRoot + "/Generated/" + baseMat.name + "_T" + tx + "x" + tz + ".mat";
            var v = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (v == null)
            {
                v = Object.Instantiate(baseMat);
                v.name = baseMat.name + "_T" + tx + "x" + tz;
                AssetDatabase.CreateAsset(v, path);
            }
            var st = new Vector2(tx, tz);
            v.SetTextureScale("_BaseMap", st);
            if (v.HasProperty("_BumpMap")) v.SetTextureScale("_BumpMap", st);
            EditorUtility.SetDirty(v);
            return v;
        }

        // —— ② 建筑细节：店招 / 落水管 / 木箱 ——————————————

        private static void Details()
        {
            var root = BVBuilder.Root("P0_Details");
            var frame = BVBuilder.PbrMat("#3B2F23", .3f);
            var wood = BVBuilder.PbrMat("#6E4A35", .05f);
            var rust = BVBuilder.PbrMat("#6E4A35", .7f);

            foreach (var shopName in new[] { "Bookshop", "Cafe", "Hotel" })
            {
                var shop = GameObject.Find(shopName);
                if (shop == null) continue;
                if (shop.transform.Find("Fascia") != null) continue;
                var renderers = shop.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) continue;
                var b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                bool south = b.center.z < 0;
                float zWall = south ? b.max.z : b.min.z;   // 面街一侧
                float dir = south ? 1 : -1;                 // 朝街外法线

                // 店招：煤黑木框 + 羊皮纸微光面板（不占实时光预算，靠 Bloom 发光）
                var glow = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                glow.SetColor("_BaseColor", new Color(.55f, .51f, .43f));
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", new Color(.45f, .38f, .22f));
                BVBuilder.Box("SignFrame_" + shopName, new Vector3(2.55f, .7f, .06f),
                              new Vector3(b.center.x, 3.9f, zWall + dir * .03f), frame, root);
                var plate = BVBuilder.Box("Sign_" + shopName, new Vector3(2.35f, .5f, .04f),
                                           new Vector3(b.center.x, 3.9f, zWall + dir * .08f), glow, root);
                plate.GetComponent<MeshRenderer>().sharedMaterial = glow; // Box 会设材质，这里保险

                // 落水管 ×2：立面竖线节奏，把「雨」钉成建筑事实
                foreach (var x in new[] { b.min.x + .3f, b.max.x - .3f })
                    BVBuilder.Box("Downspout_" + shopName, new Vector3(.12f, 3.4f, .12f),
                                  new Vector3(x, 1.7f, zWall + dir * .08f), rust, root);
            }

            // 酒馆入口旁木箱组（放在天井东南、避开 T45 走道脊柱）
            BVBuilder.Box("CrateA", new Vector3(.55f, .55f, .55f), new Vector3(-20.4f, .275f, -22.4f), wood, root, rotY: 15f);
            BVBuilder.Box("CrateB", new Vector3(.45f, .45f, .45f), new Vector3(-19.9f, .8f, -22.9f), wood, root, rotY: -20f);
        }

        // —— ③ 管线质感 ——————————————————————————————————

        private static void Pipeline()
        {
            var urp = UniversalRenderPipeline.asset;
            if (urp != null)
            {
                urp.shadowDistance = 50f;
                urp.shadowCascadeCount = 2;
                urp.supportsHDR = true;
                urp.msaaSampleCount = 2;
                // 软阴影无公开属性，走序列化字段（URP 资产 m_SoftShadowsSupported）
                var so = new SerializedObject(urp);
                var soft = so.FindProperty("m_SoftShadowsSupported");
                if (soft != null) { soft.boolValue = true; so.ApplyModifiedProperties(); }
                EditorUtility.SetDirty(urp);
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null && !profile.Has<WhiteBalance>())
            {
                var wb = new WhiteBalance { name = "WhiteBalance" };
                wb.temperature.Override(-8f);
                wb.tint.Override(3f);
                AssetDatabase.AddObjectToAsset(wb, profile);
                profile.components.Add(wb);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }
        }
    }
}
