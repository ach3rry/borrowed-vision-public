using Group9.MVD;
using NUnit.Framework;
using UnityEngine;

namespace Group9.MVD.Tests
{
    /// <summary>设置项的范围钳制、默认值与持久化。快照/还原本机 PlayerPrefs，测试不留污染。</summary>
    public sealed class AlphaPlayerSettingsTests
    {
        bool hadResolutionPref;
        int savedResolutionPref;
        (float sensitivity, float fov, float headBob, float volume, float music, float effects, float brightness,
            bool crosshair, int resolution) saved;

        [OneTimeSetUp]
        public void CapturePlayerPrefs()
        {
            hadResolutionPref = PlayerPrefs.HasKey(AlphaPlayerSettings.ResolutionPrefsKey);
            savedResolutionPref = PlayerPrefs.GetInt(AlphaPlayerSettings.ResolutionPrefsKey, 0);
            saved = (AlphaPlayerSettings.Sensitivity, AlphaPlayerSettings.FieldOfView, AlphaPlayerSettings.HeadBob,
                AlphaPlayerSettings.Volume, AlphaPlayerSettings.Music, AlphaPlayerSettings.Effects, AlphaPlayerSettings.Brightness,
                AlphaPlayerSettings.Crosshair, AlphaPlayerSettings.ResolutionIndex);
        }

        [OneTimeTearDown]
        public void RestorePlayerPrefs()
        {
            AlphaPlayerSettings.Sensitivity = saved.sensitivity;
            AlphaPlayerSettings.FieldOfView = saved.fov;
            AlphaPlayerSettings.HeadBob = saved.headBob;
            AlphaPlayerSettings.Volume = saved.volume;
            AlphaPlayerSettings.Music = saved.music;
            AlphaPlayerSettings.Effects = saved.effects;
            AlphaPlayerSettings.Brightness = saved.brightness;
            AlphaPlayerSettings.Crosshair = saved.crosshair;
            AlphaPlayerSettings.ResolutionIndex = saved.resolution;
            // 还原「本来没有这个键」或原本的非默认值，避免测试留下的 0 覆盖玩家已有偏好。
            if (hadResolutionPref) PlayerPrefs.SetInt(AlphaPlayerSettings.ResolutionPrefsKey, savedResolutionPref);
            else PlayerPrefs.DeleteKey(AlphaPlayerSettings.ResolutionPrefsKey);
            PlayerPrefs.Save();
            AlphaPlayerSettings.ReloadFromPlayerPrefs();
        }

        [SetUp]
        public void Reset() => AlphaPlayerSettings.ResetToDefaults();

        [TearDown]
        public void Restore() => AlphaPlayerSettings.ResetToDefaults();

        [Test]
        public void Defaults_ArePlayable()
        {
            Assert.That(AlphaPlayerSettings.Sensitivity, Is.EqualTo(1f).Within(.001f));
            Assert.That(AlphaPlayerSettings.FieldOfView, Is.InRange(60f, 90f));
            Assert.That(AlphaPlayerSettings.HeadBob, Is.InRange(0f, 1f));
            Assert.IsTrue(AlphaPlayerSettings.Crosshair);
            Assert.That(AlphaPlayerSettings.Volume, Is.EqualTo(1f).Within(.001f));
            Assert.That(AlphaPlayerSettings.Music, Is.EqualTo(.60f).Within(.001f));
            Assert.That(AlphaPlayerSettings.Effects, Is.EqualTo(.30f).Within(.001f), "开局默认音效应为 30%");
            Assert.That(AlphaPlayerSettings.Music, Is.GreaterThan(0f));
            Assert.That(AlphaPlayerSettings.Effects, Is.GreaterThan(0f));
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(AlphaPlayerSettings.ResolutionDefaultIndex));
            Assert.That(AlphaPlayerSettings.ResolutionLabel, Is.EqualTo("跟随屏幕"));
        }

        [Test]
        public void Sensitivity_ClampsToUsableRange()
        {
            AlphaPlayerSettings.Sensitivity = 99f;
            Assert.That(AlphaPlayerSettings.Sensitivity, Is.EqualTo(AlphaPlayerSettings.SensitivityMax));
            AlphaPlayerSettings.Sensitivity = 0f;
            Assert.That(AlphaPlayerSettings.Sensitivity, Is.EqualTo(AlphaPlayerSettings.SensitivityMin));
        }

