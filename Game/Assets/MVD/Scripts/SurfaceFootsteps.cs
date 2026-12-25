using System;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 脚步与落地声（#24）。步距由真实位移累计，速度决定步频；木/石两类按脚下碰撞体判定。
    /// 跳跃与落地复用现有录音（石阶/木阶）做音高与音量区分，不新增音频资产：
    /// 落地用一条独立 AudioSource 降调播放，起跳用短促轻音，避免「跳一下像踩了一脚地板」。
    /// </summary>
    [RequireComponent(typeof(FirstPersonController), typeof(AudioSource))]
    public sealed class SurfaceFootsteps : MonoBehaviour
    {
        public Collider[] WoodFloors;
        public AudioClip[] WoodSteps;
        public AudioClip[] StoneSteps;
        [Tooltip("落地时降调播放的那组（一般给石阶）；留空则用 StoneSteps")]
        public AudioClip[] LandingSteps;
        public event Action<Collider, AudioClip> StepPlayed;

        const float WalkSpacing = .98f;
        const float SprintSpacing = 1.31f;

        readonly RaycastHit[] floorHits = new RaycastHit[12];
        FirstPersonController player;
        AudioSource speaker, accent;
        Vector3 previous;
        float travelled;
        int nextWood, nextStone, nextLand;
        bool subscribed;

        void Awake()
        {
            player = GetComponent<FirstPersonController>();
            speaker = GetComponent<AudioSource>();
            accent = gameObject.AddComponent<AudioSource>();   // 落地/起跳：独立音高，不动主脚步源
            accent.playOnAwake = false;
            accent.spatialBlend = .3f;
            accent.outputAudioMixerGroup = speaker.outputAudioMixerGroup;
            if (WoodFloors == null || Array.Exists(WoodFloors, floor => !floor) ||
                !Complete(WoodSteps) || !Complete(StoneSteps))
                throw new InvalidOperationException("脚步需要有效的木地面碰撞体和两组音效。");
            if (!Complete(LandingSteps)) LandingSteps = StoneSteps;
        }

        static bool Complete(AudioClip[] clips) => clips?.Length > 0 && Array.TrueForAll(clips, clip => clip);

        void OnEnable()
        {
            previous = transform.position;
            if (player != null && !subscribed)
            {
                player.Landed += OnLanded;
                player.Jumped += OnJumped;
                subscribed = true;
            }
        }

        void OnDisable()
        {
            if (player != null && subscribed)
            {
                player.Landed -= OnLanded;
                player.Jumped -= OnJumped;
                subscribed = false;
            }
            ResetStride();
        }

        void LateUpdate()
        {
            var movement = transform.position - previous;
            previous = transform.position;
            if (player.Game == null || player.Game.Mode != GameplayMode.Explore || player.Seated || Time.timeScale == 0)
            {
                ResetStride();
                return;
            }

            // 跨越可行走高度或单帧移动过远时重新计步，避免跌落恢复制造脚步。
            var body = player.Body;
            if (!body.isGrounded || movement.sqrMagnitude > 1.21f ||
                Mathf.Abs(movement.y) > body.stepOffset + .14f)
            {
                travelled = 0f;
                return;
            }

            movement.y = 0f;
            travelled += movement.magnitude;
            // 步距随速度拉开：慢走步子密、快跑步子长，和镜头步态用同一个速度来源。
            float speed = movement.magnitude / Mathf.Max(.0001f, Time.deltaTime);
            float spacing = Mathf.Lerp(WalkSpacing, SprintSpacing, Mathf.InverseLerp(2.1f, 4.2f, speed));
            if (travelled < spacing) return;
            travelled %= spacing;
            var floor = GroundUnder(body);
            if (!floor) return;

            bool wood = Array.IndexOf(WoodFloors, floor) >= 0;
            var clip = wood ? Next(WoodSteps, ref nextWood) : Next(StoneSteps, ref nextStone);
            float run = Mathf.InverseLerp(2.1f, 4.2f, speed);
            speaker.pitch = UnityEngine.Random.Range(.96f, 1.04f);
            speaker.PlayOneShot(clip, Mathf.Lerp(wood ? .69f : .60f, .91f, run));
            StepPlayed?.Invoke(floor, clip);
        }

        void OnLanded(float impact)
        {
            if (accent == null || player == null || player.Game == null || player.Game.Mode != GameplayMode.Explore) return;
            float strength = Mathf.Clamp01((impact - 2.2f) / 7f);
            if (strength <= .02f) return;
            accent.pitch = Mathf.Lerp(.96f, .86f, strength);
            accent.PlayOneShot(Next(LandingSteps, ref nextLand), Mathf.Lerp(.22f, .55f, strength));
        }

        void OnJumped()
        {
            if (accent == null || player == null || player.Game == null || player.Game.Mode != GameplayMode.Explore) return;
            // 起跳只是布料/鞋底擦地的一下：用木头脚步升调、压低音量，不盖过落地。
            accent.pitch = 1.06f;
            accent.PlayOneShot(WoodSteps[0], .075f);
        }

        Collider GroundUnder(CharacterController body)
        {
            Vector3 origin = body.bounds.center;
            origin.y = body.bounds.min.y + body.stepOffset + .20f;
            // 只把可站立的表面当作地面，排除同层栏杆侧壁和 Trigger。
            int count = Physics.SphereCastNonAlloc(origin, .10f, Vector3.down, floorHits,
                body.stepOffset + .36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider floor = null;
            for (int i = 0; i < count; i++)
            {
                var hit = floorHits[i];
                // 引导用地面的隐形碰撞盒（如 GuidanceYard_Home）不是可见地板，不能盖住真木地板的声音归属。
                if (hit.collider.gameObject.name.StartsWith("Guidance", StringComparison.Ordinal)) continue;
                if (hit.collider == body || hit.normal.y < .52f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                floor = hit.collider;
            }
            return floor;
        }

        static AudioClip Next(AudioClip[] clips, ref int index)
        {
            if (clips == null || clips.Length == 0) return null;
            var clip = clips[index % clips.Length];
            index = (index + 1) % clips.Length;
            return clip;
        }

        void ResetStride()
        {
            travelled = 0f;
            if (speaker && speaker.isPlaying) speaker.Stop();
            if (accent && accent.isPlaying) accent.Stop();
        }

        void OnApplicationPause(bool paused) { if (paused) ResetStride(); }
        void OnApplicationFocus(bool focused) { if (!focused) ResetStride(); }
    }
}
