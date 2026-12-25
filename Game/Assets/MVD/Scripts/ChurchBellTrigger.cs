using UnityEngine;

namespace Group9.MVD
{
    // 钟楼用这段独立的钟声，广场巨钟的剧情信号仍由主线负责。
    public sealed class ChurchBellTrigger : MonoBehaviour
    {
        public AudioSource Bell;
        bool rung;

        void OnTriggerEnter(Collider other)
        {
            if (rung || !other.TryGetComponent<FirstPersonController>(out _)) return;
            Bell.Play();
            rung = true;
        }
    }
}
