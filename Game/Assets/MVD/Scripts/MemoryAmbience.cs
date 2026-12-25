using UnityEngine;

namespace Group9.MVD
{
    public sealed class MemoryAmbience : MonoBehaviour
    {
        public PrototypeGameManager Game;
        AudioSource source;
        AudioClip clip;
        void Start()
        {
            const int rate = 22050;
            var samples = new float[rate * 8];
            var random = new System.Random(9016);
            float smooth = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                smooth = smooth * .985f + ((float)random.NextDouble() * 2 - 1) * .015f;
                float envelope = Mathf.Pow(Mathf.Sin(Mathf.PI * i / (samples.Length - 1)), 2);
                samples[i] = (smooth * .4f + Mathf.Sin(t * 2 * Mathf.PI * 55) * .025f) * envelope;
            }
            clip = AudioClip.Create("GeneratedWindAndTransformer", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = .24f;
            source.Play();
        }
        void Update()
        {
            source.pitch = Game.State.ActivePerspective == PerspectiveId.StationMaster ? .82f : Game.State.ActivePerspective == PerspectiveId.Archivist ? 1.16f : 1;
        }
        void OnDestroy()
        {
            if (clip != null) Destroy(clip);
        }
    }
}
