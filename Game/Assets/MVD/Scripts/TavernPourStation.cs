using System;
using UnityEngine;

namespace Group9.MVD
{
    [Serializable]
    public sealed class TavernServiceState
    {
        public const float KegCapacity = 4000f;
        public const float GlassCapacity = 160f;

        // 保存已流出的总量及其中排入水槽的量，避免三处容量各自累积舍入误差。
        public float DispensedMl;
        public float DrainedMl;

        public float KegMl => KegCapacity - DispensedMl;
        public float GlassMl => DispensedMl - DrainedMl;
        public bool GlassFull => DispensedMl >= DrainedMl + GlassCapacity;

        public bool Validate() => DispensedMl >= 0f && DispensedMl <= KegCapacity
            && DrainedMl >= 0f && DrainedMl <= DispensedMl && DispensedMl <= DrainedMl + GlassCapacity;

        public TavernServiceState Clone() => new() { DispensedMl = DispensedMl, DrainedMl = DrainedMl };

        public void Transfer(float millilitres)
        {
            DispensedMl = Mathf.Min(DispensedMl + millilitres, Mathf.Min(KegCapacity, DrainedMl + GlassCapacity));
        }

        public void Drain() => DrainedMl = DispensedMl;
    }

    /// <summary>酒头、同一只杯子及洗杯位共用一份容量。只通过正式探索交互操作。</summary>
    public sealed class TavernPourStation : MonoBehaviour, IInteractable
    {
        const float FlowMlPerSecond = 48f;
        const float UsableDistance = 3f;

        public Transform Cup;
        public Transform CupRest;
        public Transform CupUnderTap;
        public Transform Spout;
        public Transform Liquid;
        public Transform Foam;
        public Collider CupTarget;
        public Collider ReturnTarget;
        public Collider DrainTarget;
        public LineRenderer Stream;
        public MeshFilter StreamTube;
        public MeshFilter Meniscus;
        public AudioSource PourAudio;
        public AudioClip PlaceAudio;
        public AudioSource DrainAudio;
        public float LiquidBottomY;
        public float FullLiquidHeight;

        Mesh tubeMesh;
        readonly Vector3[] tubeVertices = new Vector3[12];
        readonly Vector3[] tubeNormals = new Vector3[12];
        readonly Vector2[] tubeUvs = new Vector2[12];
        int[] tubeTriangles;
        AlphaPuzzleState session;
        bool pouring;
        bool holding;

        public bool IsPouring => pouring;
        public string Prompt => pouring ? "停止倒酒" : session?.TavernService switch
        {
            { GlassFull: true } => "酒杯已满",
            { KegMl: <= 0f } => "酒桶已空",
            _ => "打开酒头"
        };

        ParticleSystem foamParticles;
        Transform[] iceCubes;

        void Start()
        {
            RefreshSession();
            BuildFoamParticles();
            BuildIceCubes();
        }

        /// <summary>T05：三块浮在酒液里的冰。挂在杯根下，跟着杯子一起被拿起/放下；空杯时隐藏。</summary>
        void BuildIceCubes()
        {
            if (Cup == null || Liquid == null || Foam == null) return;
            var foamMaterial = Foam.GetComponent<MeshRenderer>()?.sharedMaterial;
            var ice = foamMaterial != null ? new Material(foamMaterial) { name = "T_BeerIce" } : null;
            if (ice != null)
            {
                ice.color = new Color(.72f, .82f, .88f, 1f);
                ice.SetFloat("_Smoothness", .88f);
                ice.SetFloat("_Metallic", 0f);
            }
            float width = Mathf.Max(.01f, Liquid.localScale.x);
            iceCubes = new Transform[3];
            for (int i = 0; i < iceCubes.Length; i++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Beer ice " + i;
                var collider = cube.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                cube.transform.SetParent(Cup, false);
                cube.transform.localScale = Vector3.one * Mathf.Max(.012f, width * .27f);
                cube.transform.localRotation = Quaternion.Euler(18f * (i + 1), 37f * (i + 2), 11f * i);
                var renderer = cube.GetComponent<MeshRenderer>();
                if (ice != null) renderer.sharedMaterial = ice;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cube.SetActive(false);
                iceCubes[i] = cube.transform;
            }
        }

