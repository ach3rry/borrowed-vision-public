using System;
using System.IO;
using System.Linq;
using Group9.MVD.ProceduralFire;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    public static class ProceduralFireBake
    {
        const string Root = "Assets/MVD/ProceduralFire/";
        const string Residence = "Assets/MVD/MechanicHomeLab/Prefabs/RepairmanResidence.prefab";

        [MenuItem("Tools/Group 9/Fire/Update official residence hearth")]
        public static void UpdateResidenceHearth()
        {
            var prefab = PrefabUtility.LoadPrefabContents(Residence);
            try
            {
                ApplyResidenceHearth(prefab.transform);
                ApplyResidenceOilLamps(prefab.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, Residence))
                    throw new IOException("无法保存正式住宅壁炉。");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log("[ProceduralFire] RESIDENCE_HEARTH_SAVED");
        }

        static void ApplyResidenceOilLamps(Transform home)
        {
            int seed = 43;
            foreach (var lamp in home.GetComponentsInChildren<LabLamp>(true))
            {
                if (lamp.Fire) { lamp.Fire.Seed = seed++; continue; }
                var old = lamp.Glow.FirstOrDefault(renderer => renderer && renderer.name == "vintage_oil_lamp_flame");
                if (!old) continue;
                Vector3 origin = old.bounds.center;
                origin.y = old.bounds.min.y;
                lamp.Fire = Create(old.transform.parent, origin, FireUse.OilLamp, seed++, lamp.Light && lamp.Light.enabled);
                lamp.Glow = lamp.Glow.Where(renderer => renderer != old).ToArray();
                old.enabled = false;
            }
            CommunicationsFinish.Lighting(home);
        }

        [MenuItem("Tools/Group 9/Fire/Update official church candles")]
        public static void UpdateChurchCandles()
        {
            var prefab = PrefabUtility.LoadPrefabContents(P1ChurchNave.PrefabPath);
            try
            {
                ApplyChurchCandles(prefab.transform);
                if (!PrefabUtility.SaveAsPrefabAsset(prefab, P1ChurchNave.PrefabPath))
                    throw new IOException("无法保存正式教堂烛台。");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            AssetDatabase.SaveAssets();
            Debug.Log("[ProceduralFire] CHURCH_CANDLES_SAVED");
        }

        [MenuItem("Tools/Group 9/Fire/Tune Hearth v1.4")]
        public static void TuneHearthV14()
        {
            var profile = AssetDatabase.LoadAssetAtPath<ProceduralFireProfile>("Assets/MVD/ProceduralFire/Hearth.asset");
            if (!profile) throw new System.InvalidOperationException("缺 Hearth.asset");
            // 八束窄火舌沿木柴铺开，而不是六束都挤在圆心合成一团橙色布。
            profile.Radiance = 2.15f;
            profile.TongueSigma = 2.2f;
            profile.TongueBreakup = .62f;
            profile.Turbulence = .92f;
            profile.Density = 4.3f;
            profile.LightIntensity = .38f;
            profile.EmitterCount = 8;
            float[] x = { -.12f, -.06f, .0f, .06f, .12f, -.03f, .04f, .09f };
            float[] z = { -.02f, .04f, -.03f, .02f, -.01f, -.06f, .06f, -.05f };
            float[] widths = { .058f, .052f, .061f, .047f, .052f, .042f, .039f, .036f };
            float[] heights = { .23f, .31f, .27f, .35f, .25f, .20f, .22f, .19f };
            float[] angles = { .3f, 1.1f, 2.0f, .7f, 1.7f, 2.6f, .2f, 1.2f };
            for (int i = 0; i < widths.Length; i++)
            {
                profile.Emitters[i] = new Vector4(x[i], z[i], widths[i], widths[i] * .42f);
                profile.EmitterParams[i] = new Vector4(0f, heights[i], .92f, angles[i]);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log("[ProceduralFire] HEARTH_TUNED");
        }

        [MenuItem("Tools/Group 9/Fire/Migrate v1.4 Profiles")]
        public static void MigrateV14Profiles()
        {
            Profile(FireUse.Hearth);
            Profile(FireUse.Brazier);
            AssetDatabase.SaveAssets();
            Debug.Log("[ProceduralFire] PROFILES_MIGRATED");
        }

        internal static void ApplyChurchCandles(Transform church)
        {
            int index = 0;
            foreach (var wax in church.GetComponentsInChildren<MeshRenderer>()
                         .Where(renderer => renderer.name is "Candle_-1" or "Candle_1" or "Candle_Wax"))
            {
                index++;
                string name = "Church candle fire " + index;
                if (church.Find(name)) continue;
                var point = wax.bounds.center;
                point.y = wax.bounds.max.y;
                var wick = BVBuilder.Box("Wick", new Vector3(.003f, .009f, .003f), point + Vector3.up * .0045f,
                    BVBuilder.PbrMat("#29211B", .17f), church, 0f, false);
                var fire = Create(church, point + Vector3.up * .008f, FireUse.Candle, 70 + index, true);
                fire.name = name;
                wick.transform.SetParent(fire.transform, true);
            }
            if (index != 4) throw new InvalidOperationException("正式教堂应有两支祭坛蜡烛和两支落地蜡烛。");
        }

        internal static void ApplyResidenceHearth(Transform home)
        {
            var previous = home.GetComponentsInChildren<HearthCombustionController>(true).Single();
            var existing = previous.GetComponentInChildren<ProceduralFireController>(true);
            if (existing)
            {
                EnsureHearthAnchors(previous, existing);
                BindFuelParticles(previous.transform, existing);
                return;
            }
            var source = previous.Flames.Select(renderer => renderer.transform.position).ToArray();
            if (source.Length != 3) throw new InvalidOperationException("住宅壁炉需要三个现有木柴挂点。");
            var basePoint = source.Aggregate(Vector3.zero, (sum, point) => sum + point) / source.Length;
            basePoint.y = source.Min(point => point.y) - .014f;
            var fire = Create(previous.transform, basePoint, FireUse.Hearth, 26, true);
            fire.Fuel = previous.Wood;
            fire.Glow = previous.Glow;
            fire.FillLights = new[] { previous.Fill };
            fire.Sparks = previous.Sparks;
            fire.Crackle = home.GetComponentsInChildren<AudioSource>(true)
                .SingleOrDefault(source => source.name == "Fire and crackle");
            if (!fire.Crackle)
                throw new InvalidOperationException("住宅壁炉缺少原来的空间音源。");
            fire.Crackle.playOnAwake = false;
            fire.FuelAnchors = source.Select((point, index) =>
            {
                var anchor = new GameObject("Wood flame origin " + (index + 1)).transform;
                anchor.SetParent(fire.transform, false);
                anchor.position = point;
                return anchor;
            }).ToArray();
            if (fire.Sparks)
            {
                fire.Sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = FireMaterial("Spark");
                var main = fire.Sparks.main;
                main.playOnAwake = false;
            }
            foreach (var flame in previous.Flames) flame.gameObject.SetActive(false);
            BindFuelParticles(previous.transform, fire);
            previous.enabled = false;
        }

        static void BindFuelParticles(Transform hearth, ProceduralFireController fire)
        {
            var particles = hearth.GetComponentsInChildren<ParticleSystem>(true);
            fire.FuelParticles = particles.Where(system => system.name is "Ash" or "Embers").ToArray();
            foreach (var system in fire.FuelParticles)
            {
                var main = system.main;
                main.playOnAwake = false;
            }
            foreach (var system in particles.Where(system => system.name == "Smoke"))
                system.gameObject.SetActive(false);
        }

        /// <summary>
        /// 旧三处火源来自旧火焰片位置；按扫描木柴的实际包围盒补两根，覆盖左右两侧，
        /// 已有手动锚点不删，重跑不会重复添加。
        /// </summary>
        static void EnsureHearthAnchors(HearthCombustionController previous, ProceduralFireController fire)
        {
            if (fire.FuelAnchors == null) fire.FuelAnchors = new Transform[0];
            if (fire.FuelAnchors.Length >= 5) return;
            var wood = previous.Wood != null ? previous.Wood.Where(r => r).ToArray() : null;
            if (wood == null || wood.Length == 0) return;
            var bounds = wood[0].bounds;
            foreach (var renderer in wood) bounds.Encapsulate(renderer.bounds);
            var added = new System.Collections.Generic.List<Transform>(fire.FuelAnchors);
            float[] fractions = { .22f, .5f, .78f };
            foreach (float fraction in fractions)
            {
                if (added.Count >= 5) break;
                Vector3 point = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, fraction),
                    bounds.max.y - .02f, bounds.center.z);
                bool close = added.Any(anchor => anchor && Vector3.Distance(anchor.position, point) < .08f);
                if (close) continue;
                var anchor = new GameObject("Wood flame origin fill " + (added.Count + 1)).transform;
                anchor.SetParent(fire.transform, false);
                anchor.position = point;
                added.Add(anchor);
            }
            if (added.Count != fire.FuelAnchors.Length)
            {
                fire.FuelAnchors = added.ToArray();
                EditorUtility.SetDirty(fire);
            }
        }

        internal static ProceduralFireController Create(Transform parent, Vector3 fuelOrigin, FireUse use, int seed, bool lit)
        {
            var root = new GameObject("Procedural fire " + use).transform;
            root.SetParent(parent, false);
            root.position = fuelOrigin;
            var controller = root.gameObject.AddComponent<ProceduralFireController>();
            controller.Profile = Profile(use);
            controller.Seed = seed;
            controller.StartLit = lit;
            var size = FirePresetDefaults.Size(use);
            controller.Volume = Proxy(root, "Flame volume", Vector3.up * (size.y * .5f), size);
            if (use == FireUse.Hearth)
            {
                controller.SmokeVolume = Proxy(root, "Smoke volume", Vector3.up * .285f,
                    new Vector3(.42f, .30f, .26f));
            }
            return controller;
        }

        static Renderer Proxy(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = center;
            cube.transform.localScale = size;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            var renderer = cube.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = FireMaterial("Volume");
            renderer.enabled = false;
            return renderer;
        }

        static ProceduralFireProfile Profile(FireUse use)
        {
            string path = Root + use + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<ProceduralFireProfile>(path);
            if (profile) { Migrate(profile, use); return profile; }
            profile = ScriptableObject.CreateInstance<ProceduralFireProfile>();
            FirePresetDefaults.ConfigureNew(profile, use);
            if (use == FireUse.Hearth)
            {
                profile.LightIntensity = .46f;
                profile.LightRange = 2.7f;
                profile.AudioVolume = .088f;
                profile.Density = 5.2f;
                profile.Radiance = 1.05f;
                profile.CoreColor = new Color(1.55f, .86f, .30f);
                profile.FuelHeatScale = .80f;
            }
            AssetDatabase.CreateAsset(profile, path);
            Migrate(profile, use);
            return profile;
        }

        /// <summary>
        /// v1.4 原地迁移：只补形态与发射源参数，已有调校值保留，不删资产、不改 GUID。
        /// Hearth/Brazier 切到定向火舌；Candle/OilLamp 继续用旧 Wick（单独校准）。
        /// </summary>
        static void Migrate(ProceduralFireProfile profile, FireUse use)
        {
            if (use != FireUse.Hearth && use != FireUse.Brazier) return;
            bool changed = false;
            if (profile.Shape != FireShape.LuminousTongues) { profile.Shape = FireShape.LuminousTongues; changed = true; }
            if (profile.TargetStepMetres > .02f) { profile.TargetStepMetres = .006f; changed = true; }
            if (profile.TongueSigma <= 0f) { profile.TongueSigma = use == FireUse.Hearth ? 3.2f : 3.0f; changed = true; }
            if (profile.Emitters == null || profile.Emitters.Length != 8)
            {
                profile.Emitters = new Vector4[8];
                changed = true;
            }
            if (profile.EmitterParams == null || profile.EmitterParams.Length != 8)
            {
                profile.EmitterParams = new Vector4[8];
                changed = true;
            }
            bool tuned = false;
            for (int i = 0; i < profile.Emitters.Length; i++)
                if (profile.Emitters[i].z > .001f || profile.EmitterParams[i].y > .001f) { tuned = true; break; }
            if (!tuned)
            {
                // 只补空数组的默认值；已经有手工宽厚/高度的资产不覆盖。
                float[] widths = { .062f, .052f, .048f, .058f, .044f, .05f };
                float[] heights = { .20f, .24f, .17f, .26f, .18f, .22f };
                float[] weights = { 1f, .9f, .85f, .95f, .8f, .75f };
                for (int i = 0; i < widths.Length; i++)
                {
                    profile.Emitters[i] = new Vector4(0f, 0f, widths[i], widths[i] * .42f);
                    profile.EmitterParams[i] = new Vector4(0f, heights[i], weights[i], 0f);
                }
                profile.EmitterCount = widths.Length;
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(profile);
        }

        static Material FireMaterial(string kind)
        {
            string path = Root + kind + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            string shaderPath = Root + "Shaders/Procedural" + (kind == "Volume" ? "VolumeFire" : "Spark") + ".shader";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("程序火焰 Shader 无法运行：" + shaderPath);
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
