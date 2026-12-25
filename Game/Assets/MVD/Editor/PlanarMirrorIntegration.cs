using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 给维修师住宅洗手镜换上独立平面反射镜片。
    /// 镜框保留原材质；只替换第二个材质槽（Mirror.mat），并把组件挂在同一 Renderer 上。
    /// </summary>
    public static class PlanarMirrorIntegration
    {
        const string ShaderPath = "Assets/MVD/Shaders/PlanarMirror.shader";
        const string MaterialPath = "Assets/MVD/Materials/PlanarMirror.mat";
        const string PrefabPath = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";
        const string MirrorName = "Washstand wall mirror";

        [MenuItem("Tools/Group 9/Art/Apply Planar Mirror")]
        public static void Apply()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new FileNotFoundException("缺少平面反射 Shader。", ShaderPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "PlanarMirror" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader) material.shader = shader;

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var mirror = root.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(renderer => renderer.name == MirrorName);
                if (mirror == null) throw new InvalidOperationException("找不到 " + MirrorName);
                var materials = mirror.sharedMaterials;
                if (materials.Length < 2)
                    throw new InvalidOperationException(MirrorName + " 需要镜框和镜片两个材质槽。");
                materials[1] = material;
                mirror.sharedMaterials = materials;
                var reflection = mirror.GetComponent<PlanarReflectionSurface>() ??
                                 mirror.gameObject.AddComponent<PlanarReflectionSurface>();
                reflection.Configure(null, mirror, mirror.transform, 1);
                EditorUtility.SetDirty(reflection);
                if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                    throw new IOException("无法保存维修师住宅 Prefab。");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[PlanarMirror] MIRROR_APPLIED");
        }
    }
}
