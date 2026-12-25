using UnityEngine;

namespace Group9.MVD
{
    public sealed class FinalTrigger : MonoBehaviour
    {
        public PrototypeGameManager Game;
        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<FirstPersonController>() != null) Game.Complete();
        }
        void OnTriggerStay(Collider other)
        {
            // 胶囊边缘先接触触发器；持续检查直到角色脚底真正进入室内。
            if (other.GetComponent<FirstPersonController>() != null) Game.Complete();
        }
    }
}
