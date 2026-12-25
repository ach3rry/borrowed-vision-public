using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Group9.MVD.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Group9.MVD.Tests
{
    public sealed class ImmersiveGenerationTests
    {
        static string Digest(string path){using(var sha=SHA256.Create())return System.Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));}
        [Test, Explicit("需要本机归档的 Town_RainyStreet 场景")]public void Regeneration_PreservesSourceScenesAndRealCharacterBindings()
        {
            string[] sources={RainyTownGenerator.ScenePath,SceneCorrectionGenerator.CorrectedScene};
            var hashes=sources.Select(Digest).ToArray();
            ImmersiveTownGenerator.Generate();ImmersiveTownGenerator.Generate();
            CollectionAssert.AreEqual(hashes,sources.Select(Digest).ToArray());
            Assert.AreEqual(1,Object.FindObjectsByType<HumanoidNpcBehaviour>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1,Object.FindObjectsByType<ImmersiveExperience>(FindObjectsSortMode.None).Length);
            var npc=Object.FindAnyObjectByType<HumanoidNpcBehaviour>();
            Assert.IsTrue(npc.Animator.avatar.isHuman&&npc.Animator.avatar.isValid);
            Assert.AreEqual(9,npc.GetComponentsInChildren<SkinnedMeshRenderer>().Length);
            Assert.AreEqual("npc_station_master",npc.Root.name);
            Assert.IsNull(npc.Root.GetComponent<MeshRenderer>());
            var controller=(AnimatorController)npc.Animator.runtimeAnimatorController;
            Assert.AreEqual(5,controller.layers[0].stateMachine.states.Length);
            Assert.IsTrue(controller.layers[0].iKPass);
            Assert.IsTrue(controller.layers[0].stateMachine.states.All(s=>s.state.motion is AnimationClip c&&!c.empty&&c.humanMotion));
            foreach(var renderer in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach(var material in renderer.sharedMaterials){Assert.IsNotNull(material.mainTexture);Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader));}
            var reveal=Shader.Find("Group9/Immersion/MemoryReveal");Assert.IsNotNull(reveal);Assert.IsFalse(ShaderUtil.ShaderHasError(reveal));
            Assert.Greater(new FileInfo("../SourceAssets/Characters/StationMaster/StationMaster.blend").Length,10000000);
            EditorSceneManager.SaveScene(npc.gameObject.scene);
        }
    }
}
