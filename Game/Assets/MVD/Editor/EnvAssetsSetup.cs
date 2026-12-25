using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// α0.1 environment kit landing: Antony residence, industrial shell parts and church
    /// furniture from Tools/Blender/env_assets_alpha.py. Builds URP materials from the
    /// FBX slot names, saves independent prefabs, and assembles a throwaway preview scene.
    /// Nothing here writes into Town / Town_MVD_V03.
    /// </summary>
    public static class EnvAssetsSetup
    {
        const string HouseFbx = "Assets/Art/Environment/Residences/AntonyHouse/AntonyHouse.fbx";
        const string HouseDir = "Assets/Art/Environment/Residences/AntonyHouse";
        const string RepairDir = "Assets/Art/Environment/Residences/RepairmanHouse";
        internal const string RepairPrefab = RepairDir + "/RepairmanHouse.prefab";
        static readonly string[] RepairSolidParts =
        {
            "Repair_FrontWall", "Repair_BackWall", "Repair_EastWall", "Repair_WestWall", "Repair_Floor",
            "Repair_DoorThreshold", "Repair_DoorStep", "Repair_DoorJamb",
            "Repair_Bed", "Repair_Wardrobe", "Repair_Stove", "Repair_DeskTop", "Repair_DeskLeg",
            "Repair_BenchTop", "Repair_BenchLeg", "Repair_Chair"
        };
        const string IndDir = "Assets/Art/Environment/Industrial";
        const string ChurchDir = "Assets/Art/Props/ChurchKit";
        const string MatDir = "Assets/Art/Environment/EnvKit/Materials";
        const string DemoScene = "Assets/MVD/Scenes/Examples/EnvAssets_Demo.unity";

        [MenuItem("Tools/Group 9/Env Assets/Build Prefabs And Demo Scene")]
        public static void BuildAll()
        {
            try
            {
                BuildMaterials();
                AssetDatabase.Refresh();
                var house = BuildHousePrefab();
                var chimney = BuildSimple(IndDir + "/ChimneyStack.fbx", "ChimneyStack", true);
                var bay = BuildSimple(IndDir + "/FactoryBay.fbx", "FactoryBay", true);
                var rack = BuildSimple(IndDir + "/PipeRack.fbx", "PipeRack", true);
                var drain = BuildSimple(IndDir + "/DrainSet.fbx", "DrainSet", true);
                var road = BuildSimple(IndDir + "/RoadModule.fbx", "RoadModule", false);
                var pew = BuildSimple(ChurchDir + "/ChurchPew.fbx", "ChurchPew", true);
                var candle = BuildSimple(ChurchDir + "/CandleStand.fbx", "CandleStand", true);
                var lectern = BuildSimple(ChurchDir + "/Lectern.fbx", "Lectern", true);
                BuildDemoScene(house, chimney, bay, rack, drain, road, pew, candle, lectern);
                AssetDatabase.SaveAssets();
                Debug.Log("ENV_ASSETS_BUILD_OK");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------ materials

        static void BuildMaterials()
        {
            EnsureFolder("Assets/Art/Environment");
            EnsureFolder("Assets/Art/Environment/EnvKit");
            EnsureFolder(MatDir);
            foreach (var key in MaterialKeys) MaterialFor(key);
        }

        static readonly string[] MaterialKeys =
        {
            "Env_Brick_SoftRed", "Env_Brick_Sooted", "Env_Brick_SootStained", "Env_Stone_Grey",
            "Env_Stone_OldMasonry", "Env_Roof_Slate", "Env_Plaster_Interior", "Env_Plaster_Exterior",
            "Env_Wood_Floor", "Env_Wood_Warm", "Env_Wood_PaintedGrey", "Env_Iron_Black",
            "Env_Iron_Rusted", "Env_Zinc_Grey", "Env_Brass_Old", "Env_Glass_Window",
            "Env_Fabric_Wool", "Env_Fabric_StripeRed", "Env_Paper", "Env_Stone_Paving",
            "Env_Candle_Wax", "Env_Soot", "Env_Leather_Brown", "Env_Plaster_Warm",
            "Env_Plaster_White", "Env_Wood_Dark", "Env_Floor_Worn", "Env_Enamel_Cream",
            "Env_Oilcloth_Green", "Env_Paper_Aged", "Env_Fabric_Linen", "Env_Fabric_StripeBlue",
            "Env_Fabric_Canvas", "Env_Paint_DoorGreen"
        };

        struct Surface
        {
            public string tex, normal, tint;
            public float smooth, metal, tiling, normalStrength;
            public bool transparent;
        }

        static Surface SurfaceFor(string key)
        {
            var s = new Surface { smooth = .35f, metal = 0f, tiling = .5f, normalStrength = .8f };
            switch (key)
            {
                case "Env_Brick_SoftRed": s.tex = Poly("brick_wall_07", "brick_wall_07_diff_1k"); s.normal = Poly("brick_wall_07", "brick_wall_07_nor_gl_1k"); s.tint = "#9A8578"; s.tiling = 1.375f; s.smooth = .26f; s.normalStrength = .75f; break;
                case "Env_Brick_Sooted": s = SurfaceFor("Env_Brick_SoftRed"); s.tint = "#6E6058"; s.smooth = .3f; break;
                case "Env_Brick_SootStained": s = SurfaceFor("Env_Brick_SoftRed"); s.tint = "#403A36"; s.smooth = .34f; break;
                case "Env_Stone_Grey": s.tex = Poly("concrete_wall_001", "concrete_wall_001_diff_1k"); s.normal = Poly("concrete_wall_001", "concrete_wall_001_nor_gl_1k"); s.tint = "#A6A49C"; s.tiling = 1.8f; s.smooth = .22f; s.normalStrength = .55f; break;
                case "Env_Stone_OldMasonry": s.tex = Rainy("old_stone_wall_02/old_stone_wall_02_diff_2k"); s.normal = Rainy("old_stone_wall_02/old_stone_wall_02_nor_gl_2k"); s.tiling = .45f; s.smooth = .24f; break;
                case "Env_Roof_Slate": s.tex = Poly("concrete_wall_001", "concrete_wall_001_diff_1k"); s.normal = Poly("concrete_wall_001", "concrete_wall_001_nor_gl_1k"); s.tint = "#525A60"; s.tiling = 1.3f; s.smooth = .34f; break;
                case "Env_Plaster_Interior": s.tex = Poly("grey_plaster", "grey_plaster_diff_1k"); s.normal = Poly("grey_plaster", "grey_plaster_nor_gl_1k"); s.tint = "#B2AC9E"; s.tiling = .8f; s.smooth = .16f; s.normalStrength = .35f; break;
                case "Env_Plaster_Exterior": s.tex = Poly("damaged_plaster", "damaged_plaster_diff_1k"); s.normal = Poly("damaged_plaster", "damaged_plaster_nor_gl_1k"); s.tint = "#ADA79B"; s.tiling = .8f; s.smooth = .18f; break;
                case "Env_Wood_Floor": s.tex = Poly("wood_planks_grey", "wood_planks_grey_diff_1k"); s.normal = Poly("wood_planks_grey", "wood_planks_grey_nor_gl_1k"); s.tint = "#8A7660"; s.tiling = 1.5f; s.smooth = .42f; break;
                case "Env_Wood_Warm": s.tex = Poly("wood_planks_grey", "wood_planks_grey_diff_1k"); s.normal = Poly("wood_planks_grey", "wood_planks_grey_nor_gl_1k"); s.tint = "#A97C4E"; s.tiling = 1.6f; s.smooth = .34f; break;
                case "Env_Wood_PaintedGrey": s.tex = Poly("weathered_plank_siding", "weathered_plank_siding_diff_1k"); s.normal = Poly("weathered_plank_siding", "weathered_plank_siding_nor_gl_1k"); s.tint = "#59665F"; s.tiling = 1f; s.smooth = .38f; break;
                case "Env_Iron_Black": s.tint = "#15181A"; s.smooth = .5f; s.metal = .85f; break;
                case "Env_Iron_Rusted": s.tex = Rainy("rusty_metal_02/rusty_metal_02_diff_2k"); s.normal = Rainy("rusty_metal_02/rusty_metal_02_nor_gl_2k"); s.tint = "#7A6255"; s.metal = .4f; s.smooth = .28f; break;
                case "Env_Zinc_Grey": s.tint = "#5D666B"; s.metal = .7f; s.smooth = .34f; break;
                case "Env_Brass_Old": s.tint = "#B08A48"; s.metal = 1f; s.smooth = .55f; break;
                case "Env_Glass_Window": s.tint = "#26302F"; s.smooth = .95f; s.transparent = true; break;
                case "Env_Fabric_Wool": s.tex = Amb("Fabric001/Fabric001_1K-JPG_Color"); s.normal = Amb("Fabric001/Fabric001_1K-JPG_NormalGL"); s.tiling = 1.1f; s.smooth = .12f; break;
                case "Env_Fabric_StripeRed": s = SurfaceFor("Env_Fabric_Wool"); s.tint = "#9C4E43"; s.smooth = .14f; break;
                case "Env_Paper": s.tint = "#C8BCA6"; s.smooth = .14f; break;
                case "Env_Stone_Paving": s.tex = Amb("PavingStones006/PavingStones006_1K-JPG_Color"); s.normal = Amb("PavingStones006/PavingStones006_1K-JPG_NormalGL"); s.tint = "#9E9C96"; s.tiling = 1.2f; s.smooth = .38f; break;
                case "Env_Candle_Wax": s.tint = "#D8CBA8"; s.smooth = .35f; break;
                case "Env_Soot": s.tint = "#111111"; s.smooth = .9f; break;
                case "Env_Leather_Brown": s.tex = Poly("weathered_plank_siding", "weathered_plank_siding_diff_1k"); s.tint = "#5E3B26"; s.tiling = 2.2f; s.smooth = .3f; break;
                case "Env_Plaster_Warm": s.tint = "#B7AC96"; s.smooth = .2f; break;
                case "Env_Plaster_White": s = SurfaceFor("Env_Plaster_Interior"); s.tint = "#D2D0C8"; s.tiling = .45f; break;
                case "Env_Wood_Dark": s = SurfaceFor("Env_Wood_Warm"); s.tint = "#6B4E36"; s.tiling = 1.3f; break;
                case "Env_Floor_Worn": s = SurfaceFor("Env_Wood_Floor"); s.tint = "#7A6650"; s.smooth = .5f; break;
                case "Env_Enamel_Cream": s.tint = "#D8D2BE"; s.smooth = .55f; s.metal = .1f; break;
                case "Env_Oilcloth_Green": s.tint = "#2E3B2F"; s.smooth = .3f; break;
                case "Env_Paper_Aged": s.tint = "#CFC4AC"; s.smooth = .12f; break;
                case "Env_Fabric_Linen": s = SurfaceFor("Env_Fabric_Wool"); s.tint = "#E2DCCB"; s.tiling = 1.2f; s.smooth = .1f; break;
                case "Env_Fabric_StripeBlue": s = SurfaceFor("Env_Fabric_Linen"); s.tint = "#5D6E86"; s.smooth = .12f; break;
                case "Env_Fabric_Canvas": s = SurfaceFor("Env_Fabric_Linen"); s.tint = "#9C9482"; s.tiling = 1.6f; s.smooth = .14f; break;
                case "Env_Paint_DoorGreen": s.tint = "#33403A"; s.smooth = .5f; break;
            }
            return s;
        }

        static string Poly(string folder, string file) => $"Assets/Art/PBR/PolyHaven/{folder}/{file}.jpg";
        static string Amb(string path) => $"Assets/Art/PBR/ambientCG/{path}.jpg";
        static string Rainy(string path) => $"Assets/Art/RainyTown/Textures/{path}.png";

        static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        static Material MaterialFor(string key)
        {
            if (MatCache.TryGetValue(key, out var cached) && cached != null) return cached;
            string path = $"{MatDir}/{key}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key };
                AssetDatabase.CreateAsset(material, path);
            }
            var s = SurfaceFor(key);
            var baseMap = string.IsNullOrEmpty(s.tex) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(s.tex);
            material.SetTexture("_BaseMap", baseMap);
            material.SetTextureScale("_BaseMap", new Vector2(s.tiling, s.tiling));
            var normalMap = string.IsNullOrEmpty(s.normal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(s.normal);
            material.SetTexture("_BumpMap", normalMap);
            material.SetTextureScale("_BumpMap", new Vector2(s.tiling, s.tiling));
            float bump = normalMap != null ? s.normalStrength : 0f;
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", bump);
            material.SetFloat("_Smoothness", s.smooth);
            material.SetFloat("_Metallic", s.metal);
            material.SetFloat("_Surface", s.transparent ? 1f : 0f);
            Color tint = Color.white;
            if (!string.IsNullOrEmpty(s.tint)) ColorUtility.TryParseHtmlString(s.tint, out tint);
            if (s.transparent) tint.a = .32f;
            material.SetColor("_BaseColor", tint);
            if (s.transparent)
            {
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = -1;
            }
            EditorUtility.SetDirty(material);
            MatCache[key] = material;
            return material;
        }

        [MenuItem("Tools/Group 9/Env Assets/Build Repairman Dwelling")]
        public static void BuildRepairmanDwelling()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(RepairDir + "/RepairmanHouse.fbx");
            if (source == null) throw new FileNotFoundException("维修师住所 FBX");
            var root = Object.Instantiate(source, Vector3.zero, Quaternion.identity);
            root.name = "RepairmanHouse";
            try
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == null) throw new InvalidOperationException($"维修师住所 {renderer.name} 缺少材质槽。");
                        string key = slots[i].name.Split('.')[0];
                        slots[i] = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{key}.mat") ?? Resolve(key);
                        if (slots[i] == null) throw new InvalidOperationException($"维修师住所 {renderer.name} 缺少材质 {key}。");
                    }
                    renderer.sharedMaterials = slots;
                }
                var hingeAnchor = FindDeep(root.transform, "Anchor_DoorHinge");
                var leaf = FindDeep(root.transform, "Repair_Entrance_Leaf");
                if (hingeAnchor == null || leaf == null) throw new InvalidOperationException("维修师住所门扇缺少模型或铰链锚点。");
                var hinge = new GameObject("Repairman entrance hinge").transform;
                hinge.SetParent(root.transform, false);
                hinge.position = new Vector3(hingeAnchor.position.x, 0f, leaf.GetComponent<MeshRenderer>().bounds.center.z);
                var leafBounds = leaf.GetComponent<MeshRenderer>().bounds;
                foreach (var part in root.GetComponentsInChildren<Transform>(true))
                    if (part.name.StartsWith("Repair_Entrance_", StringComparison.Ordinal))
                        part.SetParent(hinge, true);
                var collider = hinge.gameObject.AddComponent<BoxCollider>();
                collider.center = hinge.InverseTransformPoint(leafBounds.center);
                collider.size = leafBounds.size;
                var door = hinge.gameObject.AddComponent<HouseDoor>();
                door.Leaf = hinge;
                door.OpenAngle = hinge.position.x < leafBounds.center.x ? 95f : -95f;
                door.PromptText = "推开维修师住所的门";
                TrimRepairmanThreshold(root.transform, leafBounds);

                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!filter.sharedMesh || filter.transform.IsChildOf(hinge) || filter.TryGetComponent<Collider>(out _)) continue;
                    // 衣帽、墙上相框和松散的小摆件只参与渲染，门口的胶囊通道由结构件决定。
                    if (!Array.Exists(RepairSolidParts, prefix => filter.name.StartsWith(prefix, StringComparison.Ordinal))) continue;
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
                AddLamp(root, "Anchor_LampDesk", new Color(1f, .74f, .48f), 2.3f, 3.8f);
                AddLamp(root, "Anchor_LampBench", new Color(1f, .76f, .50f), 2.6f, 4.3f);
                AddLamp(root, "Anchor_LampCeiling", new Color(1f, .80f, .58f), 1.8f, 5.6f);
                AddLamp(root, "Anchor_LampBed", new Color(1f, .64f, .36f), 1.1f, 3f);
                AddLamp(root, "Anchor_LampPorch", new Color(1f, .70f, .42f), 2.2f, 5f);

                if (!PrefabUtility.SaveAsPrefabAsset(root, RepairPrefab, out bool saved) || !saved)
                    throw new IOException("维修师住所 Prefab 保存失败。");
                AssetDatabase.SaveAssets();
                foreach (var anchor in root.GetComponentsInChildren<Transform>())
                    if (anchor.name.StartsWith("Anchor_", StringComparison.Ordinal))
                        Debug.Log($"[RepairmanDwelling] {anchor.name} {anchor.position:F3}");
                Debug.Log($"[RepairmanDwelling] DONE {RendererBounds(root)} door={leafBounds}");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void TrimRepairmanThreshold(Transform home, Bounds leaf)
        {
            // 原饰线跨过真实门洞。按门扇宽度截断两侧饰面，避免门打开后还有勒脚挡住人。
            float left = leaf.min.x - .05f, right = leaf.max.x + .05f;
            foreach (var renderer in home.GetComponentsInChildren<MeshRenderer>(true))
            {
                var name = renderer.name;
                if (name != "Repair_PlinthFront" && name != "Repair_DadoF" && name != "Repair_DadoCapF" &&
                    !name.StartsWith("Repair_WainscotF", StringComparison.Ordinal)) continue;
                var box = renderer.bounds;
                if (box.max.x <= left || box.min.x >= right) continue;
                var material = renderer.sharedMaterial;
                AddSection(box.min.x, left);
                AddSection(right, box.max.x);
                Object.DestroyImmediate(renderer.gameObject);

                void AddSection(float x0, float x1)
                {
                    if (x1 - x0 < .02f) return;
                    BVBuilder.Box(name + " trimmed", new Vector3(x1 - x0, box.size.y, box.size.z),
                        new Vector3((x0 + x1) * .5f, box.center.y, box.center.z), material, home);
                }
            }
        }

        static Material Resolve(string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            string name = slot;
            int dot = name.IndexOf('.');
            if (dot > 0) name = name.Substring(0, dot);
            if (MaterialKeysContains(name)) return MaterialFor(name);
            if (name.StartsWith("Env_Book_", StringComparison.Ordinal)) return BookMaterial(name);
            return null;
        }

        static bool MaterialKeysContains(string name)
        {
            foreach (var key in MaterialKeys) if (key == name) return true;
            return false;
        }

        static Material BookMaterial(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(m, path);
            int hash = 17;
            foreach (char c in name) hash = hash * 31 + c;
            var rnd = new System.Random(hash);
            var color = Color.HSVToRGB((float)rnd.NextDouble(), .28f, .22f + .12f * (float)rnd.NextDouble());
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", .3f);
            return m;
        }

        // ------------------------------------------------------------------ prefabs

        static GameObject BuildHousePrefab()
        {
            var prefab = BuildSimple(HouseFbx, "AntonyHouse", true, HouseDir);
            var contents = PrefabUtility.LoadPrefabContents(HouseDir + "/AntonyHouse.prefab");
            try
            {
                var root = contents;
                // group the entrance leaf under a hinge pivot so a door controller can rotate it
                var doorParts = new List<GameObject>();
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("Antony_Entrance", StringComparison.Ordinal)) doorParts.Add(t.gameObject);
                if (doorParts.Count > 0)
                {
                    // hinge sits on the opening edge; children keep their world pose, so the leaf
                    // must not be shifted by the pivot's own offset
                    var hinge = new GameObject("DoorPivot");
                    hinge.transform.SetParent(root.transform, false);
                    hinge.transform.localPosition = new Vector3(-1.88f, 0f, -0.15f);
                    foreach (var part in doorParts)
                        part.transform.SetParent(hinge.transform, true);
                }
                // local lights at the anchors painted in Blender (metres, Unity xyz after axis swap)
                AddLamp(root, "Anchor_LampLiving", new Color(1f, .72f, .42f), 1.9f, 6.5f);
                AddLamp(root, "Anchor_LampBedroom", new Color(1f, .76f, .48f), 2.3f, 5.2f);

                var experience = new GameObject("AudioAnchor_Living");
                experience.transform.SetParent(root.transform, false);
                var anchor = FindDeep(root.transform, "Anchor_Spawn");
                if (anchor != null) experience.transform.localPosition = anchor.localPosition;
                var source = experience.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.5f;
                source.maxDistance = 14f;

                // reuse registered Poly Haven props at the painted anchors, fitted to real sizes
                Nest("Assets/Art/Props/PolyHaven/alarm_clock_01/alarm_clock_01_1k.fbx", "Prop_AlarmClock", root, "Anchor_Clock", .19f);
                Nest("Assets/Art/Props/PolyHaven/vintage_oil_lamp/vintage_oil_lamp_1k.fbx", "Prop_OilLamp", root, "Anchor_LampLiving", .40f);
                Nest("Assets/Art/Props/PolyHaven/vintage_suitcase/vintage_suitcase_1k.fbx", "Prop_Suitcase", root, "Anchor_Spawn", .62f);
                

                PrefabUtility.SaveAsPrefabAsset(contents, HouseDir + "/AntonyHouse.prefab", out bool ok);
                if (!ok) throw new IOException("house prefab save failed");
                Debug.Log("ENV_HOUSE_PREFAB_OK");
                return AssetDatabase.LoadAssetAtPath<GameObject>(HouseDir + "/AntonyHouse.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        /// <summary>Registered library props come in with arbitrary unit scale, so fit them to a
        /// real-world size instead of trusting the FBX root scale, then rest them on the anchor.</summary>
        static void Nest(string fbxPath, string name, GameObject root, string anchorName, float targetLongestMetres)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var anchor = FindDeep(root.transform, anchorName);
            if (asset == null || anchor == null)
            {
                Debug.LogWarning("[Env] missing nest source or anchor: " + fbxPath + " / " + anchorName);
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.name = name;
            instance.transform.SetParent(anchor, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            var box = RendererBounds(instance);
            float longest = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
            if (longest <= 0.0001f)
            {
                Debug.LogWarning("[Env] nested prop has no measurable bounds: " + fbxPath);
                return;
            }
            instance.transform.localScale = Vector3.one * (targetLongestMetres / longest);
            box = RendererBounds(instance);
            instance.transform.position += anchor.position - new Vector3(box.center.x, box.min.y, box.center.z);
            foreach (var collider in instance.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
            Debug.Log($"[Env] nested {name}: source longest {longest:F2}m -> {targetLongestMetres:F2}m");
        }

        static Bounds RendererBounds(GameObject go)
        {
            bool first = true;
            var bounds = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        static void AddLamp(GameObject root, string anchorName, Color color, float intensity, float range)
        {
            var anchor = FindDeep(root.transform, anchorName);
            if (anchor == null) { Debug.LogWarning("[Env] no anchor " + anchorName); return; }
            var go = new GameObject("Lamp_" + anchorName.Replace("Anchor_", ""));
            go.transform.SetParent(anchor, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .75f;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static GameObject BuildSimple(string fbxPath, string name, bool colliders, string dir = null)
        {
            dir ??= Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            string prefabPath = $"{dir}/{name}.prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (source == null) throw new FileNotFoundException(fbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.name = name;
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            RebindMaterials(instance);
            if (colliders)
            {
                int count = 0;
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                    var mc = filter.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = filter.sharedMesh;
                    count++;
                }
                Debug.Log($"[Env] {name}: {count} mesh colliders");
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath, out bool ok);
            Object.DestroyImmediate(instance);
            if (!ok) throw new IOException("prefab save failed: " + prefabPath);
            return prefab;
        }

        static void RebindMaterials(GameObject root)
        {
            var report = new HashSet<string>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var target = Resolve(slots[i] != null ? slots[i].name : null);
                    if (target == null) continue;
                    slots[i] = target;
                }
                renderer.sharedMaterials = slots;
                report.Add(renderer.name);
            }
            Debug.Log($"[Env] materials rebound on {report.Count} renderers under {root.name}");
        }

        // ------------------------------------------------------------------ demo scene

        static void BuildDemoScene(GameObject house, GameObject chimney, GameObject bay, GameObject rack,
                                   GameObject drain, GameObject road, GameObject pew, GameObject candle,
                                   GameObject lectern)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Demo_Ground";
            ground.transform.localScale = new Vector3(12, 1, 12);
            var groundMat = new Material(MaterialFor("Env_Stone_Paving"));
            groundMat.SetTextureScale("_BaseMap", new Vector2(90f, 90f));
            groundMat.SetTextureScale("_BumpMap", new Vector2(90f, 90f));
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            var sun = new GameObject("Demo_Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(.74f, .73f, .70f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            // rake the +Z facades from the upper left so the street side is not in shade
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-.42f, -.60f, -.68f));
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.38f, .42f, .48f);
            RenderSettings.ambientEquatorColor = new Color(.26f, .28f, .31f);
            RenderSettings.ambientGroundColor = new Color(.11f, .11f, .12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .0045f;
            RenderSettings.fogColor = new Color(.42f, .46f, .50f);
            var sky = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.skybox = sky;

            var volumeGo = new GameObject("Demo_Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            EnsureFolder("Assets/Art/Environment/EnvKit");
            AssetDatabase.CreateAsset(profile, "Assets/Art/Environment/EnvKit/EnvDemo_Profile.asset");
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>();
            color.contrast.Override(6f);
            color.saturation.Override(-6f);
            color.postExposure.Override(.55f);
            volume.sharedProfile = profile;

            // Blender +Y (house front) maps to Unity -Z, so the facade sits on z = 0 facing +Z.
            Place(house, "AntonyHouse", Vector3.zero, 0);
            Place(drain, "DrainSet", new Vector3(-4.42f, 0, .02f), 0);
            Place(road, "RoadModule_1", new Vector3(-2.3f, .02f, 4.2f), 90);
            Place(road, "RoadModule_2", new Vector3(1.7f, .02f, 4.2f), 90);
            Place(road, "RoadModule_3", new Vector3(-6.3f, .02f, 4.2f), 90);
            // two bays share a wall line so the pair reads as one factory elevation,
            // the stack and pipe rack stand in the yard behind it
            Place(bay, "FactoryBay_1", new Vector3(19.4f, 0, 2), 0);
            Place(bay, "FactoryBay_2", new Vector3(25.8f, 0, 2), 0);
            Place(chimney, "ChimneyStack", new Vector3(16.2f, 0, 8.4f), 0);
            Place(rack, "PipeRack", new Vector3(22.6f, 0, 7.4f), 0);
            // church furnishing sample: nave row + reading stand
            for (int i = 0; i < 4; i++)
                Place(pew, "Pew_" + i, new Vector3(-12, 0, -1.4f + i * 1.35f), 0);
            Place(candle, "CandleStand", new Vector3(-13.6f, 0, 3.0f), 0);
            Place(lectern, "Lectern", new Vector3(-10.2f, 0, 3.2f), 205f);

            var cam = new GameObject("Demo_Camera");
            var camera = cam.AddComponent<Camera>();
            camera.fieldOfView = 52f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 400f;
            cam.transform.position = new Vector3(-1.1f, 1.7f, 10.5f);
            cam.transform.LookAt(new Vector3(-1.9f, 3.4f, 0));
            var data = cam.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;

            EnsureFolder("Assets/MVD/Scenes/Examples");
            if (!EditorSceneManager.SaveScene(scene, DemoScene))
                throw new IOException("demo scene save failed");
            Debug.Log("ENV_DEMO_SCENE_OK " + DemoScene);
        }

        static void Place(GameObject prefab, string name, Vector3 position, float yaw)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = name;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0, yaw, 0);
            instance.isStatic = true;
        }

        // ------------------------------------------------------------------ bounds probe

        [MenuItem("Tools/Group 9/Env Assets/Report House Outliers")]
        public static void ReportHouseOutliers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HouseDir + "/AntonyHouse.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = Vector3.zero;
            var list = new List<(string name, Bounds b)>();
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                list.Add((r.name + " [" + r.GetType().Name + "]", r.bounds));
            list.Sort((a, b) => b.b.size.magnitude.CompareTo(a.b.size.magnitude));
            for (int i = 0; i < Math.Min(12, list.Count); i++)
                Debug.Log($"OUTLIER {list[i].name} size={list[i].b.size.ToString("F2")} center={list[i].b.center.ToString("F2")}");
            var under = instance.transform.Find("AudioAnchor_Living");
            if (under != null) Debug.Log($"OUTLIER audioanchor local={under.localPosition.ToString("F3")} lossy={under.lossyScale.ToString("F3")}");
            Object.DestroyImmediate(instance);
            Debug.Log("ENV_BOUNDS_OK");
        }

        [MenuItem("Tools/Group 9/Env Assets/Report Prefab Bounds")]
        public static void ReportBounds()
        {
            var paths = new[]
            {
                HouseDir + "/AntonyHouse.prefab", IndDir + "/ChimneyStack.prefab", IndDir + "/FactoryBay.prefab",
                IndDir + "/PipeRack.prefab", IndDir + "/DrainSet.prefab", IndDir + "/RoadModule.prefab",
                ChurchDir + "/ChurchPew.prefab", ChurchDir + "/CandleStand.prefab", ChurchDir + "/Lectern.prefab"
            };
            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { Debug.Log("BOUNDS_MISSING " + path); continue; }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                var bounds = new Bounds();
                bool first = true;
                foreach (var r in renderers)
                {
                    if (first) { bounds = r.bounds; first = false; }
                    else bounds.Encapsulate(r.bounds);
                }
                Debug.Log($"BOUNDS {prefab.name} min={bounds.min.ToString("F2")} max={bounds.max.ToString("F2")} size={bounds.size.ToString("F2")}");
                Object.DestroyImmediate(instance);
            }
            Debug.Log("ENV_BOUNDS_OK");
        }

        // ------------------------------------------------------------------ capture

        struct Pose { public string id; public Vector3 pos, look; public float fov; }

        static readonly Pose[] Poses =
        {
            new Pose { id = "01_house_from_street", pos = new Vector3(-1.0f, 1.62f, 12.5f), look = new Vector3(-1.9f, 3.6f, 0f), fov = 45 },
            new Pose { id = "02_house_door_detail", pos = new Vector3(-1.25f, 1.58f, 3.1f), look = new Vector3(-1.4f, 1.25f, 0f), fov = 50 },
            new Pose { id = "03_living_from_corner", pos = new Vector3(-.62f, 1.62f, -2.35f), look = new Vector3(-3.6f, 1.05f, -5.4f), fov = 64 },
            new Pose { id = "04_bedroom", pos = new Vector3(-.72f, 4.72f, -2.5f), look = new Vector3(-3.4f, 3.95f, -5.6f), fov = 62 },
            new Pose { id = "05_industrial_skyline", pos = new Vector3(-1.5f, 1.7f, 25f), look = new Vector3(17f, 7.6f, 4f), fov = 50 },
            new Pose { id = "06_church_furniture", pos = new Vector3(-15.2f, 1.6f, 5.2f), look = new Vector3(-11.6f, .75f, -1.2f), fov = 54 }
        };

        [MenuItem("Tools/Group 9/Env Assets/Demo Capture (Batch Only)")]
        public static void Capture()
        {
            try
            {
                string round = Arg("-round", Environment.GetEnvironmentVariable("ENV_CAPTURE_ROUND") ?? "manual");
                bool toDeliverables = Array.IndexOf(Environment.GetCommandLineArgs(), "-deliverable") >= 0;
                var scene = EditorSceneManager.OpenScene(DemoScene);
                var folder = Path.GetFullPath(Path.Combine(Application.dataPath,
                    "../../Deliverables/Media/EnvAssets/" + round));
                if (!toDeliverables)
                    folder = Path.GetFullPath(Path.Combine(Application.dataPath,
                        "../Logs/VisualAudit/EnvAssets/" + round));
                Directory.CreateDirectory(folder);
                string manifest = $"Env assets {round}; Unity {Application.unityVersion}; {SystemInfo.graphicsDeviceType}; URP; EditMode second render per pose; 1600x900; eye height 1.6m";
                File.WriteAllText(Path.Combine(folder, "manifest.txt"), manifest);
                foreach (var pose in Poses)
                {
                    var cam = new GameObject("CaptureCamera");
                    var camera = cam.AddComponent<Camera>();
                    camera.enabled = false;
                    camera.fieldOfView = pose.fov;
                    camera.nearClipPlane = .05f;
                    camera.farClipPlane = 400f;
                    cam.transform.position = pose.pos;
                    cam.transform.LookAt(pose.look);
                    var extra = cam.AddComponent<UniversalAdditionalCameraData>();
                    extra.renderPostProcessing = true;
                    var rt = new RenderTexture(1600, 900, 24) { name = "Env_RT" };
                    camera.targetTexture = rt;
                    var active = RenderTexture.active;
                    var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    try
                    {
                        camera.Render();
                        camera.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes(Path.Combine(folder, pose.id + ".png"), tex.EncodeToPNG());
                        File.AppendAllText(Path.Combine(folder, "manifest.txt"),
                            $"\n{pose.id}: pos={pose.pos.ToString("F2", CultureInfo.InvariantCulture)} -> {pose.look.ToString("F2", CultureInfo.InvariantCulture)} fov={pose.fov}");
                    }
                    finally
                    {
                        RenderTexture.active = active;
                        Object.DestroyImmediate(tex);
                        camera.targetTexture = null;
                        Object.DestroyImmediate(rt);
                        Object.DestroyImmediate(cam);
                    }
                }
                Debug.Log("ENV_CAPTURE_OK " + folder);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static string Arg(string option, string fallback)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, option);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
