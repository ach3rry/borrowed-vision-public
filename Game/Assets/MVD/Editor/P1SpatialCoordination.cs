using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    // 形体、接地与空气透视统一施工。玩法门洞和碰撞仍由原建筑负责。
    static class P1SpatialCoordination
    {
        const string Art = TownMVDGenerator.Root + "Art/Materials/";

        internal static void Apply()
        {
            Street();
            Monument();
            Wetland();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        static void Street()
        {
            var environment = GameObject.Find("GeneratedEnvironment").transform;
            var hotel = environment.Find("Hotel");
            var root = BVBuilder.Root("P1_ArchitecturalRhythm");
            var stone = Material("StreetQuoins", Art + "P1_Street_DressedStone.mat", "#72756E", .31f);
            var timber = Material("StreetJoinery", Art + "P1_Room_FurnitureWood.mat", "#82705A", .22f);
            var iron = Material("StreetAgedIron", Art + "P1_Street_RoofIron.mat", "#454C4B", .40f);
            float z = hotel.Find("RecessedDoor").position.z - .20f;

            // 檐口的三道退台只在原有屋顶轮廓内加阴影和层次，不抬高门洞。
            float roof = System.Array.Find(BlockLayout.Load().shops, b => b.id == "Hotel").height;
            for (int i = 0; i < 3; i++)
                BVBuilder.Box("HotelCornice", new Vector3(8.20f - i * .13f, .075f, .24f + i * .055f),
                    new Vector3(hotel.position.x, roof - .22f - i * .085f, z - i * .035f),
                    i == 1 ? timber : stone, root, collision: false);
            for (int i = 0; i < 6; i++)
                BVBuilder.Box("EaveDentil", new Vector3(.11f, .16f, .16f),
                    new Vector3(hotel.position.x - 3.38f + i * 1.35f, roof - .42f, z - .08f),
                    stone, root, collision: false);

            var plaque = new GameObject("HotelNumberPlaque").transform;
            plaque.SetParent(root, false);
            plaque.position = hotel.Find("RecessedDoor").position + new Vector3(1.13f, 1.73f, -.24f);
            BVBuilder.Box("EnamelNumber", new Vector3(.29f, .18f, .025f), plaque.position,
                iron, plaque, collision: false);
            var label = new GameObject("Number17");
            label.transform.SetParent(plaque, false);
            label.transform.localPosition = new Vector3(0f, 0f, -.018f);
            var text = label.AddComponent<TextMesh>();
            text.text = "17";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = .0038f;
            text.font = MVDHUD.GetFont();
            text.color = new Color32(191, 183, 160, 255);

            // 只在一侧加服务管线与电表，避免每栋都用完全相同的装饰模板。
            float serviceX = hotel.position.x - 3.57f;
            BVBuilder.Box("HotelServiceRiser", new Vector3(.062f, 5.75f, .075f),
                new Vector3(serviceX, 2.91f, z + .015f), iron, root, collision: false);
            for (int i = 0; i < 4; i++)
                BVBuilder.Box("RiserBracket", new Vector3(.17f, .045f, .12f),
                    new Vector3(serviceX, .65f + i * 1.52f, z - .015f), iron, root, collision: false);
            BVBuilder.Box("ServiceMeter", new Vector3(.25f, .37f, .15f),
                new Vector3(serviceX, 1.38f, z - .06f), timber, root, collision: false);
        }

        static void Monument()
        {
            var monument = GameObject.Find("P0_Megastructure").transform;
            var root = BVBuilder.Root("P1_MonumentDetails");
            var concrete = Material("MonumentEdges", Art + "P1_Finish_MonumentConcrete.mat", "#737B78", .32f);
            var dark = Material("MonumentSeals", Art + "P1_Finish_MonumentConcrete.mat", "#252D2D", .42f);
            var metal = Material("MonumentMetal", Art + "P1_Street_RoofIron.mat", "#515C59", .39f);
            for (int side = -1; side <= 1; side += 2)
            {
                BVBuilder.Box("ApproachButtress", new Vector3(.70f, 2.85f, 2.9f),
                    new Vector3(18f + side * 1.95f, 1.425f, 76.3f), concrete, root, collision: false);
                BVBuilder.Box("ButtressFoot", new Vector3(.95f, .36f, 3.3f),
                    new Vector3(18f + side * 1.95f, .18f, 76.3f), dark, root, collision: false);
            }
            BVBuilder.Box("DoorLintel", new Vector3(4.6f, .48f, 2.8f),
                new Vector3(18f, 3.15f, 76.3f), concrete, root, collision: false);
            for (int i = 0; i < 3; i++)
                BVBuilder.Box("DoorJambRebate", new Vector3(.14f, 2.75f, .16f),
                    new Vector3(17.05f + i * .95f, 1.38f, 74.83f), dark, root, collision: false);
            for (int i = 0; i < 4; i++)
                BVBuilder.Box("ApproachTread", new Vector3(3.1f, .065f + i * .02f, .40f),
                    new Vector3(18f, .055f + i * .012f, 73.1f + i * .42f), concrete, root, collision: false);
            foreach (float x in new[] { 15.3f, 20.7f })
            {
                BVBuilder.Box("PilgrimWaymarker", new Vector3(.21f, .85f, .24f),
                    new Vector3(x, .425f, 65f), concrete, root, collision: false);
                BVBuilder.Box("WaymarkerBand", new Vector3(.225f, .085f, .25f),
                    new Vector3(x, .70f, 65f), metal, root, collision: false);
            }
        }

        static void Wetland()
        {
            var town = GameObject.Find("P1_Act45").transform;
            var root = BVBuilder.Root("P1_ShoreDetails");
            var bank = Material("WetBank", Art + "P1_Finish_PilgrimSetts.mat", "#454B47", .49f);
            var stone = Material("WetStone", Art + "P1_Finish_PilgrimSetts.mat", "#606762", .53f);
            var random = new System.Random(240911);
            // 岸线是一串局部、低矮的泥坎和石块，保留大片静水与倒影。
            for (int i = 0; i < 15; i++)
            {
                float z = -23f + i * 3.15f;
                float x = 117.3f + 1.4f * Mathf.Sin(z * .28f);
                var mound = BVBuilder.Box("SoftBank", new Vector3(2.8f, .13f, 3.3f),
                    new Vector3(x, -.47f, z), bank, root,
                    rotY: (float)(random.NextDouble() * 15 - 7.5), collision: false);
                mound.name = "SoftBank_" + i;
                for (int j = 0; j < 2; j++)
                {
                    var pebble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    pebble.name = "BankStone_" + i + "_" + j;
                    UnityEngine.Object.DestroyImmediate(pebble.GetComponent<Collider>());
                    pebble.transform.SetParent(root, false);
                    pebble.transform.position = new Vector3(x + (float)random.NextDouble() * 1.3f - .65f,
                        -.44f, z + (float)random.NextDouble() * 2.0f - 1.0f);
                    pebble.transform.localScale = new Vector3(.28f + (float)random.NextDouble() * .35f,
                        .12f, .24f + (float)random.NextDouble() * .26f);
                    pebble.GetComponent<MeshRenderer>().sharedMaterial = stone;
                }
            }
            // 中景芦苇按小丛疏密组织，避免在倒影前重复同一距离的一排。
            var reeds = town.Find("P1_ReedClumps");
            for (int i = 0; i < reeds.childCount; i++)
            {
                var clump = reeds.GetChild(i);
                clump.localScale *= i % 4 == 0 ? .57f : .79f;
                clump.position += new Vector3((i % 3 - 1) * .22f, 0f, Mathf.Sin(i * 2.3f) * .33f);
            }
        }

        static Material Material(string name, string sourcePath, string tint, float smoothness)
        {
            string path = Art + "P1_Coord_" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
                if (source == null) throw new FileNotFoundException(sourcePath);
                material = new Material(source) { name = "P1_Coord_" + name };
                AssetDatabase.CreateAsset(material, path);
            }
            ColorUtility.TryParseHtmlString(tint, out var color);
            material.color = color;
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
