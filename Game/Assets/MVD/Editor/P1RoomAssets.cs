using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    // 每件家具的原点在脚底或悬挂点，场景代码只决定摆位，材质与几何可分别替换。
    static class P1RoomAssets
    {
        const string Models = "Assets/Art/Props/RoomKit/";
        const string Materials = TownMVDGenerator.Root + "Art/Materials/";

        internal static GameObject Place(Transform parent, string id, Vector3 foot, float yaw = 0, Material surface = null)
        {
            var model = Instantiate(parent, id);
            model.transform.rotation = Quaternion.Euler(0, yaw, 0) * model.transform.rotation;
            var bounds = Bounds(model);
            model.transform.position += foot - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (surface != null)
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    renderer.sharedMaterial = surface;
            return model;
        }

        static GameObject Instantiate(Transform parent, string id)
        {
            string path = Models + id + ".fbx";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (source == null) throw new FileNotFoundException(path);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            model.name = id;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = Surface(renderer.sharedMaterial.name);
            return model;
        }

        static Material Surface(string key)
        {
            string path = Materials + "P1_Room_" + key + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            if (key == "FurnitureWood")
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(Materials + "P1_Night_FacadeTimber.mat");
                if (source == null) throw new FileNotFoundException(Materials + "P1_Night_FacadeTimber.mat");
                material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                material.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                material.SetTextureScale("_BaseMap", new Vector2(1.4f, 1.4f));
                material.SetTextureScale("_BumpMap", new Vector2(1.4f, 1.4f));
                material.SetFloat("_BumpScale", .32f);
                material.EnableKeyword("_NORMALMAP");
            }
            Color color = key switch
            {
                "FurnitureWood" => new Color32(126, 108, 86, 255),
                "FurnitureIron" => new Color32(70, 78, 75, 255),
                "FurnitureBrass" => new Color32(126, 109, 76, 255),
                "FurnitureGlass" => new Color32(69, 86, 70, 255),
                "FurnitureCeramic" => new Color32(183, 166, 130, 255),
                "FurniturePaper" => new Color32(180, 167, 140, 255),
                "FurnitureLabel" => new Color32(149, 128, 90, 255),
                _ => throw new InvalidOperationException("未识别的室内家具材质 " + key)
            };
            material.color = color;
            material.SetFloat("_Smoothness", key == "FurnitureWood" ? .22f : .38f);
            material.SetFloat("_Metallic", key == "FurnitureIron" || key == "FurnitureBrass" ? 1f : 0f);
            if (key == "FurnitureGlass") material.SetFloat("_Smoothness", .67f);
            if (key == "FurniturePaper" || key == "FurnitureLabel") material.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Bounds Bounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) throw new InvalidOperationException(model.name + " 没有网格");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
    }
}
