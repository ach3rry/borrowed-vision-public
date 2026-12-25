using UnityEngine;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class ExploreHud : MonoBehaviour
    {
        public ImmersiveExperience Experience;
        public BVUiSprites Sprites;

        Canvas canvas;
        RectTransform crosshair, borrowedCrosshair, plate;
        Text identity, promptText, messageText;
        float promptAlpha;

        void Start()
        {
            var hud = GetComponent<ImmersiveHUD>();
            if (Experience == null) Experience = hud.Experience;
            if (Sprites == null) Sprites = hud.Sprites;
            Build(Experience.Game.Player.View);
        }

        void Build(Camera viewCamera)
        {
            canvas = BVUi.CreateCanvas(transform, "ExploreHud", viewCamera);
            canvas.pixelPerfect = true;
            var root = canvas.transform;
            var center = new Vector2(.5f, .5f);
            bool art = Sprites != null && Sprites.hud_crosshair != null;

            if (art)
            {
                // 用户的 V6 准星：煤黑勾边垫底（暗场景可读），上层染羊皮纸。
                crosshair = SpriteReticle(root, "CrosshairGroup", Sprites.hud_crosshair, new Color(.94f, .9f, .82f, .95f), 150f);
                borrowedCrosshair = SpriteReticle(root, "CrosshairBorrowedGroup", Sprites.hud_crosshair_borrowed, Color.white, 170f);
            }
            else
            {
                crosshair = BVUi.Node(root, "CrosshairGroup");
                ReticleStroke(crosshair, "HorizontalShadow", new Vector2(14, 3), BVUi.Coal);
                ReticleStroke(crosshair, "VerticalShadow", new Vector2(3, 14), BVUi.Coal);
                ReticleStroke(crosshair, "Horizontal", new Vector2(12, 1), BVUi.Parchment);
                ReticleStroke(crosshair, "Vertical", new Vector2(1, 12), BVUi.Parchment);
                borrowedCrosshair = BVUi.Node(root, "CrosshairBorrowedGroup");
                var strokeInk = BVUi.Hex("#9AB5B8");
                ReticleStroke(borrowedCrosshair, "HorizontalShadow", new Vector2(20, 3), BVUi.Coal);
                ReticleStroke(borrowedCrosshair, "Horizontal", new Vector2(18, 1), strokeInk);
                ReticleStroke(borrowedCrosshair, "Vertical", new Vector2(1, 10), strokeInk);
            }

            // 视角铭牌：V6 铜牌垫底，文字压在牌面。
            if (Sprites != null && Sprites.hud_plate != null)
            {
                var plateImage = BVUi.Img(root, "Plate", Sprites.hud_plate, BVUi.Coal);
                plateImage.preserveAspect = false;
                plate = plateImage.rectTransform;
                BVUi.Place(plate, new Vector2(0, 1), new Vector2(330, 126), new Vector2(187, -62));
            }
            var borrowedInk = BVUi.Hex("#9AB5B8");
            identity = OutlinedText(root, "PlateText", 24, borrowedInk, TextAnchor.UpperLeft);
            BVUi.Place(identity.rectTransform, new Vector2(0, 1), new Vector2(310, 48), new Vector2(187, -62));

            promptText = OutlinedText(root, "PromptText", 20, BVUi.Hex("#D6DADF"), TextAnchor.MiddleCenter);
            BVUi.Place(promptText.rectTransform, center, new Vector2(460, 46), new Vector2(0, -57));
            SetAlpha(promptText, 0f);
            messageText = OutlinedText(root, "MessageText", 23, BVUi.Hex("#D6DADF"), TextAnchor.MiddleCenter);
            BVUi.Place(messageText.rectTransform, new Vector2(.5f, 0), new Vector2(1200, 50), new Vector2(0, 76));
        }

        static RectTransform SpriteReticle(Transform parent, string name, Sprite sprite, Color tint, float size)
        {
            var group = BVUi.Node(parent, name);
            var shadow = BVUi.Img(group, "Shadow", sprite, BVUi.Coal);
            BVUi.Place(shadow.rectTransform, new Vector2(.5f, .5f), new Vector2(size * 1.18f, size * 1.18f), new Vector2(2, -2));
            var main = BVUi.Img(group, "Main", sprite, tint);
            BVUi.Place(main.rectTransform, new Vector2(.5f, .5f), new Vector2(size, size), Vector2.zero);
            return group;
        }

        static void ReticleStroke(Transform parent, string name, Vector2 size, Color color)
        {
            var stroke = BVUi.Img(parent, name, null, color);
            BVUi.Place(stroke.rectTransform, new Vector2(.5f, .5f), size, Vector2.zero);
        }

        static Text OutlinedText(Transform parent, string name, int size, Color color, TextAnchor alignment)
        {
            var text = BVUi.Txt(parent, name, "", size, color, alignment);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(BVUi.Coal.r, BVUi.Coal.g, BVUi.Coal.b, .92f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        static void SetAlpha(Graphic graphic, float alpha)
        {
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        void Update()
        {
            var game = Experience.Game;
            canvas.enabled = game.Mode == GameplayMode.Explore;
            var perspective = game.State.ActivePerspective;
            bool borrowed = perspective != PerspectiveId.Reality;
            crosshair.gameObject.SetActive(!borrowed);
            borrowedCrosshair.gameObject.SetActive(borrowed);
            identity.gameObject.SetActive(borrowed);
            if (plate != null) plate.gameObject.SetActive(borrowed);
            if (borrowed)
                identity.text = perspective == PerspectiveId.StationMaster ? "借视 · 老站长" : "借视 · 档案管理员";

            var target = canvas.enabled ? Experience.Interactor.Target : null;
            if (target != null) promptText.text = "E  ·  " + target.Prompt;
            promptAlpha = canvas.enabled
                ? Mathf.MoveTowards(promptAlpha, target != null ? 1f : 0f, Time.unscaledDeltaTime * 7f)
                : 0f;
            SetAlpha(promptText, promptAlpha);

            float remaining = game.MessageUntil - Time.unscaledTime;
            bool hasMessage = remaining > 0 && !string.IsNullOrEmpty(game.Message);
            messageText.gameObject.SetActive(hasMessage);
            if (hasMessage)
            {
                messageText.text = game.Message;
                SetAlpha(messageText, Mathf.Clamp01(remaining));
            }
        }
    }
}
