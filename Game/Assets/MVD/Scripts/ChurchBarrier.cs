using UnityEngine;

namespace Group9.MVD
{
    /// <summary>
    /// 圣坛屏开口的铁栅（Debug BUG-007）：四烛没摆对之前它是实体，玩家过不去；
    /// 顺序对了整个栅门升进拱里，开口才真的通。旧方案靠五根高柱自己挡路，柱子变矮之后由它负责。
    /// </summary>
    public sealed class ChurchBarrier : MonoBehaviour
    {
        public Transform Grate;
        public Collider Blocker;
        [Tooltip("升起的距离，要能让玩家从开口底下走过。")]
        public float Lift = 2.7f;
        [Min(.05f)] public float Seconds = .9f;

        public bool Opened { get; private set; }

        Vector3 closed;
        float k;
        bool cached;

        void Awake() => Cache();

        void Cache()
        {
            if (cached) return;
            if (Grate != null) closed = Grate.localPosition;
            k = Opened ? 1f : 0f;
            cached = true;
            Apply();
        }

        /// <summary>机关解开：栅门升上去，碰撞先让开，玩家不用等动画。</summary>
        public void OpenGate()
        {
            Cache();
            Opened = true;
            if (Blocker != null) Blocker.enabled = false;
        }

        /// <summary>机关复位（只用于未解开的读档）：栅门落回原处。</summary>
        public void CloseGate()
        {
            Cache();
            Opened = false;
        }

        /// <summary>读档：按已保存的状态直接摆好，不播动画。</summary>
        public void Restore(bool opened)
        {
            Cache();
            Opened = opened;
            k = opened ? 1f : 0f;
            if (Blocker != null) Blocker.enabled = !opened;
            Apply();
        }

        void Update()
        {
            float target = Opened ? 1f : 0f;
            if (Mathf.Approximately(k, target)) return;
            k = Mathf.MoveTowards(k, target, Time.deltaTime / Mathf.Max(.05f, Seconds));
            Apply();
            // 落回原位的最后一下才恢复碰撞，免得玩家卡在门缝里。
            if (!Opened && k <= .001f && Blocker != null && !Blocker.enabled) Blocker.enabled = true;
        }

        void Apply()
        {
            if (Grate != null) Grate.localPosition = closed + Vector3.up * (Lift * k);
        }
    }
}
