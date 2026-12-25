using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// PA05 书排在 FullArtUpgrade 里被重新放回了走道（2.5m 长、悬空、封面贴图丢失）。
    /// 按钢琴盖实际包围盒缩到能放下、贴盖面摆放，并按网格名重挂封面贴图。
    /// </summary>
    public static class TavernBookFix
    {
        const string Textures = "Assets/Art/Props/PolyHaven/decorative_book_set_01/textures/";
        const string Materials = "Assets/MVD/Materials/Tavern/Books/";

        [MenuItem("Tools/Group 9/Tavern/Fix Floating Books")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath, OpenSceneMode.Single);
            var books = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name.Contains("decorative_book_set_01"));
            if (books == null) { Debug.LogError("[TBF] 找不到书排"); return; }
            if (!Place(books.gameObject)) { Debug.LogError("[TBF] 没有可放的钢琴/书架，书排保持原位"); return; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TBF] 书排已收到钢琴盖并重挂封面");
        }

        /// <summary>在 FullArtUpgrade 生成书排后调用；不依赖场景打开方式。</summary>
        public static bool Place(GameObject books)
        {
            var piano = Object.FindObjectsByType<UprightPiano>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault();
            if (piano == null) return false;
            var pb = Bounds(piano.gameObject);
            var b = Bounds(books);
            if (b.size.x < .001f || b.size.z < .001f) return false;

            // 长边沿钢琴宽度（世界 X）摆；先归一化缩放，再按长边收进盖面。
            books.transform.rotation = piano.transform.rotation;
            books.transform.localScale = Vector3.one;
            b = Bounds(books);
            if (b.size.z > b.size.x)
                books.transform.rotation *= Quaternion.Euler(0f, 90f, 0f);
            b = Bounds(books);
            float longSide = Mathf.Max(b.size.x, b.size.z);
            float target = Mathf.Min(1.15f, Mathf.Min(pb.size.x, pb.size.z) * .72f);
            books.transform.localScale *= Mathf.Clamp(target / Mathf.Max(longSide, .001f), .05f, 1f);

            b = Bounds(books);
            books.transform.position += new Vector3(pb.center.x - b.center.x, pb.max.y - b.min.y + .006f, pb.center.z - b.center.z);
            Dress(books);
            return true;
        }

        static Bounds Bounds(GameObject go)
        {
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        static void Dress(GameObject books)
        {
            var cache = new Dictionary<string, Material>();
            foreach (var renderer in books.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.name;
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + "_1k.png");
                if (texture == null) continue;
                if (!cache.TryGetValue(name, out var material))
                {
                    string asset = Materials + name + ".mat";
                    material = AssetDatabase.LoadAssetAtPath<Material>(asset);
                    if (material == null)
                    {
                        Directory.CreateDirectory(Path.GetFullPath(Materials));
                        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                        material.SetTexture("_BaseMap", texture);
                        material.SetFloat("_Smoothness", .3f);
                        AssetDatabase.CreateAsset(material, asset);
                    }
                    cache[name] = material;
                }
                renderer.sharedMaterial = material;
            }
            AssetDatabase.SaveAssets();
        }
    }
}
