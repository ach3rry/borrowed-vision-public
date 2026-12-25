using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// R17b 立面分格纪律与视差假室内：
    /// ① 全街窗玻璃（WindowGlass/InsetGlass/DisplayGlass）换 BV/InteriorMap 假室内材质——窗内可读、烛金按 hash 配给；
    /// ② 老虎窗洞口补"未眠的房"亮档玻璃；南排 Cafe 补一枚烛金锚点窗（审片处方）；
    /// ③ 路灯几何置换 Poly Haven street_lamp_01（旧杆失活可回滚，点光与发光条迁移到新灯头，灯数不变）；
    /// ④ 旅馆门缝漏光卡（门没关严，里面有灯——零灯耗的重要性照明）。
    /// 棂条截面与分格纪律在 IndustrialStreet 生成器内（阶梯截面浮出玻璃面+门中线对位）。
    /// </summary>
    public static class P1Fenestration
    {
        const string LampFbx = "Assets/Art/Props/PolyHaven/street_lamp_01/street_lamp_01_1k.fbx";
        const float X0 = -53f, X1 = -16f, Z0 = -32f, Z1 = 32f;

        [MenuItem("Tools/Group 9/P1/Rebuild Fenestration (R17b)")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(TitleSceneBuilder.GameScenePath);
            RebuildShopBuildings();
            P1LightingSetup.Apply();
            P1FacadeNightPass.Apply();
            P1FacadeCraft.Apply();
            P1WindowTrim.Apply();
            P1StreetArchitecture.Apply();
            P1StreetKitSwap.Apply();
            Apply();
            P1StreetDressing.Apply();   // R17e：湿街/接触/背雾/灯锥（依赖灯光先就位）
            P1AtmosphereSetup.Apply();  // R17f：半链补大气——R17b 起此链漏跑大气针，曝光欠账停在 -0.6EV（视觉模型四机位一致判词"黑位压死"的根因）
            P1RainFX.Apply();           // 雨幕、天际光带、西端街灯、门缝漏光及湿瓦高光
            P1GameplayWire.RepairAfterRebuild();   // 重建链会重铺临街建筑：已接玩法的场景要把书店死门重新关回去
            P1FiveActFinishes.Apply();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("立面分格轮未能保存场景。");
            Debug.Log($"[P1Fenestration] 场景已保存：{scene.path}");
        }

        /// <summary>
        /// R17b 分格纪律的载体：七栋商住楼整楼重铺（IndustrialStreet 生成器已带新棂条截面与门中线对位）。
        /// 必须先于一切依赖楼体 bounds 的针剂（灯光/湿化/立面/窗三件套/实模）执行。
        /// </summary>
        public static void RebuildShopBuildings()
        {
            var env = GameObject.Find("GeneratedEnvironment");
            if (env == null) throw new InvalidOperationException("缺少生成街区。");
            var layout = BlockLayout.Load();
            var geo = new BlockGeometry(env.transform, 4, layout.windowModule);   // stage4 = 工业夜景细节全开
            var street = new IndustrialStreet(geo);
            foreach (var shop in layout.shops)
            {
                var old = env.transform.Find(shop.id);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                street.Build(shop);
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[P1Fenestration] 七楼分格纪律重铺完成（棂条浮出玻璃+门中线对位）。");
        }

        /// <summary>楼宇生成器重建后由批处理链调用（P1LightingSetup 之后，大气之前）。</summary>
        public static void Apply()
        {
            var root = BVBuilder.Root("P1_Fenestration");
            for (int i = root.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.GetChild(i).gameObject);   // 幂等：清上轮产物再摆
            RetireWindowGlowPanels();   // 假窗光板(玻璃外2cm opaque)会挡死假室内——亮窗职能由 InteriorMap tier 接管
            InteriorWindows();
            DormerLights(root);
            CafeAnchorWindow();
            SwapStreetLamps(root);
            HotelDoorGapGlow(root);
            CoolDownPhotoFacade();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        /// <summary>撤掉 P1LightingSetup 的假窗光板：opaque 面板贴在玻璃外侧会挡死假室内视差。</summary>
        static void RetireWindowGlowPanels()
        {
            var holder = GameObject.Find("P1_Lighting")?.transform.Find("WindowGlow");
            if (holder == null) return;
            int removed = 0;
            for (int i = holder.childCount - 1; i >= 0; i--)
                if (holder.GetChild(i).name.StartsWith("P1_WindowGlow_", StringComparison.Ordinal))
                { Object.DestroyImmediate(holder.GetChild(i).gameObject); removed++; }
            Debug.Log($"[P1Fenestration] 撤假窗光板 {removed} 面（InteriorMap tier 接管亮窗配给）。");
        }

        static Material Interior(string name, float litRatio, float depth, float forcedTier = -1)
        {
            var shader = Shader.Find("Group9/BV/InteriorMap");
            if (shader == null) throw new FileNotFoundException("BV/InteriorMap shader 未编译（Art/RainyTown/Shaders/InteriorMap.shader）。");
            var path = $"{TownMVDGenerator.Root}Art/Materials/P1_Interior_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetFloat("_LitRatio", litRatio);
            mat.SetFloat("_InteriorDepth", depth);
            mat.SetFloat("_ForcedTier", forcedTier);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // —— ① 全街窗玻璃换假室内（R17d v2：店堂橱窗按楼路由书架行材质）——
        static void InteriorWindows()
        {
            var window = Interior("Window", .28f, 2.4f);
            var resident = Interior("Resident", 0f, 2.4f, forcedTier: 1);
            var shop = Interior("Shopfront", .18f, 3.6f);
            var bookshopUp = ShelfInterior("BookshopUp", 0f, 2.4f, 4f, .35f, .08f, .034f,
                new[] { "#242830", "#45484A", "#644B36", "#343B40" }, forcedTier: 1);
            var grocery = ShelfInterior("GroceryCans", .18f, 3.6f, 3f, .06f, 0f, .075f,
                new[] { "#3D434B", "#6E4A35", "#4A4A42", "#14161A" });   // 杂货=罐头行：宽列均匀无斜倚
            var repairs = ShelfInterior("RepairsTools", .18f, 3.6f, 2f, .55f, .18f, .05f,
                new[] { "#14161A", "#3D434B", "#565E52", "#6E4A35" });   // 修理=工具板行：稀疏乱高差
            int wins = 0, shops = 0, shelves = 0, dimmed = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.name != "WindowGlass" && r.name != "InsetGlass" && r.name != "DisplayGlass") continue;
                var c = r.bounds.center;
                if (c.x < X0 || c.x > X1 || c.z < Z0 || c.z > Z1) continue;
                string owner = BuildingOf(r.transform);
                if (r.name == "DisplayGlass")
                {
                    r.sharedMaterial = owner switch { "Grocery" => grocery, "Repairs" => repairs, _ => shop };
                    shops++;
                }
                else if (owner == "Bookshop") { r.sharedMaterial = bookshopUp; shelves++; }
                else if (owner == "Hotel" && r.transform.parent.Find("HotelSashWindow") != null)
                {
                    int column = Mathf.Clamp(Mathf.RoundToInt((c.x + 44f) / 2.48f), 0, 2);
                    string tier = column == 0 ? "Dark" : column == 1 ? "Curtain" : "Reflection";
                    r.sharedMaterial = Interior("Hotel" + tier, 0f, 2.4f, column == 2 ? 1 : 0);
                    wins++;
                }
                else if (r.name == "WindowGlass" && c.x >= -52f && c.x <= -20f && c.y >= 4.2f && Mathf.Abs(c.z) >= 4f)
                {
                    // 普通住户窗降亮，CafeAnchorWindow 随后恢复南街锚点。
                    r.sharedMaterial = resident;
                    dimmed++;
                }
                else { r.sharedMaterial = window; wins++; }
            }
            Debug.Log($"[P1Fenestration] 假室内窗 {wins} 樘、店堂橱窗 {shops} 面、书店书架窗 {shelves} 樘、降亮住户窗 {dimmed} 樘。");
        }

        /// <summary>向上找归属楼栋名（WindowGlass 挂在 RecessedWindow 组下，DisplayGlass 直挂楼根）。</summary>
        static string BuildingOf(Transform t)
        {
            while (t != null)
            {
                if (t.parent != null && t.parent.name == "GeneratedEnvironment") return t.name;
                t = t.parent;
            }
            return "";
        }

        /// <summary>R17d v2：Interior 基础上写书架行参数（持久化 .mat，重跑值不变——T59 断言锚点）。</summary>
        static Material ShelfInterior(string name, float litRatio, float depth, float rows, float jitter,
                                      float lean, float width, string[] paletteHex, float forcedTier = -1)
        {
            var mat = Interior(name, litRatio, depth, forcedTier);
            mat.SetFloat("_ShelfRows", rows);
            mat.SetFloat("_SpineJitter", jitter);
            mat.SetFloat("_SpineLean", lean);
            mat.SetFloat("_SpineWidth", width);
            // 材质颜色数组不会随 .mat 序列化，逐个颜色属性可在重启和构建后还原书脊色。
            for (int i = 0; i < paletteHex.Length; i++)
            {
                ColorUtility.TryParseHtmlString(paletteHex[i], out var color);
                mat.SetColor($"_SpineColor{i}", color);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // —— ② 老虎窗"未眠的房" ——
        static void DormerLights(Transform root)
        {
            var dormer = Interior("Dormer", 0f, 2.0f, forcedTier: 2);
            // R17L 刀2：roofline 老虎窗暖光 198 超契约带（179-184）——_WarmColor 自基准 ×0.88 全体入带；
            // 旅馆双生窗其一另开 DormerB ×0.78（审片刀3"破对称"预支），对望主角一明一暗。
            // 幂等：基准取 shader 默认值 (0.85,0.64,0.25)，绝不读材质现值再乘——否则每次重建累乘衰减
            //（2026-11-24 勘误：旧写法读 GetColor 再乘，靠上游重置才没无限变暗）。
            var warm = new Color(.85f, .64f, .25f, 1f);
            dormer.SetColor("_WarmColor", warm * .88f);
            var dormerB = Interior("DormerB", 0f, 2.0f, forcedTier: 1);
            dormerB.SetColor("_WarmColor", warm * .78f);
            bool hotelTwinDimmed = false;
            int placed = 0;
            foreach (var front in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (front == null) continue;   // 快照含本轮已销毁件（如上轮 DormerInteriorGlass），假 null 守卫
                if (!front.name.StartsWith("Street_", StringComparison.Ordinal)) continue;
                for (int i = front.childCount - 1; i >= 0; i--)
                {
                    var kit = front.GetChild(i);
                    if (!kit.name.StartsWith("Kit_dormer", StringComparison.Ordinal)) continue;
                    for (int d = kit.childCount - 1; d >= 0; d--)          // 幂等：清上轮挂在 kit 下的旧玻璃
                        if (kit.GetChild(d).name == "DormerInteriorGlass")
                            Object.DestroyImmediate(kit.GetChild(d).gameObject);
                    var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(glass.GetComponent<Collider>());
                    glass.name = "DormerInteriorGlass";
                    glass.transform.SetParent(kit, false);                 // quad 不转身：面朝墙内，shader 双面渲染
                    glass.transform.localPosition = new Vector3(0, .53f, -.50f);
                    glass.transform.localScale = new Vector3(.84f, .70f, 1);
                    bool hotelTwin = !hotelTwinDimmed && Mathf.Abs(kit.position.x + 41f) < 6f;
                    glass.GetComponent<MeshRenderer>().sharedMaterial = hotelTwin ? dormerB : dormer;
                    if (hotelTwin) hotelTwinDimmed = true;
                    placed++;
                }
            }
            Debug.Log($"[P1Fenestration] 老虎窗未眠房 {placed} 扇。");
        }

        // —— ③ 南排烛金锚点（shopfronts_south 机位焦点债）——
        static void CafeAnchorWindow()
        {
            var anchor = Interior("Anchor", 0f, 2.4f, forcedTier: 2);
            // R17f 英雄窗：_WarmColor ×1.9 于普通烛金（视觉模型判词"四扇同亮无焦点层级"），
            // 灯光斑 lerp 目标随之抬高 → 唯一爆点，其余 tier2 窗退为陪衬。
            anchor.SetColor("_WarmColor", new Color(1.62f, 1.22f, .47f));
            MeshRenderer target = null; float bestX = float.MinValue;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.name != "WindowGlass") continue;
                var c = r.bounds.center;
                if (c.z > -11f || c.z < -19f || Mathf.Abs(c.x + 37.5f) > 4.5f || c.y < 4f) continue;   // Cafe 临街上层窗
                if (c.x > bestX) { bestX = c.x; target = r; }
            }
            if (target != null)
            {
                target.sharedMaterial = anchor;
                Debug.Log($"[P1Fenestration] 南排锚点窗落在 x={target.bounds.center.x:F1}。");
            }
        }

        // —— ④ 路灯置换（几何换代，灯数契约不动）——
        static void SwapStreetLamps(Transform root)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampFbx);
            if (prefab == null) throw new FileNotFoundException(LampFbx);
            var iron = BVBuilder.PbrMat("#3D434B", .55f);
            int swapped = 0, lightsMoved = 0;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr.name != "StreetLamp" || tr.parent == null) continue;
                if (!tr.Find("LampDiffuser")) continue;
                tr.gameObject.SetActive(true);   // 复役退役杆：重算 bounds、确定性重摆（上轮保存后杆已 inactive，
                                                 // 若只认激活杆，重放时旧套件被 Root 清掉后再也建不回来——灯全灭）
                var head = tr.Find("LampDiffuser").GetComponent<MeshRenderer>().bounds.center;
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                lamp.name = $"LampSwap_{tr.position.x:F0}_{tr.position.z:F0}";
                // FBX 的灯杆沿局部 Z 轴；导入根旋转把它扶直，不能用街灯朝向覆盖。
                lamp.transform.SetPositionAndRotation(tr.position, tr.rotation * lamp.transform.localRotation);
                float rawH = 0f;
                foreach (var rr in lamp.GetComponentsInChildren<MeshRenderer>())
                    rawH = Mathf.Max(rawH, rr.bounds.max.y - lamp.transform.position.y);
                if (rawH <= .1f) throw new InvalidOperationException($"{lamp.name} 导入高度异常");
                lamp.transform.localScale *= 5.95f / rawH;
                if (!TryGetSwapLampBulb(lamp.transform, out var lampHead) || lampHead.y < tr.position.y + 4f)
                    throw new InvalidOperationException($"{lamp.name} 灯泡位置异常：{lampHead}");
                // R17L 刀2：专用灯玻璃资产（修刀1b引入的共享污染——BVBuilder.PbrMat 是 (hex,smoothness)
                // 缓存资产，就地 SetColor 会传染全项目同键使用者；见 P1StreetKitSwap:213 的同类警告）。
                // 发射=cold×0.6：-41 号灯玻璃 HDR 0.55→~0.33，后期 214 压进 ≤170 契约带。
                SetSwapLampMaterials(lamp.transform, SwapLampGlass(), iron);
                // 点光与发光条迁移到新灯头（P1_Lighting 产物，位置随新几何）
                var lighting = GameObject.Find("P1_Lighting")?.transform.Find("StreetLights");
                if (lighting != null)
                    for (int i = 0; i < lighting.childCount; i++)
                    {
                        var child = lighting.GetChild(i);
                        if (Vector3.Distance(child.position, head) >= 1.4f) continue;
                        float drop = child.GetComponent<Light>() != null ? .2f : .34f;
                        child.position = lampHead + Vector3.down * drop;
                        lightsMoved++;
                    }
                if (lamp.name == "LampSwap_-19_-19") FitTavernApproachLamp(lamp.transform);
                tr.gameObject.SetActive(false);                          // 旧杆退役（可回滚）
                swapped++;
            }
            Debug.Log($"[P1Fenestration] 路灯置换 {swapped} 盏，迁移点光/发光条 {lightsMoved} 件。");
        }

        internal static void FitTavernApproachLamp(Transform lamp)
        {
            if (lamp == null) return;
            const float pavementX = -19.70f;
            var offset = Vector3.right * (pavementX - lamp.position.x);
            if (Mathf.Abs(offset.x) < .001f) return;
            if (!TryGetSwapLampBulb(lamp, out var bulb))
                throw new InvalidOperationException("缺酒馆入口路灯的灯泡锚点。");
            lamp.position += offset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            var lights = GameObject.Find("P1_Lighting/StreetLights")?.transform;
            if (lights == null) return;
            foreach (Transform light in lights)
                if (Vector3.Distance(light.position, bulb) < .65f) light.position += offset;
        }

        // —— ⑤ 旅馆门缝漏光（零灯耗：门没关严，里面灯亮着）——
        static Material[] LampSourceMaterials(MeshRenderer renderer)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
            return (source != null ? source : renderer).sharedMaterials;
        }

        internal static bool TryGetSwapLampBulb(Transform fixture, out Vector3 head)
        {
            foreach (var renderer in fixture.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var slots = LampSourceMaterials(renderer);
                for (int i = 0; i < slots.Length && i < mesh.subMeshCount; i++)
                {
                    if (slots[i] == null || !slots[i].name.EndsWith("_bulb", StringComparison.OrdinalIgnoreCase)) continue;
                    head = renderer.transform.TransformPoint(mesh.GetSubMesh(i).bounds.center);
                    return true;
                }
            }
            head = default;
            return false;
        }

        /// <summary>R17L 刀2：置换灯专用玻璃材质（资产化，铅灰暗反照率 + 冷辉降档）。
        /// 不走 BVBuilder.PbrMat 缓存（mutate 传染）；发射挂接 ColdLampGlow 权威再 ×0.6 降档。</summary>
        internal static Material SwapLampGlass()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_SwapLampGlass.mat";
            ColorUtility.TryParseHtmlString("#343A40", out var lead);
            // 先把要写进去的值全部算好（ColdLampGlow() 会触碰 AssetDatabase——不能夹在设属性与存盘之间，
            // 否则 _EMISSION 关键字不落盘：材质文件里有 _EmissionColor 却不发光。2026-11-24 由 T58 抓出）。
            var emission = P1LightingSetup.ColdLampGlow().GetColor("_EmissionColor") * .42f;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_SwapLampGlass" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", lead);
            material.SetFloat("_Smoothness", .6f);
            material.SetFloat("_Metallic", 0f);
            // 关键坑（QA_R4 复盘坐实，见 P1LightingSetup.EnsureMat）：脚本新建材质的 GI 标志默认 EmissiveIsBlack，
            // 导入期会把 _EMISSION 关键字整个剥掉——必须显式 RealtimeEmissive + EnableKeyword 双保险。
            // 2026-11-24：本函数此前漏了这一句，灯玻璃材质存盘后 _EMISSION 丢失、灯泡不发光，由 T58 抓出。
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void SetSwapLampMaterials(Transform fixture, Material glow, Material body = null)
        {
            foreach (var renderer in fixture.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = LampSourceMaterials(renderer);
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length && i < materials.Length; i++)
                {
                    string name = slots[i] != null ? slots[i].name : string.Empty;
                    if (name.EndsWith("_glass", StringComparison.OrdinalIgnoreCase) || name.EndsWith("_bulb", StringComparison.OrdinalIgnoreCase))
                        materials[i] = glow;
                    else if (body != null) materials[i] = body;
                }
                renderer.sharedMaterials = materials;
            }
        }

        static void HotelDoorGapGlow(Transform root)
        {
            var env = GameObject.Find("GeneratedEnvironment");
            var hotel = env?.transform.Find("Hotel");
            var door = hotel?.Find("RecessedDoor");
            if (door == null) { Debug.LogWarning("[P1Fenestration] 旅馆门未找到，门缝漏光跳过。"); return; }
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "HotelDoorGapGlow";
            glow.transform.SetParent(root, false);
            glow.transform.position = door.position + door.forward * 0.12f;    // 门内侧 12cm（屋内）
            glow.transform.rotation = Quaternion.LookRotation(-door.forward);  // 面朝街，光从门缝漏出
            glow.transform.localScale = new Vector3(1.34f, 2.72f, 1);          // 大于门洞一圈→光从缝里漏
            glow.GetComponent<MeshRenderer>().sharedMaterial = HotelGlowMat();
        }

        /// <summary>旅馆门缝漏光材质（独立持久化资产）：R17f 起不再落在共享 Proc_D9A441_0.10 上——
        /// 旧版本针与 P1RainFX.ExtraDoorGlows（2.6）先后 mutate 同一缓存资产，后写者赢，旅馆被陪衬档覆盖。</summary>
        static Material HotelGlowMat()
        {
            const string path = TownMVDGenerator.Root + "Art/Materials/P1_HotelDoorGapGlow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "P1_HotelDoorGapGlow" };
                ColorUtility.TryParseHtmlString("#D9A441", out var amber);
                m.color = amber;
                m.SetFloat("_Smoothness", .1f);
                AssetDatabase.CreateAsset(m, path);
            }
            m.EnableKeyword("_EMISSION");
            ColorUtility.TryParseHtmlString("#D9A441", out var glow);
            m.SetColor("_EmissionColor", glow.linear * 3.2f);   // R17e 实测：8-15/255 低于 12 下限 → ×3.2 提到可读（仍非爆灯）
            EditorUtility.SetDirty(m);
            return m;
        }

        // —— ⑥ Photo 白楼冷亮压档（roofline 争焦者降一档）——
        static void CoolDownPhotoFacade()
        {
            var arch = GameObject.Find(P1StreetArchitecture.RootName);
            var front = arch?.transform.Find("Street_Photo");
            if (front == null) return;
            int cooled = 0;
            foreach (var r in front.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_Smoothness")) continue;
                if (m.GetFloat("_Smoothness") < .4f) continue;
                var clone = Object.Instantiate(m);
                clone.name = m.name + "_Matte";
                clone.SetFloat("_Smoothness", .3f);
                r.sharedMaterial = clone;
                cooled++;
            }
            if (cooled > 0) Debug.Log($"[P1Fenestration] Photo 楼压档 {cooled} 件（退出天际线争焦）。");
        }
    }
}
