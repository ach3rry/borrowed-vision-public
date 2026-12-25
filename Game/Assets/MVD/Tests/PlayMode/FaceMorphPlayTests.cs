using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>PlayMode 验证 ARKit 表情 morph 在实际 NPC 蒙皮上生效（编辑模式 SetBlendShapeWeight 不会刷新蒙皮）。</summary>
    public sealed class FaceMorphPlayTests
    {
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/VisualAudit/CharacterFace"));

        [UnityTest, Timeout(120000)]
        public IEnumerator NpcJawAndBlinkChangePixels()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Town");
            yield return null;
            yield return null;

            AlphaStoryNpc npc = null;
            SkinnedMeshRenderer body = null;
            foreach (var candidate in Object.FindObjectsByType<AlphaStoryNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                foreach (var smr in candidate.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh;
                    if (mesh == null) continue;
                    bool hasJaw = false, hasSmile = false;
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                    {
                        var n = mesh.GetBlendShapeName(i);
                        if (n == "jawOpen") hasJaw = true;
                        if (n == "mouthSmileLeft") hasSmile = true;
                    }
                    if (!hasJaw || !hasSmile) continue;
                    npc = candidate; body = smr; break;
                }
                if (npc != null) break;
            }
            Assert.IsNotNull(npc, "场上没有带 jawOpen morph 的人物");
            var face = npc.GetComponent<CharacterFaceMorphs>() ?? npc.gameObject.AddComponent<CharacterFaceMorphs>();
            face.Npc = npc;
            face.Animator = npc.Animator;
            face.Cache();
            Assert.IsTrue(face.HasMorphs);

            var head = npc.Animator.GetBoneTransform(HumanBodyBones.Head);
            var camGo = new GameObject("face test camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 24f; cam.nearClipPlane = .01f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .09f, .1f);
            var from = head.position + npc.transform.forward * .6f + Vector3.up * .02f;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(head.position - from, Vector3.up));

            yield return null;
            var neutral = Snap(cam, "00_neutral_play");

            var acting = npc.GetComponent<CharacterActing>() ?? npc.gameObject.AddComponent<CharacterActing>();
            acting.Npc = npc; acting.Animator = npc.Animator; acting.Face = face;
            face.Acting = acting;
            face.FarUpdateDistance = 10000f;
            acting.SpeakFor(2f);
            yield return new WaitForSeconds(.35f);
            Debug.Log($"[FMP] npc={npc.name} hasMorphs={face.HasMorphs} speaking={acting.Speaking} " +
                      $"viseme={MaxViseme(body)} smile={Weight(body, "mouthSmileLeft")}");
            var speech = Snap(cam, "02_speech_play");
            Assert.Greater(MaxViseme(body), 1f, "对白没有驱动 viseme 权重");

            yield return new WaitForSeconds(2.2f);
            Assert.Less(MaxViseme(body), 5f, "对白结束后 viseme 没有回落");
            face.BlinkNow();
            yield return new WaitForSeconds(.05f);
            var blink = Snap(cam, "01_blink_play");

            face.SetExpression(FaceExpression.Warm, 1f);
            yield return new WaitForSeconds(.4f);
            var smile = Snap(cam, "03_smile_play");
            float strongSmile = Weight(body, "mouthSmileLeft");
            Assert.Greater(strongSmile, 5f, "Warm 表情没有写入权重");
            var brows = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(s => s.name.Contains("eyebrow") || s.name.Contains("eyelash"));
            if (brows != null && Weight(brows, "mouthSmileLeft") > 0f)
                Debug.Log("[FMP] child sync mouthSmile=" + Weight(brows, "mouthSmileLeft"));

            face.SetExpression(FaceExpression.Warm, .4f);
            yield return new WaitForSeconds(.4f);
            float softSmile = Weight(body, "mouthSmileLeft");
            Assert.Less(softSmile, strongSmile * .85f, "SetExpression 的 weight 没有生效");
            Assert.Greater(softSmile, 0f, "Warm 0.4 被清零");

            Assert.Greater(RegionDiff(neutral, speech), 2f, "说话口型没有改变画面：" + RegionDiff(neutral, speech));
            Assert.Greater(RegionDiff(neutral, blink), 1f, "眨眼没有改变画面：" + RegionDiff(neutral, blink));
            Assert.Greater(RegionDiff(neutral, smile), 1f, "微笑没有改变画面：" + RegionDiff(neutral, smile));
            Object.Destroy(camGo);
            Object.Destroy(neutral); Object.Destroy(speech); Object.Destroy(blink); Object.Destroy(smile);
        }

        static Texture2D Snap(Camera cam, string id)
        {
            Directory.CreateDirectory(Folder);
            const int w = 480, h = 480;
            var target = new RenderTexture(w, h, 24);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active; var prev = cam.targetTexture;
            try
            {
                cam.targetTexture = target; cam.Render();
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, w, h), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(Folder, id + ".png"), image.EncodeToPNG());
                return image;
            }
            finally { cam.targetTexture = prev; RenderTexture.active = active; Object.DestroyImmediate(target); }
        }

        static float Weight(SkinnedMeshRenderer smr, string key)
        {
            var mesh = smr.sharedMesh;
            for (int i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i) == key) return smr.GetBlendShapeWeight(i);
            return 0f;
        }

        static float MaxViseme(SkinnedMeshRenderer smr)
        {
            var mesh = smr.sharedMesh;
            float max = 0f;
            for (int i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i).StartsWith("viseme_")) max = Mathf.Max(max, smr.GetBlendShapeWeight(i));
            return max;
        }

        static float RegionDiff(Texture2D a, Texture2D b)
        {
            int w = a.width, h = a.height;
            int x0 = w / 4, x1 = w * 3 / 4, y0 = h / 4, y1 = h * 3 / 4;
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            float sum = 0f; int n = 0;
            for (int y = y0; y < y1; y += 2)
                for (int x = x0; x < x1; x += 2)
                {
                    int i = y * w + x;
                    sum += Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b);
                    n++;
                }
            return n == 0 ? 0f : sum / n;
        }

        static float PixelDiff(Texture2D a, Texture2D b)
        {
            var pa = a.GetPixels32(); var pb = b.GetPixels32();
            float sum = 0f;
            for (int i = 0; i < pa.Length; i += 4)
                sum += Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b);
            return sum / (pa.Length / 4f);
        }
    }
}
