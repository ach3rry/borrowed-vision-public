using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Group9.MVD
{
    /// <summary>
    /// 独立住所试玩的装配层：复用正式场景的第一人称、视线交互、输入栈、电话与线索阅读。
    /// 试玩进度只属于本次会话，不读写正式存档。
    /// </summary>
    public sealed class RepairmanResidenceExperience : MonoBehaviour
    {
        public RepairmanResidence Residence;
        public PrototypeGameManager Game;
        public AlphaInputCoordinator Input;
        public PlayerInteractor Interactor;
        public bool Observer { get; private set; }

        const string PhoneLayer = "residence.phone";
        Text reticle, prompt, hint;
        RotaryPhoneClue reading;
        bool solvedBeforeObservation;
        float hintUntil;

        Camera View => Game.Player.View;
        RotaryPhone Phone => Residence.Phone;

        void Start()
        {
            Residence.FrontDoor.Game = Game;
            Game.SetMode(GameplayMode.Explore);
            Game.Player.Place(Residence.Spawn.position, Residence.Spawn.eulerAngles.y);
            Game.Player.RestoreLook(7);
            Phone.HandleEscape = false;
            // 独立试玩按「巨钟已停摆」的合法起始状态处理：拨对即接通本地事件。
            Phone.CanConnect = () => !Observer;
            Phone.OnUse.AddListener(UsePhone);
            Phone.OnExited.AddListener(OnPhoneExit);
            foreach (var clue in Residence.Clues) clue.OnRead.AddListener(() => Read(clue));
            Residence.RepairDrawing.OnRead.AddListener(() => Read(Residence.RepairDrawing));
            var canvas = BVUi.CreateCanvas(transform, "Residence HUD", View);
            canvas.planeDistance = .12f;
            reticle = Label(canvas, "Reticle", "·", 27, .5f);
            prompt = Label(canvas, "Interaction", "", 28, .13f);
            hint = Label(canvas, "Controls", "", 22, .07f);
            hintUntil = Time.unscaledTime + 6;
        }

        static Text Label(Canvas canvas, string name, string text, int size, float height)
        {
            var label = BVUi.Txt(canvas.transform, name, text, size, Color.white, TextAnchor.MiddleCenter);
            BVUi.Place(label.rectTransform, new Vector2(.5f, height), new Vector2(1320, 60), Vector2.zero);
            label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            return label;
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            reticle.enabled = !Input.InOverlay;
            if (Phone.Active)
            {
                prompt.text = Phone.DisplayStatus;
                hint.text = Phone.Controls;
                return;
            }
            if (reading)
            {
                prompt.text = hint.text = "";
                return;
            }
            if (Input.InOverlay) return;
            if (keyboard?.oKey.wasPressedThisFrame == true)
            {
                Observer = !Observer;
                if (Observer) solvedBeforeObservation = Phone.Solved;
                else Phone.RestoreSolved(solvedBeforeObservation);
                hintUntil = Time.unscaledTime + 5;
            }
            prompt.text = Interactor.Target == null ? "" : "E  " + Interactor.Target.Prompt;
            hint.text = Time.unscaledTime < hintUntil
                ? (Observer ? "自由观察 · O 返回试玩" : "WASD 行走 · E 交互 · O 自由观察") : "";
        }

        void UsePhone()
        {
            if (Input.InOverlay || !Input.Push(PhoneLayer, GameplayMode.Inspect, Phone.Leave, Phone)) return;
            Phone.ReducedMotion = AlphaPlayerSettings.HeadBob <= 0;
            if (!Phone.Enter(View))
            {
                Input.Pop();
                return;
            }
            Game.SetMode(GameplayMode.Inspect);
        }

        void OnPhoneExit()
        {
            if (Input.TopOwner == PhoneLayer) Input.Pop();
            if (!Input.InOverlay) Game.SetMode(GameplayMode.Explore);
        }

        void Read(RotaryPhoneClue clue)
        {
            if (Input.InOverlay || Phone.Active) return;
            if (!Input.Push(clue.Id, GameplayMode.Inspect, CloseReading, clue)) return;
            reading = clue;
            Game.SetMode(GameplayMode.Inspect);
            clue.Open(View, CloseReading);
        }

        void CloseReading()
        {
            if (!reading) return;
            string owner = reading.Id;
            reading.Close();
            reading = null;
            if (Input.TopOwner == owner) Input.Pop();
            if (!Input.InOverlay) Game.SetMode(GameplayMode.Explore);
        }

        void OnDisable()
        {
            if (reading) reading.Close();
            reading = null;
            if (Input) Input.Clear();
        }
    }
}
