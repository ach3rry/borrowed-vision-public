using UnityEngine;

namespace Group9.MVD
{
    public sealed class HearthCombustionController : MonoBehaviour
    {
        public Light Glow, Fill;
        public Renderer[] Wood;
        public Renderer[] Flames;
        public ParticleSystem Sparks;
        static readonly int Heat = Shader.PropertyToID("_Heat");
        static readonly int Seed = Shader.PropertyToID("_Seed");
        MaterialPropertyBlock block;
        float nextBurst, burst;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            nextBurst = Time.time + Random.Range(1.6f, 4f);
        }

        void LateUpdate()
        {
            float t = Time.time;
            if (t >= nextBurst)
            {
                Sparks.Emit(Random.Range(1, 5));
                nextBurst = t + Random.Range(3.2f, 7f);
                burst = .08f;
            }
            burst = Mathf.MoveTowards(burst, 0f, Time.deltaTime * .42f);
            float heat = .39f + .31f * Mathf.PerlinNoise(t * 1.09f, 3.6f)
                + .16f * Mathf.PerlinNoise(t * 4.27f, 8.4f) + burst;
            Glow.intensity = .34f * (1f + (heat - .65f) * .54f);
            Fill.intensity = .054f + .047f * heat;
            for (int i = 0; i < Flames.Length; i++)
            {
                Flames[i].GetPropertyBlock(block);
                block.SetFloat(Heat, heat * (.76f + .24f * Mathf.PerlinNoise(t * 1.1f, i * 2.1f)));
                Flames[i].SetPropertyBlock(block);
            }
            for (int i = 0; i < Wood.Length; i++)
            {
                Wood[i].GetPropertyBlock(block);
                block.SetFloat(Seed, i * 1.79f);
                block.SetFloat(Heat, heat * (.61f + .39f * Mathf.PerlinNoise(t * .64f, i * 6.1f)));
                Wood[i].SetPropertyBlock(block);
            }
        }
    }
}
