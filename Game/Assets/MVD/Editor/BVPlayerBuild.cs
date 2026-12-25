using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Group9.MVD.Editor
{
    /// <summary>当前正式游戏（标题、LayoutB 和 V03）的 Windows 构建入口（#6）。
    /// 显式场景列表构建，不修改 EditorBuildSettings（清理构建设置里的旧场景
    /// 是 #6 的另一半，需单独审查）；产物在 Game/Builds/BorrowedVision/，不进仓库。</summary>
    public static class BVPlayerBuild
    {
        [MenuItem("Tools/Group 9/Build Windows Player (Release Scenes)")]
        public static void BuildWindows()
        {
            string[] scenes = TitleSceneBuilder.ReleaseScenes;
            foreach (string scene in scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    throw new FileNotFoundException("构建场景不存在，先全量重建。", scene);
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "BorrowedVision"));
            Directory.CreateDirectory(directory);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(directory, "BorrowedVision.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            File.WriteAllText(Path.Combine(directory, "BuildSummary.txt"),
                "Result=" + report.summary.result + "\nUnity=" + Application.unityVersion +
                "\nTarget=StandaloneWindows64\nBytes=" + report.summary.totalSize +
                "\nErrors=" + report.summary.totalErrors + "\nWarnings=" + report.summary.totalWarnings +
                "\nScenes=" + string.Join(",", scenes) + "\nOutput=" + options.locationPathName + "\n");
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows 构建失败：" + report.summary.result + "，错误数：" + report.summary.totalErrors);
            Debug.Log("Windows Player 构建完成：" + options.locationPathName);
        }
    }
}
