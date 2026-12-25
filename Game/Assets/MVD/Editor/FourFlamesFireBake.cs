using System.IO;
using Group9.MVD.ProceduralFire;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Group9.MVD.Editor
{
    /// <summary>
    /// 四焰火盆的生产资产（Procedural Fire v1.3）：Brazier Profile、燃料材质、火焰 Prefab。
    /// 只做教堂四根机关柱用的那一类；不碰其他场景，不点菜单在正式图上撒预览对象。
    /// 生成的 Prefab 由 P1ChurchNave.Columns 实例化，四个实例各有自己的 Seed。
    /// </summary>
    public static class FourFlamesFireBake
    {
        public const string PrefabPath = "Assets/MVD/Prefabs/ChurchFourFlames/BrazierFire.prefab";
        const string ProfilePath = "Assets/MVD/ProceduralFire/Brazier.asset";
        const string FuelMaterialPath = "Assets/MVD/ProceduralFire/Generated/BrazierCharcoal.mat";
        const string CharcoalPath = "Assets/Art/Props/ChurchKit/FourFlames/Charcoal_Bed.obj";
        const string BrazierPath = "Assets/BorrowedVision/FourFlames/Models/Brazier_BR01.prefab";
        const string CracklePath = "Assets/MVD/Audio/AlphaFoley/FireCrackle_Loop.wav";
        const string VolumeMaterial = "Assets/MVD/ProceduralFire/Volume.mat";
        const string SparkMaterial = "Assets/MVD/ProceduralFire/Spark.mat";

        [MenuItem("Tools/MVD/Fire/Build Church Brazier Prefab")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/MVD/ProceduralFire/Generated");
            if (!AssetDatabase.IsValidFolder("Assets/MVD/Prefabs"))
                AssetDatabase.CreateFolder("Assets/MVD", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/MVD/Prefabs/ChurchFourFlames"))
                AssetDatabase.CreateFolder("Assets/MVD/Prefabs", "ChurchFourFlames");

            var profile = BuildProfile();
            var fuel = BuildFuelMaterial();
            var volume = AssetDatabase.LoadAssetAtPath<Material>(VolumeMaterial);
            var spark = AssetDatabase.LoadAssetAtPath<Material>(SparkMaterial);
            var crackle = AssetDatabase.LoadAssetAtPath<AudioClip>(CracklePath);
            if (!volume || !spark || !crackle)
                throw new FileNotFoundException("缺少 Procedural Fire 的材质或循环音效：" + VolumeMaterial + " / " + SparkMaterial + " / " + CracklePath);

            var root = new GameObject("BrazierFire");
            try
            {
                // 体积代理：以火源底部为原点，Y=-.5 为底部；单位立方体，按燃料实际尺寸非均匀缩放。
                var size = new Vector3(.26f, .30f, .26f);
                var volumeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                volumeGo.name = "Flame volume";
                Object.DestroyImmediate(volumeGo.GetComponent<Collider>());
                volumeGo.transform.SetParent(root.transform, false);
                volumeGo.transform.localPosition = Vector3.up * (size.y * .5f);
                volumeGo.transform.localScale = size;
                var volumeRenderer = volumeGo.GetComponent<Renderer>();
                volumeRenderer.sharedMaterial = volume;
                volumeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                volumeRenderer.receiveShadows = false;

                var smokeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                smokeGo.name = "Smoke volume";
                Object.DestroyImmediate(smokeGo.GetComponent<Collider>());
                smokeGo.transform.SetParent(root.transform, false);
                smokeGo.transform.localPosition = Vector3.up * (size.y * .95f);
                smokeGo.transform.localScale = new Vector3(size.x * .82f, size.y * 1.25f, size.z * .82f);
                var smokeRenderer = smokeGo.GetComponent<Renderer>();
                smokeRenderer.sharedMaterial = volume;
                smokeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                smokeRenderer.receiveShadows = false;

                // BR01 正式火盆（已按 0.32 m 盆口缩放、根在底部）；火源放在盆口中心。
                var brazierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BrazierPath);
                if (!brazierPrefab) throw new FileNotFoundException("缺少火盆 Prefab，先运行 Build Four Flames Model Prefabs：" + BrazierPath);
                var brazier = (GameObject)PrefabUtility.InstantiatePrefab(brazierPrefab, root.transform);
                brazier.name = "Brazier bowl";
                brazier.transform.localPosition = Vector3.zero;
                brazier.transform.localRotation = Quaternion.identity;
                float rim = .652f;
                var charcoal = AssetDatabase.LoadAssetAtPath<GameObject>(CharcoalPath);
                if (!charcoal) throw new FileNotFoundException("缺少炭床网格：" + CharcoalPath);
                var bed = (GameObject)PrefabUtility.InstantiatePrefab(charcoal, root.transform);
                bed.name = "Charcoal bed";
                FitBed(bed, .26f);
                // 放在盆口里（略低一厘米），火焰从炭缝升起。
                bed.transform.position += Vector3.up * (rim - .01f - bed.transform.position.y);
                var fuelRenderers = bed.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in fuelRenderers) renderer.sharedMaterial = fuel;

                var glowGo = new GameObject("Local warm light");
                glowGo.transform.SetParent(root.transform, false);
                glowGo.transform.localPosition = Vector3.up * (size.y * .45f);
                var glow = glowGo.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = profile.LightColor;
                glow.range = profile.LightRange;
                glow.intensity = 0f;
                glow.shadows = LightShadows.None;
                glow.enabled = false;

                var sparkGo = new GameObject("Analytic sparks");
                sparkGo.transform.SetParent(root.transform, false);
                sparkGo.transform.localPosition = Vector3.up * (size.y * .15f);
                var sparks = sparkGo.AddComponent<ParticleSystem>();
                var main = sparks.main;
                main.playOnAwake = false;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.3f, .9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .65f);
                main.startSize = new ParticleSystem.MinMaxCurve(.004f, .009f);
                main.maxParticles = 32;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f;
                shape.radius = size.x * .22f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
                var emission = sparks.emission;
                emission.rateOverTime = 0f;
                var colour = sparks.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, .28f, .05f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                colour.color = gradient;
                sparkGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = spark;

                var audio = root.AddComponent<AudioSource>();
                audio.clip = crackle;
                audio.loop = true;
                audio.playOnAwake = false;
                audio.spatialBlend = 1f;
                audio.minDistance = .45f;
                audio.maxDistance = 7f;
                audio.rolloffMode = AudioRolloffMode.Linear;
                audio.volume = 0f;

                foreach (Transform child in root.transform)
                    if (!child.name.Contains("Brazier bowl") && !child.name.Contains("Charcoal"))
                        child.localPosition += Vector3.up * rim;
                var controller = root.AddComponent<ProceduralFireController>();
                controller.Profile = profile;
                controller.Volume = volumeRenderer;
                controller.SmokeVolume = smokeRenderer;
                controller.Fuel = fuelRenderers;
                controller.Glow = glow;
                controller.Sparks = sparks;
                controller.Crackle = audio;
                controller.StartLit = false;
                controller.Seed = 1;

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (!prefab) throw new IOException("火盆 Prefab 保存失败：" + PrefabPath);
                Debug.Log("[FourFlamesFire] 火盆 Prefab 已生成：" + PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
                AssetDatabase.SaveAssets();
            }
        }

        static ProceduralFireProfile BuildProfile()
        {
            // v1.4：原地升级 Profile，保留 GUID 与人工调参；只有不存在时才用默认值新建。
            var profile = AssetDatabase.LoadAssetAtPath<ProceduralFireProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<ProceduralFireProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
                FirePresetDefaults.ConfigureNew(profile, FireUse.Brazier);
                // 教堂四焰的起点值（FIRE_DESIGN_MATRIX 第 2 节）：低矮分散火舌、点燃/熄灭与炭床冷却。
                profile.IgnitionSeconds = .65f;
                profile.FlameFadeSeconds = .7f;
                profile.CoolingSeconds = 5f;
                profile.Taper = 1.35f;
                profile.Fragmentation = .92f;
                profile.Turbulence = .78f;
                profile.Density = 4.2f;
                profile.Radiance = 1.35f;
                profile.FlameOpacity = .015f;
                profile.SmokeStrength = .05f;
                profile.CoolingSmoke = .04f;
                profile.SmokeSteps = 12;
                profile.LightIntensity = 1.35f;
                profile.LightRange = 2.2f;
                profile.SparksPerSecond = 1.2f;
                profile.AudioVolume = .30f;
                profile.NearSteps = 40;
                profile.FarSteps = 20;
                EditorUtility.SetDirty(profile);
            }
            // 形态升级只补缺失字段；Density/Radiance/Light/Audio 等已调值保持不变。
            bool changed = false;
            if (profile.Shape != FireShape.LuminousTongues) { profile.Shape = FireShape.LuminousTongues; changed = true; }
            if (profile.TargetStepMetres > .02f) { profile.TargetStepMetres = .006f; changed = true; }
            if (profile.TongueSigma <= 0f) { profile.TongueSigma = 3f; changed = true; }
            if (profile.Emitters == null || profile.Emitters.Length != 8)
            {
                profile.Emitters = new Vector4[8];
                profile.EmitterParams = new Vector4[8];
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(profile);
            return profile;
        }

        static Material BuildFuelMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FuelMaterialPath);
            if (material) return material;
            var shader = Shader.Find("MVD/Procedural Fire/Fuel");
            if (!shader) throw new FileNotFoundException("缺少燃料 Shader：MVD/Procedural Fire/Fuel");
            material = new Material(shader) { name = "BrazierCharcoal" };
            AssetDatabase.CreateAsset(material, FuelMaterialPath);
            return material;
        }

        /// <summary>把导入的炭床模型缩到火盆口径内，底面落在 y = 0.045（铁托上沿）。</summary>
        static void FitBed(GameObject bed, float width)
        {
            var renderers = bed.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new System.InvalidOperationException("炭床网格没有渲染器。");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = width / Mathf.Max(.001f, Mathf.Max(bounds.size.x, bounds.size.z));
            bed.transform.localScale = Vector3.one * scale;
            Physics.SyncTransforms();
            bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            bed.transform.position += Vector3.up * (.045f - bounds.min.y);
        }

    }
}
