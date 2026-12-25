using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>人物表演层验收：正式图里每个人物都接了表演层，说话时下颌确实开合。</summary>
    public sealed class CharacterActingTests
    {
        [UnityTest, Timeout(120000)]
        public IEnumerator FormalMapStoryNpcsHaveActing()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var npcs = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var (person, count, garment) in new[]
            {
                ("anthony", 1, "knitted_sweater"),
                ("ivan", 1, "_Vest"),
                ("bishop", 1, "monk_robe"),
                ("ferryman", 1, "monk_robe_hood")
            })
            {
                var characters = npcs.Where(npc => npc.PersonId == person).ToArray();
                Assert.AreEqual(count, characters.Length, person);
                foreach (var npc in characters)
                {
                    Assert.IsNotNull(npc.Animator, $"{npc.name} 缺少正式模型 Animator");
                    Assert.IsTrue(npc.Animator.avatar && npc.Animator.avatar.isHuman, $"{npc.name} 缺少人体骨骼");
                    Assert.IsNotNull(npc.Head, $"{npc.name} 缺少头部引用");
                    Assert.IsNotNull(npc.GetComponent<CharacterActing>(), npc.name);
                    var meshes = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    var eye = meshes.Single(mesh => mesh.name.Contains("high-poly"));
                    if (npc.gameObject.activeInHierarchy)
                    {
                        var mat = eye.sharedMaterial;
                        Debug.Log($"[Cast] {npc.name} eye={mat.name} shader={mat.shader.name} map={mat.mainTexture} bounds={eye.bounds} volume={AudioListener.volume}");
                        Assert.IsNotNull(mat.mainTexture, $"{npc.name} 缺少眼球贴图");
                    }
                    Assert.IsTrue(meshes.Any(mesh => mesh.name.Contains(garment)), $"{npc.name} 未使用正式服装");
                    if (npc.PersonId == "ferryman")
                    {
                        foreach (var part in new[] { "Cowl", "Mantle" })
                        {
                            var cloth = meshes.Single(m => m.sharedMaterial && m.sharedMaterial.name == part);
                            Assert.IsTrue(cloth.enabled && cloth.sharedMaterial.mainTexture);
                            Assert.AreEqual(cloth.bones.Length, cloth.sharedMesh.bindposes.Length);
                            Assert.AreEqual(cloth.sharedMesh.subMeshCount, cloth.sharedMaterials.Length);
                            Assert.IsTrue(cloth.sharedMaterials.All(slot => slot != null));
                            Assert.IsTrue(cloth.bones.All(b => b != null));
                        }
                    }
                    Assert.IsTrue(meshes.Any(mesh => mesh.sharedMesh && mesh.sharedMesh.GetBlendShapeIndex("jawOpen") >= 0),
                        $"{npc.name} 丢失下颌表情");
                }
            }

            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-characterHqShots") >= 0)
                foreach (var npc in npcs.Where(npc => npc.Animator && npc.Head && !npc.Silent))
                {
                    npc.gameObject.SetActive(true);
                    yield return new WaitForSecondsRealtime(.5f);
                    var animator = npc.Animator;
                    Vector3 Bone(HumanBodyBones b) => animator.GetBoneTransform(b).position;
                    float span = Vector3.Distance(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.RightUpperArm));
                    float eye = npc.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name.Contains("high-poly")).bounds.center.y - npc.transform.position.y;
                    Debug.Log($"[Proportion] {npc.name} eye={eye:F3} shoulders={span:F3} head={npc.Head.localScale} scale={animator.transform.localScale}");
                    Assert.That(eye, Is.InRange(1f, 2f));
                    CapturePortrait(npc, "_idle");
                    npc.GetComponent<CharacterActing>().SpeakFor(2);
                    yield return new WaitForSecondsRealtime(.7f);
                    CapturePortrait(npc, "_talk");
                    if (npc.PersonId == "ferryman")
                    {
                        var hood = npc.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name.Contains("monk_robe_hood"));
                        Assert.AreEqual("HoodOpen", hood.sharedMesh.name);
                        Assert.AreEqual(0, hood.sharedMesh.blendShapeCount);
                        CapturePortrait(npc, "_front");
                    }
                }
        }

        internal static void CapturePortrait(AlphaStoryNpc npc, string suffix = "")
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/CharacterHQ/Town"));
            Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("Character audit camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 38f;
            var focus = npc.Head.position - Vector3.up * .205f;
            camera.transform.position = focus + npc.transform.forward * 1.37f + Vector3.up * .20f;
            if (npc.PersonId == "ivan")
                camera.transform.position = npc.Head.position + npc.transform.forward * .68f
                    + npc.transform.right * .30f + Vector3.up * .18f;
            if (npc.PersonId == "ivan" || suffix != "")
                focus = npc.Head.position - Vector3.up * .045f;
            if (suffix != "" && npc.PersonId != "ivan")
                camera.transform.position = npc.Head.position + npc.transform.forward * .67f + Vector3.up * .06f;
            if (npc.PersonId == "ferryman")
            {
                focus = npc.Head.position + Vector3.up * .015f;
                camera.transform.position = npc.Head.position + npc.transform.forward * .58f
                    - Vector3.up * (suffix == "_front" ? .015f : .135f);
            }
            camera.nearClipPlane = .035f;
            camera.transform.rotation = Quaternion.LookRotation(focus - camera.transform.position);
            var target = new RenderTexture(800, 900, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, npc.name + suffix + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator RecordChurchCharacterPlayMode()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-characterHqVideo") < 0)
                Assert.Ignore("按需录制正式小镇人物画面。");
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            var npc = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Single(item => item.PersonId == "bishop" && !item.Silent);
            var acting = npc.GetComponent<CharacterActing>();
            Assert.IsNotNull(acting);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/CharacterHQ/VideoFrames"));
            Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("Church live character audit");
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 48f;
            var target = new RenderTexture(960, 540, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var oldCapture = Time.captureFramerate;
            const int fps = 12;
            Time.captureFramerate = fps;
            try
            {
                camera.targetTexture = target;
                for (int i = 0; i < 30 * fps; i++)
                {
                    float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((i - 120f) / 156f));
                    Vector3 center = npc.Head.position - Vector3.up * .25f;
                    camera.transform.position = center + npc.transform.forward * Mathf.Lerp(2.6f, 1.45f, walk)
                        + npc.transform.right * Mathf.Lerp(-.48f, .36f, walk) + Vector3.up * .17f;
                    camera.transform.rotation = Quaternion.LookRotation(center - camera.transform.position);
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    image.Apply(false);
                    File.WriteAllBytes(Path.Combine(folder, $"church-{i:D4}.jpg"), image.EncodeToJPG(88));
                    RenderTexture.active = previous;
                    yield return null;
                }
            }
            finally
            {
                Time.captureFramerate = oldCapture;
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator SpeakingNpcOpensJaw()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;
            // 找一个当前在场的人物（伊万等人从一开始就在场），不新实例化预制体，
            // 避免 Unity 6 GPU Resident Drawer 在批处理里对动态 SkinnedMesh 实例崩溃。
            // 只有 Animator 真正启用的人物会走 LateUpdate 的状态机；场景里可能有轮到后几天才启用的人。
            var npc = Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(n => n.Animator != null && n.Animator.isActiveAndEnabled &&
                                     n.Animator.hasTransformHierarchy &&
                                     n.Animator.GetBoneTransform(HumanBodyBones.Jaw) != null);
            Assert.IsNotNull(npc, "场上没有带 Jaw 骨且 Animator 启用的人物");
            var acting = npc.GetComponent<CharacterActing>() ?? npc.gameObject.AddComponent<CharacterActing>();
            acting.enabled = true;
            acting.Npc = npc;
            acting.Animator = npc.Animator;
            acting.View = npc.Game != null && npc.Game.Player != null && npc.Game.Player.View != null
                ? npc.Game.Player.View.transform : null;
            yield return new WaitForSeconds(.5f);
            var jaw = npc.Animator.GetBoneTransform(HumanBodyBones.Jaw);
            var before = jaw.localRotation;
            var face = npc.GetComponent<CharacterFaceMorphs>();
            bool hasMorphs = face != null && face.HasMorphs;
            acting.SpeakFor(2f);
            yield return new WaitForSeconds(.3f);
            if (hasMorphs)
            {
                float max = 0f;
                foreach (var smr in npc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh;
                    if (mesh == null) continue;
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                        max = Mathf.Max(max, smr.GetBlendShapeWeight(i));
                }
                Assert.Greater(max, 1f, "说话时没有任何面部 morph 权重");
            }
            else
                Assert.Greater(Quaternion.Angle(before, jaw.localRotation), .6f, "说话时下颌没有开合");
            Assert.AreEqual(PerformanceState.Talk, acting.State, "说话时没有进入 Talk 表演状态");
            acting.SetExpression(FaceExpression.Warm);
            Assert.AreEqual(FaceExpression.Warm, acting.Expression, "表情接口没有记录状态");
        }
    }
}
