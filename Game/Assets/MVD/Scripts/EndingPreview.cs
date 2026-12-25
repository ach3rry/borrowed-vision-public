using UnityEngine;
using UnityEngine.InputSystem;

namespace Group9.MVD
{
    public sealed class EndingPreview : MonoBehaviour
    {
        public AlphaDialogueScript Script;
        AlphaDialogueHud hud;
        int line;
        public EndingIllustration Book => hud?.Ending;
        public int Line => line;

        void Start()
        {
            hud = new AlphaDialogueHud(null, transform);
            Replay();
        }
        public void Replay()
        {
            hud.Hide();
            line = -1;
            Next();
        }
        public void Next()
        {
            if (++line >= Script.Lines.Length) { Stop(); return; }
            var current = Script.Lines[line];
            hud.ShowEnding(current, line, Next, Stop);
            hud.SetRevealed(current.Text.Length);
        }
        public void Stop() => hud.Hide();
        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.rKey.wasPressedThisFrame) Replay();
            else if (keys != null && keys.escapeKey.wasPressedThisFrame) Stop();
            else Book?.Tick(true);
        }
        void OnDestroy()
        {
            hud?.Dispose();
        }
    }
}
