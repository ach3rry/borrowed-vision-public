using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Group9.MVD.Editor
{
    public static class SharePackage
    {
        const string Scene=ImmersiveTownGenerator.ScenePath;
        [MenuItem("Tools/Group 9/Sharing/Configure Imported Demo")]
        public static void Configure()
        {
            var pipeline=AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if(pipeline==null)throw new InvalidOperationException("缺少随包提供的 PC URP 配置。");
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            PlayerSettings.colorSpace=ColorSpace.Linear;
            EditorBuildSettings.scenes=new[]{Scene,TownMVDGenerator.Root + "Scenes/Town_World_Blockout.unity"}
                .Select(path=>new EditorBuildSettingsScene(path,true)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("已配置 URP、Linear 色彩与两个运行场景。请在 Player Settings 将 Active Input Handling 设为 Input System Package (New)，然后打开 Town_Immersive。");
        }
        public static void Export()
        {
            string output=Path.GetFullPath("../Deliverables/Releases/Demo_20261120/BorrowedVision_Demo_20261120.unitypackage");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var roots=AssetDatabase.GetAllAssetPaths().Where(path=>
                (path.StartsWith(TownMVDGenerator.Root)&&!path.StartsWith(TownMVDGenerator.Root + "Tests/"))||path.StartsWith("Assets/Settings/"))
                .Where(path=>!AssetDatabase.IsValidFolder(path)).ToArray();
            var files=AssetDatabase.GetDependencies(roots,true).Concat(roots).Distinct()
                .Where(path=>path.StartsWith("Assets/")&&!path.StartsWith(TownMVDGenerator.Root + "Tests/")&&!AssetDatabase.IsValidFolder(path)).OrderBy(path=>path).ToArray();
            if(!files.Contains(Scene)||!files.Contains(StationMasterAssets.ModelPath))throw new InvalidOperationException("导出清单缺少入口或人物模型。");
            AssetDatabase.ExportPackage(files,output,ExportPackageOptions.Default);
            File.WriteAllLines(Path.ChangeExtension(output,"assets.txt"),files);
            Debug.Log("SHARE_PACKAGE_EXPORTED: "+output+"; assets="+files.Length+"; bytes="+new FileInfo(output).Length);
        }
        public static void ValidateImported()
        {
            Configure();EditorSceneManager.OpenScene(Scene);
            var game=UnityEngine.Object.FindAnyObjectByType<PrototypeGameManager>();
            if(game==null||game.Experience==null)throw new InvalidOperationException("入口玩法组件缺失。");
            foreach(var transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject)>0)throw new InvalidOperationException("脚本丢失："+transform.name);
            var actor=UnityEngine.Object.FindAnyObjectByType<HumanoidNpcBehaviour>();
            if(actor==null||!actor.Animator.avatar.isHuman||!actor.Animator.avatar.isValid||actor.Animator.runtimeAnimatorController.animationClips.Distinct().Count()!=5)
                throw new InvalidOperationException("导入后人物 Avatar 或动画不完整。");
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(renderer.sharedMaterials.Any(material=>material==null||material.shader==null||ShaderUtil.ShaderHasError(material.shader)))
                    throw new InvalidOperationException("导入后材质或 Shader 异常："+renderer.name);
            Debug.Log("SHARE_IMPORT_VALIDATED: scene scripts, materials, humanoid avatar and five animations; scene objects="+UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length);
        }
    }
}
