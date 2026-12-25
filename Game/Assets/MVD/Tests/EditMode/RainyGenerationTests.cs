using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Group9.MVD.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Tests
{
    public sealed class RainyGenerationTests
    {
        static string Digest(string path)
        {
            using(var hash=SHA256.Create())return System.Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path)));
        }
        [Test, Explicit("需要本机归档的 Town_RainyStreet 场景和材质生成原料")]
        public void Regeneration_PreservesOriginalGameplayAndManualLayer()
        {
            string before=Digest(SceneCorrectionGenerator.CorrectedScene);
            EditorSceneManager.OpenScene(RainyTownGenerator.ScenePath);
            var game=Object.FindAnyObjectByType<PrototypeGameManager>();
            string door=GlobalObjectId.GetGlobalObjectIdSlow(game.Door).ToString();
            var manual=GameObject.Find("ArtOverrides");bool created=manual==null;
            if(created)manual=new GameObject("ArtOverrides");
            var probe=new GameObject("RainyGenerationVerification");probe.transform.SetParent(manual.transform,false);
            try
            {
                EditorSceneManager.SaveScene(manual.scene);
                RainyTownGenerator.Generate();RainyTownGenerator.Generate();
                Assert.AreEqual(before,Digest(SceneCorrectionGenerator.CorrectedScene));
                Assert.IsNotNull(GameObject.Find("RainyGenerationVerification"));
                game=Object.FindAnyObjectByType<PrototypeGameManager>();
                Assert.AreEqual(door,GlobalObjectId.GetGlobalObjectIdSlow(game.Door).ToString());
                Assert.IsNotNull(game.Perspectives.Bridge);Assert.IsNotNull(game.Perspectives.Alcove);
                Assert.AreEqual(1,Object.FindObjectsByType<RainyWeather>(FindObjectsSortMode.None).Length);
                Assert.AreEqual(7,GameObject.Find("GeneratedEnvironment").GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("StreetHouse_")));
            }
            finally
            {
                var current=GameObject.Find("RainyGenerationVerification");if(current!=null)Object.DestroyImmediate(current);
                if(created){var layer=GameObject.Find("ArtOverrides");if(layer!=null)Object.DestroyImmediate(layer);}
                EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            }
        }
        [Test]
        public void ImportedPbrAndWeatherShaders_AreUsable()
        {
            foreach(string id in new[]{"Cobble_WetSetts","Plaster_FadedIvory","Stone_AgedMasonry","Metal_WeatheredIron","Wood_DampTimber","Awning_FadedBurgundy"})
            {
                var mat=AssetDatabase.LoadAssetAtPath<Material>(RainyMaterialLibrary.Root+"Materials/"+id+".mat");
                Assert.IsNotNull(mat,id);Assert.IsNotNull(mat.GetTexture("_BaseMap"),id);
                Assert.IsNotNull(mat.GetTexture("_BumpMap"),id);Assert.IsNotNull(mat.GetTexture("_MetallicGlossMap"),id);
                Assert.IsFalse(ShaderUtil.ShaderHasError(mat.shader), id + " " + string.Join("\n",
                    ShaderUtil.GetShaderMessages(mat.shader).Select(m => $"{m.file}({m.line}) {m.message}")));
            }
            foreach(string id in new[]{"Rain","Ripple","Puddle","Sky"})
            {
                var shader=Shader.Find("Group9/Rainy/"+id);Assert.IsNotNull(shader,id);
                Assert.IsTrue(shader.isSupported,id);Assert.IsFalse(ShaderUtil.ShaderHasError(shader),id);
            }
        }
    }
}
