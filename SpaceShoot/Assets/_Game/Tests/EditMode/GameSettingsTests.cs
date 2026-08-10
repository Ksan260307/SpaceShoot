using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>プレイヤーが変更できる設定(感度・音量・画面効果)。</summary>
    public class GameSettingsTests
    {
        private GameSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = new GameSettings();
            _settings.ResetToDefault();
        }

        [Test]
        public void DefaultsAreUsable()
        {
            Assert.AreEqual(Tuning.MouseSensitivity, _settings.MouseSensitivity);
            Assert.IsFalse(_settings.InvertMouseY);
            Assert.Greater(_settings.SfxVolume, 0f);
            Assert.AreEqual(1f, _settings.ScreenShake);
        }

        [Test]
        public void SensitivityStepsWithinRange()
        {
            for (int i = 0; i < 50; i++) _settings.StepSensitivity(1);
            Assert.AreEqual(GameSettings.MaxSensitivity, _settings.MouseSensitivity);

            for (int i = 0; i < 100; i++) _settings.StepSensitivity(-1);
            Assert.AreEqual(GameSettings.MinSensitivity, _settings.MouseSensitivity);
        }

        [Test]
        public void VolumesStayBetweenZeroAndOne()
        {
            for (int i = 0; i < 30; i++) _settings.StepSfxVolume(1);
            Assert.AreEqual(1f, _settings.SfxVolume);

            for (int i = 0; i < 30; i++) _settings.StepBgmVolume(-1);
            Assert.AreEqual(0f, _settings.BgmVolume);
        }

        [Test]
        public void ScreenShakeCanBeTurnedOff()
        {
            for (int i = 0; i < 20; i++) _settings.StepScreenShake(-1);
            Assert.AreEqual(0f, _settings.ScreenShake, "揺れを完全に切れる");

            for (int i = 0; i < 20; i++) _settings.StepScreenShake(1);
            Assert.AreEqual(GameSettings.MaxShake, _settings.ScreenShake);
        }

        [Test]
        public void ClampFixesOutOfRangeValues()
        {
            _settings.MouseSensitivity = 99f;
            _settings.SfxVolume = -3f;
            _settings.ScreenShake = 99f;
            _settings.Clamp();

            Assert.AreEqual(GameSettings.MaxSensitivity, _settings.MouseSensitivity);
            Assert.AreEqual(0f, _settings.SfxVolume);
            Assert.AreEqual(GameSettings.MaxShake, _settings.ScreenShake);
        }

        [Test]
        public void SaveAndLoadRoundTrips()
        {
            var store = new MemoryStore();
            _settings.MouseSensitivity = 0.08f;
            _settings.InvertMouseY = true;
            _settings.SfxVolume = 0.3f;
            _settings.BgmVolume = 0.9f;
            _settings.ScreenShake = 0.5f;
            _settings.Save(store);

            var loaded = new GameSettings();
            loaded.Load(store);

            Assert.That(loaded.MouseSensitivity, Is.EqualTo(0.08f).Within(0.0001f));
            Assert.IsTrue(loaded.InvertMouseY);
            Assert.That(loaded.SfxVolume, Is.EqualTo(0.3f).Within(0.0001f));
            Assert.That(loaded.BgmVolume, Is.EqualTo(0.9f).Within(0.0001f));
            Assert.That(loaded.ScreenShake, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void LoadWithoutDataKeepsDefaults()
        {
            var loaded = new GameSettings();
            loaded.Load(new MemoryStore());
            Assert.AreEqual(Tuning.MouseSensitivity, loaded.MouseSensitivity);
        }

        [Test]
        public void LoadIgnoresGarbage()
        {
            var store = new MemoryStore();
            store.SetString(Tuning.KeyStorageSettings, "sens=abc,,nonsense,sfx=0.4,unknown=9");

            var loaded = new GameSettings();
            loaded.Load(store);

            Assert.AreEqual(Tuning.MouseSensitivity, loaded.MouseSensitivity, "壊れた項目は既定値");
            Assert.That(loaded.SfxVolume, Is.EqualTo(0.4f).Within(0.0001f), "読める項目は反映する");
        }

        [Test]
        public void SerializedFormIsCultureIndependent()
        {
            _settings.MouseSensitivity = 0.075f;
            StringAssert.Contains("sens=0.075", _settings.Serialize());
        }

        [Test]
        public void ResetRestoresDefaults()
        {
            _settings.MouseSensitivity = 0.02f;
            _settings.InvertMouseY = true;
            _settings.ResetToDefault();

            Assert.AreEqual(Tuning.MouseSensitivity, _settings.MouseSensitivity);
            Assert.IsFalse(_settings.InvertMouseY);
        }
    }
}
