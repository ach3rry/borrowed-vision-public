using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 全场景美术升级与 CC0 Poly Haven 高精度资产复用：
    /// 在 P1AlphaStory 之后执行，将下载的 7 套高精度 FBX 模型与 2 套 PBR 材质
    /// 落位到酒馆、教堂、维修工位与安东尼住宅，并补充酒馆横梁与教堂哥特肋拱。
    /// </summary>
    public static class P1FullArtUpgrade
    {
        public const string RootName = "AlphaArtUpgrade";
        const string PropsDir = "Assets/Art/Props/PolyHaven/";
        const string PbrDir = "Assets/Art/PBR/PolyHaven/";

        public static void Apply(Scene scene)
        {
            var previous = GameObject.Find(RootName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous);

            var root = new GameObject(RootName);
            UpgradeStreetAndGround(root.transform);
            UpgradeLightingAndAtmosphere();
            UpgradeTavern(root.transform);
            UpgradeChurch(root.transform);
            UpgradeHomes(root.transform);
            UpgradeIvanMaterial();
            Debug.Log("[FullArtUpgrade] FULL_ART_UPGRADE_DONE");
        }

        static void UpgradeStreetAndGround(Transform parent)
        {
            var group = new GameObject("Town_P0_Overhaul").transform;
            group.SetParent(parent, false);

            var cobble = CreateOrUpdatePbrMat("Assets/Art/Props/RoomKit/Tavern/TownCobblestone.mat", "TownCobblestone",
                PbrDir + "cobblestone_pavement/", "cobblestone_pavement_diff_1k.jpg", "cobblestone_pavement_nor_gl_1k.jpg",
                new Vector2(18f, 18f), 0.24f, 0.9f, new Color(.78f, .79f, .80f));
            var flagstone = CreateOrUpdatePbrMat("Assets/Art/Props/RoomKit/Tavern/TownFlagstone.mat", "TownFlagstone",
                PbrDir + "monastery_stone_floor/", "monastery_stone_floor_diff_1k.jpg", "monastery_stone_floor_nor_gl_1k.jpg",
                new Vector2(14f, 14f), 0.22f, 0.85f, new Color(.74f, .75f, .74f));
            var brick = CreateOrUpdatePbrMat("Assets/Art/Props/RoomKit/Tavern/TownPerimeterBrick.mat", "TownPerimeterBrick",
                PbrDir + "brick_wall_07/", "brick_wall_07_diff_1k.jpg", "brick_wall_07_nor_gl_1k.jpg",
                new Vector2(10f, 3f), 0.18f, 0.85f, new Color(.72f, .68f, .65f));
            var slateRoof = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TownSlateRoof", color = new Color(.22f, .24f, .27f) };
            slateRoof.SetFloat("_Smoothness", .25f);

            // T10（V3 包）：移除按名称前缀（Road_/Ground_/Berm_）覆盖材质的旧逻辑——
            // 它会盖掉 P1TownLayoutB 按语义 SurfaceKind 赋的材质，且 Square 等命名不覆盖导致铺面不统一。
            // 材质唯一归属是地面生成器；本升级阶段不再触碰正式铺装。
            var layoutB = GameObject.Find("LayoutB");
            if (layoutB != null && !Application.isPlaying)
            {
                // 天空体块仍由本阶段负责（远景围合），不涉及铺装。
            }

            // 连续维多利亚背景天际线与围合（遮蔽四周地图边界）
            void SkylineBlock(string name, Vector3 pos, Vector3 size, float yaw)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = name;
                body.transform.SetParent(group, false);
                body.transform.SetPositionAndRotation(pos + Vector3.up * (size.y * .5f), Quaternion.Euler(0, yaw, 0));
                body.transform.localScale = size;
                UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().sharedMaterial = brick;

                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = name + "_Roof";
                roof.transform.SetParent(group, false);
                roof.transform.SetPositionAndRotation(pos + Vector3.up * (size.y + .75f), Quaternion.Euler(0, yaw, 0));
                roof.transform.localScale = new Vector3(size.x + .4f, 1.5f, size.z + .4f);
                UnityEngine.Object.DestroyImmediate(roof.GetComponent<Collider>());
                roof.GetComponent<Renderer>().sharedMaterial = slateRoof;
            }

            for (int i = 0; i < 6; i++)
                SkylineBlock("Skyline_S_" + i, new Vector3(-34f + i * 18f, 0f, -24f), new Vector3(15f, 8.5f + (i % 3) * 2.2f, 8f), 0f);
            for (int i = 0; i < 5; i++)
                SkylineBlock("Skyline_N_" + i, new Vector3(-28f + i * 20f, 0f, 58f), new Vector3(16f, 10f + (i % 2) * 3.0f, 9f), 0f);
            ClearChurchBackdrop(group);
            for (int i = 0; i < 4; i++)
                SkylineBlock("Skyline_W_" + i, new Vector3(-42f, 0f, -12f + i * 19f), new Vector3(10f, 9f + (i % 2) * 2.5f, 15f), 0f);
            for (int i = 0; i < 4; i++)
                SkylineBlock("Skyline_E_" + i, new Vector3(68f, 0f, -8f + i * 19f), new Vector3(10f, 9.5f + (i % 3) * 2.0f, 15f), 0f);

        }

        internal static void ClearChurchBackdrop(Transform street)
        {
            // 留出内室后墙和背景楼之间的间距，也包含屋檐厚度。
            foreach (var name in new[] { "Skyline_N_3", "Skyline_N_3_Roof" })
            {
                var part = street.Find(name);
                var position = part.localPosition;
                position.z = ChurchStep12Layout.Entrance.z + ChurchStep12Layout.RearZ + 4.7f + 2f;
                part.localPosition = position;
            }
        }

        static void UpgradeLightingAndAtmosphere()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.46f, .50f, .55f);
            RenderSettings.ambientEquatorColor = new Color(.34f, .37f, .40f);
            RenderSettings.ambientGroundColor = new Color(.19f, .20f, .22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.35f, .39f, .43f);
            RenderSettings.fogDensity = 0.0085f;
        }

        static Material CreateOrUpdatePbrMat(string matPath, string name, string dir, string diffName, string normName,
            Vector2 tiling, float smoothness, float bumpScale, Color tint)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            WirePbr(mat, dir, diffName, normName, tiling, smoothness, bumpScale);
            mat.SetColor("_BaseColor", tint);
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing == null) AssetDatabase.CreateAsset(mat, matPath);
            else { EditorUtility.CopySerialized(mat, existing); mat = existing; EditorUtility.SetDirty(mat); }
            return mat;
        }

        static void UpgradeTavern(Transform parent)
        {
            // 1. 皮革卡座升级为暗红真皮 PBR（leather_red_02），酒馆木地板接入 old_wood_floor
            var leather = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Props/RoomKit/Tavern/TavernLeather.mat");
            if (leather != null)
            {
                WirePbr(leather, PbrDir + "leather_red_02/", "leather_red_02_diff_1k.jpg", "leather_red_02_nor_gl_1k.jpg",
                    new Vector2(2f, 2f), 0.36f, 0.75f);
                leather.SetColor("_BaseColor", new Color(.34f, .10f, .09f));
                EditorUtility.SetDirty(leather);
            }
            var oak = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Props/RoomKit/Tavern/TavernOak.mat");
            if (oak != null)
            {
                WirePbr(oak, PbrDir + "old_wood_floor/", "old_wood_floor_diff_1k.jpg", "old_wood_floor_nor_gl_1k.jpg",
                    new Vector2(3f, 3f), 0.30f, 0.75f);
            }

            var ivan = GameObject.Find("Anchor_Ivan");
            if (ivan == null) return;
            Vector3 o = ivan.transform.position;
            var group = new GameObject("Tavern_CC0_Upgrades").transform;
            group.SetParent(parent, false);

            // 3. 酒馆砖石承重柱与粗木横梁（打破低矮平顶与盒状大厅）
            var plasterBrick = CreateOrUpdatePbrMat("Assets/Art/Props/RoomKit/Tavern/TavernVaultBrick.mat", "TavernVaultBrick",
                PbrDir + "rough_plaster_brick_04/", "rough_plaster_brick_04_diff_1k.jpg", "rough_plaster_brick_04_nor_gl_1k.jpg",
                new Vector2(2f, 3f), 0.18f, 0.90f, new Color(.78f, .74f, .70f));
            for (int i = 0; i < 4; i++)
            {
                float z = -3.6f + i * 1.65f;
                if (oak != null)
                {
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    beam.name = "TavernVaultBeam_" + i;
                    beam.transform.SetParent(group, false);
                    beam.transform.position = o + new Vector3(-.3f, 2.52f, z);
                    // 原来 6.8m 通长梁从 x≈8.9 伸到 15.7，直接横穿酒馆梯井；
                    // 收到东侧厅内，左端落在梯井墙外（x≈10.9）。
                    beam.transform.localScale = new Vector3(4.8f, 0.22f, 0.24f);
                    UnityEngine.Object.DestroyImmediate(beam.GetComponent<Collider>());
                    beam.GetComponent<Renderer>().sharedMaterial = oak;
                }
                if (i == 0 || i == 3)
                {
                    var pier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pier.name = "TavernMasonryPier_" + i;
                    pier.transform.SetParent(group, false);
                    pier.transform.position = o + new Vector3(1.72f, 1.30f, z);
                    pier.transform.localScale = new Vector3(0.42f, 2.60f, 0.42f);
                    UnityEngine.Object.DestroyImmediate(pier.GetComponent<Collider>());
                    pier.GetComponent<Renderer>().sharedMaterial = plasterBrick;
                }
            }
        }

        static void UpgradeChurch(Transform parent)
        {
            var church = GameObject.Find("Alpha_ChurchNave");
            if (church == null) return;
            if (church.transform.Find(ChurchStep12Layout.ArchitectureName)) return;
            var group = new GameObject("Church_CC0_Upgrades").transform;
            group.SetParent(parent, false);

            // 1. 教堂地面接入 Poly Haven monastery_stone_floor PBR 贴图
            var stoneMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ChurchMonasteryStone" };
            WirePbr(stoneMat, PbrDir + "monastery_stone_floor/", "monastery_stone_floor_diff_1k.jpg",
                "monastery_stone_floor_nor_gl_1k.jpg", new Vector2(6f, 10f), 0.28f, 0.85f);
            string matPath = "Assets/Art/Props/RoomKit/Tavern/ChurchMonasteryStone.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing == null) AssetDatabase.CreateAsset(stoneMat, matPath);
            else { EditorUtility.CopySerialized(stoneMat, existing); stoneMat = existing; EditorUtility.SetDirty(stoneMat); }

            foreach (var r in church.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0)
                    r.sharedMaterial = stoneMat;
            }

            // 2. 祭坛与内室摆放真实黄铜烛台（brass_candleholders）与烫金圣经
            var altar = FindChild(church.transform, "Anchor_Altar");
            if (altar != null)
            {
                PlaceProp(group, "brass_candleholders", altar.position + new Vector3(-0.75f, 1.05f, 0.1f), 0f, 1.15f);
                PlaceProp(group, "brass_candleholders", altar.position + new Vector3(0.75f, 1.05f, 0.1f), 180f, 1.15f);
                PlaceHeroBible(group, altar.position + new Vector3(0f, 1.07f, -0.08f), 12f);
            }
            var inner = FindChild(church.transform, "Anchor_InnerRoom");
            if (inner != null)
                PlaceProp(group, "brass_candleholders", inner.position + new Vector3(1.4f, 0f, 0.8f), 35f, 1.35f);

            FinishChurchApproach(church.transform, group);
        }

        internal static void FinishChurchApproach(Transform church, Transform upgrades)
        {
            if (church.Find(ChurchStep12Layout.ArchitectureName)) return;
            // 旧装饰斜梁的两端都没有接触墙、柱或顶棚。
            foreach (var part in upgrades.Cast<Transform>().Where(part =>
                         part.name.StartsWith("GothicRib_", StringComparison.Ordinal)).ToArray())
                UnityEngine.Object.DestroyImmediate(part.gameObject);

            foreach (var (name, intensity) in new[]
            {
                ("Porch_Lamp", 1.75f), ("Light_Entry", 2.35f),
                ("Light_W1", 3.05f), ("Light_E1", 2.85f), ("Light_Chancel", 1.65f)
            })
            {
                var lamp = FindChild(church, name).GetComponent<Light>();
                lamp.intensity = intensity;
                PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            }
        }

        static void UpgradeHomes(Transform parent)
        {
            // 仅保留稳稳落桌/落地的点缀，避免超出桌面边缘或与既有家具重叠浮空
            var group = new GameObject("Homes_CC0_Upgrades").transform;
            group.SetParent(parent, false);
            if (DeskBooksPose(out var at, out var surface, out var rotation))
            {
                var books = PlaceProp(group, "book_encyclopedia_set_01", at, rotation.eulerAngles.y, 0.80f);
                if (books != null) SitDeskBooks(books.transform, at, surface, rotation);
            }
        }

        /// <summary>
        /// 书桌上的书组：坐在卷帘书桌桌面的右半边（积木盒右边），书脊朝玩家。
        /// 不能按 Anchor_Desk 加固定高度摆：那个锚点在桌前的站位，书组会悬在桌沿外的半空。位置和高度都从实例上量。
        /// </summary>
        static bool DeskBooksPose(out Vector3 at, out float surface, out Quaternion rotation)
        {
            at = Vector3.zero;
            surface = 0f;
            rotation = Quaternion.identity;
            var house = GameObject.Find("Alpha_AnthonyHouse");
            var box = house != null ? FindChild(house.transform, "Alpha_ProjectionBox") : null;
            var desk = house != null ? FindChild(house.transform, "desk roll-top-desk") : null;
            if (box == null || desk == null) return false;
            // 书桌实例自转 180°：forward 朝玩家，玩家看过去的右手边是 -right。
            Vector3 forward = Vector3.ProjectOnPlane(desk.forward, Vector3.up).normalized;
            Vector3 right = -Vector3.ProjectOnPlane(desk.right, Vector3.up).normalized;
            // 模型原点在书排的一端（书排沿模型 -x 铺开）：原点放在右端，整排才落在盒子右边的桌面上。
            at = box.position + right * .65f + forward * .05f;
            Physics.SyncTransforms();
            var slab = house.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c => c.name == "Desk base");
            if (slab != null) surface = slab.bounds.max.y;
            else if (Physics.Raycast(at + Vector3.up * .3f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore))
                surface = hit.point.y;
            else
                return false;
            rotation = Quaternion.LookRotation(-forward, Vector3.up) * Quaternion.Euler(0f, 7f, 0f);
            return true;
        }

        static void SitDeskBooks(Transform books, Vector3 at, float surface, Quaternion rotation)
        {
            books.SetPositionAndRotation(at, rotation);
            Physics.SyncTransforms();
            var renderers = books.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException(books.name + " 没有可渲染的部件。");
            books.position += Vector3.up * (surface + .0005f - renderers.Min(r => r.bounds.min.y));
        }

        /// <summary>已经建好的 Town 场景里把书组挪回桌面，不重跑整场美术升级。</summary>
        [MenuItem("Tools/Group 9/Town/安东尼书桌上的书归位")]
        public static void RefitDeskBooks()
        {
            const string scenePath = "Assets/MVD/Scenes/Town.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var group = GameObject.Find(RootName + "/Homes_CC0_Upgrades");
            var books = group != null ? FindChild(group.transform, "CC0_book_encyclopedia_set_01") : null;
            if (books == null) throw new InvalidOperationException("Town 场景里找不到安东尼住宅的书组 " + RootName + "/Homes_CC0_Upgrades。");
            if (!DeskBooksPose(out var at, out var surface, out var rotation))
                throw new InvalidOperationException("量不到安东尼书桌的桌面，书组无法归位。");
            SitDeskBooks(books, at, surface, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(books);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("保存失败 " + scenePath);
            Debug.Log("[FullArtUpgrade] DESK_BOOKS_REFIT " + books.position.ToString("F4") + " surface " + surface.ToString("F4")
                + " yaw " + rotation.eulerAngles.y.ToString("F1"));
        }

        static void UpgradeIvanMaterial()
        {
            var body = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Characters/Ivan/Materials/Ivan_Body.mat");
            if (body != null) { body.SetFloat("_Smoothness", 0.36f); EditorUtility.SetDirty(body); }
            var eyes = AssetDatabase.LoadAssetAtPath<Material>("Assets/MVD/Characters/Ivan/Materials/Ivan_high-poly.mat");
            if (eyes != null) { eyes.SetFloat("_Smoothness", 0.92f); EditorUtility.SetDirty(eyes); }
        }

        static GameObject PlaceProp(Transform parent, string assetId, Vector3 worldPos, float yaw, float scale)
        {
            string fbxPath = PropsDir + assetId + "/" + assetId + ".fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null)
            {
                Debug.LogWarning("[FullArtUpgrade] 缺少 PolyHaven 模型：" + fbxPath);
                return null;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = "CC0_" + assetId;
            inst.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            inst.transform.localScale = Vector3.one * scale;
            foreach (var col in inst.GetComponentsInChildren<Collider>())
                UnityEngine.Object.DestroyImmediate(col);
            return inst;
        }

        static void WirePbr(Material mat, string dir, string diffName, string normName, Vector2 tiling, float smoothness, float bumpScale)
        {
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + diffName);
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", tiling);
                mat.SetColor("_BaseColor", Color.white);
            }
            string normPath = dir + normName;
            if (AssetImporter.GetAtPath(normPath) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        static void PlaceHeroBible(Transform parent, Vector3 pos, float yaw)
        {
            const string dir = "Assets/Art/Props/HeroBooks/";
            var mat = CreateOrUpdatePbrMat(dir + "HeroBible.mat", "HeroBible", dir,
                "Bible_Cover_Base.png", "Bible_Cover_Normal.png", Vector2.one, 0.72f, 1.0f, Color.white);
            var mg = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "Bible_Cover_MetallicGloss.png");
            if (mg != null)
            {
                mat.SetTexture("_MetallicGlossMap", mg);
                mat.SetFloat("_Metallic", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                EditorUtility.SetDirty(mat);
            }
            var book = GameObject.CreatePrimitive(PrimitiveType.Cube);
            book.name = "Hero_GoldFoil_Bible";
            book.transform.SetParent(parent, false);
            book.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            book.transform.localScale = new Vector3(0.24f, 0.055f, 0.32f);
            UnityEngine.Object.DestroyImmediate(book.GetComponent<Collider>());
            book.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
