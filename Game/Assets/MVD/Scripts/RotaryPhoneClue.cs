using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class RotaryPhoneClue : MonoBehaviour, IInteractable
    {
        public string Id;
        public string Caption;
        public Sprite Chart;
        [TextArea] public string Inscription;
        public bool CanCollect;
        public Sprite[] Pages;
        public Transform Hinge;
        public Transform ClosedPose;
        public GameObject[] WorldPages;
        public AudioSource PageSound;
        public RotaryPhoneClue ExtraClue { get; set; }
        internal RotaryPhoneClue Directory { get; set; }
        int openedFrame;
        public Transform EngravingAnchor { get; set; }
        public Transform InspectionView { get; set; }
        public bool ResidenceDirectory { get; set; }
        public UnityEvent OnRead = new UnityEvent();
        public string Prompt => ResidenceDirectory ? "查看封面" : Caption;
        public int VisiblePage { get; private set; }
        public bool Reading => canvas;

        Canvas canvas;
        Image print;
        Text hint;
        Quaternion openRotation, closedRotation;
        float angle, turnUntil, turnDirection;
        bool translation;
        Action exit;
        Pose initialView, closeView;
        float initialFov, focus;
        RectMask2D leaf;
        CanvasGroup spread;
        float opening;
        bool turnRequested;

        void Awake()
        {
            if (Hinge)
            {
                openRotation = Hinge.localRotation;
                closedRotation = ClosedPose ? ClosedPose.localRotation
                    : openRotation * Quaternion.AngleAxis(154, Vector3.forward);
                Hinge.localRotation = closedRotation;
            }
            ShowWorldPages(false);
        }

        public void Interact()
        {
            if (ResidenceDirectory) ExtraClue.OnRead.Invoke();
            else OnRead.Invoke();
        }

        public void Open(Camera view, Action close)
        {
            if (Reading) return;
            exit = close;
            openedFrame = Time.frameCount;
            turnRequested = false;
            translation = false;
            turnUntil = 0;
            VisiblePage = 0;
            // 模型在场景里按米非等比缩放。阅读层独立于模型，生命周期由 Close 和 OnDisable 管理。
            canvas = BVUi.CreateCanvas(null, "Read " + Caption, view);
            canvas.planeDistance = Mathf.Max(.09f, view.nearClipPlane + .03f);
            canvas.sortingOrder = 70;
            if (InspectionView)
            {
                BeginInspection(view);
                AddControls();
                SetHint();
                return;
            }
            if (ResidenceDirectory)
            {
                OpenSpread(view);
                AddControls();
                RefreshPage();
                return;
            }
            var shade = BVUi.Img(canvas.transform, "Reading backdrop", null, new Color(.04f, .026f, .018f, .65f));
            BVUi.Stretch(shade.rectTransform);
            print = BVUi.Img(canvas.transform, "Document", Chart, Color.white);
            BVUi.Place(print.rectTransform, new Vector2(.5f, .54f),new Vector2(940,620),Vector2.zero);
            print.preserveAspect = true;
            AddControls();
            RefreshPage();
        }

        void BeginInspection(Camera view)
        {
            initialView = new Pose(view.transform.position, view.transform.rotation);
            initialFov = view.fieldOfView;
            focus = 0;
            closeView = new Pose(InspectionView.position, InspectionView.rotation);
            if (Directory)
            {
                var binding = EngravingAnchor.parent;
                var bounds = binding.GetComponent<MeshFilter>().sharedMesh.bounds;
                float halfHeight = Mathf.Max(bounds.extents.y, bounds.extents.x / view.aspect);
                float distance = halfHeight / (.68f * Mathf.Tan(initialFov * .5f * Mathf.Deg2Rad));
                var target = binding.TransformPoint(0,-.008f,0);
                closeView = new Pose(target - binding.forward * distance, binding.rotation);
            }
        }

        void AddControls()
        {
            hint = BVUi.Txt(canvas.transform, "Reading controls", "", 32, BVUi.Hex("#F2DFBC"), TextAnchor.MiddleCenter);
            BVUi.Place(hint.rectTransform, new Vector2(.5f, .1f), new Vector2(1200, 62), Vector2.zero);
            hint.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
        }

        void OpenSpread(Camera view)
        {
            // 按封面四边的实际投影排版，翻动时只移动纸页边界。
            view.transform.SetPositionAndRotation(ExtraClue.closeView.position,ExtraClue.closeView.rotation);
            var binding=ExtraClue.EngravingAnchor.parent;
            var half=binding.GetComponent<MeshFilter>().sharedMesh.bounds.extents;
            half.z=0;
            var book=BVUi.Img(canvas.transform,"Bookcloth",null,BVUi.Hex("#29392F")).rectTransform;
            book.anchorMin=view.WorldToViewportPoint(binding.TransformPoint(-half));
            book.anchorMax=view.WorldToViewportPoint(binding.TransformPoint(half));
            book.offsetMin=book.offsetMax=Vector2.zero;
            leaf=book.gameObject.AddComponent<RectMask2D>();
            spread=book.gameObject.AddComponent<CanvasGroup>();
            void Fit(RectTransform item,float left,float bottom,float right,float top)
            {
                item.anchorMin=new Vector2(left,bottom);
                item.anchorMax=new Vector2(right,top);
                item.offsetMin=item.offsetMax=Vector2.zero;
            }
            foreach(bool left in new[]{true,false})
            {
                var page=BVUi.Img(book,left?"Left page":"Right page",
                    BVUi.FigmaSprite(left?"Read/ExchangePaperLeft":"Read/ExchangePaperRight"),Color.white);
                page.preserveAspect=false;
                Fit(page.rectTransform,left ? .012f : .5f,.016f,left ? .5f : .988f,.984f);
            }
            var title=BVUi.Txt(book,"Title","电话簿",47,BVUi.Hex("#402C1F"),TextAnchor.MiddleCenter);
            title.font=BVUi.FigmaTitleFont();
            Fit(title.rectTransform,.04f,.67f,.46f,.88f);
            print=BVUi.Img(book,"Document",Chart,Color.white);
            Fit(print.rectTransform,.55f,.22f,.94f,.78f);
            opening=spread.alpha=0;
        }

        public void Close()
        {
            if (!Reading) return;
            canvas.gameObject.SetActive(false);
            Destroy(canvas.gameObject);
            canvas = null;
            spread = null;
            leaf = null;
            exit = null;
            ShowWorldPages(false);
        }

        void Update()
        {
            if (Hinge && !ResidenceDirectory)
            {
                float target = Reading ? 1 : 0;
                angle = Mathf.MoveTowards(angle, target, Time.unscaledDeltaTime * 3.8f);
                Hinge.localRotation = Quaternion.Slerp(closedRotation, openRotation, Mathf.SmoothStep(0, 1, angle));
            }
            if (!Reading || !AlphaInputCoordinator.InputAllowed(this)) return;
            if (spread && opening<1)
            {
                opening=Mathf.Min(1,opening+Time.unscaledDeltaTime/.38f);
                float progress=Mathf.SmoothStep(0,1,opening);
                spread.alpha=Mathf.SmoothStep(0,1,opening*2);
                leaf.padding=new Vector4(0,0,(1-progress)*leaf.rectTransform.rect.width,0);
            }
            if (InspectionView && focus < 1)
            {
                focus = AlphaPlayerSettings.HeadBob > 0 ? Mathf.Min(1, focus + Time.unscaledDeltaTime * (Directory ? 3 : 4)) : 1;
                var view = canvas.worldCamera;
                float t = Mathf.SmoothStep(0, 1, focus);
                view.transform.SetPositionAndRotation(Vector3.Lerp(initialView.position, closeView.position, t),
                    Quaternion.Slerp(initialView.rotation, closeView.rotation, t));
                if (!Directory) view.fieldOfView = Mathf.Lerp(initialFov, 40, t);
                if (turnRequested && focus>=1) { OpenDirectory(); return; }
            }
            if (turnUntil > 0)
            {
                float t = Mathf.Clamp01(1 - (turnUntil - Time.unscaledTime) / .24f);
                print.rectTransform.localRotation = Quaternion.Euler(0, turnDirection * Mathf.Sin(t * Mathf.PI) * 86, 0);
                if (t >= .5f) SetPageImage();
                if (t >= 1) turnUntil = 0;
            }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (!AlphaInputCoordinator.OverlayActive && keyboard.escapeKey.wasPressedThisFrame)
            {
                exit?.Invoke();
                return;
            }
            if (Directory && Time.frameCount > openedFrame && keyboard.eKey.wasPressedThisFrame)
            {
                OpenDirectory();
                return;
            }
            if (keyboard.vKey.wasPressedThisFrame && !string.IsNullOrEmpty(Inscription))
            {
                translation = !translation;
                SetHint();
            }
            if (Pages?.Length > 0 && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame))
            {
                int increment = keyboard.rightArrowKey.wasPressedThisFrame ? 1 : -1;
                VisiblePage = (VisiblePage + increment + Pages.Length + 1) % (Pages.Length + 1);
                turnDirection = increment;
                if (AlphaPlayerSettings.HeadBob > 0) turnUntil = Time.unscaledTime + .24f;
                else SetPageImage();
                SetHint();
                if (PageSound) PageSound.Play();
            }
        }

        internal void OpenDirectory()
        {
            if (!Reading || !Directory || !AlphaInputCoordinator.InputAllowed(this)) return;
            if(focus<1) { turnRequested=true; return; }
            exit.Invoke();
            Directory.OnRead.Invoke();
        }

        void RefreshPage()
        {
            SetPageImage();
            SetHint();
            ShowWorldPages(true);
            if (PageSound) PageSound.Play();
        }

        void SetPageImage() => print.sprite = VisiblePage == 0 ? Chart : Pages[VisiblePage - 1];

        void SetHint()
        {
            if (InspectionView || ResidenceDirectory)
            {
                hint.text = Directory ? "E 翻开电话簿    ·    Esc 收起" : ResidenceDirectory ? "Esc 合上" : "Esc 收起";
                return;
            }
            if (translation)
            {
                var meaning = CanCollect && VisiblePage == 1 ? "两位数要逐位拨出" : Inscription;
                hint.text = meaning + "    ·    Esc 收起";
                return;
            }
            hint.text = Pages?.Length > 0 ? "← / → 翻页  ·  V 释义  ·  Esc 合上" : "V 释义  ·  Esc 收起";
        }

        void ShowWorldPages(bool open)
        {
            foreach (var page in WorldPages ?? Array.Empty<GameObject>()) page.SetActive(open);
        }

        void OnDisable()
        {
            Close();
        }
    }
}
