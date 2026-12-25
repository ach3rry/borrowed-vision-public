using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    /// <summary>
    /// α0.1 单一输入所有者（#71/#24，09:42 复审修正）。每层记录 owner/模式/唯一关闭回调，
    /// ESC 关闭当前层，B 压入背包层再按 B/ESC 返回原谜题层。协调器以 -100 先于旧入口执行，
    /// 同帧消费通过 InputConsumedThisFrame 让 PrototypeGameManager/ImmersiveExperience 短路，
    /// 避免 Pop 后旧入口再次处理同一 ESC。退出恢复位置/旋转/FOV/相机启用/光标/该层模式。
    /// 输入按所有者授权（09:56 复审 P1-6）：只有栈顶层的所有者可以读键鼠，底层谜题在背包层压上来时暂停。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class AlphaInputCoordinator : MonoBehaviour
    {
        public PrototypeGameManager Game;
        public FirstPersonController Player;

        [Tooltip("默认叠层模式；Push(owner, mode, close) 可覆盖")]
        public GameplayMode OverlayMode = GameplayMode.Inspect;
        [Tooltip("背包层模式（B 键压入）")]
        public GameplayMode InventoryMode = GameplayMode.Journal;
        public bool ManageBagShortcut = true;

        struct Frame
        {
            public string Owner;
            public object OwnerObject;
            public GameplayMode LayerMode;
            public Action Close;
            public Action RequestClose;
            public GameplayMode PriorMode;
            public CursorLockMode PriorCursor;
            public bool PriorCursorVisible;
            public Vector3 ViewLocalPosition;
            public Quaternion ViewLocalRotation;
            public bool ViewEnabled;
            public float Fov;
        }

        readonly Stack<Frame> stack = new Stack<Frame>();
        readonly List<Action> pendingCompletions = new List<Action>();
        bool closing;
        Coroutine glide;
        static int consumedFrame = -1;
        static AlphaInputCoordinator active;

        /// <summary>进入近景时镜头从玩家视角推到取景位所用的时间。</summary>
        public const float NearViewGlide = .45f;

        /// <summary>镜头还在往近景取景位推。期间按当前相机算出来的屏幕坐标下一帧就作废，操作要等它停稳。</summary>
        public bool ViewGliding => glide != null;

        /// <summary>本帧已被叠层消费输入；旧入口必须据此短路。用帧号避免跨帧残留。</summary>
        public static bool InputConsumedThisFrame => consumedFrame == Time.frameCount;

        /// <summary>由当前输入所有者标记本帧已消费：同帧的后续入口（Update/EventSystem/旧交互）必须短路。</summary>
        public static void ConsumeInput() { consumedFrame = Time.frameCount; }

        /// <summary>叠层期间为 true；模块可用它屏蔽自身 ESC。</summary>
        public static bool OverlayActive { get; private set; }

        /// <summary>
        /// 某模块此刻是否拥有输入。场景里没有协调器（独立工坊）时一律放行，保持 #85 示例原行为；
        /// 有协调器时只有栈顶层的所有者可以读输入：背包层压上来时底层谜题暂停，
        /// 退出叠层后演奏驱动也不再响应按键。
        /// </summary>
        public static bool InputAllowed(object owner)
        {
            if (owner == null) return false;
            if (active == null) return true;
            return active.stack.Count > 0 && active.stack.Peek().OwnerObject == owner;
        }

        public bool InOverlay => stack.Count > 0;
        internal bool Clearing { get; private set; }
        /// <summary>协调器正在 Pop 回调退层：此时 Owner 已出栈，上层 Close 是合法关闭而不是越权。</summary>
        public bool Popping => closing;
        public int Depth => stack.Count;
        public string TopOwner => stack.Count > 0 ? stack.Peek().Owner : "";
        public object TopOwnerObject => stack.Count > 0 ? stack.Peek().OwnerObject : null;

        /// <summary>兼容入口：用默认 owner/模式压层，无关闭回调。</summary>
        public bool Push() { return Push("overlay", OverlayMode, null); }

        /// <summary>进入叠层：保存当前控制权与该层专属模式、关闭回调和输入所有者。</summary>
        public bool Push(string owner, GameplayMode mode, Action close, object ownerObject = null, Action requestClose = null)
        {
            if (Game == null || Player == null || Player.View == null) return false;
            bool wasEmpty = stack.Count == 0;
            if (wasEmpty && Game.Mode == GameplayMode.Explore && Player.ViewBlending)
                Player.SettleView();
            var frame = Capture(owner, mode, close, ownerObject);
            frame.RequestClose = requestClose;
            stack.Push(frame);
            if (wasEmpty) OverlayActive = true;
            ApplyLayer(stack.Peek());
            return true;
        }

        /// <summary>退出当前层：唯一关闭回调只调一次，防止递归 Pop。</summary>
        public void Pop()
        {
            if (stack.Count == 0 || closing) return;
            consumedFrame = Time.frameCount;
            closing = true;
            try
            {
                var frame = stack.Pop();
                // 先记下此刻的近景位姿：面板关闭时会自己把相机放回去，退出滑行要从近景那一端起步。
                var view = Player != null ? Player.View : null;
                Vector3 fromPosition = view != null ? view.transform.localPosition : Vector3.zero;
                Quaternion fromRotation = view != null ? view.transform.localRotation : Quaternion.identity;
                float fromFov = view != null ? view.fieldOfView : 0f;
                if (glide != null) { StopCoroutine(glide); glide = null; }
                if (frame.Close != null && (!(frame.OwnerObject is UnityEngine.Object owner) || owner != null))
                {
                    // 场景卸载会先销毁面板，再走到这里清输入层。已销毁的面板没有可恢复的状态，不能再调它的关闭回调。
                    try { frame.Close(); }
                    catch (Exception error) { Debug.LogError("AlphaInputCoordinator 关闭回调失败：" + frame.Owner + " " + error.Message); }
                }
                Restore(frame);
                // 回到探索视角：镜头从近景滑回头部，不硬切；本来就停在头上的层（资料页、背包）滑行量为零。
                if (frame.PriorMode == GameplayMode.Explore && Player != null && view != null)
                    Player.BlendViewFrom(fromPosition, fromRotation, fromFov);
                if (stack.Count > 0) ApplyLayer(stack.Peek());
                else OverlayActive = false;
            }
            finally { closing = false; }
            // 完成回调最后才发：回调可能开下一个近景/演出，必须等旧层完全还原，否则新层会吃到旧相机/模式。
            DrainCompletions();
        }

        /// <summary>退层进行中则挂起，等 Pop 全部恢复完再按序执行；不在退层中则立即执行。</summary>
        public void DeferCompletion(Action callback)
        {
            if (callback == null) return;
            if (closing) pendingCompletions.Add(callback);
            else callback();
        }

        void DrainCompletions()
        {
            if (pendingCompletions.Count == 0) return;
            var drain = new List<Action>(pendingCompletions);
            pendingCompletions.Clear();
            foreach (var completion in drain) completion();
        }

        /// <summary>
        /// 进入近景：镜头从玩家此刻的视角平滑推到取景位，不直接跳机位。
        /// 只有叠层期间能用（探索时角色控制器每帧写相机位姿）。玩家关了步态（减少动态）就直接切。
        /// </summary>
        public void GlideViewTo(Vector3 position, Quaternion rotation, float fov)
        {
            var view = Player != null ? Player.View : null;
            if (view == null) return;
            if (glide != null) StopCoroutine(glide);
            glide = null;
            if (!isActiveAndEnabled)
            {
                view.transform.SetPositionAndRotation(position, rotation);
                view.fieldOfView = fov;
                return;
            }
            glide = StartCoroutine(Gliding(view, position, rotation, fov));
        }

        IEnumerator Gliding(Camera view, Vector3 position, Quaternion rotation, float fov)
        {
            Vector3 fromPosition = view.transform.position;
            Quaternion fromRotation = view.transform.rotation;
            float fromFov = view.fieldOfView;
            // 远的推满时长，近的按距离缩短，免得原地也要等够半秒。
            float duration = Mathf.Clamp(Vector3.Distance(fromPosition, position) / 2.2f, .16f, NearViewGlide);
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                float travel = Mathf.SmoothStep(0f, 1f, time / duration);
                view.transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, position, travel),
                    Quaternion.Slerp(fromRotation, rotation, travel));
                view.fieldOfView = Mathf.Lerp(fromFov, fov, travel);
                yield return null;
            }
            view.transform.SetPositionAndRotation(position, rotation);
            view.fieldOfView = fov;
            glide = null;
        }

        /// <summary>
        /// 一次性清空所有层（读档/重开/场景卸载），各层关闭回调仍按栈序调用。
        /// 关闭回调里若有人再次压层或递归调用 Clear，内层 Pop 会因 closing 标志直接返回；
        /// 这里用循环上限兜底，保证循环一定结束。
        /// </summary>
        public void Clear()
        {
            if (closing || Clearing) return;
            Clearing = true;
            try { ClearLayers(); }
            finally { Clearing = false; }
        }

        void ClearLayers()
        {
            int guard = 0;
            while (stack.Count > 0 && guard++ < 64) Pop();
            if (stack.Count <= 0) return;
            // 兜底路径：最底层的帧保存着进入叠层之前的控制权，必须还原，不能直接丢弃。
            Frame bottom = stack.Peek();
            foreach (var frame in stack) bottom = frame;
            Restore(bottom);
            stack.Clear();
            OverlayActive = false;
        }

        Frame Capture(string owner, GameplayMode mode, Action close, object ownerObject)
        {
            var view = Player.View;
            return new Frame
            {
                Owner = owner ?? "overlay",
                OwnerObject = ownerObject,
                LayerMode = mode,
                Close = close,
                PriorMode = Game.Mode,
                PriorCursor = Cursor.lockState,
                PriorCursorVisible = Cursor.visible,
                ViewLocalPosition = view.transform.localPosition,
                ViewLocalRotation = view.transform.localRotation,
                ViewEnabled = view.gameObject.activeSelf,
                Fov = view.fieldOfView
            };
        }

        void ApplyLayer(Frame frame)
        {
            Game.SetMode(frame.LayerMode);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Restore(Frame frame)
        {
            if (Game == null || Player == null || Player.View == null) return;
            var view = Player.View;
            Game.SetMode(frame.PriorMode);
            Cursor.lockState = frame.PriorCursor;
            Cursor.visible = frame.PriorCursorVisible;
            view.transform.localPosition = frame.ViewLocalPosition;
            view.transform.localRotation = frame.ViewLocalRotation;
            view.fieldOfView = frame.Fov;
            if (view.gameObject.activeSelf != frame.ViewEnabled) view.gameObject.SetActive(frame.ViewEnabled);
            // 退出近景时清掉进入前的动量：否则回到探索的那一帧会带着旧速度继续滑一段。
            if (Player != null) Player.StopMomentum();
            Physics.SyncTransforms();
        }

        void Update()
        {
            if (stack.Count == 0) return;   // 非叠层期间完全让位给旧 Experience 输入
            var k = Keyboard.current;
            if (k == null) return;
            bool escape = k.escapeKey.wasPressedThisFrame;
            bool bag = ManageBagShortcut && k.bKey.wasPressedThisFrame;
            if (!escape && !bag) return;
            if (TopOwnerObject is EndingComic)
            {
                consumedFrame = Time.frameCount;
                return;
            }

            if (escape && stack.Peek().OwnerObject is RotaryPhone phone)
            {
                phone.RequestExit();
                consumedFrame = Time.frameCount;
                return;
            }

            if (bag && TopOwner != "inventory")
            {
                // B：从谜题压入背包层，关闭背包后回到原谜题层（原谜题层状态仍在栈里）。
                Push("inventory", InventoryMode, null);
            }
            else if (escape && stack.Peek().RequestClose is Action requestClose) requestClose();
            else { Pop(); }
            consumedFrame = Time.frameCount;   // 包括 Pop 后本帧：旧入口不得再读同一按键
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused || stack.Count == 0) return;
            // 对话和故事页的正常退层表示玩家主动跳过。切出窗口时保留这一层。
            int remaining = stack.Count;
            while (remaining-- > 0 && stack.Count > 0 && TopOwnerObject is not AlphaDialogueRunner && TopOwnerObject is not AlphaStoryDirector)
            {
                if (closing || TopOwnerObject is EndingComic) break;
                Pop();
            }
            consumedFrame = Time.frameCount;
        }

        void OnEnable() { active = this; }

        void OnDisable()
        {
            glide = null;
            if (stack.Count > 0) Clear();
            if (active == this) active = null;
        }
    }
}
