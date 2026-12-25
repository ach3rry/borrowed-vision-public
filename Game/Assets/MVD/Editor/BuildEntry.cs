using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    /// <summary>Windows 构建入口（#6）：使用标题及两张可从菜单进入的地图，产出
    /// Windows64 Player 到 &lt;工程&gt;/Builds/Windows/（.gitignore 已挡，不进仓库）。
    /// 失败抛异常——批处理下 -executeMethod 的异常会让 Unity 以非零退出码结束。</summary>
    public static class BuildEntry
    {
        public static void BuildWindows()
        {
            ApplyWindowsAppIcon();
            var scenes = TitleSceneBuilder.ReleaseScenes;
            foreach (var scene in scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    throw new FileNotFoundException("构建场景不存在。", scene);
            if (Application.isBatchMode)
            {
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TitleSceneBuilder.TownScenePath);
                IntegrationBatch.ValidateCast();
            }
            var output = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Builds", "Windows", "BorrowedVision.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
            // Windows 试玩包使用 DX11 以兼顾机房设备，构建后恢复编辑器的图形 API 设置。
            var previousApis = PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64);
            bool switched = previousApis.Length != 1 || previousApis[0] != GraphicsDeviceType.Direct3D11;
            if (switched)
            {
                Debug.Log("[BuildEntry] 本次构建临时使用 DX11-only（原 API: " + string.Join(",", previousApis) + "）");
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            }
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                });
            }
            finally
            {
                if (switched)
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, previousApis);
            }
            var s = report.summary;
            if (s.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException($"构建失败：{s.result}（错误 {s.totalErrors} 条，警告 {s.totalWarnings} 条）。");
            // BuildPipeline 的 Success 不等于磁盘上真有可用产物：再核一次 exe 与数据目录。
            var artifact = new FileInfo(output);
            var dataDir = Path.Combine(Path.GetDirectoryName(output) ?? ".", "BorrowedVision_Data");
            if (!artifact.Exists || artifact.Length == 0 || !Directory.Exists(dataDir))
                throw new System.InvalidOperationException("构建报告成功，但产物缺失或不完整：" + output);
            // 纯 ASCII 完成标记：Tools/Unity/BuildWindowsPlayer.ps1 要在日志里核对它，
            // 而 PowerShell 5.1 读无 BOM 的 UTF-8 日志按 GBK，上面的中文行会变乱码没法匹配（#49 评审）。
            Debug.Log("[BuildEntry] BUILD_SUCCEEDED " + output);
            Debug.Log($"[BuildEntry] BUILD_VERIFIED exe={artifact.Length} data={Directory.GetFiles(dataDir, "*", SearchOption.AllDirectories).Length}");
            Debug.Log($"[BuildEntry] 构建成功：{output}\n" +
                      $"大小 {s.totalSize / 1048576.0:0.0} MB，警告 {s.totalWarnings}，错误 {s.totalErrors}，用时 {s.totalTime.TotalMinutes:0.0} 分钟。");
        }

        const string WindowsAppIconAsset = "Assets/Art/UI/BorrowedVision_AppIcon.png";

        static void ApplyWindowsAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(WindowsAppIconAsset);
            if (icon == null)
                throw new FileNotFoundException("Windows application icon is missing.", WindowsAppIconAsset);
            var sizes = PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
            var icons = new Texture2D[sizes.Length];
            for (var i = 0; i < icons.Length; i++) icons[i] = icon;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone, icons);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildEntry] APP_ICON_APPLIED {WindowsAppIconAsset} slots={icons.Length} sizes={string.Join(",", sizes)}");
        }
    }
}
