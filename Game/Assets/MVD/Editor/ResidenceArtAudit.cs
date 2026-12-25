using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Group9.MVD;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UObject = UnityEngine.Object;

public static partial class ResidenceArtAudit
{
    const string Town = "Assets/MVD/Scenes/Town.unity";
    const string Prefab = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Serializable] sealed class Report
    {
        public string unity, renderer, scene, prefab, commit, scope;
        public List<Row> assets = new(), hierarchy = new(), materials = new(), textures = new();
        public List<Row> lighting = new(), images = new(), geometry = new();
        public string[] sceneDependencies, prefabDependencies, residenceDependencies;
        public List<string> notes = new();
    }

    [Serializable] sealed class Row
    {
        public string id, scope, name, path, parent, type, asset, origin, shader, details, image, settings;
        public string[] bindings, components, evidence;
        public int vertices, subMeshes;
        public long triangles;
        public float[] position, localPosition, rotation, localRotation, scale, worldScale, center, size;
        public bool active, enabled;
        public List<Parameter> parameters;
        public List<Channel> uv;
    }

    [Serializable] sealed class Parameter
    {
        public string name, type, description, text, texture, attributes;
        public float[] value, tiling, offset;
    }

    [Serializable] sealed class Channel
    {
        public int index, dimension, count;
        public float[] min, max;
    }

    sealed class Export
    {
        public readonly string Folder, Repo;
        public readonly Report Data = new();
        public readonly HashSet<string> ResidenceFiles = new(StringComparer.Ordinal);
        public readonly Dictionary<Mesh, Row> Meshes = new();
        public readonly Dictionary<Material, Row> Materials = new();
        public readonly Dictionary<Texture, Row> Textures = new();
        public string[] SourceLines;

        public Export(string folder = "ArtAudit")
        {
            Repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
            Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/" + folder));
            foreach (var dir in new[] { "", "Settings", "Textures", "SceneViews", "ModelViews", "Sources" })
                Directory.CreateDirectory(Path.Combine(Folder, dir));
            var docs = new[] { "SourceAssets/AssetSources.md", "Docs/资产来源台账.md" };
            SourceLines = docs.SelectMany(doc =>
            {
                var source = Path.Combine(Repo, doc);
                File.Copy(source, Path.Combine(Folder, "Sources", Path.GetFileName(doc)), true);
                return File.ReadLines(source).Select((text, index) => doc + ":" + (index + 1) + " " + text);
            }).ToArray();
        }

        public string Rel(string group, string id, string extension) => group + "/" + id + extension;
        public string PathFor(string relative) => Path.Combine(Folder, relative);
        public void Json(string relative, string json) => File.WriteAllText(PathFor(relative), json, new UTF8Encoding(false));
    }

    [MenuItem("Tools/Group 9/住宅/只读导出美术审查包")]
    public static void Run() => ExportTo("ArtAudit");

    public static void ExportTo(string folder)
    {
        var e = new Export(folder);
        var report = e.Data;
        report.commit = File.ReadAllText(Path.Combine(e.Repo, "Game/.art-audit-revision")).Trim();
        report.scene = Town;
        report.prefab = Prefab;
        report.unity = Application.unityVersion;
        report.renderer = SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType;
        report.scope = "正式小镇序列化的住宅实例与住宅源 Prefab。场景依赖另列全镇；详细对象以住宅与实际关联的渲染配置为范围。";
        report.sceneDependencies = AssetDatabase.GetDependencies(Town, true).OrderBy(path => path).ToArray();
        report.prefabDependencies = AssetDatabase.GetDependencies(Prefab, true).OrderBy(path => path).ToArray();
        e.ResidenceFiles.UnionWith(report.prefabDependencies);

        var scene = EditorSceneManager.OpenScene(Town, OpenSceneMode.Single);
        var flow = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AlphaMainlineFlow>(true)).Single();
        var home = flow.Phone.GetComponentInParent<RepairmanResidence>();
        if (!home) throw new InvalidOperationException("正式地图电话不在维修师住宅内。");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        string uvPath = e.PathFor("Geometry-UV.csv.gz");
        using (var output = new StreamWriter(new GZipStream(File.Create(uvPath), System.IO.Compression.CompressionLevel.Optimal)))
        {
            output.WriteLine("mesh_id,channel,vertex,u,v,z,w");
            ReadTree(e, home.transform, "scene", output);
            ReadTree(e, prefab.transform, "prefab", output);
        }
        ReadEnvironment(e, scene.GetRootGameObjects(), flow.Player.View, home);
        report.residenceDependencies = e.ResidenceFiles.Count == 0 ? Array.Empty<string>()
            : AssetDatabase.GetDependencies(e.ResidenceFiles.ToArray(), true).OrderBy(path => path).ToArray();
        var residencePaths = new HashSet<string>(report.residenceDependencies);
        foreach (var asset in report.sceneDependencies.Concat(report.residenceDependencies).Distinct().OrderBy(path => path))
        {
            var type = AssetDatabase.GetMainAssetTypeAtPath(asset);
            var row = new Row { path = asset, id = AssetDatabase.AssetPathToGUID(asset),
                type = type?.Name, scope = residencePaths.Contains(asset) ? "residence" : "town" };
            report.assets.Add(row);
            if (row.scope == "residence" && type != null && typeof(Texture).IsAssignableFrom(type))
            {
                foreach (var item in AssetDatabase.LoadAllAssetsAtPath(asset).OfType<Texture>()) ReadTexture(e, item);
            }
        }
        TakeSceneViews(e, flow, home);
        TakeModelViews(e, flow, home);
        report.notes.Add("模型来源证据为仓库台账中与路径或文件名精确匹配的候选行，项目外来源未登记时留空。");
        report.notes.Add("场景画面由 Unity 在编辑器用正式场景、相机、材质和后处理渲染，壁炉粒子在内存中预模拟；不触发剧情。");
        report.notes.Add("独立模型图使用正式实例的网格、材质和变换，在 Unity 预览场景中使用中性灯光；线框图使用真实网格。");
        report.notes.Add("Geometry-UV.csv.gz 记录所有实际存在的 UV 通道和每个顶点的坐标，未使用的维度填 0。");
        e.Json("AssetInventory.json", JsonUtility.ToJson(report, true));
        WriteCsv(e, "Assets.csv", report.assets);
        WriteCsv(e, "Hierarchy.csv", report.hierarchy);
        WriteCsv(e, "Geometry.csv", report.geometry);
        WriteCsv(e, "Materials.csv", report.materials);
        WriteCsv(e, "Textures.csv", report.textures);
        WriteCsv(e, "Lighting.csv", report.lighting);
        WriteCsv(e, "Images.csv", report.images);
        if (scene.isDirty) Debug.Log("[ArtAudit] 构图仅存在于内存，没有保存场景。");
        Debug.Log($"[ArtAudit] COMPLETE objects={report.hierarchy.Count} meshes={report.geometry.Count} " +
                  $"materials={report.materials.Count} textures={report.textures.Count} images={report.images.Count}");
    }

    static void ReadTree(Export e, Transform root, string scope, StreamWriter uv)
    {
        foreach (var node in root.GetComponentsInChildren<Transform>(true))
        {
            string path = HierarchyPath(node, root);
            var parts = node.GetComponents<Component>();
            var row = new Row {
                id = Identity(node.gameObject), scope = scope, path = path,
                parent = node == root ? "" : HierarchyPath(node.parent, root),
                name = node.name, type = "GameObject", active = node.gameObject.activeInHierarchy,
                enabled = node.gameObject.activeSelf, position = V(node.position), localPosition = V(node.localPosition),
                rotation = Q(node.rotation), localRotation = Q(node.localRotation),
                scale = V(node.localScale), worldScale = V(node.lossyScale),
                components = parts.Select(part => part ? part.GetType().FullName : "missing script").ToArray()
            };
            var source = PrefabUtility.GetCorrespondingObjectFromSource(node.gameObject);
            row.origin = AssetDatabase.GetAssetPath(source ? source : node.gameObject);
            AddPath(e, row.origin);
            var renderer = node.GetComponent<Renderer>();
            if (renderer)
            {
                row.center = V(renderer.bounds.center);
                row.size = V(renderer.bounds.size);
                row.bindings = renderer.sharedMaterials.Select((mat, slot) => slot + ":" + ReadMaterial(e, mat)).ToArray();
                row.details = "Renderer enabled=" + renderer.enabled + "; shadows=" + renderer.shadowCastingMode +
                    "; lightmap=" + renderer.lightmapIndex + "; reflectionProbes=" + renderer.reflectionProbeUsage;
            }
            Mesh mesh = node.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (renderer is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
            if (renderer is ParticleSystemRenderer particles && particles.renderMode == ParticleSystemRenderMode.Mesh)
                mesh = particles.mesh;
            if (mesh) RecordMesh(mesh, "visual");
            foreach (var collider in node.GetComponents<MeshCollider>())
                if (collider.sharedMesh) RecordMesh(collider.sharedMesh, "collision");
            foreach (var part in parts)
            {
                if (!part) continue;
                var it = new SerializedObject(part).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue)
                        AddPath(e, AssetDatabase.GetAssetPath(it.objectReferenceValue));
            }
            e.Data.hierarchy.Add(row);

            void RecordMesh(Mesh referenced, string use)
            {
                var entry = ReadMesh(e, referenced, uv);
                if (use == "visual" || row.asset == null)
                {
                    row.asset = entry.id;
                    row.vertices = entry.vertices;
                    row.triangles = entry.triangles;
                }
                row.details += "; " + use + "=" + entry.id;
            }
        }
    }

    static Row ReadMesh(Export e, Mesh mesh, StreamWriter uv)
    {
        if (e.Meshes.TryGetValue(mesh, out var row)) return row;
        string path = AssetDatabase.GetAssetPath(mesh);
        AddPath(e, path);
        var model = AssetImporter.GetAtPath(path) as ModelImporter;
        string filename = Path.GetFileName(path);
        string[] evidence = filename.Length > 0
            ? e.SourceLines.Where(line => line.Contains(filename, StringComparison.OrdinalIgnoreCase)).ToArray()
            : Array.Empty<string>();
        row = new Row { id = "mesh-" + (e.Meshes.Count + 1).ToString("D4"), name = mesh.name, type = "Mesh",
            path = path, asset = Identity(mesh), vertices = mesh.vertexCount, subMeshes = mesh.subMeshCount,
            center = V(mesh.bounds.center), size = V(mesh.bounds.size), evidence = evidence, uv = new(),
            origin = model ? model.assetPath : path.Length > 0 ? path : "Unity built-in or scene-local mesh" };
        e.Meshes.Add(mesh, row);
        e.Data.geometry.Add(row);
        row.details = string.Join(" | ", Enumerable.Range(0, mesh.subMeshCount).Select(index =>
        {
            var topology = mesh.GetTopology(index);
            long count = mesh.GetIndexCount(index);
            if (topology == MeshTopology.Triangles) row.triangles += count / 3;
            if (topology == MeshTopology.Quads) row.triangles += count / 2;
            return index + ":" + topology + ":" + count;
        }));
        if (model)
        {
            row.settings = e.Rel("Settings", row.id + "-importer", ".json");
            e.Json(row.settings, EditorJsonUtility.ToJson(model, true));
        }
        using var meshData = MeshUtility.AcquireReadOnlyMeshData(mesh);
        var data = meshData[0];
        for (int channel = 0; channel < 8; channel++)
        {
            var attribute = (VertexAttribute)((int)VertexAttribute.TexCoord0 + channel);
            if (!data.HasVertexAttribute(attribute)) continue;
            using var coords = new NativeArray<Vector4>(data.vertexCount, Allocator.Temp);
            data.GetUVs(channel, coords);
            var min = Vector4.one * float.PositiveInfinity;
            var max = Vector4.one * float.NegativeInfinity;
            for (int vertex = 0; vertex < coords.Length; vertex++)
            {
                var coord = coords[vertex];
                min = Vector4.Min(min, coord);
                max = Vector4.Max(max, coord);
                uv.WriteLine(row.id + "," + channel + "," + vertex + "," + F(coord.x) + "," + F(coord.y) + "," + F(coord.z) + "," + F(coord.w));
            }
            row.uv.Add(new Channel { index = channel, dimension = data.GetVertexAttributeDimension(attribute),
                count = coords.Length, min = coords.Length > 0 ? V4(min) : null, max = coords.Length > 0 ? V4(max) : null });
        }
        return row;
    }

    static string ReadMaterial(Export e, Material mat)
    {
        if (!mat) return "";
        if (e.Materials.TryGetValue(mat, out var found)) return found.id;
        var shader = mat.shader;
        string path = AssetDatabase.GetAssetPath(mat);
        string shaderPath = AssetDatabase.GetAssetPath(shader);
        AddPath(e, path);
        AddPath(e, shaderPath);
        var row = new Row { id = "mat-" + (e.Materials.Count + 1).ToString("D4"), name = mat.name, type = "Material",
            path = path, origin = shaderPath, shader = shader ? shader.name : null, asset = Identity(mat), parameters = new(),
            details = $"queue={mat.renderQueue}; instancing={mat.enableInstancing}; doubleSidedGI={mat.doubleSidedGI}; GI={mat.globalIlluminationFlags}",
            bindings = mat.shaderKeywords };
        e.Materials.Add(mat, row);
        e.Data.materials.Add(row);
        row.settings = e.Rel("Settings", row.id + "-serialized", ".json");
        e.Json(row.settings, EditorJsonUtility.ToJson(mat, true));
        if (!shader) return row.id;
        for (int index = 0; index < shader.GetPropertyCount(); index++)
        {
            string key = shader.GetPropertyName(index);
            var type = shader.GetPropertyType(index);
            var p = new Parameter { name = key, type = type.ToString(), description = shader.GetPropertyDescription(index),
                attributes = string.Join(", ", shader.GetPropertyAttributes(index)) };
            switch (type)
            {
                case ShaderPropertyType.Color: p.value = V4(mat.GetColor(key)); break;
                case ShaderPropertyType.Vector: p.value = V4(mat.GetVector(key)); break;
                case ShaderPropertyType.Int: p.text = mat.GetInteger(key).ToString(Culture); break;
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range: p.value = new[] { mat.GetFloat(key) }; break;
                case ShaderPropertyType.Texture:
                    var texture = mat.GetTexture(key);
                    p.texture = texture ? ReadTexture(e, texture).id : null;
                    p.text = texture ? AssetDatabase.GetAssetPath(texture) : shader.GetPropertyTextureDefaultName(index);
                    p.tiling = V2(mat.GetTextureScale(key));
                    p.offset = V2(mat.GetTextureOffset(key));
                    break;
            }
            row.parameters.Add(p);
        }
        return row.id;
    }

    static Row ReadTexture(Export e, Texture texture)
    {
        if (e.Textures.TryGetValue(texture, out var row)) return row;
        string path = AssetDatabase.GetAssetPath(texture);
        AddPath(e, path);
        row = new Row { id = "tex-" + (e.Textures.Count + 1).ToString("D4"), name = texture.name, path = path,
            asset = Identity(texture), type = texture.GetType().Name,
            size = new float[] { texture.width, texture.height },
            details = $"{texture.dimension}; {texture.graphicsFormat}; {texture.filterMode}; {texture.wrapMode}; mipmaps={texture.mipmapCount}" };
        e.Textures.Add(texture, row);
        e.Data.textures.Add(row);
        if (texture.dimension == TextureDimension.Tex2D)
        {
            row.image = e.Rel("Textures", row.id, ".png");
            int width = Mathf.Max(1, Mathf.RoundToInt(256f * texture.width / Mathf.Max(texture.width, texture.height)));
            int height = Mathf.Max(1, Mathf.RoundToInt(256f * texture.height / Mathf.Max(texture.width, texture.height)));
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(texture, target);
                SaveImage(target, e.PathFor(row.image), true);
            }
            finally { RenderTexture.ReleaseTemporary(target); }
        }
        else if (texture.dimension == TextureDimension.Cube)
        {
            var shader = Shader.Find("Hidden/ResidenceArtAudit/CubemapPreview");
            if (!shader) throw new InvalidOperationException("缺少立方体贴图预览 Shader。");
            var material = new Material(shader);
            var target = RenderTexture.GetTemporary(256, 128, 0, RenderTextureFormat.ARGB32);
            try
            {
                material.SetTexture("_AuditCube", texture);
                Graphics.Blit(null, target, material);
                row.image = e.Rel("Textures", row.id, ".png");
                SaveImage(target, e.PathFor(row.image), true);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(target);
                UObject.DestroyImmediate(material);
            }
        }
        else
        {
            var preview = AssetPreview.GetAssetPreview(texture);
            if (preview && preview.isReadable)
            {
                row.image = e.Rel("Textures", row.id, ".png");
                File.WriteAllBytes(e.PathFor(row.image), preview.EncodeToPNG());
            }
            else e.Data.notes.Add(row.id + ": 无法在批处理生成 " + texture.dimension + " 预览，实际引用仍在清单。");
        }
        return row;
    }

    static string Identity(UObject item)
    {
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string guid, out long id)
            ? guid + ":" + id.ToString(Culture) : GlobalObjectId.GetGlobalObjectIdSlow(item).ToString();
    }

    static string HierarchyPath(Transform node, Transform root)
        => node == root || !node.parent ? node.name : HierarchyPath(node.parent, root) + "/" + node.GetSiblingIndex() + ":" + node.name;
    static void AddPath(Export e, string path) { if (path.StartsWith("Assets/") || path.StartsWith("Packages/")) e.ResidenceFiles.Add(path); }
    static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] V2(Vector2 v) => new[] { v.x, v.y };
    static float[] V4(Vector4 v) => new[] { v.x, v.y, v.z, v.w };
    static float[] Q(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
    static string F(float v) => v.ToString("R", Culture);
    static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    static void WriteCsv(Export e, string file, IEnumerable<Row> rows)
    {
        using var output = new StreamWriter(e.PathFor(file), false, new UTF8Encoding(true));
        output.WriteLine("id,scope,name,type,path,parent,asset,origin,shader,vertices,triangles,size,position,local_position,rotation,local_rotation,scale,world_scale,active,enabled,bindings,settings,image,details");
        foreach (var row in rows)
        {
            string Vec(float[] values) => values == null ? "" : string.Join(" ", values.Select(F));
            output.WriteLine(string.Join(",", new[] { row.id, row.scope, row.name, row.type, row.path, row.parent, row.asset,
                row.origin, row.shader, row.vertices.ToString(Culture), row.triangles.ToString(Culture), Vec(row.size),
                Vec(row.position), Vec(row.localPosition), Vec(row.rotation), Vec(row.localRotation), Vec(row.scale),
                Vec(row.worldScale), row.active.ToString(), row.enabled.ToString(), string.Join("|", row.bindings ?? Array.Empty<string>()),
                row.settings, row.image, row.details }.Select(Csv)));
        }
    }
}
