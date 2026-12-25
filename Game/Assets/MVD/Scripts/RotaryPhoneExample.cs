using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    public sealed class RotaryPhoneExample : MonoBehaviour
    {
        public Camera View;
        public PrototypeGameManager Game;
        public RotaryPhone Phone;
        public RotaryPhoneClue[] Clues;
        public bool WorkshopClockStopped = true;
        public bool ShowDebugNavigation;

        Text caption, controls, reticle;
        RotaryPhoneClue reading;
        Text digits;
        bool running;
        int closedFrame = -1;

        void Start()
        {
            Game.SetMode(GameplayMode.Pause);
            Game.Player.RestoreLook(View.transform.localEulerAngles.x > 180
                ? View.transform.localEulerAngles.x - 360 : View.transform.localEulerAngles.x);
            var canvas = BVUi.CreateCanvas(transform, "Workshop prompt", View);
            if (ShowDebugNavigation && Debug.isDebugBuild) AlphaWorkshopNavigation.Attach(canvas.transform);
            canvas.planeDistance = .09f;
            caption = Prompt(canvas, "Status", 32, .15f);
            controls = Prompt(canvas, "Controls", 25, .09f);
            var strip = BVUi.Img(canvas.transform,"Dialed",null,new Color(.095f,.066f,.052f,.91f));
            BVUi.Place(strip.rectTransform,new Vector2(.5f,.91f),new Vector2(360,72),Vector2.zero);
            foreach(float side in new[]{-1f,1f})
            {
                var gold=new Color(.79f,.65f,.43f,.88f);
                var line=BVUi.Img(strip.transform,"Rule",null,gold);
                var dash=BVUi.Img(strip.transform,"Dash",null,gold);
                BVUi.Place(line.rectTransform,Vector2.one*.5f,new Vector2(340,1),new Vector2(0,31*side));
                BVUi.Place(dash.rectTransform,Vector2.one*.5f,new Vector2(35,1),new Vector2(123*side,0));
                line.raycastTarget=dash.raycastTarget=false;
            }
            digits = BVUi.Txt(strip.transform,"Number","",42,BVUi.Hex("#F2DFBC"),TextAnchor.MiddleCenter);
            BVUi.Place(digits.rectTransform,new Vector2(.5f,.5f),new Vector2(360,72),Vector2.zero);
            strip.raycastTarget = digits.raycastTarget = false;
            reticle = Prompt(canvas, "Reticle", 27, .5f);
            reticle.text = "·";
            Phone.CanConnect = () => WorkshopClockStopped;
            Phone.OnUse.AddListener(ApproachPhone);
            Phone.OnExited.AddListener(ResumeExploration);
            foreach (var clue in Clues)
                clue.OnRead.AddListener(() => Read(clue));
        }

        static Text Prompt(Canvas canvas, string name, int size, float height)
        {
            var text = BVUi.Txt(canvas.transform, name, "", size, new Color(.93f, .88f, .79f), TextAnchor.MiddleCenter);
            BVUi.Place(text.rectTransform, new Vector2(.5f, height), new Vector2(1400, 60), Vector2.zero);
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            return text;
        }

        void Update()
        {
            reticle.enabled = running && !reading && !Phone.Active && AlphaPlayerSettings.Crosshair;
            digits.transform.parent.gameObject.SetActive(Phone.Active && Phone.Framed);
            digits.text=Phone.Dialed;
            if (Phone.Active)
            {
                caption.text = Phone.DisplayStatus;
                controls.text = Phone.Controls;
                return;
            }
            caption.text = controls.text = "";
            if (reading || closedFrame == Time.frameCount) return;
            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                running = false;
                Game.SetMode(GameplayMode.Pause);
                return;
            }
            if (!running)
            {
                controls.text = "WASD 行走  ·  鼠标观察  ·  E 交互";
                if (Mouse.current?.leftButton.wasPressedThisFrame != true && keyboard?.eKey.wasPressedThisFrame != true) return;
                running = true;
                Game.SetMode(GameplayMode.Explore);
                return;
            }
            if (!Physics.Raycast(View.transform.position, View.transform.forward, out var hit, 2.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            var target = hit.collider.GetComponentInParent<IInteractable>();
            if (target == null) return;
            controls.text = "E  " + target.Prompt;
            if (keyboard?.eKey.wasPressedThisFrame == true) target.Interact();
        }

        void Read(RotaryPhoneClue clue)
        {
            if (reading || Phone.Active) return;
            reading = clue;
            Game.SetMode(GameplayMode.Inspect);
            clue.Open(View, ResumeExploration);
        }

        void ApproachPhone()
        {
            if (reading || !Phone.Enter(View)) return;
            Game.SetMode(GameplayMode.Inspect);
        }

        void ResumeExploration()
        {
            if (reading) reading.Close();
            reading = null;
            closedFrame = Time.frameCount;
            Game.SetMode(running ? GameplayMode.Explore : GameplayMode.Pause);
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused || !Game) return;
            running = false;
            if (Phone && Phone.Active) Phone.Leave();
            ResumeExploration();
        }
    }
}
