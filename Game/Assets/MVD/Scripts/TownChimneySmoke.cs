using UnityEngine;

namespace Group9.MVD
{
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class TownChimneySmoke : MonoBehaviour
    {
        public TownClockLandmark Clock;
        ParticleSystem smoke;
        bool wasRunning, searched;

        void Start()
        {
            smoke = GetComponent<ParticleSystem>();
            ApplyClockState();
            smoke.Play();
        }

        void Update()
        {
            if (Clock == null && !searched) { searched = true; Clock = FindAnyObjectByType<TownClockLandmark>(); }
            bool running = Clock == null || Clock.Running;
            if (wasRunning != running) ApplyClockState();
        }

        void ApplyClockState()
        {
            // 没有巨钟的场景（样板、远景块）按工业区仍在运转处理，不能因为少一个引用每帧抛空引用。
            wasRunning = Clock == null || Clock.Running;
            // 停摆时只保留炉膛余温的低排放，已经飘出的烟继续消散。
            var emission = smoke.emission;
            emission.rateOverTime = wasRunning ? 3.6f : .48f;
        }
    }
}
