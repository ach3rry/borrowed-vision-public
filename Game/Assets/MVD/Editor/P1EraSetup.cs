using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>时代定调落地针（用户 2026-11-22：E1×E2×E3 结合，教堂必留）。
    /// 2026-11-25 起中殿/塔楼退役为 PR #61 的 Blender 成品资产（v2 加宽：约 13.5×14.25×25m，真实门窗、
    /// 玫瑰窗、塔钟与青铜钟；独立源在根 SourceAssets/Environment/Architecture/Church）。
    /// 广场东北角同一地块：塔端前立面朝广场（-z），西移避开东侧墓碑。
    /// 碰撞用两盒代理（整体低盒 + 高塔簇盒），可进入中殿是 #7 后续工作。
    /// 墓地 5 方歪斜墓碑保留（E1 年代证据）。ArtOverrides/P1_Era，幂等重建，零实时光。</summary>
    public static class P1EraSetup
    {
        const string Kit = "Assets/Art/Environment/Architecture/Church/";
        // 站位可调：v2 中殿加宽至 12.5m（外沿 ±6.24），西移至 9.5 让开东侧墓碑（x16.3 起）。
        const float SiteX = 9.5f;
        const float SiteZ = 17.6f;
        // FBX 导入后 Blender 前立面（塔端）落在 Unity +z；转 180° 使其朝广场方向 -z。
        const float YawDeg = 180f;

        [MenuItem("Tools/Group 9/P1/P1 Era (E1 Church) Setup")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
                Debug.Log("[P1Era] " + Apply());
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存教堂所在场景。");
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            var t = BVBuilder.Root("P1_Era");
            var rng = new System.Random(20011125);
            int n = 0;

            var prefab = ImportChurch();
            var church = (GameObject)PrefabUtility.InstantiatePrefab(prefab, t);
            church.name = "P1_Church_Asset";
            church.transform.position = new Vector3(SiteX, 0f, SiteZ);
            church.transform.rotation = Quaternion.Euler(0f, YawDeg, 0f);
            n++;

            var all = BoundsOf(church);
            var body = church.AddComponent<BoxCollider>();
            var localCenter = church.transform.InverseTransformPoint(all.center);
            localCenter.y = 4.5f;
            body.center = localCenter;
            body.size = new Vector3(all.size.x, 9f, all.size.z);
            n++;

            // 高塔簇（max.y>14 的渲染器并集）单独一只全高盒。
            bool first = true;
            Bounds tower = new Bounds();
            foreach (var renderer in church.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.bounds.max.y <= 14f) continue;
                if (first) { tower = renderer.bounds; first = false; }
                else tower.Encapsulate(renderer.bounds);
            }
            if (!first)
            {
                var spire = church.AddComponent<BoxCollider>();
                var c = church.transform.InverseTransformPoint(tower.center);
                var s = church.transform.InverseTransformVector(tower.size);
                spire.center = c;
                spire.size = new Vector3(Mathf.Abs(s.x) + .1f, tower.size.y, Mathf.Abs(s.z) + .1f);
                n++;
            }

            // —— 墓地：东侧 5 方歪斜墓碑（E1 年代证据）——
            var stoneMat = BVBuilder.PbrMat("#3A3D42", .4f);
            for (int i = 0; i < 5; i++)
            {
                float yaw = (float)((rng.NextDouble() - .5) * 26);
                BVBuilder.Box($"P1_Grave_{i}", new Vector3(.42f, .75f + (float)rng.NextDouble() * .3f, .14f),
                              new Vector3(17.5f + (float)(rng.NextDouble() - .5) * 2.4f, .38f,
                                          14.5f + i * 1.35f + (float)(rng.NextDouble() - .5) * .5f),
                              stoneMat, t, yaw);
                n++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"E1 教堂完成：成品资产 + {n - 1} 件代理/墓碑（PR #61 壳体，可进入中殿留待后续）。" +
                   "机位复核：act2_to_plaza / act3_plaza_church。";
        }

        /// <summary>FBX→Prefab 幂等导入：Church_* 槽位映射到 URP Lit 材质（含玻璃透明档）。
        /// public：#64 布局样板场景（P1TownLayoutB）复用同一 Prefab。</summary>
        public static GameObject ImportChurch()
        {
            string sourcePath = Kit + "Church.fbx";
            string prefabPath = Kit + "Church.prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath))
                throw new FileNotFoundException(sourcePath);
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            bool fresh = saved == null;
            var prefab = fresh
                ? (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath))
                : PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool changed = false;
                foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    bool isDial = renderer.name == "Church_ClockFace";
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == null || !slots[i].name.StartsWith("Church_", StringComparison.Ordinal)) continue;
                        // 塔钟表盘在 FBX 里借用 Slate 槽，夜里读作深灰；换独立象牙发光盘面。
                        // 已映射的存量槽（_Urp 结尾）也要走重映射，否则 isDial 对存量 Prefab 不可达（复审指认）。
                        if (!isDial && slots[i].name.EndsWith("_Urp", StringComparison.Ordinal))
                        {
                            // 材质资产文件缺失（悬空引用）时按原名重建，防止品红。
                            if (AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GetAssetPath(slots[i])) != null) continue;
                            slots[i] = Surface(slots[i].name.Replace("_Urp", ""));
                            changed = true;
                            continue;
                        }
                        var mapped = isDial ? Surface("Church_Clock_Dial") : Surface(slots[i].name);
                        if (AssetDatabase.GetAssetPath(slots[i]) != AssetDatabase.GetAssetPath(mapped))
                        {
                            slots[i] = mapped;
                            changed = true;
                        }
                    }
                    if (changed) renderer.sharedMaterials = slots;
                }
                if (fresh)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath, out bool savedOk);
                    if (!savedOk) throw new IOException(prefabPath);
                }
                else if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath, out bool savedOk);
                    if (!savedOk) throw new IOException(prefabPath);
                }
            }
            finally
            {
                if (fresh) UnityEngine.Object.DestroyImmediate(prefab);
                else PrefabUtility.UnloadPrefabContents(prefab);
            }
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        }

        /// <summary>URP 材质表：颜色取自 church_asset.py 的线性值转 gamma；roughness→1-smoothness。</summary>
        static Material Surface(string key)
        {
            string path = Kit + key + "_Urp.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            // (gamma hex, smoothness, metallic, alpha)
            var p = key switch
            {
                "Church_Stone_OldMasonry" => ("#969A9C", .18f, 0f, 1f),
                "Church_Stone_DressedEdges" => ("#ACACA6", .24f, 0f, 1f),
                "Church_Roof_Slate" => ("#404A53", .28f, 0f, 1f),
                "Church_Roof_LeadFlashing" => ("#657073", .55f, .72f, 1f),
                "Church_Door_Oak" => ("#614937", .32f, 0f, 1f),
                "Church_Iron" => ("#363D3F", .54f, .82f, 1f),
                "Church_Bell_Bronze" => ("#8F7956", .62f, .78f, 1f),
                "Church_Glass_MutedAmber" => ("#9A7E5A", .74f, 0f, .42f),
                "Church_Glass_Smoke" => ("#627575", .70f, 0f, .40f),
                "Church_Glass_PaleHoney" => ("#92876C", .68f, 0f, .45f),
                "Church_Glass_Russet" => ("#845243", .70f, 0f, .38f),
                "Church_Clock_Dial" => ("#D8CFBA", .40f, 0f, 1f),
                _ => throw new InvalidOperationException("未识别的教堂材质 " + key)
            };
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key + "_Urp" };
            if (ColorUtility.TryParseHtmlString(p.Item1, out var c))
            {
                c.a = p.Item4;
                material.color = c;
            }
            material.SetFloat("_Smoothness", p.Item2);
            material.SetFloat("_Metallic", p.Item3);
            if (key == "Church_Clock_Dial")
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(.91f, .83f, .69f) * .55f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (key.StartsWith("Church_Glass_", StringComparison.Ordinal))
            {
                // 夜景“里面有灯”：R9 结论羊皮纸色在夜空读作冷白，用暖琥珀；
                // 强度以透过 Bloom 阈值为准（旧柳叶窗 1.4 实测成立）。
                material.EnableKeyword("_EMISSION");
                float glow = key == "Church_Glass_Smoke" ? .8f
                    : key == "Church_Glass_Russet" ? 1f
                    : key == "Church_Glass_MutedAmber" ? 1.2f : 1.3f;
                material.SetColor("_EmissionColor", new Color(.91f, .66f, .34f) * glow);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (p.Item4 < 1f)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Bounds BoundsOf(GameObject go)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (first) { bounds = renderer.bounds; first = false; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return bounds;
        }
    }
}
