using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Group9.MVD.Tests
{
    /// <summary>声音行为定向验证（#16/#46 评审要求）：无雨门控、借眼切换的记忆声源、
    /// 酒馆与旅馆室内混音与木地板表面、静音循环的暂停/恢复。借眼段在 ResetDemo 出生点
    /// 做（安全落脚点有保证）；传送段用安全落点（酒馆 y=-2.7、旅馆 y=3.6 都在
    /// FallReset 的 y&lt;-6 界内），不依赖键鼠，批处理可跑。</summary>
    public sealed class SoundscapeBehaviorTests
    {
        static IEnumerator Settle(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Soundscape_RainGatingBorrowedEyesIndoorZonesPauseResume()
        {
            yield return SceneManager.LoadSceneAsync("Town_MVD_V03");
            yield return null; yield return null;
            var game = Object.FindAnyObjectByType<PrototypeGameManager>();
            Assert.IsNotNull(game);
            for (int i = 0; i < 10; i++) yield return null;
            game.ResetDemo();
            yield return Settle(1f);
            var sound = game.GetComponent<SpatialSoundscape>();
            Assert.IsNotNull(sound, "SpatialSoundscape 未接线");

            // ① 无雨门控：V03 无启用的 RainyWeather → RainAudible=false，雨源静音暂停。
            Assert.IsFalse(sound.RainAudible, "无雨场景 RainAudible 应为 false");
            Assert.LessOrEqual(sound.RainSource.volume, .001f, "雨声应静音");
            Assert.IsFalse(sound.RainSource.isPlaying, "静音雨源应暂停（省声道）");

            // ② 借眼切换（出生点）：老站长视角出现列车记忆声源，切回后静音暂停。
            game.UnlockPerspective(PerspectiveId.StationMaster);   // ResetDemo 后视角是锁定的
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.StationMaster),
                "切到老站长失败，当前提示：" + game.Message);
            float deadline = Time.unscaledTime + 8f;
            while (game.Perspectives.Busy && Time.unscaledTime < deadline) yield return null;
            yield return Settle(2f);
            Assert.AreEqual(PerspectiveId.StationMaster, game.State.ActivePerspective, "视角未提交");
            Assert.Greater(sound.TrainSource.volume, .02f, "老站长视角的列车记忆声源未出现");
            Assert.IsTrue(game.Perspectives.RequestSwitch(PerspectiveId.Reality),
                "切回现实失败，当前提示：" + game.Message);
            deadline = Time.unscaledTime + 8f;
            while (game.Perspectives.Busy && Time.unscaledTime < deadline) yield return null;
            yield return Settle(3f);
            Assert.LessOrEqual(sound.TrainSource.volume, .001f, "切回现实后列车记忆应静音");
            Assert.IsFalse(sound.TrainSource.isPlaying, "静音的列车记忆源应暂停");

            // ③ 地下酒馆：室内混音淡入、表面判定为木、室内 tone 出声、街面风声暂停。
            game.Player.Place(new Vector3(-18f, -2.7f, -12.4f), 90f);
            yield return Settle(2.5f);
            Assert.Greater(sound.CurrentIndoorBlend, .8f, "酒馆室内混音未淡入（TavernZone 未覆盖）");
            Assert.AreEqual("wood", sound.CurrentSurface, "酒馆脚步表面应为木");
            Assert.Greater(sound.InteriorSource.volume, .05f, "酒馆室内 tone 未出声");
            Assert.IsFalse(sound.WindSource.isPlaying, "室内时街面风声应暂停（目标静音即省声道）");

            // ④ 旅馆二楼客房：同一套室内判定（旧 Y 界 [-1,4] 曾把这里排除在外）。
            game.Player.Place(new Vector3(-38f, 3.6f, -18f), 90f);
            yield return Settle(2.5f);
            Assert.Greater(sound.CurrentIndoorBlend, .8f, "旅馆客房室内混音未淡入（HotelRoomZone 未覆盖）");
            Assert.AreEqual("wood", sound.CurrentSurface, "旅馆客房脚步表面应为木");

            // ⑤ 恢复：回到广场，风声从暂停点续播。
            game.Player.Place(new Vector3(0f, .1f, 0f), 90f);
            yield return Settle(2.5f);
            Assert.Less(sound.CurrentIndoorBlend, .2f, "广场室内混音应退潮");
            Assert.Greater(sound.WindSource.volume, .05f, "回到室外风声未恢复音量");
            Assert.IsTrue(sound.WindSource.isPlaying, "恢复后风声应从暂停点继续播放");
        }
    }
}
