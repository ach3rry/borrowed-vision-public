using System;
using UnityEngine;

namespace Group9.MVD
{
    public sealed class WhitePerceptionHall : MonoBehaviour
    {
        public enum Mode { Everyday, Sculpture, Revelation }

        [Serializable]
        public struct HallLight
        {
            public Light Source;
            public Vector3 Power;
        }

        [SerializeField] Transform arrival;
        [SerializeField] Transform terminus;
        [SerializeField] Renderer[] surfaces;
        [SerializeField] Renderer[] shafts;
        [SerializeField] HallLight[] lights;
        [SerializeField, Range(.35f, 3f)] float secondsPerMode = 1.22f;
        [SerializeField, Range(.03f, .15f)] float waveSoftness = .115f;
        [SerializeField, Range(0f, .35f)] float shaftIntensity = .12f;
        [SerializeField] bool gentleTransitions;

        static readonly int Perception = Shader.PropertyToID("_Perception");
        static readonly int Origin = Shader.PropertyToID("_HallOrigin");
        static readonly int Axis = Shader.PropertyToID("_HallAxis");
        static readonly int Feather = Shader.PropertyToID("_Feather");
        static readonly int Intensity = Shader.PropertyToID("_Intensity");
        MaterialPropertyBlock block;
        float phase;
        public Mode Target { get; private set; }
        public bool IsSettled => Mathf.Approximately(phase, (float)Target);

        public void Configure(Transform entry, Transform end, Renderer[] stone, Renderer[] scatter, HallLight[] fixtures)
        {
            arrival = entry;
            terminus = end;
            surfaces = stone;
            shafts = scatter;
            lights = fixtures;
        }

        void OnEnable()
        {
            if (!arrival || !terminus || surfaces == null || shafts == null || lights == null)
                throw new InvalidOperationException("量水厅需要入场、末端、表面、散射面与灯具绑定。");
            SetImmediate(Mode.Everyday);
        }

        /// <summary>在模块自己的表面、灯具和显隐几何上过渡。</summary>
        public void Request(Mode mode)
        {
            if (mode < Mode.Everyday || mode > Mode.Revelation) throw new ArgumentOutOfRangeException(nameof(mode));
            Target = mode;
        }

        public void SetImmediate(Mode mode)
        {
            Request(mode);
            phase = (float)mode;
            if (arrival && terminus) Apply();
        }

        void Update()
        {
            if (IsSettled && !transform.hasChanged) return;
            float duration = gentleTransitions ? secondsPerMode * 1.55f : secondsPerMode;
            phase = Mathf.MoveTowards(phase, (float)Target, Time.unscaledDeltaTime / duration);
            Apply();
        }

        void Apply()
        {
            block ??= new MaterialPropertyBlock();
            Vector3 start = arrival.position;
            Vector3 direction = terminus.position - start;
            direction = Vector3.ProjectOnPlane(direction, transform.up);
            Vector3 unit = direction.normalized;
            block.Clear();
            block.SetFloat(Perception, phase);
            block.SetVector(Origin, start);
            block.SetVector(Axis, new Vector4(unit.x, unit.y, unit.z, Mathf.Max(.1f, direction.magnitude)));
            block.SetFloat(Feather, gentleTransitions ? .145f : waveSoftness);
            foreach (var surface in surfaces) surface.SetPropertyBlock(block);
            float stone = Mathf.SmoothStep(0, 1, Mathf.Clamp01(phase));
            float revelation = Mathf.SmoothStep(0, 1, Mathf.Clamp01(phase - 1));
            block.Clear();
            block.SetFloat(Intensity, shaftIntensity * revelation);
            foreach (var shaft in shafts)
            {
                shaft.enabled = revelation > .001f;
                shaft.SetPropertyBlock(block);
            }
            foreach (var fixture in lights)
            {
                fixture.Source.intensity = Mathf.Lerp(Mathf.Lerp(fixture.Power.x, fixture.Power.y, stone),
                    fixture.Power.z, revelation);
            }
            transform.hasChanged = false;
        }

        void OnDisable()
        {
            if (arrival && terminus) SetImmediate(Mode.Everyday);
        }
    }
}
