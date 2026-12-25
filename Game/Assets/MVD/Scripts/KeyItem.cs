using UnityEngine;
using UnityEngine.Events;

namespace Group9.MVD
{
    /// <summary>
    /// 可拾取的钥匙（#77 的占位来源；正式钥匙盒由 #73 的积木投影谜题给出）。
    /// 拾取后藏起渲染与碰撞，并把 keyId 记进 <see cref="Keyring"/>；读档只置状态。
    /// </summary>
    public sealed class KeyItem : MonoBehaviour, IInteractable
    {
        public string KeyId = "key.church.inner";
        public string DisplayName = "黄铜钥匙";
        public Keyring Keys;
        public PrototypeGameManager Game;
        public UnityEvent OnCollected = new UnityEvent();

        public bool Collected { get; private set; }

        public string Prompt => Collected ? DisplayName + "（已拿走）" : "拾起" + DisplayName;

        void Awake()
        {
            if (Keys == null) Keys = Keyring.Find();
            if (Game == null) Game = FindAnyObjectByType<PrototypeGameManager>();
            if (Collected) Show(false);
        }

        public void Interact()
        {
            if (Collected) return;
            Collected = true;
            if (Keys == null) Keys = Keyring.Find();
            if (Keys != null) Keys.Add(KeyId);
            Show(false);
            if (Game != null) Game.Notify("拿到" + DisplayName + "。");
            OnCollected.Invoke();
        }

        /// <summary>读档：只置状态，不发 OnCollected。</summary>
        public void RestoreCollected(bool collected)
        {
            Collected = collected;
            Show(!collected);
        }

        void Show(bool visible)
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = visible;
        }
    }
}
