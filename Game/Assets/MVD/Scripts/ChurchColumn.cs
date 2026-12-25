using Group9.MVD.ProceduralFire;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 四烛机关的一根石柱（Debug BUG-007）：柱身不动，玩家按 E 点燃或熄灭柱顶的火焰。
    /// 每根柱顶刻一件圣物——圣杯、圣经、十字架、另一只圣杯；顺序对了整排亮起，按错整排熄灭。
    /// </summary>
    public sealed class ChurchColumn : MonoBehaviour, IInteractable
    {
        public ColumnOrderPuzzle Puzzle;
        public string ColumnId = "col-1";
        [Tooltip("柱顶的圣物：圣杯 / 圣经 / 十字架 / 圣杯（第二只杯子另有一个 id）。")]
        public string Inscription = "圣杯";
        [Tooltip("柱顶的火焰对象；只在点亮时可见。")]
        public GameObject Flame;
        [Tooltip("火焰的光；跟着亮度一起亮。")]
        public Light Glow;
        [Tooltip("公共程序化燃烧（Procedural Fire v1.3）。有它时火焰、光、声音、余热都归它管，旧的 Flame/Glow 不再写。")]
        public ProceduralFireController Controller;
        public AudioSource Source;
        public AudioClip IgniteClip;
        public AudioClip DouseClip;
        [Min(.05f)] public float Seconds = .45f;
        public string PromptText = "点燃石柱";

        public bool Pressed { get; private set; }

        public string Prompt => Pressed ? "火焰已经点燃了" : PromptText + "（柱顶刻着" + Inscription + "）";

        float lit;

        void Awake()
        {
            lit = Pressed ? 1f : 0f;
            Apply();
        }

        public void Interact()
        {
            // BV-M02：石柱是正式机关（pillar.church），没轮到剧情阶段不能点，防止提前到教堂就按响四烛。
            if (Puzzle != null)
            {
                var director = FindAnyObjectByType<AlphaStoryDirector>();
                if (director != null && !director.Allow(Puzzle.PuzzleId))
                {
                    if (Puzzle.Game != null) Puzzle.Game.Notify(director.LockedMessage(Puzzle.PuzzleId));
                    return;
                }
                Puzzle.Press(ColumnId);
            }
            else SetPressed(!Pressed);
        }

        public void SetPressed(bool pressed)
        {
            if (Pressed == pressed) return;
            Pressed = pressed;
            if (Controller != null) Controller.SetBurning(pressed, true);
            else Play(pressed ? IgniteClip : DouseClip);
        }

        /// <summary>读档/复位：直接摆到目标亮度，不播过渡。</summary>
        public void SnapToPressed(bool pressed)
        {
            Pressed = pressed;
            lit = pressed ? 1f : 0f;
            if (Controller != null) Controller.SetBurning(pressed, false);
            else Apply();
        }

        void Update()
        {
            float target = Pressed ? 1f : 0f;
            if (Mathf.Approximately(lit, target)) return;
            lit = Mathf.MoveTowards(lit, target, Time.deltaTime / Mathf.Max(.05f, Seconds));
            Apply();
        }

        void Apply()
        {
            // 迁移到公共燃烧模块后，火焰/光/余热只能由 Controller 写，旧路径只服务还没迁移的对象。
            if (Controller != null) return;
            if (Flame != null)
            {
                bool visible = lit > .01f;
                if (Flame.activeSelf != visible) Flame.SetActive(visible);
                if (visible) Flame.transform.localScale = Vector3.one * Mathf.Lerp(.25f, 1f, lit);
            }
            if (Glow != null)
            {
                Glow.intensity = 2.4f * lit;
                Glow.enabled = lit > .01f;
            }
        }

        void Play(AudioClip clip)
        {
            if (Source != null && clip != null) Source.PlayOneShot(clip);
        }
    }
}
