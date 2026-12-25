using System;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class RainyWeather : MonoBehaviour
    {
        public Camera PlayerCamera;
        public PrototypeGameManager Game;
        public Material RainMaterial;
        public Material RippleMaterial;
        [Range(0, 1)] public float Intensity = .7f;
        public Vector3 Wind = new Vector3(.8f, 0, .1f);
        public bool EnableRain = true;
        public bool ExternalAudio;
        const int Grid = 7;
        const float Cell = 3;
        readonly Probe[] probes = new Probe[Grid * Grid];
        struct Probe { public Vector3 ground, normal; public bool valid, sheltered; public float ceiling; public Bounds roofBounds; }
        ParticleSystem rain, ripples;
        AudioSource rainSound, steps;
        AudioClip rainClip, stepClip;
        Material ownedRain, ownedRipple;
        Vector3 previousPlayer;
        Vector2Int gridOrigin;
        float probeAt, emitAt, rippleAt, stepDistance;
        int probeCursor;
        bool seeded, covered;

        void Start()
        {
            if (PlayerCamera == null || Game == null || Game.Player == null)
                throw new InvalidOperationException("雨天系统需要 PlayerCamera、Game 与 Game.Player。");
            if (RainMaterial == null) RainMaterial = ownedRain = NewMaterial("Group9/Rainy/Rain");
            if (RippleMaterial == null) RippleMaterial = ownedRipple = NewMaterial("Group9/Rainy/Ripple");
            rain = CreateParticles("Local Rain", RainMaterial, false, 1400);
            ripples = CreateParticles("Rain Ground Rings", RippleMaterial, true, 32);
            if (!ExternalAudio)
            {
                rainClip = CreateRainClip();
                stepClip = CreateStepClip();
                rainSound = gameObject.AddComponent<AudioSource>();
                rainSound.clip = rainClip; rainSound.loop = true; rainSound.volume = .23f;
                rainSound.spatialBlend = 0; rainSound.Play();
                steps = gameObject.AddComponent<AudioSource>();
                steps.spatialBlend = 0; steps.volume = .18f;
            }
            previousPlayer = Game.Player.transform.position;
            RefreshOrigin();
            for (int i = 0; i < probes.Length; i++) UpdateProbe(i);
        }

        static Material NewMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("缺少天气 Shader: " + shaderName);
            return new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        ParticleSystem CreateParticles(string objectName, Material material, bool horizontal, int maximum)
        {
            var child = new GameObject(objectName) { layer = 10 };
            child.transform.SetParent(transform, false);
            var system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maximum; main.startSpeed = 0; main.startLifetime = 1;
            var emission = system.emission; emission.enabled = false;
            var shape = system.shape; shape.enabled = false;
            if (!horizontal)
            {
                // 引擎碰撞缓存负责网格边界的屋檐，避免风把雨带进遮棚下。
                var collision = system.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.World;
                collision.mode = ParticleSystemCollisionMode.Collision3D;
                collision.quality = ParticleSystemCollisionQuality.Low;
                collision.collidesWith = (1 << 0) | (1 << 8) | (1 << 9);
                collision.lifetimeLoss = 1;
                collision.dampen = 1;
                collision.enableDynamicColliders = false;
            }
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = horizontal ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1; renderer.velocityScale = .017f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var size = system.sizeOverLifetime; size.enabled = horizontal;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .15f, 1, 1));
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(horizontal ? .32f : .75f, 0), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            system.Play();
            return system;
        }

        void RefreshOrigin()
        {
            Vector3 p = PlayerCamera.transform.position;
            var origin = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
            if (seeded && origin == gridOrigin) return;
            gridOrigin = origin; seeded = true;
            // 网格换位后先作废旧探针，分批补齐，避免使用上一位置的屋檐结果。
            for (int i = 0; i < probes.Length; i++) probes[i].valid = false;
        }

        void UpdateProbe(int index)
        {
            Vector3 p = new Vector3((gridOrigin.x + index % Grid - Grid / 2 + .5f) * Cell,
                Game.Player.transform.position.y + .6f, (gridOrigin.y + index / Grid - Grid / 2 + .5f) * Cell);
            var probe = new Probe();
            if (Physics.Raycast(p, Vector3.down, out RaycastHit floor, 8, (1 << 0) | (1 << 8) | (1 << 9), QueryTriggerInteraction.Ignore))
            {
                probe.valid = floor.normal.y > .7f;
                probe.ground = floor.point;
                probe.normal = floor.normal;
                probe.sheltered = Physics.Raycast(floor.point + Vector3.up * .25f, Vector3.up,
                    out RaycastHit roof, 50, 1 << 9, QueryTriggerInteraction.Ignore);
                probe.ceiling = probe.sheltered ? roof.point.y : floor.point.y + 11;
                if (probe.sheltered) probe.roofBounds = roof.collider.bounds;
            }
            probes[index] = probe;
        }

        void Update()
        {
            if (rain == null) return;
            RefreshOrigin();
            if (Time.time >= probeAt)
            {
                // 固定探针预算，雨粒子不逐个进行物理查询。
                probeAt = Time.time + .08f;
                for (int n = 0; n < 7; n++) { UpdateProbe(probeCursor); probeCursor = (probeCursor + 1) % probes.Length; }
                covered = Physics.Raycast(PlayerCamera.transform.position, Vector3.up, 30, 1 << 9, QueryTriggerInteraction.Ignore);
            }
            float strength = EnableRain ? Mathf.Clamp01(Intensity) : 0;
            if (Time.time >= emitAt && strength > 0)
            {
                emitAt = Time.time + .05f;
                int count = Mathf.RoundToInt(24 * strength);
                for (int i = 0; i < count; i++) EmitDrop(UnityEngine.Random.Range(0, probes.Length));
            }
            if (Time.time >= rippleAt && strength > 0)
            {
                rippleAt = Time.time + .12f / Mathf.Max(strength, .1f);
                Probe probe = probes[UnityEngine.Random.Range(0, probes.Length)];
                if (probe.valid && !probe.sheltered)
                {
                    Vector3 point = SampleGround(probe);
                    var emit = new ParticleSystem.EmitParams { position = point + Vector3.up * .018f,
                        startLifetime = .65f, startSize = UnityEngine.Random.Range(.25f, .55f), startColor = Color.white };
                    ripples.Emit(emit, 1);
                }
            }
            Vector3 player = Game.Player.transform.position;
            Vector3 motion = player - previousPlayer; motion.y = 0; previousPlayer = player;
            if (steps != null && Game.Mode == GameplayMode.Explore && Game.Player.Body != null && Game.Player.Body.isGrounded && motion.magnitude < .6f)
            {
                stepDistance += motion.magnitude;
                if (stepDistance > 1.65f)
                {
                    stepDistance %= 1.65f;
                    steps.pitch = UnityEngine.Random.Range(.88f, 1.12f);
                    steps.PlayOneShot(stepClip, .75f);
                }
            }
            else stepDistance = 0;
            if (rainSound != null)
                rainSound.volume = Mathf.MoveTowards(rainSound.volume, strength * (covered ? .10f : .25f), Time.deltaTime * .12f);
        }

        void EmitDrop(int index)
        {
            Probe probe = probes[index];
            if (!probe.valid) return;
            Vector3 position = probe.ground;
            Vector3 velocity = Wind + Vector3.down * 15;
            float height = 10;
            if (probe.sheltered)
            {
                // 仅在暴露探针与屋檐探针的边界生成少量滴水。
                int neighbour = ExposedNeighbour(index);
                if (neighbour < 0 || UnityEngine.Random.value > .12f) return;
                Vector3 direction = probes[neighbour].ground - probe.ground;
                if (Mathf.Abs(direction.x) > Mathf.Abs(direction.z))
                    position.x = direction.x > 0 ? probe.roofBounds.max.x + .025f : probe.roofBounds.min.x - .025f;
                else
                    position.z = direction.z > 0 ? probe.roofBounds.max.z + .025f : probe.roofBounds.min.z - .025f;
                height = probe.ceiling - probe.ground.y - .08f;
                velocity = Vector3.down * 8;
            }
            else
            {
                // 每根细雨保持在已检测网格内部，避免穿入相邻遮雨区域。
                position = SampleGround(probe);
            }
            position.y += height;
            rain.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity,
                startLifetime = height / -velocity.y, startSize = UnityEngine.Random.Range(.011f, .02f),
                startColor = new Color(.64f, .71f, .75f, .78f) }, 1);
        }

        int ExposedNeighbour(int index)
        {
            int x = index % Grid, z = index / Grid;
            if (x < Grid - 1 && IsExposed(index + 1)) return index + 1;
            if (x > 0 && IsExposed(index - 1)) return index - 1;
            if (z < Grid - 1 && IsExposed(index + Grid)) return index + Grid;
            if (z > 0 && IsExposed(index - Grid)) return index - Grid;
            return -1;
        }

        bool IsExposed(int index) => probes[index].valid && !probes[index].sheltered;

        static Vector3 SampleGround(Probe probe)
        {
            Vector3 offset = new Vector3(UnityEngine.Random.Range(-1f, 1f), 0, UnityEngine.Random.Range(-1f, 1f));
            offset.y = -Vector3.Dot(probe.normal, offset) / probe.normal.y;
            return probe.ground + offset;
        }

        static AudioClip CreateRainClip()
        {
            const int rate = 22050, seconds = 8;
            var random = new System.Random(29471);
            var data = new float[rate * seconds];
            float low = 0, soft = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float noise = (float)random.NextDouble() * 2 - 1;
                low += .10f * (noise - low);
                soft += .025f * (noise - soft);
                data[i] = low * .48f + soft * .20f + noise * .025f;
            }
            // 两端作短渐变，滤波噪声循环时不产生接缝脉冲。
            int fade = rate / 5;
            float seam = (data[0] + data[data.Length - 1]) * .5f;
            for (int i = 0; i < fade; i++)
            {
                float blend = i / (float)fade;
                data[i] = Mathf.Lerp(seam, data[i], blend);
                int end = data.Length - 1 - i;
                data[end] = Mathf.Lerp(seam, data[end], blend);
            }
            var clip = AudioClip.Create("Soft Rain Noise", data.Length, 1, rate, false);
            clip.SetData(data, 0); return clip;
        }

        static AudioClip CreateStepClip()
        {
            const int rate = 22050;
            var data = new float[rate / 4];
            var random = new System.Random(8109);
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += .14f * (noise - low);
                float contact = Mathf.Exp(-t * 55) * Mathf.Min(1, t * 900);
                float splash = Mathf.Exp(-Mathf.Abs(t - .045f) * 65) * .25f;
                data[i] = low * contact * 2 + noise * splash * .24f;
            }
            var clip = AudioClip.Create("Wet Stone Footstep", data.Length, 1, rate, false);
            clip.SetData(data, 0); return clip;
        }

        void OnDestroy()
        {
            if (rainSound != null) { rainSound.Stop(); rainSound.clip = null; Destroy(rainSound); }
            if (steps != null) { steps.Stop(); steps.clip = null; Destroy(steps); }
            if (rain != null) { rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); Destroy(rain.gameObject); }
            if (ripples != null) { ripples.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); Destroy(ripples.gameObject); }
            if (rainClip != null) Destroy(rainClip);
            if (stepClip != null) Destroy(stepClip);
            if (ownedRain != null) Destroy(ownedRain);
            if (ownedRipple != null) Destroy(ownedRipple);
        }
    }
}
