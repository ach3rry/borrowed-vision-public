using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 把一次 E 交互转成 UnityEvent 的通用中继：给本身不是 IInteractable 的物件（如酒馆琴体）提供入口。
    /// PlayerInteractor 射线命中子碰撞体后按父链找到这里，调用 Interact → 触发 OnUse。
    /// </summary>
    public sealed class InteractRelay : MonoBehaviour, IInteractable
    {
        public string PromptText = "查看";
        public UnityEvent OnUse = new UnityEvent();

        public string Prompt => PromptText;
        public void Interact() => OnUse.Invoke();
    }
}
