using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>五幕共用旧石、灰泥、木和帆布的表面尺度，各幕保留自己的光源和剧情重点。</summary>
    public static class P1FiveActFinishes
    {
        const string Art = TownMVDGenerator.Root + "Art/Materials/";
        const string Cloth = BlockGeometry.ArtPath + "Prefabs/Bookshop/AwningCloth.mat";

        [MenuItem("Tools/Group 9/P1/Five Act Finishes")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            Apply();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("五幕表面材质未能保存。");
        }

        [MenuItem("Tools/Group 9/P1/Hotel Finishes")]
        public static void RunHotel()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            Hotel(RequiredRoot("P0_HotelRoom"));
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("旅馆表面材质未能保存。");
        }

        internal static void Apply()
        {
            var hotel = RequiredRoot("P0_HotelRoom");
            var bar = RequiredRoot("P0_BasementBar");
            var monument = RequiredRoot("P0_Megastructure");
            var river = RequiredRoot("P1_Act45");
            Hotel(hotel);
            Street();
            Bar(bar);
            Monument(monument, river);
            Wetland(river);
            P1SpatialCoordination.Apply();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        static void Street()
        {
            var houses = RequiredRoot("GeneratedEnvironment");
            var trims = BVBuilder.Root("P1_UpperWindowDressing");
            var blind = Finish("UpperWindowBlind", Cloth, "#777365", .19f, Vector2.one);
            blind.SetTextureScale("_BaseMap", new Vector2(1.6f, 1.8f));
            blind.SetTextureScale("_BumpMap", new Vector2(1.6f, 1.8f));
            EditorUtility.SetDirty(blind);
            // 保留窗楣与层线的秩序，分别在书店和旅馆最靠边的一扇窗里加入不同关合程度。
            PlaceBlind(houses.Find("Bookshop"), trims, "BookshopSideBlind", true, .53f, blind);
            PlaceBlind(houses.Find("Hotel"), trims, "HotelSideBlind", true, .62f, blind);
        }

        static void PlaceBlind(Transform house, Transform parent, string name, bool left, float drop, Material cloth)
        {
            MeshRenderer target = null;
            foreach (var renderer in house.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.name != "WindowGlass" || renderer.bounds.center.y < 4f) continue;
                if (target == null || (left ? renderer.bounds.center.x < target.bounds.center.x : renderer.bounds.center.x > target.bounds.center.x))
                    target = renderer;
            }
            if (target == null) throw new InvalidOperationException("未找到临街上层窗 " + house.name);
            var bounds = target.bounds;
            float height = bounds.size.y * drop;
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            bool sash = house.name == "Hotel";
            float z = sash ? bounds.min.z + .031f : bounds.min.z - .012f;
            group.position = new Vector3(bounds.center.x, bounds.max.y - height / 2f - .015f, z);
            BVBuilder.Box("RollerBlind", new Vector3(bounds.size.x - .085f, height, .014f), group.position,
                cloth, group, collision: false);
            BVBuilder.Box("BlindHem", new Vector3(bounds.size.x - .08f, .026f, .022f),
                group.position + Vector3.down * (height / 2f - .012f), cloth, group, collision: false);
        }

        static void Hotel(Transform room)
        {
            var paper = HotelWallpaper();
            var plaster = HotelCeiling();
            foreach (Transform part in room)
                if (part.name.StartsWith("Wall", StringComparison.Ordinal)) Set(part, paper);
            Set(room.Find("Ceiling"), plaster);
            Set(room.Find("Floor"), Finish("HotelBoards", Art + "P1_Night_FacadeTimber.mat", "#706253", .20f, new Vector2(3f, 2f)));
            var (joinery, linens, blanket, padded) = HotelMaterials();
            var lining = HotelWainscot();
            P1HotelFurnishings.Apply(room, linens, blanket, padded, joinery, lining, paper);
        }

        internal static void Bar(Transform hall)
        {
            var stone = Finish("BarMasonry", Art + "P1_Night_FacadeDrip.mat", "#68635B", .23f, new Vector2(4f, 2f));
            var boards = Finish("BarBoards", Art + "P1_Night_FacadeTimber.mat", "#746151", .16f, new Vector2(5f, 4f));
            var joinery = Finish("BarJoinery", Art + "P1_Night_FacadeTimber.mat", "#775E48", .29f, new Vector2(1.5f, 1f));
            foreach (Transform part in hall)
            {
                string name = part.name;
                if (name.StartsWith("Wall", StringComparison.Ordinal) ||
                    (name.StartsWith("Stair", StringComparison.Ordinal) && !name.StartsWith("StairGuard", StringComparison.Ordinal)) ||
                    name.StartsWith("Ceiling", StringComparison.Ordinal) || name == "DoorHeader")
                    Set(part, stone);
                else if (name == "Floor") Set(part, boards);
                else if (name == "Counter" || name.StartsWith("Table", StringComparison.Ordinal)) Set(part, joinery);
            }

            P1TavernInterior.Place(hall, joinery, Vector3.zero, P1TavernInterior.V03Cubemap);
            // 反射必须在大气/雾配好之后烘：本方法由 P1Batch 在 ⑥ P1AtmosphereSetup 之后调用，时序成立。
            P1TavernInterior.BakeReflection(hall, P1TavernInterior.V03Cubemap);
        }

        static void Monument(Transform monument, Transform surroundings)
        {
            var concrete = Finish("MonumentConcrete", Art + "P1_Night_FacadePlaster.mat", "#707775", .24f, new Vector2(3f, 2f));
            concrete.SetTextureScale("_BaseMap", new Vector2(9f, 3f));
            concrete.SetTextureScale("_BumpMap", new Vector2(9f, 3f));
            EditorUtility.SetDirty(concrete);
            foreach (string name in new[] { "SaucerHall", "CoreColumn", "DoorHall" }) Set(monument.Find(name), concrete);
            foreach (Transform part in surroundings)
                if (part.name.StartsWith("Haunch", StringComparison.Ordinal)) Set(part, concrete);

            var wetStone = Finish("PilgrimSetts", "Assets/Art/PBR/ambientCG/Generated/PavingStones006_Auto.mat",
                "#656967", .40f, new Vector2(1.8f, 3.2f));
            foreach (Transform part in monument)
                if (part.name.StartsWith("Path", StringComparison.Ordinal)) Set(part, wetStone);
        }

        static void Wetland(Transform river)
        {
            var source = RequiredMaterial(Art + "P1_Emi_SilWindow.mat");
            const string path = Art + "P1_Finish_WetlandWindow.mat";
            var window = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (window == null)
            {
                window = new Material(source) { name = "P1_Finish_WetlandWindow" };
                window.SetColor("_EmissionColor", source.GetColor("_EmissionColor") * .72f);
                AssetDatabase.CreateAsset(window, path);
            }
            Set(river.Find("P1_SilWindow_A"), window);
            Set(river.Find("P1_SilWindow_B"), window);
            river.Find("P1_SilWindow_Light").GetComponent<Light>().intensity = 105f;
            // 让近岸保留体积，同时把远处的高反差方块藏进雾中。
            RenderSettings.fogDensity = .014f;
        }

        /// <summary>旅馆共用的表面材质组（地板/细木/床品/毯子/床头软垫）。按名缓存，V03 与 LayoutB
        /// 拿到的是同一批资产——两间房的布料颜色、木色由同一处维护（#9）。</summary>
        /// <summary>旅馆墙面：植物纹墙纸（贴图 HotelBotanicalWallpaper.png，暖米色带凹凸）。
        /// V03 与 LayoutB 共用同一份资产；墙纸是房间「有生活痕迹」的主要来源（#9）。</summary>
        internal static Material HotelWallpaper()
        {
            var paper = Finish("HotelWallpaper", Art + "P1_Night_FacadePlaster.mat", "#C1B8A0", .08f, new Vector2(13f, 10f));
            // 贴图与颜色每次都重设（幂等），与原 V03 Hotel() 写法一致。
            paper.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "HotelBotanicalWallpaper.png"));
            if (paper.GetTexture("_BaseMap") == null) throw new System.IO.FileNotFoundException(Art + "HotelBotanicalWallpaper.png");
            paper.SetFloat("_BumpScale", .16f);
            paper.SetTextureScale("_BaseMap", new Vector2(13f, 10f));
            paper.SetTextureScale("_BumpMap", new Vector2(13f, 10f));
            paper.color = new Color32(193, 184, 160, 255);
            EditorUtility.SetDirty(paper);
            return paper;
        }

        /// <summary>旅馆天花板：灰泥。V03 与 LayoutB 共用。</summary>
        internal static Material HotelCeiling() =>
            Finish("HotelPlaster", Art + "P1_Night_FacadePlaster.mat", "#817B6F", .13f, new Vector2(2.2f, 1.4f));

        /// <summary>旅馆护墙板木色。V03 与 LayoutB 共用。</summary>
        internal static Material HotelWainscot() =>
            Finish("HotelWainscot", Art + "P1_Night_FacadeTimber.mat", "#82745C", .17f, new Vector2(3f, 1f));

        internal static (Material joinery, Material linens, Material blanket, Material padded) HotelMaterials()
        {
            var joinery = Finish("HotelJoinery", Art + "P1_Night_FacadeTimber.mat", "#6A5948", .30f, Vector2.one);
            var linens = Finish("HotelLinen", Cloth, "#9F9784", .09f, new Vector2(1.6f, 1.3f));
            var blanket = Finish("HotelBlanket", Cloth, "#545C59", .12f, Vector2.one);
            var padded = Finish("HotelHeadboard", Cloth, "#7E6B50", .11f, Vector2.one);
            // 布料颜色每次都重设（幂等），与原 V03 Hotel() 写法一致——材质被删后重建也能恢复。
            linens.color = new Color32(198, 181, 147, 255);
            blanket.color = new Color32(136, 77, 58, 255);
            EditorUtility.SetDirty(linens);
            EditorUtility.SetDirty(blanket);
            return (joinery, linens, blanket, padded);
        }

        internal static Material Finish(string name, string sourcePath, string tint, float smoothness, Vector2 tiling)
        {
            string path = Art + $"P1_Finish_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(RequiredMaterial(sourcePath)) { name = "P1_Finish_" + name };
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                throw new InvalidOperationException("材质路径冲突 " + path);
            AssetDatabase.CreateAsset(material, path);
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            material.SetTextureScale("_BaseMap", tiling);
            material.SetTextureScale("_BumpMap", tiling);
            return material;
        }

        static Transform RequiredRoot(string name)
        {
            var root = GameObject.Find(name);
            if (root == null) throw new InvalidOperationException("缺少五幕场景对象 " + name);
            return root.transform;
        }

        static Material RequiredMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) throw new FileNotFoundException(path);
            return material;
        }

        static void Set(Transform part, Material material)
        {
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
