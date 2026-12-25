using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// R17a 主街实模换装：把 R16 的原件特征件（Box/Arc 拼装）替换为 Blender 实模 FBX（Tools/blender/street_kit_r17a.py）。
    /// 试点为书店与旅馆；门洞、墙体与碰撞契约不动，旧原件仅失活不删除（可回滚）。
    /// </summary>
    public static class P1StreetKitSwap
    {
        const string KitPath = "Assets/Art/Props/StreetKit/";
        const string Materials = TownMVDGenerator.Root + "Art/Materials/P1_Street_";

        [MenuItem("Tools/Group 9/P1/Rebuild Street Kit (R17)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            P1WindowTrim.Apply();
            P1StreetArchitecture.Apply();
            Apply();
            P1LightingSetup.ShapeStreetLightPools();
            P1AtmosphereSetup.Apply();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("主街实模未能保存。");
        }

        public static void Apply()
        {
            var env = GameObject.Find("GeneratedEnvironment");
            if (env == null) throw new InvalidOperationException("缺少生成街区。");
            var arch = GameObject.Find(P1StreetArchitecture.RootName);
            if (arch == null) throw new InvalidOperationException("先运行 P1StreetArchitecture.Apply 再换装实模。");
            foreach (var building in BlockLayout.Load().shops)
            {
                var front = arch.transform.Find("Street_" + building.id);
                if (front == null) throw new InvalidOperationException($"缺少 Street_{building.id}。");
                for (int i = front.childCount - 1; i >= 0; i--)   // 幂等：清掉上轮实模再摆
                    if (front.GetChild(i).name.StartsWith("Kit_", StringComparison.Ordinal))
                        Object.DestroyImmediate(front.GetChild(i).gameObject);
                float z = -building.depth / 2f;
                var existing = env.transform.Find(building.id);
                float door = existing.Find("RecessedDoor").localPosition.x;
                switch (building.id)
                {
                    case "Bookshop":
                        SwapEmblem(front, door - 1.08f, z);
                        SwapChimney(front, existing);
                        PlaceBookshopVitrine(front, z);
                        break;
                    case "Hotel":
                        SwapPortal(front, door, z);
                        Place(front, "dormer", new Vector3(-1.69f, building.height + 1.86f, z + 2.55f));
                        var secondaryDormer = Place(front, "dormer", new Vector3(1.93f, building.height + 1.74f, z + 2.73f));
                        secondaryDormer.transform.localScale *= .89f;
                        Disable(front, "Dormer");
                        SwapEmblem(front, door - 1.35f, z);
                        SwapChimney(front, existing);
                        break;
                    // —— R17c 五栋（Tools/blender/street_kit_r17c.py，设计稿 v2 §四–§八）——
                    case "Photo":
                        // R17g：全尺寸山墙顶高=h+2.70，沉 .80 → 顶 9.15 次高压旅馆 9.20（原 .75 会与旅馆平头）
                        Place(front, "photo", new Vector3(0, building.height - .80f, z));
                        Disable(front, "GableMasonry", "SteppedCoping", "Oculus", "Lens");
                        break;
                    case "Grocery":
                    {
                        // 棚根 2.3 高线，波纹棚通长出挑；R17g：FBX 内手推车坡/缘石随棚挂在 ~0.40m，
                        // 落回北排铺面顶 0.0825（设计 §五：踏步×2+手推车坡在门口地面，磨光无倒角）。
                        var grocery = Place(front, "grocery", new Vector3(0, 2.30f, z));
                        DropToSidewalk(grocery.transform, "GEO-Cart", front.TransformPoint(new Vector3(0, .0825f, 0)).y);
                        Disable(front, "GrocerCanopy", "CanopyDrip", "Grocer", "DeliveryRail");
                        break;
                    }
                    case "Repairs":
                        Place(front, "repair", new Vector3(.9f, 0, z));                    // 卷帘对店窗带，基准在地面
                        Disable(front, "RepairCanopy", "CanopyDrip", "ExtractorStack", "DuctCollar", "Tools");
                        break;
                    case "Cafe":
                        Place(front, "cafe", new Vector3(0, 0, z));                        // 凸窗带 2.15–3.75，打断束带层
                        Disable(front, "Bay", "Coffee");
                        break;
                    case "Tailor":
                        SwapTailor(front, existing, door, z);
                        Disable(front, "ShutterLeaf", "ShutterLouvre", "Shears");
                        break;
                }
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        static void SwapPortal(Transform front, float door, float z)
        {
            // 原点=拱心；R16 弧面从 z-0.24 向墙内 0.195，故取深度中心 z-0.1425。
            Place(front, "portal", new Vector3(door, 2.40f, z - .1425f));
            Disable(front, "StonePortal", "PortalPier", "PortalBase", "Keystone");
        }

        static void SwapEmblem(Transform front, float x, float z)
        {
            // R17g：壳体贴墙——挂臂墙贴板背缘在原点 +0.465，原 z-0.70 会整组悬空 23.5cm；
            // 浮雕件由 P1StreetArchitecture.Emblem 同步改挂 z-0.415 基准，仍落在凹面板前 5cm。
            Place(front, "emblem", new Vector3(x, 3.70f, z - .415f));
            foreach (Transform child in front)
                if (child.name is "HangingArm" or "OpenBook" or "RoomKey" or "Shears" or "Lens" or "Tools")
                    child.gameObject.SetActive(false);
        }

        static void SwapChimney(Transform front, Transform building)
        {
            var old = building.Find("Chimney");
            if (old == null) return;
            var bounds = old.GetComponent<MeshRenderer>().bounds;
            var baseCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Place(front, "chimney", front.InverseTransformPoint(baseCenter));
            old.gameObject.SetActive(false);
            var cap = building.Find("ChimneyCap");
            if (cap != null) cap.gameObject.SetActive(false);
        }

        /// <summary>R17c 裁缝铺：一套 FBX 三角度百叶模（A15/B40/C65）+ 针线悬挂招，按窗择模错落。</summary>
        static void SwapTailor(Transform front, Transform building, float door, float z)
        {
            var sign = Place(front, "tailor", new Vector3(door - 1.05f, 2.90f, z));   // 门侧墙点挂招
            KeepOnly(sign, "Sign");
            string[] variants = { "A", "B", "C", "B" };                                // 15°/40°/65°/40° 错落（设计稿 §八）
            int n = 0;
            foreach (Transform w in building)
            {
                if (w.name != "RecessedWindow") continue;
                if (w.localPosition.x < -.6f) continue;                                 // 同 R16 锚点逻辑：临街右窗组
                var kit = Place(front, "tailor", new Vector3(w.localPosition.x, w.localPosition.y, z));
                KeepOnly(kit, "Louver" + variants[n % variants.Length]);
                n++;
                if (n >= variants.Length) break;
            }
        }

        /// <summary>把套件内 GEO-&lt;prefix&gt;* 子件整体下沉，使其最低渲染点落到目标地面高度（按实际包围盒，不依赖 FBX 内常数）。</summary>
        static void DropToSidewalk(Transform kit, string prefix, float sidewalkTop)
        {
            float lowest = float.MaxValue;
            var parts = new System.Collections.Generic.List<Renderer>();
            foreach (Transform child in kit)
                if (child.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var r = child.GetComponent<Renderer>();
                    if (r == null) continue;
                    parts.Add(r);
                    lowest = Mathf.Min(lowest, r.bounds.min.y);
                }
            if (parts.Count == 0 || lowest > sidewalkTop + 5f) return;   // 挂点异常高过 5m 视为 FBX 结构变化，保持原位待人工核
            float drop = sidewalkTop - lowest;
            foreach (var r in parts)
                r.transform.localPosition += Vector3.down * drop / Mathf.Max(kit.lossyScale.y, .0001f);
        }

        /// <summary>套件内只留 GEO-&lt;prefix&gt;* 子件（其余失活不删，可回滚）。</summary>
        static void KeepOnly(GameObject kit, string prefix)
        {
            foreach (Transform child in kit.transform)
                child.gameObject.SetActive(child.name.StartsWith("GEO-" + prefix, StringComparison.Ordinal));
        }

        internal static GameObject Place(Transform front, string kit, Vector3 local)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + $"kit_{kit}.fbx");
            if (prefab == null) throw new FileNotFoundException(KitPath + $"kit_{kit}.fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, front);
            model.name = "Kit_" + kit;
            model.transform.localPosition = local;
            model.transform.localRotation = Quaternion.identity;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                int at = renderer.name.LastIndexOf('@');
                string key = at < 0 ? "stone" : renderer.name.Substring(at + 1).ToLowerInvariant();
                renderer.sharedMaterial = key switch
                {
                    "stone" => Load("DressedStone"),
                    "iron" => Load("RoofIron"),
                    "wood" => Load("Joinery"),
                    "brick" => Load("GableBrick"),
                    "brass" => BVBuilder.PbrMat("#8A6D3B", .35f),  // R17c 黄铜：oculus 框/残字板（设计稿 §四）
                    "zinc" => BVBuilder.PbrMat("#3D434B", .55f),   // R17c 锌皮：锯齿顶/波纹棚/排风管（§四–§六）
                    "paint" => BVBuilder.PbrMat("#3D434B", .72f),  // R17c 铅灰漆木：百叶（§八）
                    // —— R17d 书店橱窗（设计稿 §二 材质键）——
                    "leather" => BVBuilder.PbrMat("#6E4A35", .72f),  // 皮革装帧：铁锈褐变体入族
                    "glow" => BookshopLampGlow(),                    // 银行灯灯颈缝：烛金 emissive 剪影（非 Light）
                    "dark" when renderer.name.StartsWith("GEO-LedgerPages", StringComparison.Ordinal) => BookshopLedgerPaper(),
                    "dark" when renderer.name.Contains("Pages", StringComparison.Ordinal) => BVBuilder.PbrMat("#8F8672", .8f),
                    "dark" => BVBuilder.PbrMat("#1B2620", .5f),    // 墨绿罩/中缝/书头布/切口刷色
                    _ => BVBuilder.PbrMat("#14161A", .3f),
                };
            }
            return model;
        }

        /// <summary>R17d 橱窗陈列台：kit_bookshop（账本台/银行灯/书堆/地图架）。
        /// 橱窗盒 = 玻璃 wall+.15 ～ 暖后墙 wall+1.05，净深 0.90；kit 进深 0.93（地图唇 -0.64 ～ 桌背 +0.29）。
        /// 落位 z=wall+.81：桌背嵌入暖墙 9cm（读作"推到墙根"，不透明墙板遮断），地图唇贴玻璃面 2mm
        /// （玻璃 renderer 早已禁用露真 3D；唇 x 段落在棂条之间不咬木）。x=-0.85：视觉重心居橱窗中线
        /// （glazing=-0.73）微西，门侧（+2.62）留给 DoorGapGlow 漏光。</summary>
        static void PlaceBookshopVitrine(Transform front, float z)
        {
            Place(front, "bookshop", new Vector3(-0.85f, 0f, z + 0.81f));
        }

        /// <summary>银行灯灯颈缝材质（持久化，T59 断言锚点）：烛金 emissive ×2.8——玻璃外读作罩下亮缝。
        /// 注意不走 BVBuilder.PbrMat：那是按 (hex,smoothness) 共享的缓存资产，事后 mutate 会污染全项目同键使用者
        /// （R17f 旅馆/店堂门缝共抢 Proc_D9A441_0.10 的教训）——发光材质一律独立资产。</summary>
        static Material BookshopLampGlow()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_BookshopLampGlow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_BookshopLampGlow" };
                ColorUtility.TryParseHtmlString("#D9A441", out var amber);
                m.color = amber;
                m.SetFloat("_Smoothness", .25f);
                AssetDatabase.CreateAsset(m, path);
            }
            m.EnableKeyword("_EMISSION");
            ColorUtility.TryParseHtmlString("#D9A441", out var glow);
            m.SetColor("_EmissionColor", glow.linear * 2.8f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // 账页承接银行灯的近处暖光，单独的材质让其他书页保持原有亮度。
        static Material BookshopLedgerPaper()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_BookshopLedgerPaper.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_BookshopLedgerPaper" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = new Color32(0xCF, 0xC4, 0xAE, 0xFF);
            material.SetFloat("_Smoothness", .28f);
            material.SetColor("_EmissionColor", new Color(.62f, .34f, .14f));
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Load(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat");
            if (material == null) throw new FileNotFoundException(Materials + name + ".mat（由 P1StreetArchitecture.Apply 生成）");
            return material;
        }

        static void Disable(Transform front, params string[] prefixes)
        {
            foreach (Transform child in front)
                foreach (string prefix in prefixes)
                    if (child.name.StartsWith(prefix, StringComparison.Ordinal))
                        child.gameObject.SetActive(false);
        }
    }
}
