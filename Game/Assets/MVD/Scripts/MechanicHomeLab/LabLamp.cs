using UnityEngine;
using Group9.MVD.ProceduralFire;

namespace Group9.MVD
{
    /// <summary>
    /// A lamp of the residence lab that the walker lights and puts out: its light and every part of the fixture
    /// that glows change together, so a lamp never stays lit with its flame dark or the other way round. Lab only.
    /// </summary>
    public sealed class LabLamp : MonoBehaviour, IInteractable
    {
        public Light Light;
        /// <summary>The lit panes, flame, bulb or embers of the fixture.</summary>
        public Renderer[] Glow;
        public ProceduralFireController Fire;
        public string displayName = "灯", onPrompt = "点亮", offPrompt = "熄灭";

        public bool Lit { get; private set; }

        public string Prompt => (Lit ? offPrompt : onPrompt) + displayName;
        public event System.Action<bool> Changed;

        void Awake()
        {
            // the state is read off the light the scene was built with, so it survives being saved and loaded
            Lit = Light && Light.enabled;
            if (Fire) Fire.SetBurning(Lit, false);
        }

        public void Interact()
        {
            SetLit(!Lit, true);
            Changed?.Invoke(Lit);
        }

        public void Restore(bool lit) => SetLit(lit, false);

        void SetLit(bool lit, bool animate)
        {
            Lit = lit;
            if (Light) Light.enabled = lit;
            foreach (Renderer renderer in Glow) if (renderer) renderer.enabled = lit;
            if (Fire) Fire.SetBurning(lit, animate);
        }
    }
}
