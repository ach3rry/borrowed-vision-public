using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>R17M 贴花轮（审片"木棍感"处方 · AAA edge-decal 手法的确定性移植）。
    /// 纹理由 Tools/AssetPipeline/texgen_decals.py 程序化生成（Assets/MVD/Art/Decals/，seed 1717）。
    /// 手法：透明面片贴离表面 1-2cm，零新增灯、零碰撞；幂等（Root 清空重建）。
    /// 三类：edge_wear 锐边掉漆 / water_streak 檐下垂挂 / grime 墙脚污渍。</summary>
    public static class P1Decals
    {
        const string DecalDir = TownMVDGenerator.Root + "Art/Decals/";

        [MenuItem("Tools/Group 9/P1/Decals (R17M)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            Debug.Log("[P1Decals] " + Apply());
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("贴花轮未能保存场景。");
            Debug.Log($"[P1Decals] 场景已保存：{scene.path}");
        }

        public static string Apply()
        {
            var root = BVBuilder.Root("P1_Decals");
            int placed = 0;
            placed += EdgeWear(root);
            placed += WaterStreaks(root);
            placed += Grime(root);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"贴花完成：{placed} 处（边缘磨损/垂挂水渍/污渍）——零灯耗零碰撞。";
        }

        static Material Mat(string file, string name, float zTestBias = 0)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DecalDir + file);
            if (tex == null) throw new FileNotFoundException(DecalDir + file);
            var path = $"{TownMVDGenerator.Root}Art/Materials/P1_Decal_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "P1_Decal_" + name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1);                      // Transparent
            m.SetFloat("_Blend", 0);                        // Alpha
            m.SetColor("_BaseColor", Color.white);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>透明贴片面片：贴离表面 offset 厘米，法线朝外（+rotation 可调）。尺寸=世界米。</summary>
        static int Quad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector2 size, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = rot;
            q.transform.localScale = new Vector3(size.x, size.y, 1);
            q.GetComponent<MeshRenderer>().sharedMaterial = mat;
            q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.GetComponent<MeshRenderer>().receiveShadows = false;
            return 1;
        }

        // —— ① 边缘磨损：贴街面台阶棱/橱窗台口（面片水平贴地、露出条朝街） ——
        static int EdgeWear(Transform root)
        {
            var mat = Mat("edge_wear_strip.png", "EdgeWear");
            int n = 0;
            // 书店与旅馆门前台阶棱（锚 Existing 建筑，沿街面横放）
            foreach (var (id, x) in new[] { ("Bookshop", -49.6f), ("Hotel", -41f) })
            {
                var b = GameObject.Find("GeneratedEnvironment")?.transform.Find(id);
                if (b == null) continue;
                var step = b.Find("StoneThreshold");
                var at = step != null ? step.position : b.position + Vector3.right * 0;
                n += Quad(root, $"Wear_{id}_step", at + new Vector3(0, .012f, .06f),
                    Quaternion.Euler(90, 0, 0), new Vector2(1.4f, .35f), mat);
            }
            return n;
        }

        // —— ② 垂挂水渍：檐口/落水管下方的墙面竖条 ——
        static int WaterStreaks(Transform root)
        {
            var mat = Mat("water_streak.png", "WaterStreak");
            int n = 0;
            // 锚 P1_StreetArchitecture 的落水管（Downpipe：沿墙竖圆柱）
            var arch = GameObject.Find("P1_StreetArchitecture");
            if (arch != null)
                foreach (var t in arch.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Downpipe" && t.position.x is < -38f and > -55f)
                    {
                        var wall = t.position + Vector3.forward * .12f * Mathf.Sign(-t.position.z);
                        n += Quad(root, $"Streak_pipe_{t.position.x:F0}", wall + new Vector3(.06f, -1.1f, 0),
                            Quaternion.LookRotation(-Mathf.Sign(t.position.z) * Vector3.forward), new Vector2(.5f, 2.6f), mat);
                        if (n >= 4) break;
                    }
            return n;
        }

        // —— ③ 污渍：门口墙脚与井盖周（贴地平放） ——
        static int Grime(Transform root)
        {
            var mat = Mat("grime_patch.png", "Grime");
            int n = 0;
            foreach (var (name, pos, rotY) in new[] {
                     ("Grime_bar_gate", new Vector3(-18.4f, .014f, -18.6f), 180f),
                     ("Grime_bookshop_door", new Vector3(-48.6f, .014f, 10.4f), 0f) })
                n += Quad(root, name, pos, Quaternion.Euler(90, rotY, 0), new Vector2(1.6f, 1.6f), mat);
            return n;
        }
    }
}
