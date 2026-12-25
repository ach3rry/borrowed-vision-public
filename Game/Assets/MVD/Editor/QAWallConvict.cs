using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>R11 第①刀：主街西望"过曝黄墙"定罪实验（R10 独立审稿开的处方）。
    /// 嫌疑人：a) 画外近距暖点光洗墙 b) 墙体材质自身（过亮底色/自发光/unlit）。
    /// 做法：射线鉴定墙本体（物体名/材质/颜色）→ 基准帧 → 逐组关灯关自发光件各拍一帧对照。
    /// 只拍不改不存场景（结束后全部还原）。输出：Logs/VisualAudit/QA_Convict/{a_base,b_no_lamps,c_no_glow,d_no_shop}.png + Editor.log。</summary>
    public static class QAWallConvict
    {
        const string ScenePath = TitleSceneBuilder.GameScenePath;
        static readonly Vector3 Pos = new Vector3(-16f, 1.65f, -10f);
        static readonly Vector3 Look = new Vector3(-53f, 3f, -8f);

        public static void Run()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/VisualAudit/QA_Convict"));   // 本地留存，不进 Assets
                System.IO.Directory.CreateDirectory(folder);

                var go = new GameObject("ConvictCam");
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 70f; cam.nearClipPlane = .05f; cam.farClipPlane = 600f;
                cam.transform.position = Pos; cam.transform.LookAt(Look);
                var extra = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                extra.renderPostProcessing = true;
                var rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt;

                // 0) 射线鉴定：从机位向 ±60° 每 15° 打一发，认墙面本体
                var view = (Look - Pos).normalized;
                for (int a = -60; a <= 60; a += 15)
                {
                    var dir = Quaternion.Euler(0, a, 0) * view;
                    if (Physics.Raycast(Pos, dir, out var hit, 90f))
                    {
                        var rend = hit.collider.GetComponentInParent<MeshRenderer>();
                        var m = rend != null ? rend.sharedMaterial : null;
                        Debug.Log($"[Convict] yaw{a}° → {hit.collider.name} | mat={(m != null ? m.name : "?")}" +
                                  $" | base={(m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F3") : "?")}" +
                                  $" | emi={(m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString("F3") : "?")}" +
                                  $" | dist={hit.distance:F1}");
                    }
                    else Debug.Log($"[Convict] yaw{a}° → 无命中（天空/远处）");
                }
                // 灯清单（含被关的）
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type != LightType.Point) continue;
                    if (l.name.Contains("StreetLight") || l.name.Contains("LampLight") || l.name.Contains("WallLamp") || l.name.Contains("DoorSpill"))
                        Debug.Log($"[Convict] 灯 {l.name} pos={l.transform.position} color={l.color} I={l.intensity} R={l.range} on={l.enabled}");
                }

                Capture(cam, rt, folder + "/a_base.png");

                // 1) 关全部 street 级点光
                var lamps = new System.Collections.Generic.List<Light>();
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Point && l.enabled &&
                        (l.name.Contains("StreetLight") || l.name.Contains("LampLight") || l.name.Contains("WallLamp") || l.name.Contains("DoorSpill")))
                    { l.enabled = false; lamps.Add(l); }
                Capture(cam, rt, folder + "/b_no_lamps.png");
                foreach (var l in lamps) l.enabled = true;

                // 2) 关 P1_Lighting 全部自发光件（假窗光板/灯罩/门口 bulb）
                var glowRoot = GameObject.Find("P1_Lighting");
                var hidden = new System.Collections.Generic.List<Renderer>();
                if (glowRoot != null)
                    foreach (var r in glowRoot.GetComponentsInChildren<Renderer>(true))
                        if (r.enabled) { r.enabled = false; hidden.Add(r); }
                Capture(cam, rt, folder + "/c_no_glow.png");
                foreach (var r in hidden) r.enabled = true;

                // 3) 关书店暖材质件（DisplayGlass + 名含 Warm 的材质持有者）
                var shop = GameObject.Find("Bookshop");
                var hidden2 = new System.Collections.Generic.List<Renderer>();
                if (shop != null)
                    foreach (var r in shop.GetComponentsInChildren<Renderer>(true))
                        if (r.enabled && (r.name == "DisplayGlass" || (r.sharedMaterial != null && r.sharedMaterial.name.Contains("Warm"))))
                        { r.enabled = false; hidden2.Add(r); }
                Capture(cam, rt, folder + "/d_no_shop.png");
                foreach (var r in hidden2) r.enabled = true;

                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
                Debug.Log("[Convict] 定罪实验完成：4 对照帧 + 鉴定日志；场景未保存（全部还原）。");
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static void Capture(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var img = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            img.Apply();
            System.IO.File.WriteAllBytes(path, img.EncodeToPNG());
            RenderTexture.active = old;
            Object.DestroyImmediate(img);
            Debug.Log("[Convict] shot " + System.IO.Path.GetFileName(path));
        }
    }
}
