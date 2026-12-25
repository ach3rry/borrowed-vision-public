using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// AR-05 / AR-06：把住宅的资产对照和实验室场景的材质绑定写成表，输出到 ArtRepair/。
    /// 只读，不改场景；状态列来自下面的 Notes，工程变了要同步改。
    /// </summary>
    public static class AnthonyResidenceAudit
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Dictionary<EntityId, Color> Means = new();

        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Docs/Art/AnthonyResidence/ArtRepair"));

        // 选型编号 → 实际状态与原因。状态取值：
        //   implemented 已用首选模型；legal_alternative 已确认的备用；custom 按选型自制；
        //   pending_adaptation 自制件还需改造；temporary_placeholder 首选拿不到、先放别的模型；pending_download 首选待下载。
        static readonly Dictionary<string, (string status, string reason)> Notes = new()
        {
            ["EN01"] = ("implemented", "Painted Wooden Bench"),
            ["EN02"] = ("implemented", "Painted Wooden Cabinet"),
            ["EN03"] = ("implemented", "Small Wooden Table 01"),
            ["HW03"] = ("pending_adaptation", "自制柜式洗漱台；台面、搪瓷盆、内腔与毛巾待补"),
            ["LT03"] = ("custom", "自制旧松木餐桌"),
            ["LC01"] = ("implemented", "Painted Wooden Chair 01"),
            ["LC02"] = ("implemented", "Painted Wooden Chair 02"),
            ["LS02"] = ("implemented", "Green Chair 01"),
            ["LS03"] = ("implemented", "Rockingchair 01"),
            ["ST04"] = ("temporary_placeholder", "首选 WoodenTable 01 未用，暂放 Small Wooden Table 01"),
            ["ST01"] = ("implemented", "Painted Wooden Cabinet 02"),
            ["ST03"] = ("implemented", "Painted Wooden Shelves"),
            ["AB02"] = ("legal_alternative", "vinish.dev 床模未取得，用已确认备用 AB01 Old Bed Frame"),
            ["AN02"] = ("implemented", "ClassicNightstand 01"),
            ["AD02"] = ("temporary_placeholder", "vinish.dev 卷帘书桌未取得；暂放 Small Wooden Table 01，待换已确认备用 AD04"),
            ["AC01"] = ("implemented", "Painted Wooden Chair 02"),
            ["AW01"] = ("temporary_placeholder", "vinish.dev Shaker Wardrobe 未取得，暂放 Painted Wooden Cabinet 02"),
            ["AS02"] = ("implemented", "Wooden Display Shelves 01"),
            ["AX05"] = ("temporary_placeholder", "innerscene Wooden Toy Box 未取得，暂放 Treasure Chest"),
            ["AX03"] = ("implemented", "Treasure Chest"),
        };

        [MenuItem("Tools/Group 9/Anthony/Asset + Material Audit")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            Assets();
            Materials();
            Debug.Log("[AnthonyResidence] AUDITED " + Folder);
        }

        // ── AR-06 资产对照 ─────────────────────────────────────────────
        [Serializable] sealed class LayoutFile { public Placement[] placements; }
        [Serializable] sealed class Placement { public string slot, asset; }

        static void Assets()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnthonyResidenceBuilder.PrefabPath);
            if (!prefab) throw new FileNotFoundException(AnthonyResidenceBuilder.PrefabPath);
            var layout = JsonUtility.FromJson<LayoutFile>(File.ReadAllText("Assets/MVD/Data/AnthonyResidence/Layout.json"));
            var rows = new List<string> { "slot,asset,status,reason,placed,mesh,materials,textures,worldSize,interaction" };
            var furniture = prefab.transform.Find("Furniture");
            foreach (var slot in layout.placements)
            {
                var placed = furniture ? furniture.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(slot.slot + " ")) : null;
                if (!Notes.TryGetValue(slot.asset, out var note)) note = ("untracked", "未登记状态");
                rows.Add(string.Join(",", new[]
                {
                    Csv(slot.slot), Csv(slot.asset), Csv(note.status), Csv(note.reason),
                    Csv(placed ? placed.name.Substring(slot.slot.Length + 1) : "(empty)"),
                }.Concat(Describe(placed ? placed.gameObject : null)).Concat(new[] { Csv(placed ? Interaction(placed.gameObject) : "") })));
            }
            // 槽位之外的建筑件、交互件和灯具
            foreach (var group in new[] { "Openings", "Doors", "Interactions", "Lights" })
            {
                var parent = prefab.transform.Find(group);
                if (!parent) continue;
                foreach (Transform child in parent)
                {
                    if (!Notes.TryGetValue(child.name, out var note)) note = ("built", "");
                    rows.Add(string.Join(",", new[] { Csv(child.name), Csv(""), Csv(note.status), Csv(note.reason) }
                        .Concat(Describe(child.gameObject)).Concat(new[] { Csv(Interaction(child.gameObject)) })));
                }
            }
            File.WriteAllLines(Path.Combine(Folder, "AssetAudit.csv"), rows, new UTF8Encoding(true));
        }

        static IEnumerable<string> Describe(GameObject go)
        {
            if (!go) return new[] { "", "", "0", "", "" }.Select(Csv);
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
            var textures = materials.SelectMany(m => m.GetTexturePropertyNames().Select(n => m.GetTexture(n)))
                .Where(t => t).Distinct().Select(AssetDatabase.GetAssetPath).Distinct().ToArray();
            var bounds = default(Bounds);
            bool first = true;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh))
            {
                var box = Transform(filter.sharedMesh.bounds, filter.transform);
                if (first) { bounds = box; first = false; } else bounds.Encapsulate(box);
            }
            var mesh = renderers.SelectMany(r => r.GetComponents<MeshFilter>()).Select(f => f.sharedMesh).FirstOrDefault();
            return new[]
            {
                Csv(mesh ? AssetDatabase.GetAssetPath(mesh) : ""), Csv(materials.Length.ToString()),
                Csv(string.Join("|", textures)), Csv(first ? bounds.size.ToString("F2") : ""),
            };
        }

        // Prefab 资产不在场景里，renderer.bounds 不可靠，按网格包围盒自己变换。
        static Bounds Transform(Bounds local, Transform transform)
        {
            var corners = new Vector3[8];
            int i = 0;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        corners[i++] = transform.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3(x, y, z)));
            var bounds = new Bounds(corners[0], Vector3.zero);
            foreach (var corner in corners.Skip(1)) bounds.Encapsulate(corner);
            return bounds;
        }

        static string Interaction(GameObject go)
        {
            var types = go.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c is IInteractable).Select(c => c.GetType().Name);
            return string.Join("|", types);
        }

        // ── AR-05 材质审查 ─────────────────────────────────────────────
        static void Materials()
        {
            Means.Clear();
            var scene = EditorSceneManager.OpenScene(AnthonyResidenceBuilder.ScenePath, OpenSceneMode.Single);
            var rows = new List<string>
            {
                "object,material,asset,shader,queue,baseColor,smoothness,metallic,baseMap,bumpMap,metalGlossMap,occlusionMap,baseLinear,maskRGBA,flags",
            };
            foreach (var renderer in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).Distinct())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) { rows.Add(Csv(Hierarchy(renderer.transform)) + ",(missing)" + new string(',', 13)); continue; }
                    var baseMap = Tex(material, "_BaseMap");
                    var bump = Tex(material, "_BumpMap");
                    var mask = Tex(material, "_MetallicGlossMap");
                    var occlusion = Tex(material, "_OcclusionMap");
                    var flags = new List<string>();
                    string baseLinear = "", maskRgba = "";
                    if (baseMap)
                    {
                        var importer = Importer(baseMap);
                        if (importer != null && !importer.sRGBTexture) flags.Add("BASEMAP_LINEAR_IMPORT");
                        var baseMean = Mean(baseMap);
                        baseLinear = F(Luminance(baseMean));
                        if (Luminance(baseMean) < .035f) flags.Add("DARK_ALBEDO");
                    }
                    else flags.Add("NO_BASEMAP");
                    bool normal = material.IsKeywordEnabled("_NORMALMAP");
                    if (bump && !normal) flags.Add("BUMP_NOT_ENABLED");
                    if (!bump && normal) flags.Add("NORMAL_KEYWORD_NO_MAP");
                    if (bump && Importer(bump) != null && Importer(bump).textureType != TextureImporterType.NormalMap)
                        flags.Add("BUMP_NOT_NORMAL_IMPORT");
                    foreach (var (map, label) in new[] { (mask, "MASK"), (occlusion, "OCCLUSION") })
                    {
                        if (map && Importer(map) != null && Importer(map).sRGBTexture) flags.Add(label + "_SRGB_IMPORT");
                    }
                    if (mask)
                    {
                        // URP 17 Lit：R = 金属度，A = 光滑度；G = 遮蔽，但只有绑到 Occlusion 输入才采样。
                        var mean = Mean(mask);
                        maskRgba = mean.ToString("F2", Inv);
                        if (mean.r > .5f) flags.Add("MASK_R_HIGH_METAL");
                        if (mean.a > .9f) flags.Add("MASK_A_NEAR_1");
                        if (occlusion && occlusion != mask) flags.Add("OCCLUSION_NOT_PACKED");
                    }
                    if (material.IsKeywordEnabled("_OCCLUSIONMAP") && !occlusion) flags.Add("OCCLUSION_KEYWORD_NO_MAP");
                    rows.Add(string.Join(",", new[]
                    {
                        Csv(Hierarchy(renderer.transform)), Csv(material.name), Csv(AssetDatabase.GetAssetPath(material)),
                        Csv(material.shader ? material.shader.name : ""), Csv(material.renderQueue.ToString()),
                        Csv("#" + ColorUtility.ToHtmlStringRGB(material.color)),
                        Csv(F(Scalar(material, "_Smoothness"))), Csv(F(Scalar(material, "_Metallic"))),
                        Csv(AssetDatabase.GetAssetPath(baseMap)), Csv(AssetDatabase.GetAssetPath(bump)),
                        Csv(AssetDatabase.GetAssetPath(mask)), Csv(AssetDatabase.GetAssetPath(occlusion)),
                        baseLinear, maskRgba, Csv(string.Join("|", flags)),
                    }));
                }
            }
            File.WriteAllLines(Path.Combine(Folder, "MaterialAudit.csv"), rows, new UTF8Encoding(true));
        }

        static Texture Tex(Material material, string name) => material.HasProperty(name) ? material.GetTexture(name) : null;
        static float Scalar(Material material, string name) => material.HasProperty(name) ? material.GetFloat(name) : 0f;

        static TextureImporter Importer(Texture texture)
        {
            var path = AssetDatabase.GetAssetPath(texture);
            return path.Length > 0 ? AssetImporter.GetAtPath(path) as TextureImporter : null;
        }

        /// <summary>贴图四个通道的均值。导入后的贴图不可读，用一次 16×16 的 blit 取样。</summary>
        static Color Mean(Texture texture)
        {
            var id = texture.GetEntityId();
            if (Means.TryGetValue(id, out var known)) return known;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var read = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true);
            read.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var pixels = read.GetPixels();
            UnityEngine.Object.DestroyImmediate(read);
            var sum = Color.black;
            foreach (var pixel in pixels) sum += pixel;
            var mean = sum / pixels.Length;
            Means[id] = mean;
            return mean;
        }

        static float Luminance(Color c) => c.r * .2126f + c.g * .7152f + c.b * .0722f;
        static string F(float value) => value.ToString("F2", Inv);

        static string Hierarchy(Transform transform)
        {
            var parts = new List<string>();
            for (var t = transform; t; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }
}
