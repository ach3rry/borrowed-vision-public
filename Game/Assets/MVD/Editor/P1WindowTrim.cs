using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>R14 Phase 0 街道件：消灭"打孔窗"与"墙脚干死"两个词（见场景设计稿·附 词汇表）。
    /// ① 窗三件套：主街走廊每扇窗下沿加窗台石（外挑+滴水收边）+ 上沿窗楣——近景立面可读性的来源；
    /// ② 溅水带：临街墙面根部 0.6m 深湿暗带（词典§一"墙面分三带"的底带落地，风化#2）。
    /// 只加 box 构件不碰任何源材质/场景物；Root 幂等重建。挂 P1Batch ⑤c（P1FacadeNightPass 之后）。</summary>
    public static class P1WindowTrim
    {
        [MenuItem("Tools/Group 9/P1/P1 Window Trim + Splash Band")]
        public static void Run()
        {
            try { Debug.Log("[P1WindowTrim] " + Apply()); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // 主街走廊（与 P1LightingSetup.WindowGlow 同一过滤口径，保证两针看的是同一批窗）
        const float X0 = -53f, X1 = -16f, Z0 = -32f, Z1 = 32f;

        public static string Apply()
        {
            var root = BVBuilder.Root("P1_WindowTrim");
            var trim = BVBuilder.PbrMat("#454C55", .62f);   // R14b：湿石构件（复审"构件对光零响应"——光滑度提到路灯可咬）
            var damp = BVBuilder.PbrMat("#1C2025", .55f);   // 溅水带：深+湿（roughness 低=灯下有高光）

            int sills = 0, lintels = 0, bands = 0;

            // —— ① 窗三件套（窗台石+滴水收边+窗楣）——
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name != "WindowGlass" && r.name != "InsetGlass") continue;
                var b = r.bounds;
                var c = b.center;
                if (c.x < X0 || c.x > X1 || c.z < Z0 || c.z > Z1) continue;
                var n = r.transform.rotation * Vector3.back;      // 朝街外法线（同 WindowGlow 约定）
                if (Mathf.Abs(n.y) > .4f) continue;               // 天窗/地窗不装

                float off = b.extents.z + .045f;                  // 构件外挑量
                // 窗台石：比窗洞宽一拳、外挑、顶面微斜（用微旋转近似）
                var sill = BVBuilder.Box($"P1_Sill_{c.x:F0}_{c.z:F0}_{c.y:F0}",
                    new Vector3(b.size.x + .14f, .07f, .17f),
                    c + n * off + Vector3.down * (b.extents.y + .035f), trim, root, collision: false);
                sill.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(-4f, 0, 0);
                // 滴水收边：窗台外沿下再退一线（雨水离开墙面走——"水有来处有去处"）
                BVBuilder.Box($"P1_Drip_{c.x:F0}_{c.z:F0}_{c.y:F0}",
                    new Vector3(b.size.x + .08f, .025f, .09f),
                    c + n * (off + .05f) + Vector3.down * (b.extents.y + .082f), trim, root, collision: false);
                // 窗楣：过梁带，压住"挖洞感"
                BVBuilder.Box($"P1_Lintel_{c.x:F0}_{c.z:F0}_{c.y:F0}",
                    new Vector3(b.size.x + .14f, .09f, .10f),
                    c + n * (b.extents.z + .02f) + Vector3.up * (b.extents.y + .045f), trim, root, collision: false);
                sills++;
            }

            // —— ② 溅水带（墙根 0.5-0.8m 深湿带 + 雨垂痕竖舌）——
            //     R14b 复审："一条整齐直线暗边=贴纸感"——带高加噪声、带上沿伸 1-2 条竖向暗舌（词典·风化#1 雨垂痕）
            var rng = new System.Random(20011123);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                // 连续墙面已经由 P1FacadeCraft 负责。只处理确实落地的独立正墙。
                if (!r.enabled || (r.name != "FrontWall" && r.name != "FrontWallWing")) continue;
                var b = r.bounds;
                var c = b.center;
                if (c.x < X0 - 4 || c.x > X1 + 4 || c.z < Z0 || c.z > Z1) continue;
                var n = r.transform.rotation * Vector3.back;
                if (b.min.y < -.3f || b.min.y > .35f || b.size.y < 2.6f ||
                    Mathf.Abs(n.z) < .9f || b.size.z > .7f) continue;
                // 沿面内切：带长随 bounds 水平尺寸、贴墙面外凸 3.5cm
                float len = b.size.x * .985f;
                float bh = .5f + (float)rng.NextDouble() * .3f;                   // 带高噪声：湿线不齐
                var size = new Vector3(len, bh, .035f);
                var pos = c + n * (b.extents.z + .02f);
                pos.y = b.min.y + bh * .5f;
                BVBuilder.Box($"P1_Splash_{c.x:F0}_{c.z:F0}", size, pos, damp, root, collision: false);
                // 雨垂痕：带上沿伸出的竖向暗舌（水从墙里"走"过的证据）
                int tongues = 1 + (int)(rng.NextDouble() * 2);
                for (int tg = 0; tg < tongues; tg++)
                {
                    float th = .6f + (float)rng.NextDouble() * 1.2f;
                    float f = .15f + (float)rng.NextDouble() * .7f;               // 沿带长的随机落点
                    var tpos = pos + Vector3.right * ((f - .5f) * len)
                             + Vector3.up * (bh * .5f + th * .5f);
                    var tsize = new Vector3(.1f, th, .03f);
                    BVBuilder.Box($"P1_DripStreak_{c.x:F0}_{c.z:F0}_{tg}", tsize, tpos, damp, root, collision: false);
                }
                bands++;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return $"窗三件套 {sills} 樘（台{ sills }+滴{ sills }+楣{ sills }）/ 溅水带 {bands} 面。复核：act2_facade_close 看窗，street_mid 看墙根。";
        }
    }
}
