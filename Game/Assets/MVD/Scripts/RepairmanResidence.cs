using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Group9.MVD
{
    /// <summary>可整体移动的住所模块。原点在入口墙的地面中心，局部 +Z 朝屋内。</summary>
    public sealed class RepairmanResidence : MonoBehaviour
    {
        public Transform Spawn, Entry;
        public Transform WorkbenchView, DeskView, BedView, WashView, WindowView;
        public HouseDoor FrontDoor;
        public RotaryPhone Phone;
        /// <summary>顺序固定：白羊（桌面）、天蝎（墙面）、天秤（维修台窗玻璃）、水瓶（电话簿）。</summary>
        public RotaryPhoneClue[] Clues;
        public RotaryPhoneClue RepairDrawing;

        [Serializable]
        public struct FixtureSlot
        {
            public string Id;
            public Behaviour Part;
            public AudioClip Sound;
        }

        public FixtureSlot[] Fixtures = Array.Empty<FixtureSlot>();
        public AudioMixerGroup FixtureAudio;
        Action restoreFixtures;
        AlphaPuzzleState fixtureSession;

        public void ConnectFixtures(AlphaMainlineFlow flow)
        {
            foreach (var slot in Fixtures)
            {
                switch (slot.Part)
                {
                    case ResidenceFixture fixture:
                        fixture.Changed += Bind(slot, fixture.Open, fixture.Restore);
                        break;
                    case LabCurtain curtain:
                        curtain.Changed += Bind(slot, curtain.Closed, curtain.Restore);
                        break;
                    case LabLamp lamp:
                        lamp.Changed += Bind(slot, lamp.Lit, lamp.Restore);
                        break;
                }
            }
            RefreshFixtures();

            Action<bool> Bind(FixtureSlot slot, bool defaultValue, Action<bool> restore)
            {
                AudioSource sound = null;
                if (slot.Sound)
                {
                    sound = slot.Part.gameObject.AddComponent<AudioSource>();
                    sound.playOnAwake = false;
                    sound.spatialBlend = 1f;
                    sound.minDistance = .4f;
                    sound.maxDistance = 4f;
                    sound.outputAudioMixerGroup = FixtureAudio;
                }
                restoreFixtures += () => restore(defaultValue != (fixtureSession?.HasEvent(slot.Id) ?? false));
                return value =>
                {
                    if (sound) sound.PlayOneShot(slot.Sound, .34f);
                    if (AlphaObserverMode.BlocksSave) return;
                    var state = AlphaPuzzleRuntime.Current;
                    if (state == null) return;
                    if (value != defaultValue) state.AddEvent(slot.Id);
                    else state.Events.Remove(slot.Id);
                    if (!flow.Save()) flow.Game.Notify("家具状态未能自动保存。");
                };
            }
        }

        void LateUpdate()
        {
            if (restoreFixtures != null && fixtureSession != AlphaPuzzleRuntime.Current) RefreshFixtures();
        }

        void RefreshFixtures()
        {
            fixtureSession = AlphaPuzzleRuntime.Current;
            restoreFixtures?.Invoke();
            Physics.SyncTransforms();
        }
    }
}
