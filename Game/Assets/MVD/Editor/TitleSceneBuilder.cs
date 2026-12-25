using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>标题场景构建器：生成 Assets/MVD/Scenes/Title.unity，挂上 SimpleTitleUI（Figma 主菜单，
    /// 贴图走 Resources/UI/Figma/Menu，只有闭瞳转场的瞳孔图还是 Assets/Art/UI/ 的资产），
    /// 并设置正式场景顺序 Title、LayoutB（V03 只保留为源码历史，不进构建）。</summary>
    public static class TitleSceneBuilder
    {
        public const string TitleScenePath = TownMVDGenerator.Root + "Scenes/Title.unity";
        public const string GameScenePath = TownMVDGenerator.Root + "Scenes/Town_MVD_V03.unity";
        public const string TownScenePath = TownMVDGenerator.Root + "Scenes/Town.unity";
        // 发布包只带标题与正式地图；V03 和工坊场景仅作源码/编辑器历史，不参与构建。
        internal static string[] ReleaseScenes => new[] { TitleScenePath, TownScenePath };
        private const string UiDir = "Assets/Art/UI/";

        [MenuItem("Tools/Group 9/P0/Act0 Build Title Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 标题界面是 ScreenSpaceOverlay，仍需要一台有效的 Base Camera 才能出画面（没有 UI 相机时
            // 编辑器会报 No cameras rendering，玩家看到 Display 1 黑屏）。这台相机只负责清成黑色，
            // 不渲染任何世界层；Overlay Canvas 的 UI 不受 cullingMask 影响。
            var cameraObject = new GameObject("TitleCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.targetDisplay = 0;
            camera.depth = -1f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.useOcclusionCulling = false;
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

            var go = new GameObject("TitleUI");
            go.AddComponent<SimpleTitleUI>();

            if (!EditorSceneManager.SaveScene(scene, TitleScenePath))
                throw new System.InvalidOperationException("标题场景保存失败：" + TitleScenePath);

            ConfigureBuildScenes();

            Debug.Log($"[P0] 标题场景建好并接线：{TitleScenePath}。发布包只进入 LayoutB。");
        }

        [MenuItem("Tools/Group 9/P0/Configure Release Scenes")]
        public static void ConfigureBuildScenes()
        {
            EditorBuildSettings.scenes = ReleaseScenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            Debug.Log("[TitleSceneBuilder] Release scenes configured.");
        }

        private static Sprite LoadUi(string file)
        {
            var path = UiDir + file;
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp == null)
            {
                // 拖进来的 PNG 默认按 Default 纹理导入（无 Sprite 子资产）——切成 UI Sprite 再取
                if (AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.SaveAndReimport();
                    sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
            }
            if (sp == null) Debug.LogWarning($"[P0] {path} 未找到或无法作为 Sprite 导入——对应 UI 走程序化占位。");
            return sp;
        }
    }
}
