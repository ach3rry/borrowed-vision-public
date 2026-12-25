using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>瞳孔开合转场。程序化占位：黑色遮罩从画面中心放大盖屏 = 闭瞳；
    /// Open() 反向收起 = 睁眼。用户的 ui_iris 资产到位后换 Sprite 做异形遮罩，接口不变。
    /// 用 unscaledDeltaTime，切场景前 timeScale 变化也不卡转场。</summary>
    public class IrisTransition : MonoBehaviour
    {
        public float duration = 1.2f;

        [Tooltip("ui_iris 资产：暗底瞳孔图。盖屏终帧=整屏瞳孔（黑屏上残着一圈环）——主题签名")]
        public Sprite irisSprite;

        private Image mask;
        private System.Action afterClose;

        /// <summary>闭瞳到全黑后执行回调（如加载场景）。</summary>
        public void CloseThen(System.Action afterCloseAction)
        {
            afterClose = afterCloseAction;
            if (mask == null) StartCoroutine(CloseRun());
        }

        /// <summary>睁眼：黑幕从全屏收回到中心，然后自毁（会连带销毁本组件所在物体）。</summary>
        public void Open()
        {
            if (mask != null) StartCoroutine(OpenRun());
        }

        private IEnumerator CloseRun()
        {
            var g = new GameObject("IrisMask");
            g.transform.SetParent(transform, false);
            mask = g.AddComponent<Image>();
            mask.raycastTarget = true; // 盖屏期间挡住点击
            if (irisSprite != null)
            {
                mask.sprite = irisSprite;             // 瞳孔图从画面中心放大到全屏
                mask.color = Color.white;             // 不着色，保住青环
                mask.preserveAspect = false;          // 拉伸盖满，瞳孔在过渡中轻微变形可接受
            }
            else mask.color = Color.black;            // 无资产时的纯黑占位
            var rt = mask.rectTransform;
            rt.sizeDelta = new Vector2(4000, 4000);
            if (irisSprite != null)
            {
                // 旧瞳孔图路线：只在显式提供素材时使用。
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    rt.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, t / duration);
                    yield return null;
                }
                rt.localScale = Vector3.one;
            }
            else
            {
                // 默认：纯黑淡出，不再出现突兀的瞳孔图。
                var color = mask.color;
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    color.a = Mathf.SmoothStep(0f, 1f, t / duration);
                    mask.color = color;
                    yield return null;
                }
                color.a = 1f;
                mask.color = color;
            }
            afterClose?.Invoke();
        }

        private IEnumerator OpenRun()
        {
            var rt = mask.rectTransform;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                rt.localScale = Vector3.one * Mathf.SmoothStep(1f, 0f, t / duration);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
