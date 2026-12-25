using System.Collections;
using UnityEngine;

namespace Group9.MVD
{
    /// <summary>点唱机事件：没人点的歌，只有玩家听见。玩家进入触发半径后淡入一次，不重复。
    /// 需要 AudioSource（本组件会自动配置 playOnAwake=false / loop=true）。</summary>
    [RequireComponent(typeof(AudioSource))]
    public class JukeboxEvent : MonoBehaviour
    {
        public float triggerRadius = 6f;
        public float fade = 3f;

        private AudioSource src;
        private Transform player;
        private bool fired;
        private bool slotWarned;

        private void Start()
        {
            src = GetComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
        }

        private void Update()
        {
            if (player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p) player = p.transform;
            }
            if (fired || player == null) return;
            if (Vector3.Distance(player.position, transform.position) < triggerRadius)
            {
                // 空槽不能消耗唯一的触发资格：曲目是可替换插槽，赋曲后仍应能触发（#16）。
                if (src.clip == null)
                {
                    if (!slotWarned)
                    {
                        Debug.Log("[JukeboxEvent] 触发半径内但曲目插槽为空；保留触发资格，赋曲后可触发。");
                        slotWarned = true;
                    }
                    return;
                }
                fired = true;
                StartCoroutine(FadeIn());
            }
        }

        private IEnumerator FadeIn()
        {
            src.Play();
            for (float t = 0; t < fade; t += Time.deltaTime)
            {
                src.volume = t / fade;
                yield return null;
            }
            src.volume = 1f;
        }
    }
}
