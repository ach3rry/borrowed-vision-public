using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public sealed class RainyMaterialLibrary
    {
        public const string Root = "Assets/Art/RainyTown/";
        public Material Stone, Plaster, Metal, Wood, Glass, WarmGlass, Roof, Awning, Cobble, Pavement, Puddle, Soil, Paper;

        public static RainyMaterialLibrary LoadExisting()
        {
            return new RainyMaterialLibrary {
                Stone=Existing("Stone_AgedMasonry"),Plaster=Existing("Plaster_FadedIvory"),Metal=Existing("Metal_WeatheredIron"),Wood=Existing("Wood_DampTimber"),
                Glass=Existing("Glass_SmokyWindow"),WarmGlass=Existing("Glass_WarmWindow"),Roof=Existing("Roof_PaintedStandingSeam"),Awning=Existing("Awning_FadedBurgundy"),
                Cobble=Existing("Cobble_WetSetts"),Pavement=Existing("Pavement_WornStone"),Puddle=Existing("Puddle_ShallowRainwater"),Soil=Existing("Soil_DampJoints"),Paper=Existing("Paper_AgedNotice")};
        }
        static Material Existing(string id)
        {
            string path=Root+"Materials/"+id+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null)throw new FileNotFoundException("雨街资源尚未生成："+path);
            return material;
        }

        public static RainyMaterialLibrary Build()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader puddle = Shader.Find("Group9/Rainy/Puddle");
            if (lit == null || puddle == null)
                throw new InvalidOperationException("雨镇需要 URP/Lit 与 Group9/Rainy/Puddle Shader，须先完成 Shader 导入。");
            Directory.CreateDirectory(Root + "Materials");
            AssetDatabase.Refresh();
            Surface cobble = ImportSurface("cobblestone_floor_03", false);
            Surface plaster = ImportSurface("painted_plaster_wall", false);
            Surface stone = ImportSurface("old_stone_wall_02", false);
            Surface metal = ImportSurface("rusty_metal_02", true);
            Surface wood = ImportSurface("fine_grained_wood", false);
            Surface cloth = ImportCloth();
            var library = new RainyMaterialLibrary
            {
                Cobble = Pbr("Cobble_WetSetts", lit, cobble, new Color(.66f, .69f, .69f), .88f, .75f),
                Pavement = Pbr("Pavement_WornStone", lit, stone, new Color(.66f, .68f, .67f), .75f, .65f),
                Stone = Pbr("Stone_AgedMasonry", lit, stone, new Color(.78f, .79f, .76f), .62f, .85f),
                Plaster = Pbr("Plaster_FadedIvory", lit, plaster, new Color(.77f, .77f, .70f), .52f, .55f),
                Metal = Pbr("Metal_WeatheredIron", lit, metal, new Color(.64f, .68f, .67f), .86f, .65f),
                Wood = Pbr("Wood_DampTimber", lit, wood, new Color(.51f, .47f, .40f), .62f, .8f),
                Roof = Pbr("Roof_PaintedStandingSeam", lit, metal, new Color(.27f, .34f, .34f), .76f, .35f),
                Awning = Pbr("Awning_FadedBurgundy", lit, cloth, new Color(104f / 255f, 85f / 255f, 82f / 255f), .35f, .45f),
                Soil = Pbr("Soil_DampJoints", lit, cobble, new Color(.22f, .23f, .19f), .36f, .8f),
                Paper = Pbr("Paper_AgedNotice", lit, plaster, new Color(.88f, .83f, .68f), .15f, .12f),
                Glass = GlassMaterial("Glass_SmokyWindow", lit, new Color(.19f, .25f, .25f, .19f), Color.black),
                WarmGlass = GlassMaterial("Glass_WarmWindow", lit, new Color(.37f, .31f, .21f, .14f), new Color(.24f, .15f, .065f)),
                Puddle = MaterialAsset("Puddle_ShallowRainwater", puddle)
            };
            if (library.Puddle.HasProperty("_BaseColor")) library.Puddle.SetColor("_BaseColor", new Color(.10f, .14f, .15f, .50f));
            if (library.Puddle.HasProperty("_Smoothness")) library.Puddle.SetFloat("_Smoothness", .96f);
            EditorUtility.SetDirty(library.Puddle);
            AssetDatabase.SaveAssets();
            return library;
        }

        private sealed class Surface
        {
            public Texture2D Color, Normal, Packed;
        }

        [Serializable]
        private sealed class AssetManifest { public AssetEntry[] Entries; }
        [Serializable]
        private sealed class AssetEntry { public string AssetId; public string Channel; public string LocalPath; }

        private static string SourcePath(string id, string channel)
        {
            const string manifestPath = "Documentation/RainyTown/docs/ThirdPartyAssetManifest.json";
            var manifest = JsonUtility.FromJson<AssetManifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.Entries == null) throw new InvalidDataException("PBR资源索引无效: " + manifestPath);
            AssetEntry entry = Array.Find(manifest.Entries, item => item.AssetId == id && item.Channel == channel);
            if (entry == null || string.IsNullOrEmpty(entry.LocalPath)) throw new InvalidDataException("PBR资源索引缺少通道: " + id + "/" + channel);
            return entry.LocalPath;
        }

        private static string PackingFingerprint(string version, string[] paths)
        {
            var value = new StringBuilder(version);
            using (SHA256 sha = SHA256.Create())
                foreach (string path in paths)
                {
                    if (!File.Exists(path)) throw new FileNotFoundException("缺少PBR输入贴图。", path);
                    using (FileStream stream = File.OpenRead(path))
                        value.Append('\n').Append(path).Append(':').Append(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""));
                }
            return value.ToString();
        }

        private static Surface ImportSurface(string id, bool isMetal)
        {
            string folder = Root + "Textures/" + id + "/";
            string colorPath = SourcePath(id, "Diffuse");
            string normalPath = SourcePath(id, "nor_gl");
            string roughPath = SourcePath(id, "rough");
            string aoPath = SourcePath(id, "ao");
            string packedPath = folder + id + "_urp_mask.png";
            string mutedPath = folder + id + "_muted_color.png";
            string fingerprintPath = folder + id + "_pack-fingerprint.txt";
            string fingerprint = PackingFingerprint("URP-mask-v2;metal=" + isMetal, new[] { colorPath, normalPath, roughPath, aoPath });
            bool needsPacking = !File.Exists(packedPath) || (isMetal && !File.Exists(mutedPath))
                || !File.Exists(fingerprintPath) || File.ReadAllText(fingerprintPath) != fingerprint;
            if (needsPacking)
            {
                Texture2D source = ReadPixels(colorPath);
                Texture2D rough = ReadPixels(roughPath);
                Texture2D ao = ReadPixels(aoPath);
                if (source.width != rough.width || source.height != rough.height || ao.width != rough.width || ao.height != rough.height)
                    throw new InvalidDataException("PBR 通道尺寸不一致: " + id);
                Color32[] colors = source.GetPixels32();
                Color32[] roughness = rough.GetPixels32();
                Color32[] occlusion = ao.GetPixels32();
                var packed = new Color32[colors.Length];
                for (int i = 0; i < packed.Length; i++)
                {
                    float metallic = 0f;
                    if (isMetal)
                    {
                        Color c = colors[i];
                        // 暖色氧化层为非金属，低色差裸铁保留金属反射。
                        float oxide = Mathf.Clamp01((c.r - c.b - .025f) * 7f);
                        metallic = Mathf.Lerp(.88f, .03f, oxide);
                        float gray = c.grayscale;
                        Color muted = Color.Lerp(new Color(gray, gray, gray), c, .18f);
                        colors[i] = muted;
                    }
                    packed[i] = new Color32((byte)(255f * metallic), occlusion[i].r, 0, (byte)(255 - roughness[i].r));
                }
                WritePixels(packedPath, source.width, source.height, packed);
                if (isMetal) WritePixels(mutedPath, source.width, source.height, colors);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(rough);
                UnityEngine.Object.DestroyImmediate(ao);
                File.WriteAllText(fingerprintPath, fingerprint);
            }
            ImportTexture(colorPath, true, false);
            ImportTexture(roughPath, false, false);
            ImportTexture(aoPath, false, false);
            return new Surface
            {
                Color = ImportTexture(isMetal ? mutedPath : colorPath, true, false),
                Normal = ImportTexture(normalPath, false, true),
                Packed = ImportTexture(packedPath, false, false)
            };
        }

        private static Surface ImportCloth()
        {
            const int size = 512;
            const string version = "RainyTown-original-plain-weave-v1;512;64-threads;central-difference-normal";
            string folder = Root + "Textures/original_woven_canvas/";
            Directory.CreateDirectory(folder);
            string colorPath = folder + "canvas_color.png";
            string normalPath = folder + "canvas_normal_gl.png";
            string packedPath = folder + "canvas_urp_mask.png";
            string heightPath = folder + "canvas_height.png";
            string roughPath = folder + "canvas_roughness.png";
            string fingerprintPath = folder + "canvas_fingerprint.txt";
            if (!File.Exists(fingerprintPath) || File.ReadAllText(fingerprintPath) != version
                || !File.Exists(colorPath) || !File.Exists(normalPath) || !File.Exists(packedPath)
                || !File.Exists(heightPath) || !File.Exists(roughPath))
            {
                var heights = new float[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x * Mathf.PI * 2f / 8f;
                        float v = y * Mathf.PI * 2f / 8f;
                        // 经线和纬线交替越过对方，周期边界保证贴图无接缝。
                        float warp = Mathf.Pow(.5f + .5f * Mathf.Cos(u), 3f);
                        float weft = Mathf.Pow(.5f + .5f * Mathf.Cos(v), 3f);
                        float crossing = Mathf.Cos(u * .5f) * Mathf.Cos(v * .5f);
                        heights[y * size + x] = .35f * (warp + weft) + .12f * crossing * (warp - weft);
                    }
                var colors = new Color32[heights.Length];
                var normals = new Color32[heights.Length];
                var masks = new Color32[heights.Length];
                var heightPixels = new Color32[heights.Length];
                var roughPixels = new Color32[heights.Length];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        float h = heights[i];
                        float dx = (heights[y * size + (x + 1) % size] - heights[y * size + (x + size - 1) % size]) * .5f;
                        float dy = (heights[((y + 1) % size) * size + x] - heights[((y + size - 1) % size) * size + x]) * .5f;
                        Vector3 n = new Vector3(-dx * 3f, -dy * 3f, 1f).normalized;
                        normals[i] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1f);
                        byte shade = (byte)(225f + h * 28f);
                        byte height = (byte)(h * 255f);
                        byte roughness = (byte)(Mathf.Lerp(.94f, .79f, h) * 255f);
                        colors[i] = new Color32(shade, shade, shade, 255);
                        heightPixels[i] = new Color32(height, height, height, 255);
                        roughPixels[i] = new Color32(roughness, roughness, roughness, 255);
                        masks[i] = new Color32(0, (byte)(230f + h * 25f), 0, (byte)(255 - roughness));
                    }
                WritePixels(colorPath, size, size, colors);
                WritePixels(normalPath, size, size, normals);
                WritePixels(packedPath, size, size, masks);
                WritePixels(heightPath, size, size, heightPixels);
                WritePixels(roughPath, size, size, roughPixels);
                File.WriteAllText(fingerprintPath, version);
            }
            ImportTexture(heightPath, false, false);
            ImportTexture(roughPath, false, false);
            return new Surface { Color = ImportTexture(colorPath, true, false), Normal = ImportTexture(normalPath, false, true), Packed = ImportTexture(packedPath, false, false) };
        }

        private static Texture2D ReadPixels(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("缺少真实 PBR 贴图，请运行 Download-PbrTextures.ps1。", path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidDataException("贴图无法解码: " + path);
            return texture;
        }

        private static void WritePixels(string path, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(texture));
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static Texture2D ImportTexture(string path, bool srgb, bool normal)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer == null) throw new InvalidOperationException("无法导入贴图: " + path);
            bool changed = importer.textureType != (normal ? TextureImporterType.NormalMap : TextureImporterType.Default)
                || importer.sRGBTexture != srgb || importer.maxTextureSize != 2048 || !importer.mipmapEnabled
                || importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel != 8
                || importer.alphaSource != TextureImporterAlphaSource.FromInput;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 8;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            if (changed) importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) throw new InvalidOperationException("贴图导入后为空: " + path);
            return texture;
        }

        private static Material Pbr(string name, Shader shader, Surface surface, Color tint, float smoothness, float normalStrength)
        {
            Material material = MaterialAsset(name, shader);
            material.SetTexture("_BaseMap", surface.Color);
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BumpMap", surface.Normal);
            material.SetFloat("_BumpScale", normalStrength);
            material.SetTexture("_MetallicGlossMap", surface.Packed);
            material.SetTexture("_OcclusionMap", surface.Packed);
            material.SetFloat("_OcclusionStrength", .82f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Metallic", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GlassMaterial(string name, Shader shader, Color tint, Color emission)
        {
            Material material = MaterialAsset(name, shader);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Smoothness", .93f);
            material.SetFloat("_Metallic", .08f);
            material.SetColor("_EmissionColor", emission);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (emission.maxColorComponent > 0f) material.EnableKeyword("_EMISSION");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material MaterialAsset(string name, Shader shader)
        {
            string path = Root + "Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else material.shader = shader;
            return material;
        }
    }
}
