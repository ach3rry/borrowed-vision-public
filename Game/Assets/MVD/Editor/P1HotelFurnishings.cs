using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Group9.MVD.Editor
{
    static class P1HotelFurnishings
    {
        const string Props = "Assets/Art/Props/PolyHaven/";
        const string Materials = TownMVDGenerator.Root + "Art/Materials/";
        const uint WindowBounceLayer = 1u << 1;
        const uint BedsideLightLayer = 1u << 2;
        const float WindowBounceRange = 4.6f;
        const float WindowBounceIntensity = 4.4f;

        [MenuItem("Tools/Group 9/P1/Rebalance Hotel Window Bounce")]
        public static void RebalanceWindowBounce()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            var room = GameObject.Find("ArtOverrides/P0_HotelRoom");
            var furniture = GameObject.Find("ArtOverrides/P1_HotelFurnishings");
            var bounce = furniture?.transform.Find("CoolWindowBounce")?.GetComponent<Light>();
            if (room == null || furniture == null || bounce == null)
                throw new InvalidOperationException("无法找到旅馆室内或窗边补光，请先生成旅馆表面和家具。");
            FitWindowOpening(furniture.transform.Find("InteriorSashWindow"),
                Asset<Material>(Materials + "P1_Finish_HotelJoinery.mat"));
            ConfigureWindowBounce(room.transform, furniture.transform, bounce);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存旅馆窗边补光。");
            Debug.Log("[P1HotelFurnishings] 旅馆窗边补光已保存。");
        }

        static void ConfigureWindowBounce(Transform room, Transform furniture, Light bounce)
        {
            bounce.transform.position = new Vector3(-37.65f, 5.25f, -18.15f);
            bounce.range = WindowBounceRange;
            bounce.intensity = WindowBounceIntensity;
            bounce.GetUniversalAdditionalLightData().renderingLayers = WindowBounceLayer;
            room.Find("WarmLamp").GetComponent<Light>().GetUniversalAdditionalLightData().renderingLayers = BedsideLightLayer;
            var exterior = furniture.Find("InteriorSashWindow/HotelWindowExterior");
            foreach (var renderer in room.GetComponentsInChildren<Renderer>(true))
                if (!renderer.name.StartsWith("Stair", StringComparison.Ordinal))
                    SetRoomLightLayers(renderer, WindowBounceLayer | BedsideLightLayer);
            foreach (var renderer in furniture.GetComponentsInChildren<Renderer>(true))
            {
                // 室内点光源应落在可见的室内构件上。窗外代理依靠原有环境光。
                if (renderer.transform.IsChildOf(exterior))
                    SetRoomLightLayers(renderer, 0);
                else if (renderer.name is "GEO-UpperGlass" or "GEO-LowerGlass")
                    SetRoomLightLayers(renderer, WindowBounceLayer);
                else
                    SetRoomLightLayers(renderer, WindowBounceLayer | BedsideLightLayer);
            }
        }

        static void SetRoomLightLayers(Renderer renderer, uint roomLayers)
        {
            renderer.renderingLayerMask = (renderer.renderingLayerMask & ~(WindowBounceLayer | BedsideLightLayer)) | roomLayers;
            if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        internal static void Apply(Transform room, Material linens, Material blanket, Material padded,
            Material joinery, Material lining, Material wallpaper)
        {
            var furniture = BVBuilder.Root("P1_HotelFurnishings");
            float floor = room.Find("Floor").GetComponent<MeshRenderer>().bounds.max.y;
            var bedProxy = room.Find("Bed");
            var bedFoot = new Vector3(bedProxy.position.x, floor, bedProxy.position.z);
            var frame = DressBed(furniture, bedFoot, linens, blanket, padded);
            bedProxy.GetComponent<MeshRenderer>().enabled = false;
            bedProxy.position = bedFoot + Vector3.up * .32f;
            bedProxy.localScale = new Vector3(BoundsOf(frame).size.x, .64f, 1.10f);

            var standProxy = room.Find("Nightstand");
            var standFoot = new Vector3(standProxy.position.x, floor, standProxy.position.z);
            var stand = Place(furniture, "BedsideTable", "side_table_01", standFoot, 90f, 1f, "#856D58");
            standProxy.GetComponent<MeshRenderer>().enabled = false;
            float standTop = BoundsOf(stand).max.y;
            var lampFoot = new Vector3(standFoot.x - .065f, standTop, standFoot.z + .055f);
            Place(furniture, "BedsideOilLamp", "vintage_oil_lamp", lampFoot, 0f, .77f, "#77604A");
            Place(furniture, "BedsideAlarmClock", "alarm_clock_01",
                new Vector3(standFoot.x + .106f, standTop, standFoot.z - .105f), 72f, .9f, "#A29B8D");
            P1RoomAssets.Place(furniture, "hotel_book", new Vector3(standFoot.x + .13f, standTop - .31f, standFoot.z), -7f);
            var lamp = room.Find("WarmLamp").GetComponent<Light>();
            lamp.transform.position = lampFoot + new Vector3(.09f, .22f, .05f);
            lamp.intensity = 3.0f;
            lamp.range = 3.7f;

            DressWindow(room, furniture, wallpaper, joinery);
            var windowBounce = new GameObject("CoolWindowBounce").AddComponent<Light>();
            windowBounce.transform.SetParent(furniture, false);
            windowBounce.type = LightType.Point;
            windowBounce.color = new Color32(167, 177, 182, 255);
            windowBounce.lightmapBakeType = LightmapBakeType.Realtime;

            var suitcaseFoot = new Vector3(-37.68f, floor, -19.36f);
            var suitcase = Place(furniture, "GuestSuitcase", "vintage_suitcase", suitcaseFoot, 13f, .92f, "#847C69");
            var suitcaseProxy = room.Find("Suitcase");
            suitcaseProxy.GetComponent<MeshRenderer>().enabled = false;
            var luggageBounds = BoundsOf(suitcase);
            suitcaseProxy.SetPositionAndRotation(luggageBounds.center, Quaternion.identity);
            suitcaseProxy.localScale = luggageBounds.size;

            DressWalls(furniture, joinery, lining);
            var rug = Finish("HotelRunner", Materials + "P1_Finish_HotelBlanket.mat", "#786C56", .07f);
            rug.SetTextureScale("_BaseMap", new Vector2(3.8f, 1.3f));
            rug.SetTextureScale("_BumpMap", new Vector2(3.8f, 1.3f));
            EditorUtility.SetDirty(rug);
            BVBuilder.Box("BedsideRunner", new Vector3(1.45f, .014f, .69f), new Vector3(-38.23f, floor + .009f, -17.87f),
                rug, furniture, rotY: -3f, collision: false);
            for (int i = 0; i < 14; i++)
                foreach (float side in new[] { -1f, 1f })
                    BVBuilder.Box("RunnerFringe", new Vector3(.006f, .003f, .055f),
                        new Vector3(-38.89f + i * .10f, floor + .007f, -17.87f + side * .365f),
                        linens, furniture, rotY: -3f, collision: false);
            var photoFrame = room.Find("PhotoFrame");
            photoFrame.GetComponent<MeshRenderer>().sharedMaterial = joinery;
            SetPhotoPrint(furniture, photoFrame.position, linens);
            ConfigureWindowBounce(room, furniture, windowBounce);
        }

        static void DressWindow(Transform room, Transform furniture, Material wallpaper, Material joinery)
        {
            var window = room.Find("Window");
            // 原碰撞保留，玻璃由可独立编辑的上下窗扇承担。
            window.GetComponent<MeshRenderer>().enabled = false;
            var trim = new GameObject("InteriorSashWindow").transform;
            trim.SetParent(furniture, false);
            trim.position = new Vector3(-38f, 5.17f, -16.035f);
            BVBuilder.Box("WindowSillInfill", new Vector3(1.62f, .70f, .15f), trim.position + new Vector3(0, -1.25f, .05f),
                wallpaper, trim);
            BVBuilder.Box("WindowHeadInfill", new Vector3(1.62f, 1.10f, .15f), trim.position + new Vector3(0, 1.45f, .05f),
                wallpaper, trim);
            BVBuilder.Box("Sill", new Vector3(1.76f, .075f, .28f), trim.position + Vector3.down * .855f,
                joinery, trim, collision: false);
            P1WindowAssets.PlaceInterior(trim);

            // 室外浅窗匣只提供可读的前后关系，不绑定主街另一地点的真实建筑。
            var exterior = new GameObject("HotelWindowExterior").transform;
            exterior.SetParent(trim, false);
            var night = BVBuilder.PbrMat("#282B2B", .06f);
            var distant = BVBuilder.PbrMat("#202423", .10f);
            var mortar = BVBuilder.PbrMat("#363B37", .12f);
            BVBuilder.Box("DistantSky", new Vector3(1.80f, 1.98f, .018f), trim.position + new Vector3(0, 0, .73f),
                night, exterior, collision: false);
            BVBuilder.Box("OppositeRoof", new Vector3(1.24f, .30f, .035f),
                trim.position + new Vector3(-.24f, -.60f, .61f), distant, exterior, collision: false);
            BVBuilder.Box("OppositeChimney", new Vector3(.14f, .37f, .055f),
                trim.position + new Vector3(-.49f, -.34f, .58f), distant, exterior, collision: false);
            BVBuilder.Box("DistantLedge", new Vector3(1.40f, .025f, .025f),
                trim.position + new Vector3(-.12f, -.43f, .56f), mortar, exterior, collision: false);
            FitWindowOpening(trim, joinery);
        }

        static void FitWindowOpening(Transform trim, Material joinery)
        {
            var lining = trim.Find("OpeningLining");
            if (lining == null)
            {
                lining = new GameObject("OpeningLining").transform;
                lining.SetParent(trim, false);
                foreach (float side in new[] { -1f, 1f })
                    BVBuilder.Box(side < 0 ? "LeftReturn" : "RightReturn", new Vector3(.082f, 1.73f, .40f),
                        lining.TransformPoint(new Vector3(side * .798f, 0f, .15f)), joinery, lining, collision: false);
                BVBuilder.Box("HeadReturn", new Vector3(1.66f, .062f, .40f),
                    lining.TransformPoint(new Vector3(0f, .85f, .15f)), joinery, lining, collision: false);
                BVBuilder.Box("SillReturn", new Vector3(1.66f, .062f, .40f),
                    lining.TransformPoint(new Vector3(0f, -.85f, .15f)), joinery, lining, collision: false);
            }
            var exterior = trim.Find("HotelWindowExterior");
            var sky = exterior.Find("DistantSky");
            sky.localPosition = new Vector3(0f, .06f, 1.04f);
            sky.localScale = new Vector3(2.70f, 2.40f, .018f);
            exterior.Find("OppositeRoof").localPosition = new Vector3(-.24f, -.56f, .77f);
            exterior.Find("OppositeChimney").localPosition = new Vector3(-.49f, -.30f, .72f);
            exterior.Find("DistantLedge").localPosition = new Vector3(-.12f, -.40f, .68f);
        }

        static void DressWalls(Transform furniture, Material joinery, Material lining)
        {
            // origin.y 传 V03 地板高度 3.6：Lining 内部高度全部相对 origin.y，这样 LayoutB 传自己的地板高度即可复用。
            const float floor = 3.6f;
            Lining("WestWainscot", new Vector3(-40.35f, floor, -18f), 3.70f, 90f, 5, furniture, joinery, lining);
            Lining("SouthWainscot", new Vector3(-37.96f, floor, -19.85f), 4.72f, 0f, 6, furniture, joinery, lining);
            Lining("NorthWainscot", new Vector3(-38f, floor, -16.16f), 4.70f, 0f, 6, furniture, joinery, lining);
        }

        /// <summary>一面墙的护墙板：一排凸面板 + 竖梃 + 三道横档（最上一道是挂镜线）。
        /// origin 为该面墙内表面上、地板高度处的中点（世界坐标）；yaw 为板的朝向。
        /// 所有高度相对 origin.y（地板），V03 与 LayoutB 共用（#9）。</summary>
        internal static void Lining(string name, Vector3 origin, float width, float yaw, int panels,
            Transform parent, Material wood, Material lining)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.SetPositionAndRotation(origin, Quaternion.Euler(0f, yaw, 0f));
            float bay = width / panels;
            for (int i = 0; i < panels; i++)
            {
                float x = (i + .5f) * bay - width / 2f;
                BVBuilder.Box("RaisedPanel", new Vector3(bay - .047f, .61f, .035f),
                    group.TransformPoint(new Vector3(x, .35f, 0f)), lining, group, rotY: yaw, collision: false);
            }
            for (int i = 0; i <= panels; i++)
            {
                float x = i * bay - width / 2f;
                BVBuilder.Box("Stile", new Vector3(.055f, .61f, .055f),
                    group.TransformPoint(new Vector3(x, .35f, 0f)), wood, group, rotY: yaw, collision: false);
            }
            foreach (float y in new[] { .05f, .68f, 2.58f })
                BVBuilder.Box("Rail", new Vector3(width, .076f, .085f), group.TransformPoint(Vector3.up * y),
                    wood, group, rotY: yaw, collision: false);
        }

        /// <summary>整张床：旧铁床架 + 床品（床垫/毯子/床头软垫）+ 独立枕头。bedFoot 为床的底面中心
        /// （世界坐标），床头朝西（-x），床长沿 x 约 2m、宽沿 z 约 1.1m。V03 与 LayoutB 共用（#9）。
        /// 返回床架；调用方负责隐藏自己的床代理并把碰撞对到返回值的包围盒。</summary>
        internal static GameObject DressBed(Transform parent, Vector3 bedFoot, Material linens, Material blanket, Material padded)
        {
            var frame = Place(parent, "OldIronBedFrame", "old_bed_frame", bedFoot, 90f, 1f, "#908C82");
            var covers = Nest(parent, "Assets/Art/Props/StreetKit/hotel_bedding.fbx", "HotelBedding");
            var bedRenderers = covers.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in bedRenderers)
                r.sharedMaterial = r.name switch
                {
                    "GEO-Blanket" => blanket,
                    "GEO-HeadCushion" => padded,
                    _ => linens
                };
            var mattress = Array.Find(bedRenderers, r => r.name == "GEO-Mattress");
            var pillow = Array.Find(bedRenderers, r => r.name == "GEO-Pillow");
            // FBX 导入轴以实际渲染包围盒为准，床头在房间西侧。
            if (mattress.bounds.size.z > mattress.bounds.size.x)
                covers.transform.Rotate(0f, 90f, 0f, Space.World);
            if (pillow.bounds.center.x > mattress.bounds.center.x)
                covers.transform.Rotate(0f, 180f, 0f, Space.World);
            var mattressBounds = mattress.bounds;
            covers.transform.position += bedFoot + Vector3.up * .499f
                - new Vector3(mattressBounds.center.x, mattressBounds.min.y, mattressBounds.center.z);
            Vector3 originalPillowCenter = pillow.bounds.center;
            pillow.gameObject.SetActive(false);
            // 独立枕头已按 Unity 的向上轴导入。把底面压入床垫少许，避免转换模型旋转两次。
            P1RoomAssets.Place(parent, "hotel_pillow",
                new Vector3(originalPillowCenter.x, mattress.bounds.max.y - .025f, originalPillowCenter.z), surface: linens);
            return frame;
        }

        /// <summary>落一件旅馆摆件（PolyHaven 成品）。foot 为世界坐标落点（底面中心），yaw 为朝向。
        /// 无场景坐标假设——LayoutB 复用同一批资产与同一份 _Hotel.mat 材质缓存（#9）。</summary>
        internal static GameObject Place(Transform parent, string name, string id, Vector3 foot, float yaw, float scale, string tint)
        {
            string folder = Props + id + "/";
            var model = Nest(parent, folder + id + "_1k.fbx", name);
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.rotation;
            model.transform.localScale *= scale;
            var renderers = model.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                if (id == "vintage_suitcase" && renderer.name.StartsWith("vintage_suitcase_02", StringComparison.Ordinal))
                {
                    renderer.gameObject.SetActive(false);
                    continue;
                }
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i].name;
                    if (key.EndsWith("_glass", StringComparison.Ordinal))
                        slots[i] = Asset<Material>("Assets/Art/RainyTown/Materials/Glass_SmokyWindow.mat");
                    else if (key.EndsWith("_flame", StringComparison.Ordinal))
                        slots[i] = BVBuilder.PbrMat("#A1723F", .15f);
                    else
                        slots[i] = PropMaterial(folder, key, tint, id != "vintage_oil_lamp");
                }
                renderer.sharedMaterials = slots;
            }
            var bounds = BoundsOf(model);
            model.transform.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return model;
        }

        static Material PropMaterial(string folder, string key, string tint, bool textured)
        {
            string path = folder + key + "_Hotel.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = key + "_Hotel" };
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", .28f);
            if (textured)
            {
                string diffuse = TexturePath(folder, key, "diff");
                string normal = TexturePath(folder, key, "nor_gl");
                var importer = (TextureImporter)AssetImporter.GetAtPath(normal);
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                material.SetTexture("_BaseMap", Asset<Texture2D>(diffuse));
                material.SetTexture("_BumpMap", Asset<Texture2D>(normal));
                material.SetFloat("_BumpScale", .62f);
                material.EnableKeyword("_NORMALMAP");
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static string TexturePath(string folder, string key, string channel)
        {
            string[] textures = Directory.GetFiles(folder + "textures", $"{key}_{channel}_1k.*");
            foreach (string texture in textures)
                if (!texture.EndsWith(".meta", StringComparison.Ordinal)) return texture.Replace('\\', '/');
            throw new FileNotFoundException($"缺少旅馆摆件贴图 {key}_{channel}_1k");
        }

        static void SetPhotoPrint(Transform parent, Vector3 position, Material paper)
        {
            const string path = Materials + "P1_Finish_HotelPhotoPrint.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("Universal Render Pipeline/Unlit");
            material.SetTexture("_BaseMap", Asset<Texture2D>(TownMVDGenerator.Root + "Immersion/Textures/OldBridgePhoto.png"));
            material.color = new Color32(213, 197, 171, 255);
            EditorUtility.SetDirty(material);
            BVBuilder.Box("BridgePhotoMount", new Vector3(.306f, .225f, .008f), position + Vector3.right * .020f,
                paper, parent, rotY: 90f, collision: false);
            BVBuilder.Box("BridgePhotoPrint", new Vector3(.262f, .160f, .008f), position + Vector3.right * .025f,
                material, parent, rotY: 90f, collision: false);
        }

        static GameObject Nest(Transform parent, string path, string name)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(path), parent);
            model.name = name;
            return model;
        }

        static Material Finish(string name, string sourcePath, string tint, float smoothness)
        {
            string path = Materials + "P1_Finish_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var source = Asset<Material>(sourcePath);
                material = new Material(source) { name = "P1_Finish_" + name };
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Bounds BoundsOf(GameObject obj)
        {
            var renderers = obj.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static T Asset<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException(path);
            return asset;
        }
    }
}