        void UpdateIceCubes()
        {
            if (iceCubes == null || Liquid == null) return;
            float fill = Mathf.Clamp01((session?.TavernService?.GlassMl ?? 0f) / TavernServiceState.GlassCapacity);
            bool show = fill > .02f;
            float width = Mathf.Max(.01f, Liquid.localScale.x);
            float surface = Liquid.localPosition.y + Liquid.localScale.y * 2f;   // 圆柱原始高度 2
            for (int i = 0; i < iceCubes.Length; i++)
            {
                var cube = iceCubes[i];
                if (cube == null) continue;
                cube.gameObject.SetActive(show);
                if (!show) continue;
                float angle = Time.time * (.22f + .07f * i) + i * 2.1f;
                float radius = width * .24f;
                var local = new Vector3(
                    Liquid.localPosition.x + Mathf.Cos(angle) * radius,
                    surface - cube.localScale.y * .62f + Mathf.Sin(Time.time * 1.3f + i) * .004f,
                    Liquid.localPosition.z + Mathf.Sin(angle) * radius);
                cube.localPosition = local;
                cube.Rotate(8f * Time.deltaTime, 11f * Time.deltaTime, 5f * Time.deltaTime, Space.Self);
            }
        }

        /// <summary>T05：倒酒时杯口冒细泡沫。用杯口泡沫网格的材质和内置小球，不额外引入贴图/着色器。</summary>
        void BuildFoamParticles()
        {
            if (Foam == null) return;
            var foamRenderer = Foam.GetComponent<MeshRenderer>();
            var go = new GameObject("Beer foam bubbles");
            go.transform.SetParent(transform, false);
            foamParticles = go.AddComponent<ParticleSystem>();
            var main = foamParticles.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.015f, .05f);
            main.startSize = new ParticleSystem.MinMaxCurve(.006f, .014f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.02f;
            var emission = foamParticles.emission;
            emission.enabled = false;
            emission.rateOverTime = 22f;
            var shape = foamParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .032f;
            var velocity = foamParticles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // 三条轴必须是同一种 MinMaxCurve 模式，否则 Unity 会报 “Particle Velocity curves must all be in the same mode”。
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(.03f, .08f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = foamRenderer != null ? foamRenderer.sharedMaterial : null;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Interact()
        {
            RefreshSession();
            if (!CanUse(out _)) return;
            if (pouring)
            {
                StopPour();
                return;
            }

            var state = session.TavernService ??= new TavernServiceState();
            if (state.KegMl <= 0f || state.GlassFull) return;

            SetHolding(false);
            Cup.SetPositionAndRotation(CupUnderTap.position, CupUnderTap.rotation);
            CupTarget.enabled = false;
            pouring = true;
            Stream.enabled = false;
            if (StreamTube) StreamTube.gameObject.SetActive(true);
            PourAudio.Play();
            DrawLiquid();
        }

        public void PickUpCup()
        {
            RefreshSession();
            if (pouring || holding || !CanUse(out var view)) return;
            SetHolding(true);
            HoldInView(view);
        }

        public void ReturnCup()
        {
            RefreshSession();
            if (holding && CanUse(out _)) PutCupBack();
        }

        public void EmptyCup()
        {
            RefreshSession();
            if (!holding || !CanUse(out _) || session.TavernService is not { GlassMl: > 0f } state) return;

            state.Drain();
            DrawLiquid();
            DrainTarget.enabled = false;
            DrainAudio.Play();
        }

        void Update()
        {
            RefreshSession();
            if (foamParticles != null)
            {
                var foamEmission = foamParticles.emission;
                foamEmission.enabled = pouring && Foam != null && Foam.gameObject.activeInHierarchy;
                if (Foam != null) foamParticles.transform.position = Foam.position + Vector3.up * .012f;
            }
            UpdateIceCubes();
            if (!CanUse(out var view))
            {
                if (pouring) StopPour(false);
                if (holding) PutCupBack(false);
                DrainAudio.Stop();
                return;
            }

            if (holding) HoldInView(view);
            if (!pouring) return;

            if ((view.position - Spout.position).sqrMagnitude > UsableDistance * UsableDistance)
            {
                StopPour(false);
                return;
            }

            var state = session.TavernService;
            state.Transfer(FlowMlPerSecond * Time.deltaTime);
            DrawLiquid();
            if (state.KegMl <= 0f || state.GlassFull) StopPour();
        }

        bool CanUse(out Transform view)
        {
            view = null;
            if (session == null || AlphaPuzzleRuntime.Owner is not AlphaMainlineFlow flow
                || flow.Game.Mode != GameplayMode.Explore || !flow.Player.View) return false;
            view = flow.Player.View.transform;
            return true;
        }

        void RefreshSession()
        {
            if (session == AlphaPuzzleRuntime.Current) return;
            session = AlphaPuzzleRuntime.Current;
            StopPour(false);
            DrainAudio.Stop();
            DrawLiquid();
        }

        void SetHolding(bool value)
        {
            holding = value;
            CupTarget.enabled = !value;
            ReturnTarget.enabled = value;
            DrainTarget.enabled = value && session?.TavernService is { GlassMl: > 0f };
        }

        void HoldInView(Transform view) => Cup.SetPositionAndRotation(
            view.TransformPoint(new Vector3(.24f, -.24f, .48f)),
            Quaternion.Euler(0f, view.eulerAngles.y, 0f));

        void PlaceAtRest() => Cup.SetPositionAndRotation(CupRest.position, CupRest.rotation);

        void PutCupBack(bool audible = true)
        {
            SetHolding(false);
            PlaceAtRest();
            if (audible) PourAudio.PlayOneShot(PlaceAudio, .65f);
        }

        void StopPour(bool audible = true)
        {
            pouring = false;
            Stream.enabled = false;
            if (StreamTube) StreamTube.gameObject.SetActive(false);
            PourAudio.Stop();
            PutCupBack(audible);
        }

        void DrawLiquid()
        {
            float fill = (session?.TavernService?.GlassMl ?? 0f) / TavernServiceState.GlassCapacity;
            float height = fill * FullLiquidHeight;
            Liquid.gameObject.SetActive(height > .0001f);
            var scale = Liquid.localScale;
            Liquid.localScale = new Vector3(scale.x, height * .5f, scale.z);
            var center = Liquid.localPosition;
            Liquid.localPosition = new Vector3(center.x, LiquidBottomY + height * .5f, center.z);
            if (Foam)
            {
                Foam.gameObject.SetActive(height > .008f);
                var foamThickness = Mathf.Clamp(height * .06f, .0035f, .012f);
                Foam.localScale = new Vector3(scale.x * .98f, foamThickness * .5f, scale.z * .98f);
                Foam.localPosition = new Vector3(center.x, LiquidBottomY + height + .0015f, center.z);
            }
            if (Meniscus)
            {
                Meniscus.gameObject.SetActive(height > .008f);
                Meniscus.transform.localScale = new Vector3(scale.x, .001f, scale.z);
                Meniscus.transform.localPosition = new Vector3(center.x, LiquidBottomY + height + .002f, center.z);
            }
            if (!pouring) return;
            var surface = Cup.TransformPoint(new Vector3(center.x, LiquidBottomY + height, center.z));
            if (StreamTube) DrawStream(Spout.position, surface);
            else
            {
                Stream.SetPosition(0, Spout.position);
                Stream.SetPosition(1, surface);
            }
        }

        void DrawStream(Vector3 from, Vector3 to)
        {
            if (!tubeMesh)
            {
                tubeMesh = new Mesh { name = "Beer stream" };
                tubeMesh.MarkDynamic();
                StreamTube.sharedMesh = tubeMesh;
            }
            var delta = to - from;
            if (delta.sqrMagnitude < 1e-6f) return;
            var direction = delta.normalized;
            var right = Vector3.Cross(direction, Vector3.up);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            var forward = Vector3.Cross(right, direction);
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float angle = Mathf.PI * 2f * i / sides;
                var offset = right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
                tubeVertices[i] = from + offset * .0055f;
                tubeVertices[sides + i] = to + offset * .0035f;
                tubeNormals[i] = offset;
                tubeNormals[sides + i] = offset;
                tubeUvs[i] = new Vector2(i / (float)sides, 0f);
                tubeUvs[sides + i] = new Vector2(i / (float)sides, 1f);
            }
            if (tubeTriangles == null)
            {
                tubeTriangles = new int[sides * 6];
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    int at = i * 6;
                    tubeTriangles[at] = i;
                    tubeTriangles[at + 1] = sides + i;
                    tubeTriangles[at + 2] = sides + next;
                    tubeTriangles[at + 3] = i;
                    tubeTriangles[at + 4] = sides + next;
                    tubeTriangles[at + 5] = next;
                }
            }
            tubeMesh.Clear();
            tubeMesh.SetVertices(tubeVertices);
            tubeMesh.SetNormals(tubeNormals);
            tubeMesh.SetUVs(0, tubeUvs);
            tubeMesh.SetTriangles(tubeTriangles, 0);
            tubeMesh.RecalculateBounds();
        }

        void OnDisable()
        {
            if (Stream) StopPour(false);
            if (DrainAudio) DrainAudio.Stop();
        }
    }
}
