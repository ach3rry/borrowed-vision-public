using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Group9.MVD;

namespace Group9.MVD.Editor
{
    /// <summary>Task 9 五幕串联（对当前打开的 Town_MVD_V03 执行）：
    /// ① 玩家补 tag（V03 的 Player 是 Untagged，PhotoInspect/JukeboxEvent/ZoneFog 都按 tag 找玩家）
    /// ② 广场地面为酒馆梯井开口，并在厅上方留出地下净高
    /// ③ 五幕灯探针组 ④ 全局后处理（Bloom/Vignette/冷色 ColorAdjustments）
    /// ⑤ 基线雾 + 巨构朝圣路雾区（湿地/酒馆雾区在各幕构建器里）。幂等，可重复执行。</summary>
    public static class P0Task9Linkage
    {
        private const int WalkableLayer = 8;
        // 酒馆楼梯天井（与 BasementBarBuilder 的楼梯/梯井墙对齐）
        public const float HoleX0 = -19.1f, HoleX1 = -16.9f, HoleZ0 = -20.25f, HoleZ1 = BasementBarBuilder.ApproachEnd;
        private const string ProfilePath = TownMVDGenerator.Root + "Art/PostFX/BV_GlobalVolume.asset";

        [MenuItem("Tools/Group 9/P0/Task9 Link All")]
        public static void Run()
        {
            TagPlayer();
            CutPlazaHoleForBar();
            AddLightProbes();
            AddPostFx();
            SetBaseFog();
            SetNightLighting();
            AddMegaFogZone();
            Debug.Log("[P0] Task9 串联完成：玩家tag / 广场天井开口 / 五幕灯探针 / 全局后处理 / 基线雾 / 巨构雾区。");
        }

        private static void TagPlayer()
        {
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null || game.Player == null)
            {
                Debug.LogWarning("[P0] Task9：缺 PrototypeGameManager/Player，事件 tag 未接线。");
                return;
            }
            var go = game.Player.gameObject;
            if (go.CompareTag("Untagged")) go.tag = "Player";
        }

        internal static bool BuildPlazaFloor()
        {
            var ground = GameObject.Find("ground_square");
            var root = BVBuilder.GetRoot("P0_PlazaHole");
            var west = root.Find("PlazaHole_W");
            Material mat;
            Bounds b;
            if (ground != null)
            {
                var tr = ground.transform;
                mat = ground.GetComponent<MeshRenderer>().sharedMaterial;
                b = new Bounds(tr.position, tr.lossyScale); // 内置 Cube：世界包围盒 = pos ± scale/2
            }
            else
            {
                if (west == null)
                {
                    Debug.LogWarning("[P0] Task9：找不到广场地板。");
                    return false;
                }
                mat = west.GetComponent<MeshRenderer>().sharedMaterial;
                Physics.SyncTransforms();
                b = west.GetComponent<BoxCollider>().bounds;
                foreach (var panel in root.GetComponentsInChildren<BoxCollider>())
                    if (panel.gameObject.layer == WalkableLayer) b.Encapsulate(panel.bounds);
            }

            float bx0 = b.min.x, bx1 = b.max.x, bz0 = b.min.z, bz1 = b.max.z;
            float thickness = b.size.y;
            void Panel(string name, float x0, float x1, float z0, float z1, float depth)
            {
                if (x1 - x0 <= .001f || z1 - z0 <= .001f) return;
                BasementBarBuilder.Box(root, name, new Vector3(x1 - x0, depth, z1 - z0),
                    new Vector3((x0 + x1) * .5f, b.max.y - depth * .5f, (z0 + z1) * .5f), mat).layer = WalkableLayer;
            }

            // 保持广场完成面。地下厅上方改用薄盖板，其余地基沿用原厚度。
            float hallWest = Mathf.Max(bx0, BasementBarBuilder.HallWest);
            float hallEast = Mathf.Min(bx1, BasementBarBuilder.HallEast);
            float hallSouth = BasementBarBuilder.HallSouth;
            float hallNorth = BasementBarBuilder.HallNorth;
            const float roofDeck = .18f;
            Panel("PlazaHole_W", bx0, HoleX0, hallNorth, bz1, thickness);
            Panel("PlazaHole_W_Outer", bx0, hallWest, bz0, hallNorth, thickness);
            Panel("PlazaHole_W_South", hallWest, HoleX0, bz0, hallSouth, thickness);
            Panel("PlazaHole_W_Roof", hallWest, HoleX0, hallSouth, hallNorth, roofDeck);
            Panel("PlazaHole_E", hallEast, bx1, bz0, bz1, thickness);
            Panel("PlazaHole_E_North", HoleX1, hallEast, hallNorth, bz1, thickness);
            Panel("PlazaHole_E_South", HoleX1, hallEast, bz0, hallSouth, thickness);
            Panel("PlazaHole_E_Roof", HoleX1, hallEast, hallSouth, hallNorth, roofDeck);
            Panel("PlazaHole_S", HoleX0, HoleX1, bz0, HoleZ0, thickness);
            Panel("PlazaHole_N", HoleX0, HoleX1, hallNorth, bz1, thickness);
            Panel("PlazaHole_N_Roof", HoleX0, HoleX1, HoleZ1, hallNorth, roofDeck);
            Panel("PlazaHole_Threshold", HoleX0, HoleX1, HoleZ0, HoleZ0 + BasementBarBuilder.ThresholdDepth, .15f);
            BasementBarBuilder.Box(root, "PlazaHole_CollarN", new Vector3(HoleX1 - HoleX0 + .4f, .88f, .22f),
                new Vector3((HoleX0 + HoleX1) * .5f, b.max.y + .44f, HoleZ1 + .11f), mat);

            TrimPlazaJoints();
            if (ground != null) Object.DestroyImmediate(ground);
            return true;
        }