        [Test]
        public void Fov_ClampsAndSteps()
        {
            AlphaPlayerSettings.FieldOfView = 5f;
            Assert.That(AlphaPlayerSettings.FieldOfView, Is.EqualTo(AlphaPlayerSettings.FovMin));
            AlphaPlayerSettings.FieldOfView = 200f;
            Assert.That(AlphaPlayerSettings.FieldOfView, Is.EqualTo(AlphaPlayerSettings.FovMax));
            AlphaPlayerSettings.CycleFov(-4f);
            Assert.That(AlphaPlayerSettings.FieldOfView, Is.EqualTo(AlphaPlayerSettings.FovMax - 4f).Within(.01f));
        }

        [Test]
        public void HeadBobAndVolume_StayInUnitRange()
        {
            AlphaPlayerSettings.HeadBob = 5f;
            Assert.That(AlphaPlayerSettings.HeadBob, Is.EqualTo(1f));
            AlphaPlayerSettings.HeadBob = -2f;
            Assert.That(AlphaPlayerSettings.HeadBob, Is.EqualTo(0f));
            AlphaPlayerSettings.Volume = 3f;
            Assert.That(AlphaPlayerSettings.Volume, Is.EqualTo(1f));
        }

        [Test]
        public void ResolutionChoice_CyclesClampsAndDescribes()
        {
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(AlphaPlayerSettings.ResolutionDefaultIndex));
            Assert.That(AlphaPlayerSettings.ResolutionLabel, Is.EqualTo("跟随屏幕"));
            Assert.That(AlphaPlayerSettings.ResolutionWidth, Is.EqualTo(0), "跟随屏幕不固定像素尺寸");
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("屏幕原生分辨率"));

            AlphaPlayerSettings.ResolutionIndex = -5;
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(0));
            AlphaPlayerSettings.ResolutionIndex = 99;
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(AlphaPlayerSettings.ResolutionOptionCount - 1));
            AlphaPlayerSettings.CycleResolution(1);
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(0), "最后一个选项往后应回绕到开头");
            AlphaPlayerSettings.CycleResolution(-1);
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(AlphaPlayerSettings.ResolutionOptionCount - 1));

            AlphaPlayerSettings.ResolutionIndex = 1;
            Assert.That(AlphaPlayerSettings.ResolutionLabel, Is.EqualTo("16:9"));
            Assert.That(AlphaPlayerSettings.ResolutionWidth, Is.EqualTo(1920));
            Assert.That(AlphaPlayerSettings.ResolutionHeight, Is.EqualTo(1080));
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("1920 × 1080"));
            AlphaPlayerSettings.ResolutionIndex = 2;
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("1920 × 1200"));
            AlphaPlayerSettings.ResolutionIndex = 3;
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("2560 × 1080"));
            AlphaPlayerSettings.ResolutionIndex = 4;
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("1600 × 1200"));
        }

        [Test]
        public void ResolutionChoice_PersistsThroughPlayerPrefs()
        {
            AlphaPlayerSettings.ResolutionIndex = 2;
            Assert.That(PlayerPrefs.GetInt(AlphaPlayerSettings.ResolutionPrefsKey, -1), Is.EqualTo(2),
                "选择应立即写入 PlayerPrefs");
            AlphaPlayerSettings.ReloadFromPlayerPrefs();
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(2), "重新读取后应恢复已选比例");
            Assert.That(AlphaPlayerSettings.ResolutionLabel, Is.EqualTo("16:10"));
            Assert.That(AlphaPlayerSettings.ResolutionDetail, Is.EqualTo("1920 × 1200"));
        }

        [Test]
        public void ResetToDefaults_RestoresDisplayAndAudioDefaults()
        {
            AlphaPlayerSettings.ResolutionIndex = 3;
            AlphaPlayerSettings.Music = .1f;
            AlphaPlayerSettings.Effects = .1f;
            AlphaPlayerSettings.ResetToDefaults();
            Assert.That(AlphaPlayerSettings.ResolutionIndex, Is.EqualTo(AlphaPlayerSettings.ResolutionDefaultIndex));
            Assert.That(AlphaPlayerSettings.Music, Is.EqualTo(.60f).Within(.001f));
            Assert.That(AlphaPlayerSettings.Effects, Is.EqualTo(.30f).Within(.001f));
        }
    }
}
