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
    /// 把 vinish.dev 的 GLB（SourceAssets/Props/Vinish）装成 Unity prefab：网格从 GLB 直读，材质按 manifest 参数建。
    /// 不走 Blender，节点层级与枢轴保持原样（门扇、车窗、灯罩的转轴都还在）。
    /// manifest 由 Tools/AssetPipeline/vinish_unpack.py 生成。
    /// </summary>
    public static class VinishAssets
    {
        public const string ArtRoot = "Assets/Art/Props/Vinish/";
        public const string PrefabRoot = ArtRoot + "Prefabs/";
        public const string MaterialRoot = "Assets/MVD/Materials/AnthonyResidence/Vinish/";
        const string SourceRoot = "../../SourceAssets/Props/Vinish/";

        [MenuItem("Tools/Group 9/Anthony/Build Vinish Prefabs")]
        public static void BuildAll()
        {
            var manifestPaths = Directory.GetFiles(Path.GetFullPath(ArtRoot), "manifest.json", SearchOption.AllDirectories);
            Array.Sort(manifestPaths, StringComparer.OrdinalIgnoreCase);
            int built = 0;
            foreach (var path in manifestPaths)
            {
                var slug = Path.GetFileName(Path.GetDirectoryName(path));
                try
                {
                    Build(slug);
                    built++;
                }
                catch (Exception error)
                {
                    Debug.LogError($"[Vinish] {slug}: {error}");
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Vinish] BUILT {built}/{manifestPaths.Length} prefabs under {PrefabRoot}");
        }

        static void Build(string slug)
        {
            var folder = ArtRoot + slug + "/";
            var manifest = JsonUtility.FromJson<VinishGlb.Manifest>(File.ReadAllText(Path.GetFullPath(folder + "manifest.json")));
            var glbPath = Path.GetFullPath(Path.Combine(Application.dataPath, SourceRoot, slug, slug + ".glb"));
            if (!File.Exists(glbPath)) throw new FileNotFoundException(glbPath);
            var glb = File.ReadAllBytes(glbPath);
            PrepareTextures(folder, manifest);
            var materials = manifest.materials.Select((entry, index) => Material(folder, slug, entry, index)).ToArray();
            var meshes = manifest.meshes.Select((mesh, index) => Mesh(folder, slug, manifest, glb, mesh, index)).ToArray();

            var root = new GameObject(slug);
            try
            {
                foreach (var nodeIndex in manifest.roots) Attach(root.transform, manifest, meshes, materials, nodeIndex);
                Directory.CreateDirectory(Path.GetFullPath(PrefabRoot));
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + slug + ".prefab");
                if (!prefab) throw new IOException("prefab 保存失败");
                var renderers = prefab.GetComponentsInChildren<Renderer>();
                var bounds = renderers.Length > 0 ? renderers[0].bounds : default;
                foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                Debug.Log($"[Vinish] {slug}: {renderers.Length} renderers, size {bounds.size}, manifest {string.Join("×", manifest.size)}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>glTF 是右手 Y 上，Unity 是左手：镜像 X，三角形反序，四元数 x 保留、y/z 取反，UV 的 V 翻转。</summary>
        static void Attach(Transform parent, VinishGlb.Manifest manifest, Mesh[] meshes, Material[] materials, int index)
        {
            var node = manifest.nodes[index];
            var go = new GameObject(string.IsNullOrEmpty(node.name) ? "node" + index : node.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-node.translation[0], node.translation[1], node.translation[2]);
            go.transform.localRotation = new Quaternion(node.rotation[0], -node.rotation[1], -node.rotation[2], node.rotation[3]);
            go.transform.localScale = new Vector3(node.scale[0], node.scale[1], node.scale[2]);
            if (node.mesh >= 0 && node.mesh < meshes.Length && meshes[node.mesh])
            {
                go.AddComponent<MeshFilter>().sharedMesh = meshes[node.mesh];
                var renderer = go.AddComponent<MeshRenderer>();
                var used = manifest.meshes[node.mesh].primitives.Select(p => materials[p.material]).ToArray();
                renderer.sharedMaterials = used;
            }
            foreach (var child in node.children) Attach(go.transform, manifest, meshes, materials, child);
        }

        static Mesh Mesh(string folder, string slug, VinishGlb.Manifest manifest, byte[] glb, VinishGlb.MeshData data, int index)
        {
            var path = folder + "Meshes/" + slug + "_m" + index + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var parts = data.primitives;
            var streams = parts.Select(part => new
            {
                Position = VinishGlb.ReadFloats(glb, manifest, part.position),
                Normal = part.normal >= 0 ? VinishGlb.ReadFloats(glb, manifest, part.normal) : null,
                Uv = part.uv >= 0 ? VinishGlb.ReadFloats(glb, manifest, part.uv) : null,
                Indices = VinishGlb.ReadIndices(glb, manifest, part.indices),
            }).ToArray();

            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var ranges = new List<int[]>();      // 每个 primitive 的 index 区间 [start, count]
            var baseVertex = 0;
            foreach (var stream in streams)
            {
                int count = stream.Position.Length / 3;
                for (int i = 0; i < count; i++)
                {
                    positions.Add(new Vector3(-stream.Position[i * 3], stream.Position[i * 3 + 1], stream.Position[i * 3 + 2]));
                    normals.Add(stream.Normal != null && stream.Normal.Length > i * 3 + 2
                        ? new Vector3(-stream.Normal[i * 3], stream.Normal[i * 3 + 1], stream.Normal[i * 3 + 2])
                        : Vector3.up);
                    uvs.Add(stream.Uv != null && stream.Uv.Length > i * 2 + 1
                        ? new Vector2(stream.Uv[i * 2], 1f - stream.Uv[i * 2 + 1])
                        : Vector2.zero);
                }
                int start = triangles.Count;
                // 镜像后绕序翻转：交换每个三角形的后两个顶点。
                for (int t = 0; t < stream.Indices.Length; t += 3)
                {
                    triangles.Add(baseVertex + stream.Indices[t]);
                    triangles.Add(baseVertex + stream.Indices[t + 2]);
                    triangles.Add(baseVertex + stream.Indices[t + 1]);
                }
                ranges.Add(new[] { start, stream.Indices.Length });
                baseVertex += count;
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

        static Material Material(string folder, string slug, VinishGlb.MaterialData data, int index)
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
            material.SetColor("_BaseColor", new Color(tint[0], tint[1], tint[2], tint[3]));
            var baseMap = data.baseMap != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(folder + data.baseMap) : null;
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
            material.SetFloat("_Cull", data.doubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            var transparent = data.alphaMode == "BLEND";
            material.SetFloat("_Surface", transparent ? 1f : 0f);
            material.SetFloat("_AlphaClip", data.alphaMode == "MASK" ? 1f : 0f);
            material.SetFloat("_Cutoff", data.alphaCutoff);
            material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : data.alphaMode == "MASK" ? "TransparentCutout" : "Opaque");
            material.renderQueue = (int)(transparent ? RenderQueue.Transparent : data.alphaMode == "MASK" ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (data.alphaMode == "MASK") material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>色图 sRGB、法线 NormalMap、遮罩线性且不压 alpha；只在需要时改导入设置。</summary>
        static void PrepareTextures(string folder, VinishGlb.Manifest manifest)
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
