using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 把下载的 GLB（SourceAssets/Tavern，3dassets/innerscene/mint）装成 Unity prefab：网格从 GLB 直读，材质按 manifest 参数建。
    /// 不走 Blender，节点层级与枢轴保持原样（门扇、车窗、灯罩的转轴都还在）。
    /// manifest 由 Tools/AssetPipeline/vinish_unpack.py 生成。
    /// </summary>
    public static class TavernAssets
    {
        public const string ArtRoot = "Assets/Art/Props/Tavern/";
        public const string PrefabRoot = ArtRoot + "Prefabs/";
        public const string MaterialRoot = "Assets/MVD/Materials/Tavern/";
        const string SourceRoot = "../../SourceAssets/Tavern/";
        static readonly string[] VesselIds = { "GL01", "GL03", "GL07", "BT02", "BT04" };

        [MenuItem("Tools/Group 9/Tavern/Refresh Vessel Glass Materials")]
        public static void RefreshVesselGlassMaterials()
        {
            foreach (var id in VesselIds)
            {
                string folder = ArtRoot + "innerscene/" + id + "/";
                var manifest = JsonUtility.FromJson<TavernGlb.Manifest>(File.ReadAllText(folder + "manifest.json"));
                var glass = manifest.materials.Single(HasTransmission);
                Material(folder, "innerscene_" + id, glass, glass.index);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[TavernModels] VESSEL_GLASS_SAVED");
        }

        [MenuItem("Tools/Group 9/Tavern/Build Tavern Model Prefabs")]
        public static void BuildAll()
        {
            var manifestPaths = Directory.GetFiles(Path.GetFullPath(ArtRoot), "manifest.json", SearchOption.AllDirectories);
            Array.Sort(manifestPaths, StringComparer.OrdinalIgnoreCase);
            var projectRoot = Path.GetFullPath(".");
            int built = 0;
            foreach (var path in manifestPaths)
            {
                var absolute = Path.GetDirectoryName(path);
                var slug = Path.GetFileName(absolute);
                var vendor = Path.GetFileName(Path.GetDirectoryName(absolute));
                var folder = absolute.Substring(projectRoot.Length + 1).Replace('\\', '/') + "/";
                try
                {
                    Build(folder, vendor + "_" + slug);
                    built++;
                }
                catch (Exception error)
                {
                    Debug.LogError($"[TavernModels] {slug}: {error}");
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (packRows.Count > 0)
            {
                var csv = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "Docs/Levels/酒馆v10/PackComponents.csv"));
                Directory.CreateDirectory(Path.GetDirectoryName(csv));
                var known = File.Exists(csv) ? File.ReadAllLines(csv).Skip(1) : Array.Empty<string>();
                var fresh = packRows.Select(row => row.Split(',')[0]).Distinct().ToArray();
                File.WriteAllLines(csv, new[] { "pack,component,prefab,sizeX,sizeY,sizeZ,sceneX,sceneY,sceneZ" }
                    .Concat(known.Where(line => !fresh.Contains(line.Split(',')[0]))).Concat(packRows));
                packRows.Clear();
            }
            Debug.Log($"[TavernModels] BUILT {built}/{manifestPaths.Length} prefabs under {PrefabRoot}");
        }

        static void Build(string folder, string slug)
        {
            var manifest = JsonUtility.FromJson<TavernGlb.Manifest>(File.ReadAllText(Path.GetFullPath(folder + "manifest.json")));
            var glbPath = Path.GetFullPath(Path.Combine(Application.dataPath, SourceRoot, manifest.glb));
            if (!File.Exists(glbPath)) throw new FileNotFoundException(glbPath);
            var glb = File.ReadAllBytes(glbPath);
            PrepareTextures(folder, manifest);
            var materials = manifest.materials.Select((entry, index) => Material(folder, slug, entry, index)).ToArray();
            var meshes = manifest.meshes.Select((mesh, index) => Mesh(folder, slug, manifest, glb, mesh, index)).ToArray();

            var root = new GameObject(slug);
            try
            {
                var created = new Dictionary<int, Transform>();
                foreach (var nodeIndex in manifest.roots) Attach(root.transform, manifest, meshes, materials, nodeIndex, created);
                Directory.CreateDirectory(Path.GetFullPath(PrefabRoot));
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + slug + ".prefab");
                if (!prefab) throw new IOException("prefab 保存失败");
                var renderers = prefab.GetComponentsInChildren<Renderer>();
                var bounds = renderers.Length > 0 ? renderers[0].bounds : default;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                Debug.Log($"[TavernModels] {slug}: {renderers.Length} renderers, size {bounds.size}, manifest {string.Join("×", manifest.size)}");
                BuildGroups(folder, slug, manifest, created);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static readonly List<string> packRows = new();

        /// <summary>
        /// 整场景包（3dassets 的 starter scene）里每个部件的节点名是「编号-部件名/零件」：按编号-部件名拆成独立 prefab，
        /// 枢轴取该部件包围盒底面中心，朝向保持它在厂商场景里的样子，同一组部件用同一 yaw 摆就还是设计好的相对关系。
        /// 网格与材质仍引用整场景那一份。
        /// </summary>
        static void BuildGroups(string folder, string slug, TavernGlb.Manifest manifest, Dictionary<int, Transform> created)
        {
            var groups = new Dictionary<string, List<int>>();
            var parentOf = new Dictionary<int, int>();
            for (int i = 0; i < manifest.nodes.Length; i++)
            {
                foreach (var child in manifest.nodes[i].children) parentOf[child] = i;
                var name = manifest.nodes[i].name ?? "";
                int cut = name.IndexOf('/');
                if (cut < 0 || !created.ContainsKey(i)) continue;
                string key = name.Substring(0, cut);
                if (!groups.TryGetValue(key, out var members)) groups[key] = members = new List<int>();
                members.Add(i);
            }
            if (groups.Count == 0) return;
            int built = 0;
            foreach (var group in groups)
            {
                var holder = new GameObject(group.Key);
                try
                {
                    var members = new HashSet<int>(group.Value);
                    var bounds = default(Bounds);
                    bool first = true;
                    foreach (int member in members)
                    {
                        var renderer = created[member].GetComponent<Renderer>();
                        if (!renderer) continue;
                        if (first) { bounds = renderer.bounds; first = false; }
                        else bounds.Encapsulate(renderer.bounds);
                    }
                    if (first) continue;
                    holder.transform.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    foreach (int member in members)
                    {
                        if (members.Contains(parentOf.TryGetValue(member, out var owner) ? owner : -1)) continue;
                        created[member].SetParent(holder.transform, true);
                    }
                    var path = PrefabRoot + slug + "_" + group.Key + ".prefab";
                    var prefab = PrefabUtility.SaveAsPrefabAsset(holder, path);
                    if (!prefab) throw new IOException("部件 prefab 保存失败 " + path);
                    var centre = holder.transform.position;
                    packRows.Add($"{slug},{group.Key},{Path.GetFileName(path)},{bounds.size.x:F3},{bounds.size.y:F3},{bounds.size.z:F3},{centre.x:F3},{centre.y:F3},{centre.z:F3}");
                    built++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }
            Debug.Log($"[TavernModels] {slug}: 拆出 {built} 个部件 prefab");
        }

        /// <summary>glTF 是右手 Y 上，Unity 是左手：镜像 X，三角形反序，四元数 x 保留、y/z 取反，UV 的 V 翻转。</summary>
        static void Attach(Transform parent, TavernGlb.Manifest manifest, Mesh[] meshes, Material[] materials, int index, Dictionary<int, Transform> created)
        {
            var node = manifest.nodes[index];
            var go = new GameObject(string.IsNullOrEmpty(node.name) ? "node" + index : node.name);
            created[index] = go.transform;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-node.translation[0], node.translation[1], node.translation[2]);
            go.transform.localRotation = new Quaternion(node.rotation[0], -node.rotation[1], -node.rotation[2], node.rotation[3]);
            go.transform.localScale = new Vector3(node.scale[0], node.scale[1], node.scale[2]);
            if (node.mesh >= 0 && node.mesh < meshes.Length && meshes[node.mesh])
            {
                go.AddComponent<MeshFilter>().sharedMesh = meshes[node.mesh];
                var renderer = go.AddComponent<MeshRenderer>();
                // 有些原模型有没赋材质的 primitive（material = -1）：给一块兜底灰材质，不要越界。
                var used = manifest.meshes[node.mesh].primitives
                    .Select(p => p.material >= 0 && p.material < materials.Length ? materials[p.material] : FallbackMaterial()).ToArray();
                renderer.sharedMaterials = used;
            }
            foreach (var child in node.children) Attach(go.transform, manifest, meshes, materials, child, created);
        }

        static Mesh Mesh(string folder, string slug, TavernGlb.Manifest manifest, byte[] glb, TavernGlb.MeshData data, int index)
        {
            var path = folder + "Meshes/" + slug + "_m" + index + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var parts = data.primitives;
            var streams = parts.Select(part =>
            {
                var position = TavernGlb.ReadFloats(glb, manifest, part.position);
                return new
                {
                    Position = position,
                    Normal = part.normal >= 0 ? TavernGlb.ReadFloats(glb, manifest, part.normal) : null,
                    Uv = part.uv >= 0 ? TavernGlb.ReadFloats(glb, manifest, part.uv) : null,
                    // 非索引几何（indices = -1）按顶点顺序直接成三角形。
                    Indices = part.indices >= 0
                        ? TavernGlb.ReadIndices(glb, manifest, part.indices)
                        : Enumerable.Range(0, position.Length / 3).ToArray(),
                };
            }).ToArray();

            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var ranges = new List<int[]>();
            foreach (var stream in streams)
            {
                int count = stream.Position.Length / 3;
                int start = triangles.Count;
                Vector3 P(int i) => new Vector3(-stream.Position[i * 3], stream.Position[i * 3 + 1], stream.Position[i * 3 + 2]);
                Vector3 N(int i) => stream.Normal != null && stream.Normal.Length > i * 3 + 2
                    ? new Vector3(-stream.Normal[i * 3], stream.Normal[i * 3 + 1], stream.Normal[i * 3 + 2])
                    : Vector3.up;
                if (stream.Uv != null)
                {
                    int baseVertex = positions.Count;
                    for (int i = 0; i < count; i++)
                    {
                        positions.Add(P(i));
                        normals.Add(N(i));
                        uvs.Add(new Vector2(stream.Uv[i * 2], 1f - stream.Uv[i * 2 + 1]));
                    }
                    // 镜像后绕序翻转：交换每个三角形的后两个顶点。
                    for (int t = 0; t < stream.Indices.Length; t += 3)
                    {
                        triangles.Add(baseVertex + stream.Indices[t]);
                        triangles.Add(baseVertex + stream.Indices[t + 2]);
                        triangles.Add(baseVertex + stream.Indices[t + 1]);
                    }
                }
                else
                {
                    // A01/A02：源 GLB 没有 UV。逐三角形做盒式投影并复制顶点，避免每个 primitive 用一个轴
                    // 把斜面/曲面拉花。UV 单位是米，材质按世界尺度平铺；分件手展 UV 仍留待下一轮。
                    for (int t = 0; t < stream.Indices.Length; t += 3)
                    {
                        int ia = stream.Indices[t], ib = stream.Indices[t + 2], ic = stream.Indices[t + 1];
                        Vector3 a = P(ia), b = P(ib), c = P(ic);
                        Vector3 face = Vector3.Cross(b - a, c - a);
                        Vector3 abs = new Vector3(Mathf.Abs(face.x), Mathf.Abs(face.y), Mathf.Abs(face.z));
                        int axis = abs.x >= abs.y && abs.x >= abs.z ? 0 : abs.y >= abs.z ? 1 : 2;
                        foreach (int vertex in new[] { ia, ib, ic })
                        {
                            Vector3 point = P(vertex);
                            positions.Add(point);
                            normals.Add(N(vertex));
                            uvs.Add(axis == 0 ? new Vector2(point.z, point.y)
                                : axis == 1 ? new Vector2(point.x, point.z)
                                : new Vector2(point.x, point.y));
                        }
                        int at = positions.Count - 3;
                        triangles.Add(at);
                        triangles.Add(at + 1);
                        triangles.Add(at + 2);
                    }
                }
                ranges.Add(new[] { start, triangles.Count - start });
            }

            Directory.CreateDirectory(Path.GetFullPath(folder + "Meshes"));
            if (!mesh)
            {
                mesh = new Mesh { name = slug + "_m" + index };
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear();
            mesh.indexFormat = positions.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = streams.Length;
            for (int part = 0; part < streams.Length; part++)
                mesh.SetTriangles(triangles.GetRange(ranges[part][0], ranges[part][1]), part, false);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material fallback;

        static Material FallbackMaterial()
        {
            if (fallback) return fallback;
            Directory.CreateDirectory(Path.GetFullPath(MaterialRoot));
            var path = MaterialRoot + "TavernDefault.mat";
            fallback = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!fallback)
            {
                fallback = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TavernDefault" };
                AssetDatabase.CreateAsset(fallback, path);
            }
            fallback.color = new Color(.32f, .29f, .26f);
            fallback.SetFloat("_Smoothness", .25f);
            return fallback;
        }

        static Material Material(string folder, string slug, TavernGlb.MaterialData data, int index)
        {
            Directory.CreateDirectory(Path.GetFullPath(MaterialRoot));
            var safe = string.Join("_", data.name.Split(Path.GetInvalidFileNameChars()));
            var path = MaterialRoot + slug + "_" + safe + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = slug + "_" + safe;
            var tint = data.baseColorFactor;
            bool vesselGlass = slug.StartsWith("innerscene_", StringComparison.Ordinal)
                && Array.IndexOf(VesselIds, slug.Substring("innerscene_".Length)) >= 0 && HasTransmission(data);
            float alpha = vesselGlass ? (slug == "innerscene_BT02" ? .34f : .24f) : tint[3];
            var baseMap = data.baseMap != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(folder + data.baseMap) : null;
            if (vesselGlass)
            {
                material.shader = Shader.Find("MVD/Tavern Vessel Glass");
                material.SetTexture("_BaseMap", baseMap);
                material.SetColor("_BaseColor", new Color(tint[0], tint[1], tint[2], alpha));
                material.SetFloat("_Smoothness", .92f);
                material.SetFloat("_Refraction", .012f);
                material.SetFloat("_FresnelPower", 4f);
                material.SetColor("_RimColor", new Color(.82f, .95f, .90f, 1f));
                EditorUtility.SetDirty(material);
                return material;
            }
            material.SetColor("_BaseColor", new Color(tint[0], tint[1], tint[2], alpha));
            var normal = data.normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(folder + data.normal) : null;
            var mask = data.mask != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(folder + data.mask) : null;
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", mask);
            if (normal) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            if (mask) material.EnableKeyword("_METALLICGLOSSMAP"); else material.DisableKeyword("_METALLICGLOSSMAP");
            material.SetFloat("_BumpScale", .9f);
            // URP：金属度 = 遮罩 R × _Metallic，光滑度 = 遮罩 A × _Smoothness。无遮罩时用因子直接给值。
            material.SetFloat("_Metallic", Mathf.Clamp01(data.metallicFactor));
            material.SetFloat("_Smoothness", mask ? 1f : Mathf.Clamp01(1f - data.roughnessFactor));
            material.SetTexture("_OcclusionMap", null);
            material.DisableKeyword("_OCCLUSIONMAP");
            var emissive = data.emissiveFactor;
            var glow = new Color(emissive[0], emissive[1], emissive[2]) * Mathf.Max(1f, data.emissiveStrength); // glTF 发光强度

            if (glow.maxColorComponent > .02f)
            {
                material.SetColor("_EmissionColor", glow);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }
            // 酒具只画网格正面，防止背面高光与杯沿、杯身竖纹重复叠加。
            material.SetFloat("_Cull", data.doubleSided && !vesselGlass ? (float)CullMode.Off : (float)CullMode.Back);
            var transparent = data.alphaMode == "BLEND" || vesselGlass;
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_AlphaClip", data.alphaMode == "MASK" ? 1f : 0f);
            material.SetFloat("_Cutoff", data.alphaCutoff);
            material.SetFloat("_SrcBlend", transparent && !vesselGlass ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : data.alphaMode == "MASK" ? "TransparentCutout" : "Opaque");
            material.renderQueue = (int)(transparent ? RenderQueue.Transparent : data.alphaMode == "MASK" ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (vesselGlass)
            {
                material.SetFloat("_BlendModePreserveSpecular", 1f);
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.SetShaderPassEnabled("DepthOnly", false);
            }
            if (data.alphaMode == "MASK") material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        static bool HasTransmission(TavernGlb.MaterialData material) =>
            material.extensions?.Split('|').Contains("KHR_materials_transmission") == true;

        /// <summary>色图 sRGB、法线 NormalMap、遮罩线性且不压 alpha；只在需要时改导入设置。</summary>
        static void PrepareTextures(string folder, TavernGlb.Manifest manifest)
        {
            foreach (var data in manifest.materials)
            {
                Set(folder + data.baseMap, false, false);
                Set(folder + data.normal, true, false);
                Set(folder + data.mask, false, true);
                Set(folder + data.emissive, false, false);
            }
        }

        static void Set(string path, bool normal, bool linear)
        {
            if (path == null) return;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type) { importer.textureType = type; changed = true; }
            if (normal)
            {
                if (importer.sRGBTexture) { importer.sRGBTexture = false; changed = true; }
            }
            else if (importer.sRGBTexture == linear) { importer.sRGBTexture = !linear; changed = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (importer.mipmapEnabled == false) { importer.mipmapEnabled = true; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
    }
}
