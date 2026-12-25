using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 壁炉与铁件质感 pass：按名字把 Metal013 铁料 / BurntWood 木料贴图材质应用到壁炉区域的
    /// 铁架、柴火、钢琴铸铁件；另附 Z-fighting 扫描（重叠包围盒 + 共面法线的渲染器对，只报告不改动）。
    /// </summary>
    public static class HearthQualityPass
    {
        const string IronMat = "Assets/Art/PBR/ambientCG/Metal013/M_Iron_Grate.mat";
        const string WoodMat = "Assets/MVD/MechanicHomeLab/PlanCFurnishings/M_BurntWood_Realistic.mat";

        // REV-07：显式部件表——只按精确名（渲染器自身或其直接父级）匹配，不做全局祖先链扫描。
        // 柴火扫描网格的真名是 tkvmbanva_LOD0_TIER0_00x（挂在 Firewood scan A/B 下）。
        static readonly string[] WoodParentNames = { "Firewood scan A", "Firewood scan B", "Charred wood A", "Charred wood B", "BurntWood" };
        static readonly string[] WoodRendererNames = { "tkvmbanva_LOD0_TIER0_000", "tkvmbanva_LOD0_TIER0_001", "tkvmbanva_LOD0_TIER0_002", "tkvmbanva_LOD0_TIER0_003" };
        static readonly string[] IronExactNames = { "Fire tools", "Andiron", "Grate", "grate", "Iron", "iron", "Fire grate" };

        [MenuItem("Tools/Group 9/QA/壁炉质感: 应用铁架/柴火材质")]
        public static void Apply()
        {
            var iron = EnsureIron();
            var wood = EnsureWood();

            // 范围 = 各火焰控制器包围盒外扩 2m；没有火焰的地方一律不碰。
            var zones = Object.FindObjectsByType<ProceduralFire.ProceduralFireController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(f => { var b = f.GetComponent<Renderer>() != null ? f.GetComponent<Renderer>().bounds : new Bounds(f.transform.position, Vector3.one); b.Expand(4f); return b; })
                .ToList();

            int ironN = 0, woodN = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!zones.Any(z => z.Intersects(r.bounds))) continue;
                string n = r.gameObject.name;
                string p = r.transform.parent != null ? r.transform.parent.gameObject.name : "";
                if (WoodRendererNames.Contains(n) || WoodParentNames.Contains(p) || WoodParentNames.Contains(n))
                {
                    r.sharedMaterial = wood; woodN++;
                }
                else if (IronExactNames.Contains(n) || IronExactNames.Contains(p))
                {
                    r.sharedMaterial = iron; ironN++;
                }
            }
            Debug.Log($"[质感] 铁件 {ironN} 个、柴火 {woodN} 个已应用（显式部件表+火焰包围盒范围）。");
        }

        static Material EnsureIron()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(IronMat);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Iron_Grate" };
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/PBR/ambientCG/Metal013/Metal013_4K-JPG_Color_1k.jpg");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/PBR/ambientCG/Metal013/Metal013_4K-JPG_NormalGL_1k.jpg");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", .52f);
            AssetDatabase.CreateAsset(m, IronMat);
            return m;
        }

        static Material EnsureWood()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(WoodMat);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_BurntWood_Realistic" };
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MVD/MechanicHomeLab/PlanCFurnishings/WoodTex/Burnt_Firewood_Pack_tkvmbanva_Raw_8K_BaseColor_2k.jpg");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MVD/MechanicHomeLab/PlanCFurnishings/WoodTex/Burnt_Firewood_Pack_tkvmbanva_Raw_8K_Normal_2k.jpg");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", .34f);
            AssetDatabase.CreateAsset(m, WoodMat);
            return m;
        }

        [MenuItem("Tools/Group 9/QA/Z-Fighting 扫描（当前场景）")]
        public static void ScanZFighting()
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToList();
            var report = new List<string>();
            for (int i = 0; i < renderers.Count; i++)
            {
                var bi = renderers[i].bounds;
                for (int j = i + 1; j < renderers.Count; j++)
                {
                    var bj = renderers[j].bounds;
                    if (!bi.Intersects(bj)) continue;
                    var ni = renderers[i].transform.forward;
                    var nj = renderers[j].transform.forward;
                    // 共面候选：法线近平行 + 包围盒沿法线方向厚度重叠极小。
                    if (Vector3.Angle(ni, nj) > 4f && Vector3.Angle(ni, -nj) > 4f) continue;
                    float di = Vector3.Dot(bi.center - bj.center, ni);
                    float overlap = Mathf.Min(bi.extents.magnitude, bj.extents.magnitude);
                    float separation = Mathf.Abs(di);
                    if (separation < 0.004f && bi.size.y < 3f && bj.size.y < 3f)
                        report.Add($"{renderers[i].name}  ↔  {renderers[j].name}  (间距 {separation * 1000f:F1}mm)");
                }
            }
            if (report.Count == 0) Debug.Log("[Z-Fight] 未发现疑似共面重叠对（按包围盒+法线启发式）。");
            else Debug.Log($"[Z-Fight] {report.Count} 组疑似 z-fighting：\n" + string.Join("\n", report.Take(40)));
        }
    }
}