        private static void TrimPlazaJoints()
        {
            foreach (var joint in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (joint.name != "PlazaPavingJointX" && joint.name != "PlazaPavingJointZ") continue;
                bool alongX = joint.name == "PlazaPavingJointZ";
                int run = alongX ? 0 : 2;
                int side = alongX ? 2 : 0;
                float cutStart = alongX ? HoleX0 : HoleZ0;
                float cutEnd = alongX ? HoleX1 : HoleZ1;
                float line = joint.transform.position[side];
                if (line <= (alongX ? HoleZ0 : HoleX0) || line >= (alongX ? HoleZ1 : HoleX1)) continue;
                var bounds = joint.bounds;
                if (bounds.max[run] <= cutStart + .001f || bounds.min[run] >= cutEnd - .001f) continue;
                var size = joint.transform.localScale;
                var position = joint.transform.position;
                float before = Mathf.Max(0f, cutStart - bounds.min[run]);
                float after = Mathf.Max(0f, bounds.max[run] - cutEnd);
                if (after > 0f)
                {
                    size[run] = after;
                    position[run] = cutEnd + after * .5f;
                    if (before > 0f)
                        BVBuilder.Box(joint.name + "_BeyondTavern", size, position, joint.sharedMaterial,
                            joint.transform.parent, collision: false);
                }
                if (before > 0f)
                {
                    size[run] = before;
                    position[run] = cutStart - before * .5f;
                }
                if (before == 0f && after == 0f) Object.DestroyImmediate(joint.gameObject);
                else
                {
                    joint.transform.position = position;
                    joint.transform.localScale = size;
                }
            }
        }

