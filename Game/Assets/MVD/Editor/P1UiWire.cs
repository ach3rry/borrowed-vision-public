using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>UI 接线针（UI 重做 V6，2026-11-24）：把 Assets/Art/UI/ 的图按名字填进 V03 的 Sprite 槽，建 uGUI 界面，存场景。
    /// 运行时脚本不碰 AssetDatabase（打包后 UnityEditor 不存在）——所以"按名找图"这一步只能在编辑器针里做。
    /// 图换了重跑本针即可，运行时代码不动。幂等：先清旧 uGUI 界面再建。</summary>
    public static class P1UiWire
    {
        /// <summary>槽名 → 文件名。槽名是 BVUiSprites 的字段名（省掉了 ui_ 前缀），文件名 = "ui_" + 槽名。</summary>
        static string PathOf(string field) => BVUi.ArtDir + "ui_" + field + ".png";

        /// <summary>确保一张图是 Sprite 类型再加载。
        /// 教训（2026-11-24）：从没被引用过的 PNG，其 .meta 是 textureType=0（Default），导进来是 Texture2D——
        /// LoadAssetAtPath&lt;Sprite&gt; 返回 null，文件在盘上却"加载不到"。V1–V5 的素材一直接不上，这是原因之一。</summary>
        static Sprite Load(string field)
        {
            string path = PathOf(field);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;                         // 文件确实不存在
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;                   // 有透明通道的图：避免边缘发黑
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Tools/Group 9/P1/Wire UI (V03)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("请停止运行后再接线。");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath, OpenSceneMode.Single);
            var game = UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null) throw new InvalidOperationException("V03 缺 PrototypeGameManager。");
            var hud = game.GetComponent<ImmersiveHUD>();
            if (hud == null) throw new InvalidOperationException("V03 缺 ImmersiveHUD（先跑 Tools/Group 9/P1/Wire Gameplay）。");

            // —— ⓪ 先断开旧界面的引用，再销毁（顺序反了会留下"已销毁对象"的引用，一访问就抛）——
            ClearScreen(ref hud.Explore, "ExploreHud", game.transform);
            ClearScreen(ref hud.Pages, "ImmersivePages", game.transform);
            // 旧版本针在编辑时建过事件系统，且每跑一次多建一个（2026-11-24 场景里曾积到 3 个）。事件系统现在由运行时建，这里全部清掉。
            foreach (var es in UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(UnityEngine.FindObjectsInactive.Include))
            {
                foreach (Transform child in es.transform) { }   // 无子节点；保留结构以防将来有
                UnityEngine.Object.DestroyImmediate(es.gameObject);
            }

            // —— ① 按字段名填图：缺的如实记下，不猜、不用别的图顶替 ——
            var sprites = new BVUiSprites();
            var missing = new List<string>();
            int total = 0;
            foreach (var field in typeof(BVUiSprites).GetFields())
            {
                if (field.FieldType != typeof(Sprite)) continue;
                total++;
                var sprite = Load(field.Name);
                if (sprite == null) missing.Add(field.Name);
                else field.SetValue(sprites, sprite);
            }
            if (missing.Count > 0) Debug.LogWarning("[P1UiWire] 缺图（对应界面将用纯色块兜底）：" + string.Join(" ", missing));
            hud.Sprites = sprites;

            // —— ② 探索 HUD ——
            var explore = game.gameObject.AddComponent<ExploreHud>();
            explore.Experience = hud.Experience; explore.Sprites = sprites;
            hud.Explore = explore;
            var pages = game.gameObject.AddComponent<ImmersivePagesHud>();
            pages.Experience = hud.Experience;
            hud.Pages = pages;
            // 画布由 ExploreHud.Start() 在进游戏时按玩家相机自建（针不在编辑时建——Editor 程序集引用不了 InputSystem 包，
            // 且编辑时建的画布字段不序列化、进游戏后是死的）。事件系统同理，由 BVUi.CreateCanvas 在运行时建。

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("UI 针未能保存场景。");
            Debug.Log($"[P1UiWire] UI 接线完成：Sprite 槽 {total - missing.Count}/{total} 已填；探索 HUD = uGUI（ExploreHud）。缺：{(missing.Count == 0 ? "无" : string.Join(" ", missing))}");
        }

        /// <summary>幂等清理某块界面：先把 HUD 上的引用置空，再销毁组件，再销毁它建的画布（按名、只认直接挂在 host 下的）。</summary>
        static void ClearScreen<T>(ref T slot, string canvasName, Transform host) where T : Component
        {
            slot = null;
            foreach (var old in host.GetComponents<T>()) UnityEngine.Object.DestroyImmediate(old);
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                var child = host.GetChild(i);
                if (child.name == canvasName) UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }
    }
}
