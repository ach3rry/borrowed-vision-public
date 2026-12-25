using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>正式候选地图 LayoutB 的酒馆：环境声（S09.ES01–04）与钢琴 30 秒低音补奏谱（S07.MS01）。</summary>
    public sealed class TavernAudioTests
    {
        [UnityTest]
        public IEnumerator LayoutBTavernHasAmbienceAndTavernScore()
        {
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var sources = Object.FindObjectsByType<TavernAmbience>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(sources, Has.Length.EqualTo(1), "LayoutB 只应有一个 TavernAmbience");
            var ambience = sources[0];
            Assert.NotNull(ambience.RoomTone, "缺底噪片段 ES01");
            Assert.NotNull(ambience.Drip, "缺滴水片段 ES02");
            Assert.NotNull(ambience.FloorCreak, "缺地板吱响 ES03");
            Assert.NotNull(ambience.DoorCreak, "缺门吱呀 ES04");
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(ambience.TonePlaying);
            Assert.AreEqual(0f, ambience.DripVolume);
            Assert.AreEqual(0f, ambience.CreakVolume);
            Assert.IsNull(GameObject.Find("Factory hum"));
            Assert.IsNull(GameObject.Find("Piano sheet music"));
            Assert.GreaterOrEqual(ambience.HookedDoors, 1, "没有挂到任何门");
            Assert.LessOrEqual(ambience.Tone.volume, .5f, "底噪音量过高");

            var challenge = Object.FindAnyObjectByType<PianoBassChallenge>();
            Assert.NotNull(challenge, "LayoutB 缺 PianoBassChallenge");
            Assert.NotNull(challenge.Piano, "挑战没接上 UprightPiano");
            Assert.AreEqual(30f, challenge.RoundDuration, .01f, "谱面应是 30 秒");
            Assert.AreEqual(5, challenge.Bass.Length, "低音目标应为 5 个（S07.MS01 的五补奏）");
            Debug.Log($"[TavernTest] tone={ambience.RoomTone.name} doors={ambience.HookedDoors} score={challenge.RoundDuration}s bass={challenge.Bass.Length}");
        }
    }
}
