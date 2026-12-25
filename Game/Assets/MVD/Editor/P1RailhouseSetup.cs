using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>旧铁路巡检所落地（PR #63 成品资产，405 网格/25134 面/7 材质槽）。
    /// 落位按 Docs/Levels/旧铁路巡检所.md：地块 (-59, 0, 23)，南侧朝街，占地约 10×10m。
    /// 首轮为远观街景 + 独立代理碰撞；跨门槛进出与室内交互按文档留待下一轮。
    /// 幂等重建，零实时光。</summary>
    public static class P1RailhouseSetup
    {
        const string Kit = "Assets/Art/Environment/Architecture/Railhouse/";
        const float SiteX = -59f;
        const float SiteZ = 23f;
        // FBX 导入后 Blender 前端落在 Unity +z；门要朝街（南 = -z），转 180°。
        const float YawDeg = 180f;

        [MenuItem("Tools/Group 9/P1/Railhouse Setup")]
        public static void Run()
        {
            try
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
                Debug.Log("[Railhouse] " + Apply());
                AssetDatabase.SaveAssets();
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存巡检所所在场景。");
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static string Apply()
        {
            var t = BVBuilder.Root("P1_Railhouse");
            var prefab = ImportRailhouse();
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, t);
            house.name = "P1_Railhouse_Asset";
            house.transform.position = new Vector3(SiteX, 0f, SiteZ);
            house.transform.rotation = Quaternion.Euler(0f, YawDeg, 0f);

            // PR63 复审项：进出路线（门扇/碰撞/照明打包在 DressHouse，LayoutB 复用）
            DressHouse(house, t);

            var all = BoundsOf(house);
            // PR63 复审项：整盒代理阻断进出。改逐网格 MeshCollider（静态建筑，非凸包），
            // 墙体/门洞按真实网格生效，玩家可从门洞走进室内。
            var colliders = 0;
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null || filter.GetComponent<MeshCollider>() != null) continue;
                var mc = filter.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = filter.sharedMesh;
                colliders++;
            }
            Debug.Log($"[Railhouse] 包络 {all.size:F1}，逐网格碰撞 {colliders} 只（可进出）。");
            float minY = float.MaxValue, maxY = float.MinValue;
            var renderers = house.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                minY = Mathf.Min(minY, r.bounds.min.y);
                maxY = Mathf.Max(maxY, r.bounds.max.y);
            }
            Debug.Log($"[Railhouse] 枢轴审计：{renderers.Length} 只 renderer，世界 y [{minY:F2},{maxY:F2}]（期望 ≈[0,7.7]）。");
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"巡检所完成：成品资产落位 ({SiteX}, 0, {SiteZ}) yaw {YawDeg}，逐网格碰撞可进出。" +
                   "对照机位 act_railhouse_west / act_railhouse_near。";
        }

        /// <summary>public：#64 布局样板场景（P1TownLayoutB）复用同一 Prefab。</summary>
        public static GameObject ImportRailhouse()
        {
            string sourcePath = Kit + "RailInspectionHouse.fbx";
            string prefabPath = Kit + "RailInspectionHouse.prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath))
                throw new FileNotFoundException(sourcePath);
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            bool fresh = saved == null;
            var prefab = fresh
                ? (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath))
                : PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                // FBX 源的槽名（Library 重拷重导入后 Prefab 槽引用会失效变 null，
                // null 槽丢失材质名）——按相对层级路径+slot index 从源恢复映射（PR63 复审：
                // 同名节点会互相覆盖）。
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                var sourceSlots = new System.Collections.Generic.Dictionary<string, string[]>();
                foreach (var r in source.GetComponentsInChildren<MeshRenderer>())
                    sourceSlots[RelPath(r.transform, source.transform)] = Array.ConvertAll(r.sharedMaterials, m => m == null ? "" : m.name);
                bool changed = false;
                foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    var names = sourceSlots.TryGetValue(RelPath(renderer.transform, prefab.transform), out var src) ? src : null;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        // 有效槽（含作者自定义的非 Railhouse_ 材质）一律保留；
                        // 只恢复 null 槽或失效的 _Urp 引用。
                        bool alive = slots[i] != null && AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(AssetDatabase.GetAssetPath(slots[i])) != null;
                        if (alive) continue;
                        string key = names != null && i < names.Length && names[i].StartsWith("Railhouse_", StringComparison.Ordinal)
                            ? names[i]
                            : (slots[i] != null && slots[i].name.StartsWith("Railhouse_", StringComparison.Ordinal) ? slots[i].name : null);
                        if (key == null) continue;
                        var mapped = Surface(key.Replace("_Urp", ""));
                        if (AssetDatabase.GetAssetPath(slots[i]) != AssetDatabase.GetAssetPath(mapped))
                        {
                            slots[i] = mapped;
                            changed = true;
                        }
                    }
                    if (changed) renderer.sharedMaterials = slots;
                }
                if (fresh || changed)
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

        /// <summary>URP 材质表：颜色取自 rail_inspection_house.py 线性值转 gamma；roughness→1-smoothness。</summary>
        static Material Surface(string key)
        {
            string path = Kit + key + "_Urp.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var p = key switch
            {
                "Railhouse_Wood_Weathered" => ("#7B8780", .24f, 0f, 1f),
                "Railhouse_Joinery_OldGreyGreen" => ("#859791", .32f, 0f, 1f),
                "Railhouse_StoneFoundation" => ("#878B8E", .14f, 0f, 1f),
                "Railhouse_ChimneyBrick" => ("#877366", .18f, 0f, 1f),
                "Railhouse_Roof_Oxidized" => ("#4B5E62", .42f, .38f, 1f),
                "Railhouse_BlackIron" => ("#363D3E", .52f, .82f, 1f),
                "Railhouse_WindowGlass" => ("#738787", .76f, 0f, .45f),
                _ => throw new InvalidOperationException("未识别的巡检所材质 " + key)
            };
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key + "_Urp" };
            if (ColorUtility.TryParseHtmlString(p.Item1, out var c))
            {
                c.a = p.Item4;
                material.color = c;
            }
            material.SetFloat("_Smoothness", p.Item2);
            material.SetFloat("_Metallic", p.Item3);
            // 复用源脚本已登记的合法贴图（PR63 复审）：_BaseColor 作为 tint 乘贴图，
            // 色值按 Blender mix(strength) 折算偏亮一档，避免双重变暗。
            var (baseMap, bumpMap) = key switch
            {
                "Railhouse_Wood_Weathered" => ("Assets/Art/RainyTown/Textures/fine_grained_wood/fine_grained_wood_col_2k", "Assets/Art/RainyTown/Textures/fine_grained_wood/fine_grained_wood_nor_gl_2k"),
                "Railhouse_Joinery_OldGreyGreen" => ("Assets/Art/RainyTown/Textures/fine_grained_wood/fine_grained_wood_col_2k", "Assets/Art/RainyTown/Textures/fine_grained_wood/fine_grained_wood_nor_gl_2k"),
                "Railhouse_StoneFoundation" => ("Assets/Art/RainyTown/Textures/old_stone_wall_02/old_stone_wall_02_diff_2k", "Assets/Art/RainyTown/Textures/old_stone_wall_02/old_stone_wall_02_nor_gl_2k"),
                "Railhouse_ChimneyBrick" => ("Assets/Art/PBR/PolyHaven/brick_wall_07/brick_wall_07_diff_1k", "Assets/Art/PBR/PolyHaven/brick_wall_07/brick_wall_07_nor_gl_1k"),
                _ => (null, null)
            };
            if (baseMap != null)
            {
                var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap + ".png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap + ".jpg");
                if (baseTex == null) throw new FileNotFoundException($"巡检所必需贴图缺失：{baseMap}(.png/.jpg)");
                material.SetTexture("_BaseMap", baseTex);
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(bumpMap + ".png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>(bumpMap + ".jpg");
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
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

        /// <summary>对任意落位的巡检所实例做进出化改造：开门扇+嵌板、逐网格碰撞、
        /// 室内两盏暖灯（坐标按实例本地系换算）。布局样板场景与 V03 共用。</summary>
        public static void DressHouse(GameObject house, Transform parent)
        {
            Transform leafGo = null;
            var doorTransforms = new System.Collections.Generic.List<Transform>();
            foreach (var tr in house.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "Railhouse_Entry_DoorLeaf") leafGo = tr;
                if (tr.name.StartsWith("Railhouse_Entry_DoorPanel", StringComparison.Ordinal)) doorTransforms.Add(tr);
            }
            if (leafGo != null)
            {
                doorTransforms.Insert(0, leafGo);
                var own = leafGo.GetComponent<MeshRenderer>();
                Bounds lb;
                if (own != null) lb = own.bounds;
                else
                {
                    var rs = leafGo.GetComponentsInChildren<MeshRenderer>();
                    lb = rs.Length > 0 ? rs[0].bounds : new Bounds(leafGo.position, Vector3.zero);
                    for (int i = 1; i < rs.Length; i++) lb.Encapsulate(rs[i].bounds);
                }
                var pivot = new Vector3(lb.min.x, lb.center.y, lb.center.z);
                foreach (var tr in doorTransforms) tr.RotateAround(pivot, Vector3.up, -100f);
            }
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null || filter.GetComponent<MeshCollider>() != null) continue;
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
            var toLocal = house.transform;
            BVBuilder.PointLight("Lamp_Railhouse_Hall", toLocal.TransformPoint(new Vector3(0, 3.2f, -.5f)),
                "#D9A441", 9f, 1.1f, realtime: true, parent: parent);
            BVBuilder.PointLight("Lamp_Railhouse_Vestibule", toLocal.TransformPoint(new Vector3(-1.95f, 2.8f, 3.4f)),
                "#D9A441", 5f, .8f, realtime: true, parent: parent);
        }

        static string RelPath(Transform t, Transform root)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (var cur = t; cur != null && cur != root; cur = cur.parent)
                parts.Insert(0, cur.name);
            return string.Join("/", parts);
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
