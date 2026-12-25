using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Group9.MVD.Editor
{
    public static class RainyTownBuild
    {
        [MenuItem("Group9/雨雾小镇/构建 Windows")]
        public static void BuildWindows()
        {
            RainyTownGenerator.Generate();
            string[] scenes =
            {
                RainyTownGenerator.ScenePath,
                TownMVDGenerator.Root + "Scenes/Town_World_Blockout.unity"
            };
            foreach (string scene in scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    throw new FileNotFoundException("雨镇构建场景不存在。", scene);
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "RainyTown"));
            Directory.CreateDirectory(directory);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(directory, "BorrowedVision.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("雨镇 Windows 构建失败：" + report.summary.result + "，错误数：" + report.summary.totalErrors);
            Directory.CreateDirectory("Documentation/RainyTown/docs");
            File.WriteAllText("Documentation/RainyTown/docs/BuildSummary.txt",
                "Result="+report.summary.result+"\nUnity="+Application.unityVersion+"\nTarget=StandaloneWindows64\nBytes="+report.summary.totalSize+"\nErrors="+report.summary.totalErrors+"\nWarnings="+report.summary.totalWarnings+"\nOutput="+options.locationPathName+"\n");
            Debug.Log("雨镇 Windows 构建完成：" + options.locationPathName);
        }
    }
}
