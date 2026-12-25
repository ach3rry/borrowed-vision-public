using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>为 Street_Render 和 Plaster 指定低反照率的夜间变体。</summary>
    public static class P1FacadeNightPass
    {
        [MenuItem("Tools/Group 9/P1/P1 Facade Night Pass")]
        public static void Run()
        {
            try { Debug.Log("[P1FacadeNight] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // 定罪点名（QAWallConvict 射线 3 发命中 Street_Render、1 发命中 Plaster；其余材质未定罪不碰）
        static readonly string[] Convicted = { "Street_Render", "Plaster" };

        public static string Apply()
        {
            const string dir = TownMVDGenerator.Root + "Art/Materials";

            var cache = new System.Collections.Generic.Dictionary<Material, Material>();
            int swapped = 0, cloned = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var src = r.sharedMaterial;
                if (src == null) continue;
                bool guilty = false;
                foreach (var n in Convicted) if (src.name == n) { guilty = true; break; }
                if (!guilty) continue;
                if (!cache.TryGetValue(src, out var night))
                {
                    string path = $"{dir}/P1_Night_{src.name}.mat";
                    night = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (night == null)
                    {
                        night = new Material(src) { name = "P1_Night_" + src.name };
                        AssetDatabase.CreateAsset(night, path);
                        cloned++;
                    }
                    var c = src.GetColor("_BaseColor");
                    night.SetColor("_BaseColor", new Color(c.r * .42f, c.g * .42f, c.b * .44f, c.a));
                    EditorUtility.SetDirty(night);
                    cache[src] = night;
                }
                r.sharedMaterial = night;
                swapped++;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"Street_Render 和 Plaster 已替换 {swapped} 件，创建夜间材质 {cloned} 件。";
        }
    }
}
