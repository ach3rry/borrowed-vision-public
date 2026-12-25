using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// 近景交互面板的公共生命周期：检视、阅读、谜题、资料页共用。
    ///
    /// 负责：交互入口（IInteractable）、开关幂等、Esc 关闭、失焦/暂停/禁用时安全收尾、开关事件。
    /// 不负责：光标锁定、玩家移动、GameplayMode、相机所有权。这些归装配层唯一的输入所有者
    /// （#71 的单一模式栈）——面板只报告自己被打开/关闭，不修改公共状态。
    /// </summary>
    public abstract class FocusPanel : MonoBehaviour, IInteractable
    {
        [Header("交互入口")]
        [Tooltip("准星提示文字，最终显示为「E · 查看木盒」")]
        public string Label = "查看";

        [Tooltip("装配层在这里取得相机和输入控制权后调用 Open()。不要直接改 GameplayMode。")]
        public UnityEvent OnUse = new UnityEvent();
        public UnityEvent OnClosed = new UnityEvent();

        public string Prompt => Label;
        public bool IsOpen { get; private set; }
        protected Camera View { get; private set; }

        /// <summary>
        /// 上层叠了别的界面（例如谜题里按 B 打开随身资料）时由装配层置位：
        /// 面板保留自己的状态与画面，但暂停读键盘和鼠标，避免 Esc / 拖拽同时作用两层。
        /// </summary>
        public bool InputSuspended { get; set; }

        public void Interact()
        {
            if (IsOpen) return;
            OnUse.Invoke();
        }

        /// <summary>装配层把近景相机交给面板。重复调用、未启用、缺相机都返回 false，不留半接管。</summary>
        public bool Open(Camera view)
        {
            if (!isActiveAndEnabled || view == null || IsOpen) return false;
            View = view;
            IsOpen = true;
            try
            {
                OnOpen(view);
            }
            catch
            {
                // 打开失败不得留下「半接管」：立刻回滚开关，异常原样抛给装配层。
                IsOpen = false;
                View = null;
                throw;
            }
            return true;
        }

        /// <summary>关闭并回到装配层状态。重复调用安全；关闭后不再读写相机。</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            OnClose();
            View = null;
            OnClosed.Invoke();
        }

        protected abstract void OnOpen(Camera view);
        protected abstract void OnClose();

        protected virtual void Update()
        {
            if (!IsOpen || InputSuspended || !AlphaInputCoordinator.InputAllowed(this) ||
                AlphaInputCoordinator.InputConsumedThisFrame) return;
            if (!AlphaInputCoordinator.OverlayActive && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Close();
                return;
            }
            Tick();
        }

        protected virtual void Tick() { }
        protected virtual void OnApplicationFocus(bool focused) { if (!focused) Close(); }
        protected virtual void OnApplicationPause(bool paused) { if (paused) Close(); }
        protected virtual void OnDisable() { Close(); }
    }
}
