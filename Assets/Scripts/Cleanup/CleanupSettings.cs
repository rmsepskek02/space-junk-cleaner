using System;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>설정 값을 담는 곳. 기기에서는 PlayerPrefs, 테스트에서는 메모리.</summary>
    internal interface ISettingsStore
    {
        bool Has(string key);
        int GetInt(string key, int fallback);
        float GetFloat(string key, float fallback);
        void SetInt(string key, int value);
        void SetFloat(string key, float value);
        void Save();
    }

    internal sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        public bool Has(string key)
        {
            try { return PlayerPrefs.HasKey(key); }
            catch (Exception) { return false; }
        }

        public int GetInt(string key, int fallback)
        {
            try { return PlayerPrefs.GetInt(key, fallback); }
            catch (Exception) { return fallback; }
        }

        public float GetFloat(string key, float fallback)
        {
            try { return PlayerPrefs.GetFloat(key, fallback); }
            catch (Exception) { return fallback; }
        }

        public void SetInt(string key, int value)
        {
            try { PlayerPrefs.SetInt(key, value); }
            catch (Exception) { /* 저장하지 못해도 이번 실행에서는 바뀐 값을 쓴다. */ }
        }

        public void SetFloat(string key, float value)
        {
            try { PlayerPrefs.SetFloat(key, value); }
            catch (Exception) { }
        }

        public void Save()
        {
            try { PlayerPrefs.Save(); }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// 설정 창 값(12-15). 진행 저장과 따로 기기에 남기고, 저장 초기화로 지우지 않는다.
    /// 소리는 볼륨(0~1)과 음소거를 따로 둔다. HUD 아이콘은 음소거만 바꾸고, 다시 켜면 기억한 볼륨으로 돌아간다.
    /// 이전 버전의 효과음·배경음 켜기 값(audio_sfx_on·audio_bgm_on)은 음소거로 옮긴다.
    /// </summary>
    internal sealed class CleanupSettings
    {
        public const int DefaultFrameRate = 60;
        /// <summary>알림 발송(Codex 플랫폼 작업)이 생기기 전에는 설정 창에 알림 스위치를 보이지 않는다.</summary>
        public const bool NotificationsAvailable = false;

        private const string SfxVolumeKey = "settings.sfx-volume";
        private const string MusicVolumeKey = "settings.music-volume";
        private const string SfxMutedKey = "settings.sfx-muted";
        private const string MusicMutedKey = "settings.music-muted";
        private const string FrameRateKey = "settings.frame-rate";
        private const string ReduceEffectsKey = "settings.reduce-effects";
        private const string HideNumbersKey = "settings.hide-numbers";
        private const string KeepAwakeKey = "settings.keep-awake";
        private const string NotificationsKey = "settings.notifications";
        internal const string LegacySfxKey = "audio_sfx_on";
        internal const string LegacyMusicKey = "audio_bgm_on";

        private readonly ISettingsStore store;
        private static CleanupSettings current;

        /// <summary>기기 설정. 처음 쓸 때 PlayerPrefs에서 읽는다.</summary>
        public static CleanupSettings Current => current ??= new CleanupSettings(new PlayerPrefsSettingsStore());

        /// <summary>설정이 바뀌었다(소리·화면에 곧바로 적용한다).</summary>
        public static event Action Changed;

        public CleanupSettings(ISettingsStore store)
        {
            this.store = store;
            SfxVolume = Mathf.Clamp01(store.GetFloat(SfxVolumeKey, 1f));
            MusicVolume = Mathf.Clamp01(store.GetFloat(MusicVolumeKey, 1f));
            SfxMuted = store.Has(SfxMutedKey) ? store.GetInt(SfxMutedKey, 0) == 1 : store.GetInt(LegacySfxKey, 1) == 0;
            MusicMuted = store.Has(MusicMutedKey) ? store.GetInt(MusicMutedKey, 0) == 1 : store.GetInt(LegacyMusicKey, 1) == 0;
            FrameRate = store.GetInt(FrameRateKey, DefaultFrameRate) == 30 ? 30 : 60;
            ReduceEffects = store.GetInt(ReduceEffectsKey, 0) == 1;
            HideNumbers = store.GetInt(HideNumbersKey, 0) == 1;
            KeepAwake = store.GetInt(KeepAwakeKey, 0) == 1;
            Notifications = store.GetInt(NotificationsKey, 1) == 1;
        }

        public float SfxVolume { get; private set; }
        public float MusicVolume { get; private set; }
        public bool SfxMuted { get; private set; }
        public bool MusicMuted { get; private set; }
        public int FrameRate { get; private set; }
        public bool ReduceEffects { get; private set; }
        public bool HideNumbers { get; private set; }
        public bool KeepAwake { get; private set; }
        public bool Notifications { get; private set; }

        /// <summary>실제로 소리가 나는가(HUD 아이콘 모양). 음소거거나 볼륨 0이면 꺼짐.</summary>
        public bool SfxOn => !SfxMuted && SfxVolume > 0f;
        public bool MusicOn => !MusicMuted && MusicVolume > 0f;
        /// <summary>실제 재생 음량 배율.</summary>
        public float SfxLevel => SfxOn ? SfxVolume : 0f;
        public float MusicLevel => MusicOn ? MusicVolume : 0f;

        /// <summary>슬라이더. 0보다 크게 올리면 음소거도 푼다.</summary>
        public void SetSfxVolume(float volume)
        {
            SfxVolume = Mathf.Clamp01(volume);
            store.SetFloat(SfxVolumeKey, SfxVolume);
            if (SfxVolume > 0f && SfxMuted)
                SetBool(SfxMutedKey, SfxMuted = false);
            Commit();
        }

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Mathf.Clamp01(volume);
            store.SetFloat(MusicVolumeKey, MusicVolume);
            if (MusicVolume > 0f && MusicMuted)
                SetBool(MusicMutedKey, MusicMuted = false);
            Commit();
        }

        /// <summary>HUD 아이콘. 소리가 나면 음소거, 아니면 다시 켠다(볼륨이 0이면 100%로).</summary>
        public void ToggleSfx()
        {
            if (SfxOn)
                SetBool(SfxMutedKey, SfxMuted = true);
            else
            {
                SetBool(SfxMutedKey, SfxMuted = false);
                if (SfxVolume <= 0f)
                    store.SetFloat(SfxVolumeKey, SfxVolume = 1f);
            }
            Commit();
        }

        public void ToggleMusic()
        {
            if (MusicOn)
                SetBool(MusicMutedKey, MusicMuted = true);
            else
            {
                SetBool(MusicMutedKey, MusicMuted = false);
                if (MusicVolume <= 0f)
                    store.SetFloat(MusicVolumeKey, MusicVolume = 1f);
            }
            Commit();
        }

        public void SetFrameRate(int frameRate)
        {
            FrameRate = frameRate == 30 ? 30 : 60;
            store.SetInt(FrameRateKey, FrameRate);
            Commit();
        }

        public void SetReduceEffects(bool on) { SetBool(ReduceEffectsKey, ReduceEffects = on); Commit(); }
        public void SetHideNumbers(bool on) { SetBool(HideNumbersKey, HideNumbers = on); Commit(); }
        public void SetKeepAwake(bool on) { SetBool(KeepAwakeKey, KeepAwake = on); Commit(); }
        public void SetNotifications(bool on) { SetBool(NotificationsKey, Notifications = on); Commit(); }

        /// <summary>프레임과 화면 꺼짐 방지를 기기에 적용한다.</summary>
        public void ApplyDisplay()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FrameRate;
            Screen.sleepTimeout = KeepAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        private void SetBool(string key, bool value) => store.SetInt(key, value ? 1 : 0);

        private void Commit()
        {
            store.Save();
            if (this == current)
                Changed?.Invoke();
        }
    }
}
