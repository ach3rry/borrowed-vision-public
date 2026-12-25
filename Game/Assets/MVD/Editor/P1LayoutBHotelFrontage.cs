using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class P1LayoutBHotelFrontage
    {
        const string Folder = "Assets/Art/Props/StreetKit/HotelFrontage/";
        const string PrefabPath = Folder + "HotelFrontage.prefab";
        const string LampFbx = "Assets/Art/Props/PolyHaven/street_lamp_01/street_lamp_01_1k.fbx";

        [MenuItem("Tools/Group 9/P1/LayoutB Update Hotel Frontage")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            BakePrefab();
            Apply(GameObject.Find(BVBuilder.RootName + "/LayoutB").transform);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("无法保存 LayoutB 旅馆沿街立面。");
            Debug.Log("[LayoutBHotelFrontage] Scene saved.");
        }

        static void BakePrefab()
        {
            var brick = Masonry("HotelBrick", "GableBrick");
            var stone = Masonry("HotelStone", "DressedStone");
            var zinc = Zinc();
            var setts = LocalMaterial("HotelSetts", Require<Material>("Assets/Art/PBR/ambientCG/Generated/PavingStones006_Auto.mat"));
            setts.color = new Color32(138, 132, 121, 255);
            setts.SetFloat("_Smoothness", .33f);
            EditorUtility.SetDirty(setts);
            var root = new GameObject("HotelFrontage");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(Folder + "HotelFrontage.fbx"), root.transform);
                // FBX 导入后正面朝 +Z。转回街侧 -Z，同时恢复门洞在窗户左侧的位置。
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    string material = renderer.sharedMaterial.name;
                    renderer.sharedMaterial = material switch
                    {
                        "Brick" => brick,
                        "Stone" => stone,
                        "Zinc" => zinc,
                        "Iron" => AgedIron(),
                        "Joinery" => Street("Joinery"),
                        "Plaster" => Require<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Finish_HotelPlaster.mat"),
                        "Setts" => setts,
                        _ => throw new InvalidOperationException("旅馆立面材质槽无法识别：" + material),
                    };
                }

                var dormer = P1StreetKitSwap.Place(root.transform, "dormer", new Vector3(-3.1f, 10.03f, 2.12f));
                var chimney = P1StreetKitSwap.Place(root.transform, "chimney", new Vector3(3.68f, 10.76f, 3.58f));
                foreach (var kit in new[] { dormer, chimney })
                foreach (var renderer in kit.GetComponentsInChildren<MeshRenderer>())
                {
                    if (renderer.sharedMaterial == Street("RoofIron")) renderer.sharedMaterial = zinc;
                    if (renderer.sharedMaterial == Street("GableBrick")) renderer.sharedMaterial = brick;
                    if (renderer.sharedMaterial == Street("DressedStone")) renderer.sharedMaterial = stone;
                }
                var spandrel = FindPart(model, "GEO-Entrance spandrel").bounds;
                var sill = FindPart(model, "GEO-Drip sill").bounds;
                if (Mathf.Abs(spandrel.center.x + 1f) > .03f || Mathf.Abs(spandrel.min.y - 3.2f) > .03f ||
                    sill.min.z > -.30f || Mathf.Abs(sill.max.y - 4.151f) > .03f)
                    throw new InvalidOperationException($"旅馆立面的导入坐标不符合门窗洞口。门楣 {spandrel}，窗台 {sill}");
                if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)) throw new IOException("无法保存旅馆沿街立面 Prefab。");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        internal static void Apply(Transform layout)
        {
            // 门宽 1.20 m、上窗宽 1.60 m。两处相邻洞口共用的墙段仅留在门楣和窗台之间。
            var wall = layout.Find("Hotel_S_A").GetComponent<MeshRenderer>().sharedMaterial;
            SetWallPiece(layout, "Hotel_S_B", new Vector3(.4f, .95f, .3f), new Vector3(-10.6f, 3.675f, -2.5f), wall);
            SetWallPiece(layout, "Hotel_S_DoorHeader", new Vector3(.8f, 5.8f, .3f), new Vector3(-11.2f, 6.1f, -2.5f), wall);
            var previous = layout.Find("HotelFrontage");
            if (!previous)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(PrefabPath), layout);
                instance.transform.localPosition = new Vector3(-10f, 0f, -2.65f);
            }

            var pole = layout.Find("Lamp_HotelDoor_Pole");
            var fixture = layout.Find("Hotel door street lantern");
            if (!fixture)
            {
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(Require<GameObject>(LampFbx), layout);
                lamp.name = "Hotel door street lantern";
                fixture = lamp.transform;
                var raw = P1RoomAssets.Bounds(lamp);
                fixture.localScale *= 3.43f / raw.size.y;
                var resized = P1RoomAssets.Bounds(lamp);
                float ground = TownClockSquareBuilder.VisibleGroundY(new Vector3(pole.position.x, 0f, pole.position.z), fixture);
                if (float.IsNaN(ground)) ground = 0f;
                fixture.position += new Vector3(pole.position.x - resized.center.x, ground - resized.min.y, pole.position.z - resized.center.z);
            }
            if (!P1Fenestration.TryGetSwapLampBulb(fixture, out var bulb))
                throw new InvalidOperationException("旅馆入口路灯没有找到灯泡锚点。");
            P1Fenestration.SetSwapLampMaterials(fixture, LanternGlass(), AgedIron());
            pole.GetComponent<MeshRenderer>().enabled = false;
            pole.GetComponent<Collider>().enabled = false;
            foreach (var part in fixture.GetComponentsInChildren<MeshFilter>())
            {
                var collider = part.GetComponent<MeshCollider>();
                if (!collider) collider = part.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = part.sharedMesh;
            }
            layout.Find("Lamp_HotelDoor_Head").gameObject.SetActive(false);
            var light = layout.Find("Lamp_HotelDoor_Light").GetComponent<Light>();
            light.transform.position = bulb + new Vector3(-.17f, -.16f, -.12f);
            light.color = new Color32(224, 186, 142, 255);
            light.range = 7.2f;
            light.intensity = 2.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = .56f;
        }

        static void SetWallPiece(Transform layout, string name, Vector3 size, Vector3 position, Material material)
        {
            var part = layout.Find(name);
            if (!part)
            {
                BVBuilder.Box(name, size, position, material, layout);
                return;
            }
            part.localScale = size;
            part.position = position;
        }

        static Material Masonry(string name, string original)
        {
            string maskPath = Folder + name + "Mask.png";
            var importer = AssetImporter.GetAtPath(maskPath) as TextureImporter;
            if (!importer) throw new FileNotFoundException(maskPath);
            if (importer.sRGBTexture || importer.alphaIsTransparency || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var texture = Require<Texture2D>(maskPath);
            var material = LocalMaterial(name, Street(original));
            material.SetTexture("_MetallicGlossMap", texture);
            material.SetTexture("_OcclusionMap", texture);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", name == "HotelStone" ? .47f : 1f);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_OcclusionStrength", .65f);
            material.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Zinc()
        {
            const string path = Folder + "HotelZinc.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "HotelZinc" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = new Color32(164, 177, 181, 255);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", .48f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material LanternGlass()
        {
            var material = LocalMaterial("HotelLanternGlass", Require<Material>("Assets/Art/PBR/Proc/Proc_LayoutB_Bulb.mat"));
            material.color = new Color32(96, 76, 58, 255);
            material.SetColor("_EmissionColor", new Color(.86f, .64f, .39f) * .50f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material LocalMaterial(string name, Material original)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(original) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static MeshRenderer FindPart(GameObject model, string name) =>
            Array.Find(model.GetComponentsInChildren<MeshRenderer>(), renderer => renderer.name == name)
            ?? throw new InvalidOperationException("旅馆立面缺件：" + name);

        static Material Street(string name) =>
            Require<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Street_" + name + ".mat");

        static Material AgedIron() =>
            Require<Material>(TownMVDGenerator.Root + "Art/Materials/P1_Coord_StreetAgedIron.mat");

        static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException(path);
    }
}
