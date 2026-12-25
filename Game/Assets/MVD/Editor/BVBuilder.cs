using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// P0 五幕场景的公共构建工具。
    /// 约定：所有手工脚本构建物挂在世界根 <see cref="RootName"/>("ArtOverrides") 下，
    /// 与生成器的 GeneratedTown / GeneratedEnvironment 平行，再生成时受保护（见总文档 §7.2）。
    /// 材质统一走 <see cref="PbrMat"/>：程序化、幂等、资产化，六色宪法的唯一入口。
    /// </summary>
    public static class BVBuilder
    {
        public const string RootName = "ArtOverrides";
        private const string ProcMatDir = "Assets/Art/PBR/Proc";
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        /// <summary>取或建世界根下的子容器；已存在时清空其子物体（幂等重建）。
        /// 语义是"这个容器归本针所有、整个重来"——不要对共享容器（如 P0）使用。</summary>
        public static Transform Root(string child)
        {
            var rootGo = GameObject.Find(RootName);
            if (rootGo == null) rootGo = new GameObject(RootName);
            var found = rootGo.transform.Find(child);
            if (found != null)
            {
                for (int i = found.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(found.GetChild(i).gameObject);
                return found;
            }
            var c = new GameObject(child).transform;
            c.SetParent(rootGo.transform, false);
            return c;
        }

        /// <summary>取或建共享容器，**不清空**已有内容。Box / PointLight 的默认父节点用它——
        /// 2026-11-25 修（P0 #2）：此前默认走 Root("P0")，其清空语义会销毁上一个无 parent 调用
        /// 刚创建的物件（金匙酒馆四盏灯只剩最后一盏即此因）。多个针共享 P0，绝不能隐式清空。</summary>
        public static Transform GetRoot(string child)
        {
            var rootGo = GameObject.Find(RootName);
            if (rootGo == null) rootGo = new GameObject(RootName);
            var found = rootGo.transform.Find(child);
            if (found != null) return found;
            var c = new GameObject(child).transform;
            c.SetParent(rootGo.transform, false);
            return c;
        }

        /// <summary>程序化 PBR 材质（幂等：同名同参数复用同一资产）。颜色走六色宪法 HEX。</summary>
        public static Material PbrMat(string hex, float smoothness)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
            if (!AssetDatabase.IsValidFolder("Assets/Art/PBR")) AssetDatabase.CreateFolder("Assets/Art", "PBR");
            if (!AssetDatabase.IsValidFolder(ProcMatDir)) AssetDatabase.CreateFolder("Assets/Art/PBR", "Proc");
            var path = $"{ProcMatDir}/Proc_{hex.TrimStart('#')}_{smoothness:F2}.mat";
            Material m;
            if (MatCache.TryGetValue(path, out var cached) && cached != null) return cached;
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (ColorUtility.TryParseHtmlString(hex, out var c)) m.color = c;
                m.SetFloat("_Smoothness", smoothness);
                AssetDatabase.CreateAsset(m, path);
            }
            MatCache[path] = m;
            return m;
        }

        /// <summary>立方体构建件：确定性命名、PBR 材质、默认挂共享 P0 容器（不清空）。</summary>
        public static GameObject Box(string name, Vector3 size, Vector3 pos, Material mat,
                                     Transform parent = null, float rotY = 0f, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.localScale = size;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent != null ? parent : GetRoot("P0"), true);
            return go;
        }

        /// <summary>点光源：默认 BakedOnly 保性能，realtime=true 才进实时光预算（每幕 ≤6 盏）。
        /// parent 可显式指定容器；默认挂共享 P0 容器（不清空——此前每次调用都会销毁上一盏灯）。</summary>
        public static Light PointLight(string name, Vector3 pos, string hex, float range, float intensity,
                                       bool realtime = false, Transform parent = null)
        {
            var go = new GameObject(name);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            if (ColorUtility.TryParseHtmlString(hex, out var c)) l.color = c;
            l.lightmapBakeType = realtime ? LightmapBakeType.Realtime : LightmapBakeType.Baked;
            go.transform.position = pos;
            go.transform.SetParent(parent != null ? parent : GetRoot("P0"), true);
            return l;
        }
    }
}
