using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 安东尼住宅：按开发包 Layout.json（A 布局）生成一层可玩空间、两层立面、家具与交互件。
    /// 家具槽位用真实模型（项目已有或从 PolyHaven 下载并转换）；自制件按候选说明建简单实物。
    /// 生成节点全部挂在 AnthonyResidence 根下，手工调整挂在单独的 Overrides 下，重复生成不删除。
    /// </summary>
    public static class AnthonyResidenceBuilder
    {
        public const string PrefabPath = "Assets/MVD/Prefabs/AlphaHouses/AnthonyResidence.prefab";
        public const string ScenePath = "Assets/MVD/Scenes/Examples/AnthonyResidenceLab.unity";
        const string Poly = "Assets/Art/Props/PolyHaven/";
        const string Mats = "Assets/MVD/Materials/AnthonyResidence/";

        const float W = 8.4f, D = 6.4f, H = 3.2f, Wall = .22f, Partition = .12f;
        static Material wallIn, wallOut, floorMat, ceilingMat, wainscot, trim, roofMat, stone, doorPaint, brass, glass, darkWood;
        static Material wallLiving, wallBedroom;

        [MenuItem("Tools/Group 9/Anthony/Build Residence Prefab")]
        public static void BuildPrefabMenu() => BuildPrefab();

        [MenuItem("Tools/Group 9/Anthony/Build Residence Lab Scene")]
        public static void BuildLabMenu() => BuildLab();

        public static GameObject BuildPrefab()
        {
            Directory.CreateDirectory("Assets/MVD/Prefabs/AlphaHouses");
            Directory.CreateDirectory("Assets/MVD/Materials/AnthonyResidence");
            var root = new GameObject("AnthonyResidence");
            var house = root.AddComponent<AnthonyResidence>();
            MakeMaterials();
            BuildShell(root.transform);
            BuildOpenings(root.transform);
            BuildDoors(root.transform);
            BuildFurniture(root.transform, house);
            BuildDressing(root.transform);
            BuildInteractions(root.transform);
            BuildLights(root.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            if (!prefab) throw new IOException("无法保存 " + PrefabPath);
            Debug.Log("[AnthonyResidence] BUILT " + PrefabPath);
            return prefab;
        }

        public static void BuildLab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ?? BuildPrefab();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            house.name = "AnthonyResidence";
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/MVD/Art/PostFX/BV_GlobalVolume.asset");
            SpawnPlayer(house.GetComponent<AnthonyResidence>());
            // 街道代理：地面、街对面房屋与树篱，窗外不再是空白地平线（正式集成时替换为真实小镇几何）
            var outside = new GameObject("Street proxy").transform;
            Box(outside, "Street ground", new Vector3(-16f, -.06f, -18f), new Vector3(24f, 0f, 6.4f), Pbr("StreetStone", "#6E6A62", .3f));
            Box(outside, "Road", new Vector3(-16f, -.055f, -6.2f), new Vector3(24f, -.02f, -1.2f), Pbr("RoadCobble", "#585650", .35f));
            foreach (var (x, z, w, h, c) in new[]
                     {
                         (-4f, -9.5f, 6f, 6.5f, "#B9AC96"), (4.5f, -10f, 7f, 7.5f, "#A99C86"), (12f, -9f, 5f, 6f, "#C0B49F"),
                     })
            {
                Box(outside, "Neighbour", new Vector3(x - w * .5f, 0f, z - 3f), new Vector3(x + w * .5f, h, z + 3f), Pbr("Neighbour" + x, c, .25f));
                Box(outside, "Neighbour roof", new Vector3(x - w * .5f - .3f, h, z - 3.3f), new Vector3(x + w * .5f + .3f, h + .4f, z + 3.3f), RoofOf(), false);
                foreach (float wx in new[] { -.3f, .3f })
                    Box(outside, "Neighbour window", new Vector3(x + w * wx - .5f, 1.2f, z - 3.02f), new Vector3(x + w * wx + .5f, 2.4f, z - 2.98f), WindowOf(), false);
            }
            Box(outside, "Hedge", new Vector3(-16f, 0f, -1.6f), new Vector3(24f, 1.1f, -1.1f), Pbr("Hedge", "#3E4A34", .3f));

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(1f, .92f, .8f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(32f, 200f, 0f);
            RenderSettings.sun = sun;
            var lighting = new GameObject("Lighting presets").AddComponent<AnthonyLightingPresets>();
            lighting.Volume = volume;
            lighting.Sun = sun;
            RenderSettings.skybox = OvercastSky();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.52f, .55f, .6f);
            RenderSettings.ambientEquatorColor = new Color(.36f, .36f, .36f);
            RenderSettings.ambientGroundColor = new Color(.22f, .2f, .18f);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("无法保存 " + ScenePath);
            Debug.Log("[AnthonyResidence] LAB " + ScenePath);
        }

        // ── 材质 ────────────────────────────────────────────────────────
        static void MakeMaterials()
        {
            const string tex = "Assets/Art/Textures/AnthonyResidence/";
            const string texBase = "Assets/Art/Textures/AnthonyResidence/";
            wallIn = Textured("WallInterior", tex + "painted_plaster_wall/painted_plaster_wall_diff_1k.jpg",
                tex + "painted_plaster_wall/painted_plaster_wall_nor_gl_1k.jpg", new Vector2(2.5f, 1.6f), "#E8DCC6", .2f, .35f);
            wallOut = Textured("WallExterior", tex + "painted_plaster_wall/painted_plaster_wall_diff_1k.jpg",
                tex + "painted_plaster_wall/painted_plaster_wall_nor_gl_1k.jpg", new Vector2(2.5f, 1.6f), "#D2C6AE", .26f, .45f);
            floorMat = Textured("Floor", tex + "dark_wooden_planks/dark_wooden_planks_diff_1k.jpg",
                tex + "dark_wooden_planks/dark_wooden_planks_nor_gl_1k.jpg", new Vector2(3f, 5f), "#8C725A", .24f, .7f);
            ceilingMat = Textured("Ceiling", tex + "white_plaster_02/white_plaster_02_diff_1k.jpg", null,
                new Vector2(3f, 2.5f), "#E9E2D4", .18f, 0f);
            wainscot = Pbr("Wainscot", "#68796E", .3f);
            trim = Pbr("Trim", "#CFC6B4", .3f);
            var skyPath = Mats + "AnthonyOvercastSky.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(skyPath))
            {
                var sky = new Material(Shader.Find("Skybox/Procedural")) { name = "AnthonyOvercastSky" };
                sky.SetFloat("_SunDisk", 0f);
                sky.SetFloat("_SunSize", .01f);
                sky.SetColor("_SkyTint", new Color(.62f, .66f, .7f));
                sky.SetColor("_GroundColor", new Color(.36f, .36f, .35f));
                sky.SetFloat("_AtmosphereThickness", .85f);
                sky.SetFloat("_Exposure", 1.1f);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            wallLiving = WallpaperBase("WallpaperLiving", "Marigold");
            wallBedroom = WallpaperBase("WallpaperBedroom", "Jasmine");
            roofMat = Pbr("RoofSlate", "#494C50", .32f);
            stone = Pbr("StoneBase", "#7C7466", .35f);
            doorPaint = Pbr("DoorPaint", "#5B4634", .3f);
            brass = Pbr("Brass", "#A98B52", .45f);
            darkWood = Pbr("DarkWood", "#4E3A2B", .3f);
            glass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            glass.name = "AnthonyGlass";
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetFloat("_Smoothness", .85f);
            glass.color = new Color(.55f, .62f, .66f, .16f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.DisableKeyword("_ALPHATEST_ON");
            var path = Mats + "AnthonyGlass.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(path)) AssetDatabase.CreateAsset(glass, path);
            glass = AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        static Material Clone(string source, string name, string tint, float smoothness, float bump)
        {
            var path = Mats + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Material>(source));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_BumpScale", bump);
            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_METALLICGLOSSMAP");
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }

        const string WallpaperDir = "Assets/Art/Textures/AnthonyResidence/Wallpaper/";

        static Material WallpaperBase(string name, string paper)
        {
            var path = Mats + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = Color.white;
            material.SetFloat("_Smoothness", .12f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_BumpScale", .3f);
            material.SetTexture("_BaseMap", Imported(WallpaperDir + paper + "_base.png", false, false));
            material.SetTexture("_BumpMap", Imported(WallpaperDir + paper + "_normal.png", true, false));
            material.SetTexture("_MetallicGlossMap", Imported(WallpaperDir + paper + "_mask.png", false, true));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>按世界坐标设置平铺与偏移，让同一面墙的分段保持同一相位与米制尺度。</summary>
        static Material WallpaperPiece(Material source, string name, bool alongX, float u0, float u1, float v0, float v1, float tileMeters)
        {
            var path = Mats + name + ".mat";
            var piece = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!piece)
            {
                piece = new Material(source);
                AssetDatabase.CreateAsset(piece, path);
            }
            var tiling = new Vector2((u1 - u0) / tileMeters, (v1 - v0) / tileMeters);
            var offset = new Vector2(Mathf.Repeat(u0 / tileMeters, 1f), Mathf.Repeat(v0 / tileMeters, 1f));
            piece.SetTextureScale("_BaseMap", tiling);
            piece.SetTextureOffset("_BaseMap", offset);
            piece.SetTextureScale("_BumpMap", tiling);
            piece.SetTextureOffset("_BumpMap", offset);
            piece.SetTextureScale("_MetallicGlossMap", tiling);
            piece.SetTextureOffset("_MetallicGlossMap", offset);
            EditorUtility.SetDirty(piece);
            return piece;
        }

        static Texture2D Imported(string path, bool normal, bool linear)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                var wanted = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != wanted) { importer.textureType = wanted; changed = true; }
                if (!normal && importer.sRGBTexture == linear) { importer.sRGBTexture = !linear; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
            return texture;
        }

        static Material Textured(string name, string diff, string nor, Vector2 tiling, string tint, float smoothness, float bump)
        {
            var path = Mats + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_BumpScale", bump);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_METALLICGLOSSMAP");
            if (!string.IsNullOrEmpty(nor))
            {
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
                var importer = AssetImporter.GetAtPath(nor) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                material.SetTexture("_BumpMap", normal);
                material.SetTextureScale("_BumpMap", tiling);
                material.EnableKeyword("_NORMALMAP");
            }
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }

        const string Vinish = "Assets/Art/Props/Vinish/Prefabs/";

        static GameObject VinishPrefab(string slug) => AssetDatabase.LoadAssetAtPath<GameObject>(Vinish + slug + ".prefab");

        static GameObject VinishProp(Transform parent, string name, string slug, Vector3 at, float yaw, float scale = 1f)
        {
            var prefab = VinishPrefab(slug);
            if (!prefab) { Debug.LogWarning("[AnthonyResidence] 缺 vinish 模型 " + slug); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.localScale = Vector3.one * scale;
            go.transform.position = at;
            go.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * go.transform.rotation;
            Physics.SyncTransforms();
            var bounds = Bounds(go);
            go.transform.position += Vector3.up * (at.y - bounds.min.y);
            EnsureColliders(go);
            return go;
        }

        static Material RoofOf() => AssetDatabase.LoadAssetAtPath<Material>(Mats + "RoofSlate.mat");
        static Material WindowOf() => AssetDatabase.LoadAssetAtPath<Material>(Mats + "AnthonyGlass.mat");
        static Material OvercastSky() => AssetDatabase.LoadAssetAtPath<Material>(Mats + "AnthonyOvercastSky.mat");

        static Material Pbr(string name, string hex, float smoothness)
        {
            var path = Mats + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(hex, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            // 同名资源可能来自旧版本（带贴图），干净的纯色材质要清掉这些贴图。
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_BumpMap", null);
            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_METALLICGLOSSMAP");
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ── 建筑 ────────────────────────────────────────────────────────
        static void Box(Transform parent, string name, Vector3 min, Vector3 max, Material material, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * .5f;
            go.transform.localScale = max - min;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        /// <summary>导入的家具/门/陈设多数没有碰撞体；按网格包围盒补，玩家和交互射线才有东西可挡。</summary>
        static void EnsureColliders(GameObject root)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || filter.GetComponent<Collider>() != null) continue;
                // 地毯、门垫、纸张这类薄片不给碰撞：它们会卡住 CharacterController，
                // 而且玩家本来就该踩过去。只给有实际高度的家具、门扇和器物补碰撞。
                if (Vector3.Scale(mesh.bounds.size, filter.transform.lossyScale).y < .04f) continue;
                var box = filter.gameObject.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
            }
        }

        static void BuildShell(Transform root)
        {
            var building = new GameObject("Building").transform;
            building.SetParent(root, false);
            // 地板与天花板。地板直接挂根节点：正式图脚步系统按 …/Alpha_AnthonyHouse/Floor 找木地板。
            Box(root, "Floor", new Vector3(0, -.18f, 0), new Vector3(W, 0, D), floorMat);
            Box(building, "Ceiling", new Vector3(0, H, 0), new Vector3(W, H + .18f, D), ceilingMat);
            // 基座顶面必须低于地板顶面：原来两者都在 y=0，整片石基座和木地板共面 z-fighting，
            // 室内地面会一块灰一块木、移动时闪。
            Box(building, "Plinth", new Vector3(-.08f, -.9f, -.08f), new Vector3(W + .08f, -.02f, D + .08f), stone);
            BuildFacade(building);
            // 隔墙：卧室（x=4.45，门洞 z .68–1.68）
            WallAlongZ(building, "Partition bedroom", 4.45f, .22f, 6.18f, Partition, H,
                new[] { new Rect(.68f, 0f, 1f, 2.1f) });
            // 客厅与玄关之间（z=2.05，门洞 x 2.55–3.55）
            WallAlongX(building, "Partition living", 2.05f, .22f, 4.39f, Partition, H,
                new[] { new Rect(2.55f, 0f, 1f, 2.15f) });
            // 踢脚线与顶角线：前墙的踢脚线、护墙板在入户门洞处断开，不能横穿门扇。
            void TrimX(string name, float z0, float z1, float height, params Vector2[] holes)
            {
                float cursor = Wall;
                foreach (var hole in holes.OrderBy(h => h.x))
                {
                    if (hole.x - cursor > .01f)
                        Box(building, name, new Vector3(cursor, 0f, z0), new Vector3(hole.x, height, z1), trim, false);
                    cursor = hole.x + hole.y;
                }
                if (W - Wall - cursor > .01f)
                    Box(building, name, new Vector3(cursor, 0f, z0), new Vector3(W - Wall, height, z1), trim, false);
            }
            var frontDoor = new Vector2(2.35f, 1f);
            TrimX("Baseboard", Wall, Wall + .03f, .12f, frontDoor);
            TrimX("Baseboard", D - Wall - .03f, D - Wall, .12f);
            Box(building, "Crown", new Vector3(Wall, H - .1f, Wall), new Vector3(W - Wall, H, Wall + .03f), trim, false);
            Box(building, "Crown", new Vector3(Wall, H - .1f, D - Wall - .03f),
                new Vector3(W - Wall, H, D - Wall), trim, false);
            foreach (var (z0, z1, x0, x1) in new[]
                     {
                         (Wall, D - Wall, Wall, Wall + .03f), (Wall, D - Wall, W - Wall - .03f, W - Wall),
                     })
            {
                Box(building, "Baseboard", new Vector3(x0, 0f, z0), new Vector3(x1, .12f, z1), trim, false);
                Box(building, "Crown", new Vector3(x0, H - .1f, z0), new Vector3(x1, H, z1), trim, false);
            }
            Wallpaper(building);
            // 护墙：玄关与客厅内墙 0.9m 绿灰板；前墙同样绕开入户门。
            void WainscotX(string side, float z, float cz, bool hole)
            {
                if (!hole)
                {
                    Box(building, "Wainscot " + side, new Vector3(Wall + .01f, 0f, cz - .012f),
                        new Vector3(4.45f, .9f, cz + .012f), wainscot, false);
                    return;
                }
                Box(building, "Wainscot " + side, new Vector3(Wall + .01f, 0f, cz - .012f),
                    new Vector3(2.35f, .9f, cz + .012f), wainscot, false);
                Box(building, "Wainscot " + side, new Vector3(3.35f, 0f, cz - .012f),
                    new Vector3(4.45f, .9f, cz + .012f), wainscot, false);
            }
            WainscotX("front", Wall, Wall + .01f, true);
            WainscotX("rear", D - Wall, D - Wall - .01f, false);
        }

        /// <summary>上墙墙纸：门窗洞按二维矩形扣除，只让洞口本身裸墙，窗台下方和门窗上方仍贴纸。</summary>
        static void Wallpaper(Transform building)
        {
            var paper = new GameObject("Wallpaper").transform;
            paper.SetParent(building, false);
            const float y0 = .92f, y1 = 2.95f, gap = .006f;
            int index = 0;
            // hole = (x0, x1, yBottom, yTop)，world coordinates.
            void AlongX(string side, float z, float x0, float x1, Material material, float tile, params Vector4[] holes)
            {
                void Piece(float a, float b, float bottom, float top)
                {
                    if (b - a < .01f || top - bottom < .01f) return;
                    var piece = WallpaperPiece(material, "Wallpaper " + side + " " + index++, true, a, b, bottom, top, tile);
                    Box(paper, "Paper " + side, new Vector3(a, bottom, z - gap), new Vector3(b, top, z + gap), piece, false);
                }
                float cursor = x0;
                foreach (var hole in holes.OrderBy(h => h.x))
                {
                    Piece(cursor, hole.x, y0, y1);
                    if (hole.z > y0) Piece(hole.x, hole.y, y0, Mathf.Min(hole.z, y1));
                    if (hole.w < y1) Piece(hole.x, hole.y, Mathf.Max(hole.w, y0), y1);
                    cursor = hole.y;
                }
                Piece(cursor, x1, y0, y1);
            }
            void AlongZ(string side, float x, float z0, float z1, Material material, float tile, params Vector4[] holes)
            {
                void Piece(float a, float b, float bottom, float top)
                {
                    if (b - a < .01f || top - bottom < .01f) return;
                    var piece = WallpaperPiece(material, "Wallpaper " + side + " " + index++, false, a, b, bottom, top, tile);
                    Box(paper, "Paper " + side, new Vector3(x - gap, bottom, a), new Vector3(x + gap, top, b), piece, false);
                }
                float cursor = z0;
                foreach (var hole in holes.OrderBy(h => h.x))
                {
                    Piece(cursor, hole.x, y0, y1);
                    if (hole.z > y0) Piece(hole.x, hole.y, y0, Mathf.Min(hole.z, y1));
                    if (hole.w < y1) Piece(hole.x, hole.y, Mathf.Max(hole.w, y0), y1);
                    cursor = hole.y;
                }
                Piece(cursor, z1, y0, y1);
            }
            const float livingTile = .62f, bedroomTile = .5f;
            AlongX("living front", Wall, .24f, 4.39f, wallLiving, livingTile, new Vector4(2.35f, 3.35f, 0f, 2.15f));
            AlongX("living rear", D - Wall, .24f, 4.39f, wallLiving, livingTile, new Vector4(1.65f, 2.95f, 1.05f, 2.5f));
            AlongZ("living west", Wall, .24f, 6.16f, wallLiving, livingTile);
            AlongZ("living east", 4.45f, 2.11f, 6.16f, wallLiving, livingTile);
            AlongX("bedroom front", Wall, 4.51f, 8.16f, wallBedroom, bedroomTile, new Vector4(6.05f, 7.35f, 1.05f, 2.5f));
            AlongX("bedroom rear", D - Wall, 4.51f, 8.16f, wallBedroom, bedroomTile, new Vector4(6.55f, 7.85f, 1.42f, 2.72f));
            AlongZ("bedroom east", W - Wall, .24f, 6.16f, wallBedroom, bedroomTile);
            AlongZ("bedroom west", 4.57f, .24f, 6.16f, wallBedroom, bedroomTile, new Vector4(.68f, 1.68f, 0f, 2.1f));
        }

        static void BuildFacade(Transform building)
        {
            // 前后外墙：门洞与窗洞分段
            WallAlongX(building, "Wall front", 0f, 0f, W, Wall, H, new[]
            {
                new Rect(2.35f, 0f, 1f, 2.15f), new Rect(6.05f, 1.05f, 1.3f, 1.45f),
            }, wallOut);
            WallAlongX(building, "Wall rear", D - Wall, 0f, W, Wall, H, new[]
            {
                new Rect(1.65f, 1.05f, 1.3f, 1.45f), new Rect(6.55f, 1.42f, 1.3f, 1.3f),
            }, wallOut);
            WallAlongZ(building, "Wall west", 0f, 0f, D, Wall, H, Array.Empty<Rect>(), wallOut);
            WallAlongZ(building, "Wall east", W - Wall, 0f, D, Wall, H, Array.Empty<Rect>(), wallOut);
            // 二层立面：只作外观，窗后封板
            const float upper = 3.0f;
            foreach (float x in new[] { 1.0f, 3.6f, 6.2f })
            {
                Box(building, "Upper window frame", new Vector3(x, H + .55f, -.02f),
                    new Vector3(x + 1.0f, H + 2.0f, .02f), trim, false);
                Box(building, "Upper window pane", new Vector3(x + .06f, H + .61f, -.015f),
                    new Vector3(x + .94f, H + 1.94f, -.005f), darkWood, false);
            }
            Box(building, "Upper front wall", new Vector3(0, H + .18f, 0), new Vector3(W, H + upper, Wall), wallOut);
            Box(building, "Upper rear wall", new Vector3(0, H + .18f, D - Wall), new Vector3(W, H + upper, D), wallOut);
            Box(building, "Upper west wall", new Vector3(0, H + .18f, 0), new Vector3(Wall, H + upper, D), wallOut);
            Box(building, "Upper east wall", new Vector3(W - Wall, H + .18f, 0), new Vector3(W, H + upper, D), wallOut);
            // 双坡屋顶，屋脊沿 X
            float ridge = H + upper + (D * .5f) * Mathf.Tan(40f * Mathf.Deg2Rad);
            foreach (int side in new[] { -1, 1 })
            {
                float z0 = side < 0 ? -.5f : D * .5f;
                float z1 = side < 0 ? D * .5f : D + .5f;
                float length = Mathf.Sqrt(Mathf.Pow(z1 - z0, 2) + Mathf.Pow(ridge - (H + upper), 2)) + .3f;
                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = side < 0 ? "Roof south" : "Roof north";
                roof.transform.SetParent(building, false);
                roof.transform.localPosition = new Vector3(W * .5f, (ridge + H + upper) * .5f, (z0 + z1) * .5f);
                roof.transform.localRotation = Quaternion.Euler(side < 0 ? -40f : 40f, 0f, 0f);
                roof.transform.localScale = new Vector3(W + .8f, .14f, length);
                roof.GetComponent<Renderer>().sharedMaterial = roofMat;
                UnityEngine.Object.DestroyImmediate(roof.GetComponent<Collider>());
            }
            Box(building, "Chimney", new Vector3(6.9f, H + upper - .6f, 1.9f), new Vector3(7.6f, ridge + .4f, 2.6f), stone, false);
        }

        /// <summary>沿 X 的墙（z 平面），holes 为局部 (x, yBottom, width, height)。</summary>
        static void WallAlongX(Transform parent, string name, float z, float x0, float x1, float thickness, float height,
            Rect[] holes, Material material = null)
        {
            material ??= wallIn;
            var wall = new GameObject(name).transform;
            wall.SetParent(parent, false);
            float cursor = x0;
            foreach (var hole in holes.OrderBy(h => h.x))
            {
                if (hole.x > cursor) Slab(wall, cursor, x0, x1, hole.x, 0f, height, z, thickness, material);
                if (hole.y > 0f) Slab(wall, hole.x, x0, x1, hole.x + hole.width, 0f, hole.y, z, thickness, material);
                Slab(wall, hole.x, x0, x1, hole.x + hole.width, hole.y + hole.height, height, z, thickness, material);
                cursor = hole.x + hole.width;
            }
            if (cursor < x1) Slab(wall, cursor, x0, x1, x1, 0f, height, z, thickness, material);
        }

        static void Slab(Transform parent, float a, float x0, float x1, float b, float y0, float y1, float z, float thickness, Material material)
        {
            if (b - a < .001f || y1 - y0 < .001f) return;
            if (Mathf.Approximately(y0, 0f) && Mathf.Approximately(y1, H))
                Box(parent, "Wall panel", new Vector3(a, 0f, z), new Vector3(b, H, z + thickness), material);
            else
                Box(parent, "Wall panel", new Vector3(a, y0, z), new Vector3(b, y1, z + thickness), material);
        }

        /// <summary>沿 Z 的墙（x 平面），holes 为局部 (z, yBottom, width, height)。</summary>
        static void WallAlongZ(Transform parent, string name, float x, float z0, float z1, float thickness, float height,
            Rect[] holes, Material material = null)
        {
            material ??= wallIn;
            var wall = new GameObject(name).transform;
            wall.SetParent(parent, false);
            float cursor = z0;
            foreach (var hole in holes.OrderBy(h => h.x))
            {
                if (hole.x > cursor) Box(wall, "Wall panel", new Vector3(x, 0, cursor), new Vector3(x + thickness, height, hole.x), material);
                if (hole.y > 0f) Box(wall, "Wall panel", new Vector3(x, 0, hole.x), new Vector3(x + thickness, hole.y, hole.x + hole.width), material);
                Box(wall, "Wall panel", new Vector3(x, hole.y + hole.height, hole.x),
                    new Vector3(x + thickness, height, hole.x + hole.width), material);
                cursor = hole.x + hole.width;
            }
            if (cursor < z1) Box(wall, "Wall panel", new Vector3(x, 0, cursor), new Vector3(x + thickness, height, z1), material);
        }

        // ── 门窗 ────────────────────────────────────────────────────────
        static void BuildOpenings(Transform root)
        {
            var openings = new GameObject("Openings").transform;
            openings.SetParent(root, false);
            foreach (var (name, x0, x1, sill, height) in new[]
                     {
                         ("Front bedroom window", 6.05f, 7.35f, 1.05f, 1.45f),
                     })
                Window(openings, name, new Vector3((x0 + x1) * .5f, sill, Wall * .5f), x1 - x0, height, 0f);
            Window(openings, "Living rear window", new Vector3(2.3f, 1.05f, D - Wall * .5f), 1.3f, 1.45f, 0f);
            Window(openings, "Bedroom rear window", new Vector3(7.2f, 1.42f, D - Wall * .5f), 1.3f, 1.3f, 0f);
            DoorFrame(openings, "Bedroom doorway", new Vector3(4.45f + Partition * .5f, 0f, 1.18f), 1f, 2.1f, 90f);
            DoorFrame(openings, "Living doorway", new Vector3(3.05f, 0f, 2.05f + Partition * .5f), 1f, 2.15f, 0f);
        }

        static void Window(Transform parent, string name, Vector3 center, float width, float height, float yaw)
        {
            var window = new GameObject(name).transform;
            window.SetParent(parent, false);
            window.SetPositionAndRotation(center, Quaternion.Euler(0, yaw, 0));
            Box(window, "Sill", new Vector3(-width * .5f - .06f, -.05f, -.12f),
                new Vector3(width * .5f + .06f, .02f, .1f), stone);
            var casement = VinishPrefab("casement-window");
            if (casement)
            {
                var frame = (GameObject)PrefabUtility.InstantiatePrefab(casement, window);
                frame.name = "Casement W02";
                frame.transform.localPosition = Vector3.zero;
                frame.transform.localRotation = Quaternion.identity;
                frame.transform.localScale = Vector3.one * Mathf.Min(width / 1.45f, height / 1.595f);
            }
            else
            {
                Box(window, "Head", new Vector3(-width * .5f - .04f, height, -.11f),
                    new Vector3(width * .5f + .04f, height + .05f, .09f), trim);
                foreach (float side in new[] { -1f, 1f })
                    Box(window, "Jamb", new Vector3(side * width * .5f - .03f, 0f, -.11f),
                        new Vector3(side * width * .5f + .03f, height, .09f), trim);
                Box(window, "Mullion", new Vector3(-.025f, 0f, -.06f), new Vector3(.025f, height, .0f), trim, false);
                Box(window, "Transom", new Vector3(-width * .5f, height * .58f, -.05f),
                    new Vector3(width * .5f, height * .58f + .04f, .0f), trim, false);
                for (int pane = 0; pane < 2; pane++)
                    Box(window, "Glass " + pane, new Vector3(pane == 0 ? -width * .5f + .02f : .03f, .02f, -.03f),
                        new Vector3(pane == 0 ? -.03f : width * .5f - .02f, height - .02f, -.015f), glass, false);
            }
            var blocker = window.gameObject.AddComponent<BoxCollider>();
            blocker.center = new Vector3(0, height * .5f, 0);
            blocker.size = new Vector3(width, height, .14f);
        }

        static void DoorFrame(Transform parent, string name, Vector3 center, float width, float height, float yaw)
        {
            var frame = new GameObject(name).transform;
            frame.SetParent(parent, false);
            frame.SetPositionAndRotation(center, Quaternion.Euler(0, yaw, 0));
            foreach (float side in new[] { -1f, 1f })
                Box(frame, "Casing", new Vector3(side * width * .5f - .05f, 0f, -.08f),
                    new Vector3(side * width * .5f + .05f, height + .06f, .08f), trim);
            Box(frame, "Head casing", new Vector3(-width * .5f - .06f, height, -.08f),
                new Vector3(width * .5f + .06f, height + .09f, .08f), trim);
        }

        static void BuildDoors(Transform root)
        {
            var doors = new GameObject("Doors").transform;
            doors.SetParent(root, false);
            // Vinish 门扇从铰链朝本地 -X 展开：铰链放在门洞右缘 3.35，门扇才盖住 2.35–3.35 的洞；
            // 放 2.35 会把整扇门埋进门洞右侧的墙里。
            Door(doors, "FrontDoor", new Vector3(3.35f, 0f, Wall * .5f), 1f, 2.15f, 0f, "推开房门");
            Door(doors, "BedroomDoor", new Vector3(4.45f + Partition * .5f, 0f, .68f), 1f, 2.1f, 90f, "卧室门");
        }

        static void Door(Transform parent, string name, Vector3 hinge, float width, float height, float yaw, string prompt)
        {
            var slug = name == "FrontDoor" ? "front-door" : "panel-door";
            var prefab = VinishPrefab(slug);
            if (prefab)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                model.name = name;
                foreach (var extra in new[] { "Frame", "Stone" })
                {
                    var node = model.transform.Find(extra);
                    if (node) UnityEngine.Object.DestroyImmediate(node.gameObject);
                }
                var leaf = model.transform.Find("Door");
                if (!leaf) throw new InvalidOperationException(slug + " 缺 Door 节点");
                float leafWidth = slug == "front-door" ? .932f : .849f;
                float leafHeight = slug == "front-door" ? 2.019f : 2.02f;
                // 门扇必须等比缩放：非均匀缩放叠上旋转会把门扇/碰撞体扭进门洞。
                // 宽度差由门框侧的压条补齐（BuildOpenings 的 DoorFrame）。
                float scale = Mathf.Min(width / leafWidth, (height - .01f) / leafHeight);
                model.transform.localScale = Vector3.one * scale;
                model.transform.SetPositionAndRotation(hinge, Quaternion.Euler(0, yaw, 0));
                Physics.SyncTransforms();
                // 门扇自身原点是铰链：把门扇原点挪到 hinge，而不是门的包围盒中心。
                model.transform.position -= leaf.position - model.transform.position;
                // 等比缩放后门扇比门洞窄：用同色压条补上非铰链侧，别用非均匀缩放把门扇扭进门洞。
                float gap = width - leafWidth * scale;
                if (gap > .01f)
                {
                    var rotation = Quaternion.Euler(0, yaw, 0);
                    Box(parent, "Door jamb filler",
                        hinge + rotation * new Vector3(-width, 0f, -.08f),
                        hinge + rotation * new Vector3(-width + gap, height - .01f, .08f), trim, false);
                }
                // 门把手/信箱口/门环在 Vinish 里是 Door 的兄弟节点；并入门扇，开门时跟着走。
                foreach (var hardware in new[] { "Knob", "Knocker", "Letter_Flap" })
                {
                    var node = model.transform.Find(hardware);
                    if (node) node.SetParent(leaf, true);
                }
                EnsureColliders(model);
                var hingeDoor = model.AddComponent<HouseDoor>();
                hingeDoor.Leaf = leaf;
                hingeDoor.PromptText = prompt;
                hingeDoor.OpenAngle = 92f;
                return;
            }
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(hinge, Quaternion.Euler(0, yaw, 0));
            var pivot = new GameObject("Leaf");
            pivot.transform.SetParent(root.transform, false);
            Box(pivot.transform, "Panel", new Vector3(0, .01f, -.035f), new Vector3(width, height - .02f, .035f), doorPaint);
            Box(pivot.transform, "Lower panel", new Vector3(.12f, .18f, -.05f), new Vector3(width - .12f, .95f, -.03f), darkWood, false);
            Box(pivot.transform, "Upper panel", new Vector3(.12f, 1.15f, -.05f), new Vector3(width - .12f, height - .18f, -.03f), darkWood, false);
            Box(pivot.transform, "Handle", new Vector3(width - .18f, 1.02f, .04f), new Vector3(width - .12f, 1.1f, .12f), brass, false);
            var door = root.AddComponent<HouseDoor>();
            door.Leaf = pivot.transform;
            door.PromptText = prompt;
            door.OpenAngle = 92f;
        }

        // ── 家具 ────────────────────────────────────────────────────────
        sealed class Slot
        {
            public string id, asset, room, front; public Vector2 center, footprint; public string[] alternatives;
        }

        static IEnumerable<Slot> Layout()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/MVD/Data/AnthonyResidence/Layout.json");
            if (!text) throw new FileNotFoundException("缺少 Layout.json");
            var parsed = JsonUtility.FromJson<LayoutFile>(text.text);
            return parsed.placements.Select(p => new Slot
            {
                id = p.slot, asset = p.asset, room = p.room, front = p.front,
                center = new Vector2(p.centerXZ[0], p.centerXZ[1]),
                footprint = new Vector2(p.footprintXZ[0], p.footprintXZ[1]),
                alternatives = p.alternatives ?? Array.Empty<string>(),
            });
        }

        [Serializable] sealed class LayoutFile { public Placement[] placements; }
        [Serializable] sealed class Placement
        {
            public string slot, asset, room, front; public float[] centerXZ, footprintXZ; public string[] alternatives;
        }

        static void BuildFurniture(Transform root, AnthonyResidence house)
        {
            var slots = new GameObject("Furniture").transform;
            slots.SetParent(root, false);
            var anchors = new GameObject("Slots").transform;
            anchors.SetParent(root, false);
            foreach (var slot in Layout())
            {
                var anchor = new GameObject("Slot_" + slot.id).transform;
                anchor.SetParent(anchors, false);
                anchor.localPosition = new Vector3(slot.center.x, 0f, slot.center.y);
                anchor.localRotation = Quaternion.Euler(0, Yaw(slot.front), 0);
                GameObject placed = Place(slot, slots);
                if (placed == null) placed = Custom(slot, slots);
                if (placed == null)
                {
                    Debug.LogWarning($"[AnthonyResidence] 槽位 {slot.id}（{slot.asset}）没有可用模型，保留锚点。");
                    continue;
                }
                placed.transform.SetParent(slots, true);
                placed.name = slot.id + " " + placed.name;
                if (slot.id == "entry_bench") DressEntryBench(placed);
                house.Slots.Add(new AnthonyResidence.SlotRecord { Id = slot.id, Asset = slot.asset, Placed = placed.name });
            }
        }

        /// <summary>玄关长凳原模型是白模，换成有木纹的灰绿旧漆，和墙裙、地板一个体系。</summary>
        static void DressEntryBench(GameObject bench)
        {
            const string path = Mats + "EntryBenchWood.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "EntryBenchWood" };
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/Art/PBR/PolyHaven/old_wood_floor/old_wood_floor_diff_1k.jpg");
                if (diff) material.SetTexture("_BaseMap", diff);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = new Color(.62f, .64f, .55f);
            material.SetFloat("_Smoothness", .24f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            foreach (var renderer in bench.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = material;
        }

        static int Yaw(string front) => front switch
        {
            "+Z" => 0, "-Z" => 180, "+X" => 90, "-X" => -90, _ => 0,
        };

        static GameObject Place(Slot slot, Transform parent)
        {
            string path = Resolve(slot.asset);
            if (path == null) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = new Vector3(slot.center.x, 0f, slot.center.y);
            // FBX 根节点自带轴向转换旋转（常见 270°X）。直接赋朝向会把它盖掉，家具会躺倒；
            // 朝向只叠在世界 Y 上。
            go.transform.rotation = Quaternion.AngleAxis(Yaw(slot.front), Vector3.up) * go.transform.rotation;
            Physics.SyncTransforms();
            var bounds = Bounds(go);
            if (bounds.size.x > slot.footprint.x * 1.15f || bounds.size.z > slot.footprint.y * 1.15f)
            {
                float scale = Mathf.Min(slot.footprint.x * 1.15f / Mathf.Max(.01f, bounds.size.x),
                    slot.footprint.y * 1.15f / Mathf.Max(.01f, bounds.size.z));
                if (scale < 1f)
                {
                    go.transform.localScale *= scale;
                    Physics.SyncTransforms();
                    bounds = Bounds(go);
                    Debug.Log($"[AnthonyResidence] {slot.id} 模型偏大 {bounds.size}，按占地等比缩到 {scale:F2}");
                }
            }
            go.transform.position += Vector3.up * (0f - bounds.min.y);
            EnsureColliders(go);
            return go;
        }

        static string Resolve(string asset) => asset switch
        {
            "EN01" => Poly + "painted_wooden_bench/painted_wooden_bench_1k.fbx",
            "EN02" => Poly + "painted_wooden_cabinet_02/painted_wooden_cabinet_02_1k.fbx",
            "EN03" => Poly + "small_wooden_table_01/small_wooden_table_01_1k.fbx",
            "LT03" => null,   // 自制松木餐桌
            "LC01" => Poly + "painted_wooden_chair_01/painted_wooden_chair_01_1k.fbx",
            "LC02" => Poly + "painted_wooden_chair_02/painted_wooden_chair_02_1k.fbx",
            "LS02" => Poly + "GreenChair_01/GreenChair_01_1k.fbx",
            "LS03" => Poly + "Rockingchair_01/Rockingchair_01_1k.fbx",
            "ST01" => Poly + "painted_wooden_cabinet_02/painted_wooden_cabinet_02_1k.fbx",
            "ST03" => Poly + "painted_wooden_shelves/painted_wooden_shelves_1k.fbx",
            "ST04" => Poly + "small_wooden_table_01/small_wooden_table_01_1k.fbx",   // 选型 1.8 m 茶几超出 0.65×0.46 草稿占地，待布局确认
            "AB02" => Vinish + "wooden-single-bed.prefab",
            "AN02" => Poly + "ClassicNightstand_01/ClassicNightstand_01_1k.fbx",
            "AD02" => Vinish + "roll-top-desk.prefab",
            "AC01" => Poly + "painted_wooden_chair_02/painted_wooden_chair_02_1k.fbx",
            "AW01" => Vinish + "shaker-wardrobe.prefab",
            "AS02" => Poly + "wooden_display_shelves_01/wooden_display_shelves_01_1k.fbx",
            "AS03" => Poly + "painted_wooden_cabinet_02/painted_wooden_cabinet_02_1k.fbx",
            "AX03" => Poly + "treasure_chest/treasure_chest_1k.fbx",
            "AX05" => Poly + "treasure_chest/treasure_chest_1k.fbx",
            "HW03" => null,   // 自制洗漱台
            _ => null,
        };

        static GameObject Custom(Slot slot, Transform parent)
        {
            var go = new GameObject(slot.id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(slot.center.x, 0f, slot.center.y);
            go.transform.localRotation = Quaternion.Euler(0, Yaw(slot.front), 0);
            switch (slot.id)
            {
                case "washstand":
                    Box(go.transform, "Cabinet", new Vector3(-.36f, 0f, -.19f), new Vector3(.36f, .78f, .19f), doorPaint);
                    Box(go.transform, "Basin", new Vector3(-.24f, .78f, -.15f), new Vector3(.24f, .9f, .15f), ceilingMat);
                    Box(go.transform, "Jug", new Vector3(.14f, .9f, -.06f), new Vector3(.26f, 1.08f, .06f), ceilingMat, false);
                    return go;
                case "living_dining":
                    Box(go.transform, "Top", new Vector3(-.6f, .72f, -.375f), new Vector3(.6f, .78f, .375f), darkWood);
                    foreach (var (x, z) in new[] { (-.52f, -.3f), (.42f, -.3f), (-.52f, .22f), (.42f, .22f) })
                        Box(go.transform, "Leg", new Vector3(x, 0, z), new Vector3(x + .08f, .72f, z + .08f), darkWood);
                    return go;
                case "entry_bench":
                    Box(go.transform, "Seat", new Vector3(-.52f, .42f, -.18f), new Vector3(.52f, .48f, .18f), darkWood);
                    foreach (var x in new[] { -.46f, .38f })
                        Box(go.transform, "Leg", new Vector3(x, 0f, -.15f), new Vector3(x + .08f, .42f, .15f), darkWood);
                    return go;
            }
            if (slot.asset is "EN06" or "EN08" or "EN11" or "EN12" or "EN13" or "EN14" or "DP07" or "DP08" or "DP09" or "DP10" or "DP11" or "DP12" or "DP13")
            {
                // 小陈设由陈设阶段补；先保留空槽，避免用占位冒充成品。
                UnityEngine.Object.DestroyImmediate(go);
                return null;
            }
            UnityEngine.Object.DestroyImmediate(go);
            return null;
        }

        static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static void BuildLights(Transform root)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            var bulb = Emission("Bulb", "#FFD9A0", 6f);
            var shade = Pbr("LampShade", "#3A3733", .4f);
            var metal = Pbr("LampMetal", "#6F5C3E", .45f);
            void Lamp(string name, Vector3 at, string hex, float range, float intensity, bool pendant, float drop)
            {
                var light = BVBuilder.PointLight(name, at, hex, range, intensity, true, lights);
                light.shadows = LightShadows.Soft;
                var body = new GameObject(name + " fixture").transform;
                body.SetParent(lights, false);
                body.localPosition = at;
                if (pendant)
                {
                    // 灯线从灯体向上接到天花板：min/max 必须递增，不能靠负缩放把线翻到地板下。
                    Box(body, "Cord", new Vector3(-.008f, 0f, -.008f), new Vector3(.008f, drop, .008f), metal, false);
                    body.Find("Cord").GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cone.name = "Shade";
                    cone.transform.SetParent(body, false);
                    cone.transform.localPosition = new Vector3(0, -.06f, 0);
                    cone.transform.localScale = new Vector3(.34f, .1f, .34f);
                    cone.GetComponent<Renderer>().sharedMaterial = shade;
                    cone.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    UnityEngine.Object.DestroyImmediate(cone.GetComponent<Collider>());
                }
                // 只有吊灯保留可见灯泡；台灯、床头灯和窗光不再生成悬空发光球。
                if (pendant)
                {
                    var globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    globe.name = "Bulb";
                    globe.transform.SetParent(body, false);
                    globe.transform.localPosition = Vector3.down * .14f;
                    globe.transform.localScale = Vector3.one * .06f;
                    globe.GetComponent<Renderer>().sharedMaterial = bulb;
                    globe.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    UnityEngine.Object.DestroyImmediate(globe.GetComponent<Collider>());
                }
                // 灯体任何零件都不投自己的影，否则罩子会把向下的光整块切掉。
                foreach (var part in body.GetComponentsInChildren<Renderer>(true))
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // 无阴影的环境补光：低照度下保证墙面、地面与人物可读（v10/AR-19 要求暗部有细节）
            void Fill(string name, Vector3 at, float intensity, float range)
            {
                var light = BVBuilder.PointLight(name, at, "#FFF1DD", range, intensity, true, lights);
                light.shadows = LightShadows.None;
            }
            Fill("Fill entry", new Vector3(1.9f, 2.3f, 1.1f), .9f, 5.5f);
            Fill("Fill living", new Vector3(1.7f, 2.3f, 4.4f), 2f, 7.5f);
            Fill("Fill bedroom", new Vector3(6.2f, 2.3f, 4.2f), .9f, 6f);
            Lamp("Kitchen window cool", new Vector3(2.3f, 1.9f, D - .6f), "#BFD3DE", 4.5f, 1.1f, false, 0);
            Lamp("Entry ceiling", new Vector3(1.6f, 2.55f, 1.1f), "#E7C89A", 4.5f, 1.6f, true, .64f);
            Lamp("Living pendant", new Vector3(2.9f, 2.5f, 4.6f), "#F0D6A8", 5.5f, 1.8f, true, .7f);
            Lamp("Bedroom lamp", new Vector3(6.1f, 1.3f, 5.88f), "#E8C58F", 3.5f, .9f, false, 0);
            Lamp("Desk lamp", new Vector3(7.3f, 1.5f, 5.73f), "#F3D3A0", 3f, .8f, false, 0);
            // AL06/AL12 的真实灯具：床头柜上的彩绘玻璃灯和玄关壁灯。
            VinishProp(lights, "Bedside stained glass lamp", "stained-glass-lamp",
                new Vector3(6.1f, .58f, 5.88f), 180f, .55f);
            // 壁灯放在镜框与衣帽架之间的空墙，不能压镜面，也不能落进门洞。
            VinishProp(lights, "Entry wall lamp", "wall-lamp", new Vector3(1.85f, 2.24f, Wall + .06f), 0f, .78f);
        }

        static Material Emission(string name, string hex, float intensity)
        {
            var path = Mats + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(hex, out var color);
            material.color = color;
            material.SetColor("_EmissionColor", color * intensity);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.name = name;
            EditorUtility.SetDirty(material);
            return material;
        }


        // ── 陈设与交互 ──────────────────────────────────────────────────
        static void BuildDressing(Transform root)
        {
            var dressing = new GameObject("Dressing").transform;
            dressing.SetParent(root, false);
            // 床品：AB02 自带床垫与枕套；针织毯搭在床尾
            VinishProp(dressing, "Knitted throw", "knitted-throw", new Vector3(5.1f, .56f, 4.05f), 12f);
            // 地毯与门垫用选型 RG04 / RG02 / RG06
            VinishProp(dressing, "Living rug", "woven-jute-rug", new Vector3(3.15f, .004f, 4.4f), 6f);
            VinishProp(dressing, "Bed rug", "braided-oval-rug", new Vector3(5.1f, .004f, 3.55f), 0f);
            VinishProp(dressing, "Door mat", "coir-doormat", new Vector3(2.85f, .004f, .55f), 0f);
            // 客厅后窗罗马帘 CU05（挂在窗顶，按窗宽 1.3 m 缩放）
            VinishProp(dressing, "Roman shade", "roman-shade", new Vector3(2.3f, 1.26f, D - Wall - .02f), 180f, 1.27f);
            // 桌面与架上的实物陈设（真实模型，按包围盒坐到台面上）
            Prop(dressing, "tea_set_01", "tea_set_01/tea_set_01_1k.fbx", new Vector3(3.36f, .785f, 4.6f), 0f);
            ArrangeTea(dressing.Find("tea_set_01"));
            Prop(dressing, "wooden_spoon", "wooden_spoon/wooden_spoon_1k.fbx", new Vector3(3.5f, .79f, 4.62f), 70f);
            var furniture = root.Find("Furniture");
            var display = furniture != null
                ? furniture.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("display "))
                : null;
            if (!display) throw new InvalidOperationException("安东尼住宅缺少展示柜");
            var shelf = Bounds(display.gameObject);
            Prop(dressing, "books", "book_encyclopedia_set_01/book_encyclopedia_set_01.fbx",
                new Vector3(shelf.center.x, shelf.max.y + .001f, shelf.center.z), -90f);
            var books = dressing.Find("books");
            books.position += Vector3.ProjectOnPlane(shelf.center - Bounds(books.gameObject).center, Vector3.up);
            Prop(dressing, "wall clock", "wall_clock/wall_clock_1k.fbx", new Vector3(5.2f, 1.85f, 6.17f), 180f);
            Prop(dressing, "picture", "hanging_picture_frame_02/hanging_picture_frame_02_1k.fbx", new Vector3(.95f, 1.75f, 6.17f), 180f);
            Prop(dressing, "broom", "wooden_broom/wooden_broom_1k.fbx", new Vector3(.4f, .0f, 1.55f), 25f);
            // 展示架贴着东墙向前倾，底部与箱体留出净空：旧位置 (7.45, 3.05) 会切进架子侧板与抽屉。
            Prop(dressing, "suitcase", "vintage_suitcase/vintage_suitcase_1k.fbx", new Vector3(7.15f, 0f, 2.13f), 90f);
            // 提灯坐在茶几面上。茶几按占地缩放后只有约 0.3 m 高，高度不能写死。
            var coffee = furniture != null
                ? furniture.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("living_coffee "))
                : null;
            if (coffee == null) throw new InvalidOperationException("安东尼住宅的茶几槽位没有模型，提灯无处安放。");
            Prop(dressing, "lantern", "Lantern_01/Lantern_01_1k.fbx",
                new Vector3(1.48f, SurfaceAt(coffee.gameObject, new Vector2(1.48f, 3.93f)) + .002f, 3.93f), 0f);

            // 壁挂衣帽架：深木背板 + 车削黄铜挂钩，不再用方块冒充。
            Box(dressing, "Coat rail", new Vector3(.25f, 1.55f, .24f), new Vector3(1.5f, 1.70f, .285f), darkWood, false);
            foreach (float x in new[] { .45f, .75f, 1.05f, 1.35f })
            {
                var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stem.name = "Coat hook stem";
                stem.transform.SetParent(dressing, false);
                stem.transform.localPosition = new Vector3(x, 1.60f, .315f);
                stem.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                stem.transform.localScale = new Vector3(.012f, .045f, .012f);
                stem.GetComponent<Renderer>().sharedMaterial = brass;
                UnityEngine.Object.DestroyImmediate(stem.GetComponent<Collider>());
                var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                tip.name = "Coat hook tip";
                tip.transform.SetParent(dressing, false);
                tip.transform.localPosition = new Vector3(x, 1.60f, .362f);
                tip.transform.localScale = Vector3.one * .022f;
                tip.GetComponent<Renderer>().sharedMaterial = brass;
                UnityEngine.Object.DestroyImmediate(tip.GetComponent<Collider>());
            }
            // 两件真正挂在钩上的外套，复用仓库已有的 Vinish pea-coat，不再用圆柱/方块冒充。
            HangCoat(.52f, "Hanging grey wool coat", "#55514B", .64f);
            HangCoat(1.18f, "Hanging forest work coat", "#3C473C", .60f);
            Box(dressing, "Mirror frame", new Vector3(1.55f, 1.35f, .24f), new Vector3(2.15f, 2.0f, .28f), darkWood, false);
            var mirrorMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Materials/PlanarMirror.mat");
            Box(dressing, "Mirror glass", new Vector3(1.60f, 1.4f, .28f),
                new Vector3(2.10f, 1.95f, .285f), mirrorMaterial ? mirrorMaterial : trim, false);
            if (mirrorMaterial)
            {
                var mirrorGlass = dressing.Find("Mirror glass").gameObject;
                var reflection = mirrorGlass.AddComponent<PlanarReflectionSurface>();
                reflection.Configure(null, mirrorGlass.GetComponent<Renderer>(), mirrorGlass.transform, 0);
            }

            void HangCoat(float x, string name, string hex, float scale)
            {
                var coat = VinishProp(dressing, name, "pea-coat", new Vector3(x, 1.0f, .35f), 180f, scale);
                if (!coat) return;
                var coatBounds = Bounds(coat);
                coat.transform.position += Vector3.up * (1.585f - coatBounds.max.y);
                // 挂着的衣服不参与碰撞，避免在玄关刮住玩家。
                foreach (var collider in coat.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                var material = CoatCloth(name, hex);
                foreach (var renderer in coat.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.sharedMaterial = material;
                Material CoatCloth(string clothName, string color)
                {
                    string path = Mats + clothName + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null)
                    {
                        Directory.CreateDirectory(Path.GetFullPath(Mats));
                        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = clothName };
                        AssetDatabase.CreateAsset(material, path);
                    }
                    material.SetColor("_BaseColor", ColorUtility.TryParseHtmlString(color, out var tint) ? tint : Color.gray);
                    material.SetFloat("_Smoothness", .16f);
                    EditorUtility.SetDirty(material);
                    return material;
                }

                var loop = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                loop.name = name + " hanger loop";
                loop.transform.SetParent(dressing, false);
                loop.transform.localPosition = new Vector3(x, 1.60f, .365f);
                loop.transform.localScale = new Vector3(.006f, .035f, .006f);
                loop.GetComponent<Renderer>().sharedMaterial = brass;
                UnityEngine.Object.DestroyImmediate(loop.GetComponent<Collider>());
            }
        }

        static void ArrangeTea(Transform set)
        {
            var pieces = set.GetComponentsInChildren<MeshRenderer>();
            MeshRenderer Piece(string id) => pieces.Single(r => r.name == "tea_set_01_" + id);
            void Place(string id, float x, float z, float yaw, float lift = 0f)
            {
                var piece = Piece(id);
                var centre = piece.bounds.center;
                var rotation = Quaternion.AngleAxis(yaw, Vector3.up);
                var to = set.position + new Vector3(x, centre.y - piece.bounds.min.y + lift, z);
                var lid = pieces.SingleOrDefault(r => r.name == piece.name + "_lid");
                if (lid && !lid.transform.IsChildOf(piece.transform))
                    lid.transform.SetPositionAndRotation(to + rotation * (lid.transform.position - centre), rotation * lid.transform.rotation);
                piece.transform.SetPositionAndRotation(to + rotation * (piece.transform.position - centre), rotation * piece.transform.rotation);
            }
            Place("saucer_circular_03", -.29f, .115f, 0);
            Place("cup_small_01", -.29f, .115f, -38, .005f);
            Place("saucer_circular_04", .18f, -.155f, 0);
            Place("cup_small_02", .18f, -.155f, 134, .005f);
            Place("teapot_01", .275f, .112f, -22);
            Place("sugar_cup_01", .028f, .132f, 28);
            Place("plate_large_circular_03", -.146f, -.134f, 0);
            Place("plate_large_square_01", -.14f, -.132f, -9, .012f);
        }

        static void Prop(Transform parent, string name, string path, Vector3 at, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Poly + path);
            if (!prefab)
            {
                Debug.LogWarning("[AnthonyResidence] 缺少场景陈设 " + path);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = at;
            go.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * go.transform.rotation;
            Physics.SyncTransforms();
            var bounds = Bounds(go);
            go.transform.position += Vector3.up * (at.y - bounds.min.y);
            EnsureColliders(go);
        }

        static void BuildInteractions(Transform root)
        {
            var interactions = new GameObject("Interactions").transform;
            interactions.SetParent(root, false);
            // 卷帘书桌的包围盒顶是顶柜，比桌面高约半米：盒子和日记都按桌面高度落位，书桌碰撞也随之拆开。
            float deskSurface = DeskSurface(root, new Vector2(7.29f, 5.55f));
            // 门口的 3×3 黑白分界锁：沿用正式连线面板与门锁逻辑
            var lockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/GridLinePanels/ResidenceLineLock.prefab");
            if (lockPrefab)
            {
                var panel = (GameObject)PrefabUtility.InstantiatePrefab(lockPrefab, interactions);
                panel.name = "Front door line lock";
                // 挂在门洞右侧墙面，不能放在门洞正中（会挡住进出的玩家）；外墙面在 z=0，留 4 cm 贴墙。
                panel.transform.localPosition = new Vector3(4.15f, 1.32f, -.04f);
                panel.transform.localRotation = Quaternion.Euler(0, 0, 0);
                panel.transform.localScale = Vector3.one * .46f;
            }
            // 日记实体：桌上的旧皮面日记，复用正式阅读面板。名字与开关态必须和 P1AlphaContent 的装配约定一致，
            // 否则正式图里读不到、或者盒还没开就能先读。
            var doc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Art/Props/Puzzles/DocumentProp.prefab");
            if (doc)
            {
                var diary = (GameObject)PrefabUtility.InstantiatePrefab(doc, interactions);
                diary.name = "Alpha_Diary";
                diary.transform.localPosition = new Vector3(7.005f, deskSurface + .0005f, 5.535f);
                diary.transform.localRotation = Quaternion.Euler(0, 4f, 0);
                DressDiary(diary.transform);
                var examine = diary.GetComponentInChildren<ItemExamine>(true);
                if (examine)
                {
                    examine.Data = AssetDatabase.LoadAssetAtPath<ItemDocumentData>("Assets/MVD/Resources/Puzzles/Doc_Diary.asset");
                    if (examine.Data != null) examine.Label = examine.Data.Label;
                }
                diary.SetActive(false);   // 积木盒解开后由主线启用
            }
            // 积木盒：正式 BoxProjectionPuzzle（box.anthony），放在书桌上
            var boxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MVD/Art/Props/Puzzles/Box_Anthony.prefab");
            if (boxPrefab)
            {
                var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, interactions);
                box.name = "Alpha_ProjectionBox";
                // 木盒按网格最低点坐到桌面：枢轴不一定在底面，写死偏移会让盒底悬空（承托审计会报 FLOAT）。
                var boxBounds = Bounds(box);
                float bottomBelowPivot = box.transform.position.y - boxBounds.min.y;
                box.transform.localPosition = new Vector3(7.29f, deskSurface + bottomBelowPivot, 5.55f);
                box.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                var puzzle = box.GetComponent<BoxProjectionPuzzle>();
                if (puzzle != null)
                {
                    puzzle.PuzzleId = "box.anthony";
                    puzzle.Label = "打开铜扣木盒";
                    puzzle.RewardId = "";
                }
            }
            // 主线/观察者/故事定位用的锚点（名字是正式图约定，不能改）。挂在根上，与旧宅一致。
            Anchor(root, "Anchor_Entry", new Vector3(2.85f, .02f, -.9f));
            Anchor(root, "Anchor_Bedroom", new Vector3(6.2f, .02f, 2.6f));
            Anchor(root, "Anchor_Doorway", new Vector3(4.51f, .02f, 1.18f));
            Anchor(root, "Anchor_Desk", new Vector3(7.29f, .02f, 5.1f));
        }

        static void Anchor(Transform parent, string name, Vector3 at)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(parent, false);
            anchor.localPosition = at;
        }

        /// <summary>通用文件道具只是个白块；安东尼的日记按实例换成皮面精装本：皮封面、圆书脊、带页线的书口、铜扣。</summary>
        static void DressDiary(Transform diary)
        {
            foreach (var part in new[] { "Cover", "Pages", "Title plate" })
                if (diary.Find(part) != null) diary.Find(part).gameObject.SetActive(false);
            const float w = .15f, length = .212f, board = .0035f, block = .021f;
            float height = board * 2f + block, radius = height * .5f, top = board + block;
            const string hero = "Assets/Art/Props/HeroBooks/";
            // 皮料取同一张封面贴图里没有题签的下半幅；封面正面才带题签。
            var leather = Textured("DiaryLeather", hero + "Diary_Cover_Base.png", hero + "Diary_Cover_Normal.png",
                new Vector2(.85f, .5f), "#FFFFFF", .42f, .5f);
            leather.mainTextureOffset = new Vector2(.12f, 0f);
            EditorUtility.SetDirty(leather);
            var cover = Textured("DiaryCover", hero + "Diary_Cover_Base.png", hero + "Diary_Cover_Normal.png",
                Vector2.one, "#FFFFFF", .42f, .5f);
            cover.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(cover);
            var pages = Textured("DiaryPages", PageEdgeTexture(), null, Vector2.one, "#FFFFFF", .55f, 0f);
            var brass = Pbr("DiaryBrass", "#C9A24E", .3f);
            brass.SetFloat("_Metallic", .9f);
            EditorUtility.SetDirty(brass);

            Box(diary, "Back cover", new Vector3(-w * .5f, 0f, -length * .5f), new Vector3(w * .5f, board, length * .5f), leather, false);
            Box(diary, "Page block", new Vector3(-w * .5f + .004f, board, -length * .5f + .005f),
                new Vector3(w * .5f - .003f, top, length * .5f - .005f), pages, false);
            Box(diary, "Front cover", new Vector3(-w * .5f, top, -length * .5f), new Vector3(w * .5f, height, length * .5f), leather, false);
            CoverArt(diary, "Cover art", w, length, height + .0003f, cover);
            Spine(diary, "Spine", radius, length, 0f, leather, w, height);
            foreach (float z in new[] { -.066f, 0f, .066f })
                Spine(diary, "Spine band", radius + .0007f, .005f, z, brass, w, height);
            Box(diary, "Clasp", new Vector3(w * .5f - .006f, .003f, -.01f), new Vector3(w * .5f + .0012f, height - .003f, .01f), brass, false);
            Box(diary, "Clasp tab", new Vector3(w * .5f - .027f, height, -.01f), new Vector3(w * .5f - .006f, height + .0009f, .01f), brass, false);
            foreach (int sign in new[] { -1, 1 })
            {
                float near = sign * (length * .5f - .013f), far = sign * (length * .5f + .0004f);
                Box(diary, "Corner cap", new Vector3(w * .5f - .013f, height - .005f, Mathf.Min(near, far)),
                    new Vector3(w * .5f + .0004f, height + .0006f, Mathf.Max(near, far)), brass, false);
            }

            var box = diary.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = new Vector3(-.007f, height * .5f, 0f);
                box.size = new Vector3(w + radius + .012f, height + .004f, length + .012f);
            }
        }

        /// <summary>封面正面的题签贴图：贴图左侧的深色条落在书脊一侧。</summary>
        static void CoverArt(Transform parent, string name, float w, float length, float y, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            float x = w * .5f, z = length * .5f;
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-x, y, -z), new Vector3(x, y, -z), new Vector3(x, y, z), new Vector3(-x, y, z) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static void Spine(Transform parent, string name, float radius, float length, float z, Material material, float w, float height)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = new Vector3(-w * .5f, height * .5f, z);
            cylinder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cylinder.transform.localScale = new Vector3(radius * 2f, length * .5f, radius * 2f);
            cylinder.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(cylinder.GetComponent<Collider>());
        }

        /// <summary>书口的页线贴图：一行一页，共 64 页。生成一次存成资源，之后复用。</summary>
        static string PageEdgeTexture()
        {
            const string path = "Assets/MVD/Art/Props/Puzzles/DiaryPageEdge.png";
            if (!File.Exists(path))
            {
                const int pages = 64, rows = 8, columns = 4;
                var random = new System.Random(11);
                var tone = new float[pages];
                for (int page = 0; page < pages; page++) tone[page] = .86f + (float)random.NextDouble() * .12f;
                var texture = new Texture2D(columns, pages * rows, TextureFormat.RGBA32, false);
                var pixels = new Color32[columns * pages * rows];
                for (int y = 0; y < pages * rows; y++)
                {
                    int phase = y % rows;
                    float shade = tone[y / rows] * (phase == 0 ? .58f : phase == 1 ? .84f : 1f);
                    var colour = new Color32((byte)(235f * shade), (byte)(224f * shade), (byte)(194f * shade), 255);
                    for (int x = 0; x < columns; x++) pixels[y * columns + x] = colour;
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            return path;
        }

        /// <summary>卷帘书桌的桌面高度：在木盒的位置取书桌网格最高的朝上面。顶柜只占桌面后半，盒子摆在它前面。</summary>
        static float DeskSurface(Transform root, Vector2 xz)
        {
            var furniture = root.Find("Furniture");
            var desk = furniture != null
                ? furniture.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("desk "))
                : null;
            if (desk == null) throw new InvalidOperationException("安东尼住宅的书桌槽位没有模型，积木盒无处安放。");
            float surface = SurfaceAt(desk.gameObject, xz);
            FitDeskCollision(root, desk.gameObject, surface);
            return surface;
        }

        /// <summary>
        /// 卷帘书桌不能拿整体包围盒当碰撞：顶柜只在桌面后半上方，包围盒会把桌面上的空气也填上，
        /// 交互射线先打中桌子，桌上的盒子和日记就够不到。拆成桌面以下整块和顶柜，中间留空。
        /// </summary>
        static void FitDeskCollision(Transform root, GameObject desk, float surface)
        {
            foreach (var collider in desk.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            var holder = new GameObject("Collision").transform;
            holder.SetParent(root, false);
            var bounds = Bounds(desk);
            // 顶柜前沿按模型实测：卷帘最凸处在 z=5.80，桌面占 5.36–6.12。换书桌模型要先重量这个数。
            const float hoodFront = 5.80f;
            Slab(holder, "Desk base", bounds.min.y, surface, bounds.min.x, bounds.max.x, bounds.min.z, bounds.max.z);
            Slab(holder, "Desk hood", surface, bounds.max.y, bounds.min.x, bounds.max.x, hoodFront, bounds.max.z);

            static void Slab(Transform parent, string name, float y0, float y1, float x0, float x1, float z0, float z1)
            {
                var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = name;
                slab.transform.SetParent(parent, false);
                slab.transform.localPosition = new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f);
                slab.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
                slab.GetComponent<Renderer>().enabled = false;
            }
        }

        /// <summary>家具网格在 (x, z) 处最高的朝上面（世界坐标）。雕花倒角这类不足半平方毫米的面不算。</summary>
        static float SurfaceAt(GameObject furniture, Vector2 xz)
        {
            float top = float.NegativeInfinity;
            foreach (var filter in furniture.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var toWorld = filter.transform.localToWorldMatrix;
                var vertices = mesh.vertices;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var triangles = mesh.GetTriangles(sub);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        var a = toWorld.MultiplyPoint3x4(vertices[triangles[i]]);
                        var b = toWorld.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                        var c = toWorld.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                        var ab = b - a; var ac = c - a;
                        float twice = ab.x * ac.z - ab.z * ac.x;   // 只认朝上的面，值是投影面积的两倍
                        if (twice >= -1e-6f) continue;
                        float u = ((xz.x - a.x) * ac.z - (xz.y - a.z) * ac.x) / twice;
                        float v = (ab.x * (xz.y - a.z) - ab.z * (xz.x - a.x)) / twice;
                        if (u < -1e-4f || v < -1e-4f || u + v > 1f + 1e-4f || -twice < 1e-6f) continue;
                        top = Mathf.Max(top, a.y + u * ab.y + v * ac.y);
                    }
                }
            }
            if (float.IsNegativeInfinity(top)) throw new InvalidOperationException(furniture.name + " 在 " + xz + " 处没有朝上的表面。");
            return top;
        }

        // ── 实验室玩家 ──────────────────────────────────────────────────
        static void SpawnPlayer(AnthonyResidence house)
        {
            var root = new GameObject("Anthony first-person player");
            root.transform.SetPositionAndRotation(new Vector3(2.85f, .05f, 1.15f), Quaternion.identity);
            var player = root.AddComponent<FirstPersonController>();
            var body = root.GetComponent<CharacterController>();
            body.height = 1.72f;
            body.radius = .235f;
            body.center = Vector3.up * .86f;
            player.Speed = 2.05f;
            player.SprintSpeed = 3.1f;
            player.SmoothMovement = true;
            var game = root.AddComponent<PrototypeGameManager>();
            game.enabled = false;
            game.WorldOnly = true;
            game.Player = player;
            player.Game = game;
            var camera = new GameObject("Anthony camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.localPosition = Vector3.up * player.EyeHeight;
            camera.tag = "MainCamera";
            camera.nearClipPlane = .03f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.gameObject.AddComponent<AudioListener>();
            player.View = camera;
            var scan = root.AddComponent<PlayerInteractor>();
            scan.Game = game;
            scan.View = camera;
            scan.Range = 2.1f;
            var input = root.AddComponent<AlphaInputCoordinator>();
            input.Game = game;
            input.Player = player;
            input.ManageBagShortcut = false;
            var lab = root.AddComponent<AnthonyResidenceLab>();
            lab.Game = game;
            lab.Interactor = scan;
            lab.Input = input;
            lab.View = camera;
            lab.Hud = AnthonyResidenceHud.Create(lab, game, scan, player, camera);
            house.Spawn = root.transform;
        }

        /// <summary>一次批处理里依次重做 prefab、实验室场景和固定机位截图； Unity 启动在这台机器上会间歇停摆，少起一次是一次。</summary>
        [MenuItem("Tools/Group 9/Anthony/Rebuild Prefab + Lab + Captures")]
        public static void RebuildAll()
        {
            BuildPrefab();
            BuildLab();
            Capture();
            AnthonyResidenceAudit.Run();
            Debug.Log("[AnthonyResidence] REBUILT_ALL");
        }

        [MenuItem("Tools/Group 9/Anthony/Capture Lab Views")]
        public static void Capture()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var camera = new GameObject("Anthony capture").AddComponent<Camera>();
            camera.fieldOfView = 58f;
            camera.nearClipPlane = .03f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            // 编辑模式下没有 Start()：套一份临时的后期副本，按运行时同样的方式套预设，不改共享的后处理资产
            var presets = UnityEngine.Object.FindAnyObjectByType<AnthonyLightingPresets>();
            var source = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Volume>(true)).First(v => v.isGlobal);
            var copy = new GameObject("Capture volume").AddComponent<Volume>();
            copy.isGlobal = true;
            copy.priority = 1000;
            copy.sharedProfile = UnityEngine.Object.Instantiate(source.sharedProfile);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/AnthonyCapture"));
            var views = new (string name, Vector3 eye, Vector3 look)[]
            {
                ("01-street", new Vector3(2.9f, 1.7f, -4.4f), new Vector3(4.2f, 2.6f, 0f)),
                ("02-door-lock", new Vector3(2.85f, 1.55f, 2.05f), new Vector3(2.62f, 1.2f, .25f)),
                ("03-entry", new Vector3(3.05f, 1.65f, 2.0f), new Vector3(1.5f, 1.1f, .5f)),
                ("04-living-a", new Vector3(2.7f, 1.6f, 5.4f), new Vector3(.9f, 1.25f, 4.4f)),
                ("05-living-b", new Vector3(2.2f, 1.6f, 2.5f), new Vector3(2.8f, 1.2f, 5.4f)),
                ("05b-living-east", new Vector3(1.4f, 1.6f, 4.6f), new Vector3(3.8f, 1.2f, 3.3f)),
                ("06-living-rear", new Vector3(4.2f, 1.6f, 3.0f), new Vector3(1.0f, 1.2f, 5.2f)),
                ("07-paper-living", new Vector3(1.3f, 1.5f, 4.6f), new Vector3(1.3f, 1.4f, 6.18f)),
                ("08-paper-bedroom", new Vector3(6.0f, 1.5f, 3.2f), new Vector3(4.57f, 1.3f, 3.2f)),
                ("09-window-living", new Vector3(2.3f, 1.5f, 4.6f), new Vector3(2.3f, 1.75f, 6.18f)),
                ("10-bedroom", new Vector3(5.0f, 1.6f, .8f), new Vector3(6.0f, 1.2f, 4.6f)),
                ("11-bed", new Vector3(5.1f, 1.5f, 2.9f), new Vector3(5.1f, .9f, 5.5f)),
                ("12-desk", new Vector3(6.6f, 1.55f, 3.8f), new Vector3(7.3f, 1.0f, 5.7f)),
                ("13-wardrobe", new Vector3(6.5f, 1.5f, 2.1f), new Vector3(7.9f, 1.3f, 2.1f)),
                ("14-pendant", new Vector3(2.9f, 1.5f, 3.4f), new Vector3(2.9f, 2.5f, 4.6f)),
            };
            var target = new RenderTexture(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            if (presets) presets.Volume = copy;
            presets?.Bind();
            foreach (var (lighting, neutral) in new[] { ("L02", false), ("L01", false), ("neutral", true) })
            {
                if (presets)
                {
                    if (neutral) presets.ApplyNeutral(); else presets.Apply(lighting);
                }
                Directory.CreateDirectory(Path.Combine(folder, lighting));
                foreach (var view in views)
                {
                    camera.transform.position = view.eye;
                    camera.transform.rotation = Quaternion.LookRotation(view.look - view.eye);
                    camera.targetTexture = target;
                    camera.Render();
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder, lighting, view.name + ".png"), image.EncodeToPNG());
                }
            }
            if (presets) presets.Apply("L02");   // 让保存的选择仍是 L02
            camera.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(copy.sharedProfile);
            UnityEngine.Object.DestroyImmediate(copy.gameObject);
            Debug.Log("[AnthonyResidence] CAPTURED " + folder);
        }

    }
}
