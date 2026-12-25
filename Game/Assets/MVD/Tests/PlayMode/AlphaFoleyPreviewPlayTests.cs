#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Group9.MVD.Tests
{
    public sealed class AlphaFoleyPreviewPlayTests
    {
        [UnityTest]
        public IEnumerator ImportedCuesUseMixerGroupsAndTheStopControlSilencesLoops()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/MVD/Scenes/Examples/AlphaFoleyPreview.unity", new LoadSceneParameters(LoadSceneMode.Single));
            var sources = Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
            Assert.That(sources.Length, Is.EqualTo(17));
            Assert.That(sources.All(source => source.clip && source.clip.frequency == 48000 && !source.isPlaying), Is.True);
            Assert.That(sources.Count(source => source.loop), Is.EqualTo(4));

            var room = GameObject.Find("RoomAir");
            var roomSource = room.GetComponent<AudioSource>();
            var ratchet = GameObject.Find("PhoneRatchet").GetComponent<AudioSource>();
            Assert.That(roomSource.clip.channels, Is.EqualTo(2));
            Assert.That(roomSource.outputAudioMixerGroup.name, Is.EqualTo("Environment"));
            Assert.That(ratchet.clip.channels, Is.EqualTo(1));
            Assert.That(ratchet.outputAudioMixerGroup.name, Is.EqualTo("Interaction"));
            room.GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(roomSource.isPlaying, Is.True);
            GameObject.Find("StopAll").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.That(sources.Any(source => source.isPlaying), Is.False);
        }
    }
}
#endif
