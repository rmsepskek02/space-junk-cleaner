using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>설정 창 값(12-15). 기기 PlayerPrefs 대신 메모리 저장소로 확인한다.</summary>
    internal sealed class SettingsTests
    {
        private sealed class MemoryStore : ISettingsStore
        {
            public readonly Dictionary<string, object> Values = new();
            public int Saves;
            public bool Has(string key) => Values.ContainsKey(key);
            public int GetInt(string key, int fallback) => Values.TryGetValue(key, out object v) ? (int)v : fallback;
            public float GetFloat(string key, float fallback) => Values.TryGetValue(key, out object v) ? (float)v : fallback;
            public void SetInt(string key, int value) => Values[key] = value;
            public void SetFloat(string key, float value) => Values[key] = value;
            public void Save() => Saves++;
        }

        [Test]
        public void DefaultsMatchAgreement()
        {
            var settings = new CleanupSettings(new MemoryStore());
            Assert.AreEqual(1f, settings.SfxVolume);
            Assert.AreEqual(1f, settings.MusicVolume);
            Assert.IsTrue(settings.SfxOn);
            Assert.IsTrue(settings.MusicOn);
            Assert.AreEqual(60, settings.FrameRate);
            Assert.IsFalse(settings.KeepAwake);
            Assert.IsFalse(settings.ReduceEffects);
            Assert.IsFalse(settings.HideNumbers);
        }

        [Test]
        public void LegacyAudioOffBecomesMuteWithFullVolume()
        {
            var store = new MemoryStore();
            store.SetInt(CleanupSettings.LegacySfxKey, 0);
            store.SetInt(CleanupSettings.LegacyMusicKey, 1);
            var settings = new CleanupSettings(store);
            Assert.IsTrue(settings.SfxMuted);
            Assert.IsFalse(settings.SfxOn);
            Assert.AreEqual(1f, settings.SfxVolume);
            Assert.IsTrue(settings.MusicOn);
            settings.ToggleSfx();
            Assert.IsTrue(new CleanupSettings(store).SfxOn, "새 값이 이전 켜기 값보다 앞서야 한다.");
        }

        [Test]
        public void MuteRemembersVolumeAndSliderZeroLooksOff()
        {
            var store = new MemoryStore();
            var settings = new CleanupSettings(store);
            settings.SetSfxVolume(0.4f);
            settings.ToggleSfx();
            Assert.IsFalse(settings.SfxOn);
            Assert.AreEqual(0f, settings.SfxLevel);
            settings.ToggleSfx();
            Assert.IsTrue(settings.SfxOn);
            Assert.AreEqual(0.4f, settings.SfxLevel, 1e-6, "다시 켜면 기억한 볼륨이어야 한다.");

            settings.SetMusicVolume(0f);
            Assert.IsFalse(settings.MusicOn, "볼륨 0이면 아이콘도 꺼짐.");
            settings.ToggleMusic();
            Assert.IsTrue(settings.MusicOn);
            Assert.AreEqual(1f, settings.MusicVolume, "볼륨 0에서 다시 켜면 100%.");

            settings.ToggleMusic();
            settings.SetMusicVolume(0.5f);
            Assert.IsTrue(settings.MusicOn, "슬라이더를 올리면 음소거가 풀려야 한다.");
        }

        [Test]
        public void ValuesSurviveReload()
        {
            var store = new MemoryStore();
            var settings = new CleanupSettings(store);
            settings.SetSfxVolume(0.3f);
            settings.SetMusicVolume(0.7f);
            settings.ToggleMusic();
            settings.SetFrameRate(30);
            settings.SetReduceEffects(true);
            settings.SetHideNumbers(true);
            settings.SetKeepAwake(true);
            settings.SetNotifications(false);
            Assert.Greater(store.Saves, 0);

            var loaded = new CleanupSettings(store);
            Assert.AreEqual(0.3f, loaded.SfxVolume, 1e-6);
            Assert.AreEqual(0.7f, loaded.MusicVolume, 1e-6);
            Assert.IsTrue(loaded.MusicMuted);
            Assert.AreEqual(30, loaded.FrameRate);
            Assert.IsTrue(loaded.ReduceEffects);
            Assert.IsTrue(loaded.HideNumbers);
            Assert.IsTrue(loaded.KeepAwake);
            Assert.IsFalse(loaded.Notifications);
            loaded.SetFrameRate(45);
            Assert.AreEqual(60, loaded.FrameRate, "30·60 밖의 값은 60.");
        }

        [Test]
        public void ResetHintsClearsOnlySeenHints()
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.hintsSeen = 31;
            data.autoDraw = true;
            data.autoMerge = false;
            CleanupQa.ResetHints(data);
            Assert.AreEqual(0, data.hintsSeen);
            Assert.IsTrue(data.autoDraw);
            Assert.IsFalse(data.autoMerge);
        }

        [Test]
        public void CloudPrefersProgressResetOnAnotherDevice()
        {
            CleanupSaveData old = TestRuns.Save(40);
            old.savedAtUtcMs = 2000;
            CleanupSaveData reset = TestRuns.Save(1);
            reset.savedAtUtcMs = 1000;
            reset.resetCount = 1;
            Assert.IsTrue(CleanupCloudSave.PreferRemote(old, reset), "다른 기기에서 초기화한 진행이 옛 진행에 밀렸다.");
            Assert.IsFalse(CleanupCloudSave.PreferRemote(reset, old), "옛 진행이 초기화한 진행을 덮으면 안 된다.");

            // 초기화 횟수가 같으면 예전처럼 최고 스테이지가 앞선 쪽.
            CleanupSaveData ahead = TestRuns.Save(41);
            ahead.resetCount = 1;
            reset.bestStage = 5;
            Assert.IsTrue(CleanupCloudSave.PreferRemote(reset, ahead));
        }

        [Test]
        public void ResetCountSurvivesCaptureAndReload()
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.resetCount = 2;
            var run = new CleanupRun(data, 10);
            Assert.AreEqual(2, run.ResetCount);
            CleanupSaveData captured = CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            CleanupSaveData loaded = CleanupSave.Decode(UnityEngine.JsonUtility.ToJson(captured));
            Assert.AreEqual(2, loaded.resetCount);
        }
    }
}