        private static void CutPlazaHoleForBar()
        {
            if (!BuildPlazaFloor()) return;
            // 清掉悬在竖井上空的 V03 物（铺装装饰条/路灯等）：按碰撞体扫竖井体块，
            // 整组上溯销毁——StreetLamp 的 Base/Pole/Arm/Housing/Diffuser 是散件，必须连组带走
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (col == null || col.isTrigger || col is CharacterController) continue;
                bool underOverrides = false;
                for (var tr = col.transform; tr != null; tr = tr.parent)
                    if (tr.name.StartsWith("P0_") || tr.name == BVBuilder.RootName) { underOverrides = true; break; }
                if (underOverrides) continue;
                var cb = col.bounds;
                bool inShaft = cb.min.x < HoleX1 && cb.max.x > HoleX0 &&
                               cb.min.z < HoleZ1 && cb.max.z > HoleZ0 &&
                               cb.min.y < .6f && cb.max.y > -3f;
                if (!inShaft) continue;
                var kill = col.transform;
                while (kill.parent != null && kill.parent.parent != null &&
                       !kill.parent.name.StartsWith("P0_") && kill.parent.name != BVBuilder.RootName)
                    kill = kill.parent;
                Debug.Log($"[P0] 竖井清障：销毁 {kill.name}（洞口上方不许有 V03 残留实体）");
                Object.DestroyImmediate(kill.gameObject);
            }
            // 再清装饰条（无碰撞体、只有渲染器的铺装缝）——防止视觉上悬空
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || !(r.name.Contains("PavementJoint") || r.name.Contains("PlazaPavingJoint"))) continue;
                var p = r.transform.position;
                if (p.x > HoleX0 && p.x < HoleX1 && p.z > HoleZ0 && p.z < HoleZ1 && p.y < .5f)
                    Object.DestroyImmediate(r.gameObject);
            }

        }

        private static void AddLightProbes()
        {
            var root = BVBuilder.Root("P0_LightProbes");
            var anchors = new (string name, Vector3 p)[]
            {
                ("Hotel",      new Vector3(-38, 3.6f, -18)),
                ("Street",     new Vector3(-38, 1.2f, -10)),
                ("Plaza",      new Vector3(0, 1.2f, 0)),
                ("BarHall",    new Vector3(-18, -1.4f, -12.4f)),
                ("MegaDoor",   new Vector3(18, 2, 76)),
                ("Wetland",    new Vector3(110, 1.5f, 0)),
            };
            var offsets = new Vector3[27];
            int k = 0;
            foreach (var dy in new[] { 0f, 1f, 2f })
                foreach (var dz in new[] { -2f, 0f, 2f })
                    foreach (var dx in new[] { -2f, 0f, 2f })
                        offsets[k++] = new Vector3(dx, dy, dz);
            foreach (var a in anchors)
            {
                var go = new GameObject("Probes_" + a.name);
                go.transform.SetParent(root, false);
                go.transform.position = a.p;
                go.AddComponent<LightProbeGroup>().probePositions = offsets;
            }
        }

        private static void AddPostFx()
        {
            Directory.CreateDirectory(TownMVDGenerator.Root + "Art/PostFX");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            Replace<Bloom>(profile, b => { b.threshold.Override(1.1f); b.intensity.Override(.4f); });
            Replace<Vignette>(profile, v => v.intensity.Override(.25f));
            // 曝光、饱和度与色散归 P1AtmosphereSetup.ApplyColorGrade；P0 重放不覆盖共享分级。
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var root = BVBuilder.Root("P0_PostFX");
            var volGo = new GameObject("P0_GlobalVolume");
            volGo.transform.SetParent(root, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1;
            vol.sharedProfile = profile;
        }

        private static void Replace<T>(VolumeProfile profile, System.Action<T> configure) where T : VolumeComponent, new()
        {
            if (profile.TryGet<T>(out var old))
            {
                profile.components.Remove(old);
                Object.DestroyImmediate(old, true);
            }
            var comp = new T();
            configure(comp);
            comp.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(comp, profile);
            profile.components.Add(comp);
        }

        private static void SetBaseFog()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .008f;                       // 镇子基线：小雨薄雾
            ColorUtility.TryParseHtmlString("#3D434B", out var lead);
            RenderSettings.fogColor = lead * .52f;
        }

        private static void SetNightLighting()
        {
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            if (game == null) return;
            var shader = Shader.Find("Group9/NightOvercast");
            if (shader == null) throw new System.InvalidOperationException("缺少 Group9/NightOvercast。");
            const string skyPath = TownMVDGenerator.Root + "Art/PostFX/BV_NightOvercast.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            ColorUtility.TryParseHtmlString("#3D434B", out var lead);
            ColorUtility.TryParseHtmlString("#14161A", out var coal);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = lead * .90f;
            RenderSettings.ambientEquatorColor = lead * .98f;
            RenderSettings.ambientGroundColor = Color.Lerp(coal, lead, .35f);
            RenderSettings.reflectionIntensity = .32f;
            game.Player.View.clearFlags = CameraClearFlags.Skybox;
            game.Player.View.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            game.Perspectives.Sun.intensity = .36f;
            game.Perspectives.Sun.transform.rotation = Quaternion.Euler(23f, -66f, 0f);
            game.Perspectives.Sun.shadowStrength = .65f;
        }

        private static void AddMegaFogZone()
        {
            var root = BVBuilder.Root("P0_FogZones");
            var go = new GameObject("FogZone_MegaApproach");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(18, 8, 56);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(26, 20, 66);
            var zone = go.AddComponent<ZoneFog>();
            zone.density = .022f;
            ColorUtility.TryParseHtmlString("#3D434B", out zone.color);

            // 酒馆内最薄（地下封闭空间，雾只留一口气）
            var bar = new GameObject("FogZone_BarInterior");
            bar.transform.SetParent(root, false);
            bar.transform.position = new Vector3(-18, -1.5f, -12.4f);
            var barCol = bar.AddComponent<BoxCollider>();
            barCol.size = new Vector3(12, 3, 9);
            var barZone = bar.AddComponent<ZoneFog>();
            barZone.density = .004f;
            ColorUtility.TryParseHtmlString("#20242A", out barZone.color);
        }
    }
}
