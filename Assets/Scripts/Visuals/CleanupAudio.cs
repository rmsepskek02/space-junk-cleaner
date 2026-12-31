using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum Sfx
    {
        Laser, Focused, Pulse, Chain, Twin, Cutter,
        BreakLight, BreakMetal, BreakHeavy, Scrap,
        Upgrade, StageClear, Click,
        BossAlarm, BossWarning, Fragment, BossKill, BossFail,
        Warp, ChipGain, NewWeapon, Merge,
        ShieldUp, ShieldDown, DroneLaunch, Heal,
        Explosion, CrateOpen, MissionClaim,
        Missile, Railgun, Drone, Plasma,
        Cryo, Boomerang, Storm
    }

    /// <summary>
    /// 효과음과 배경음악. 소리는 ArtSource/Audio/make-audio.py로 직접 합성한 WAV(Resources/Audio)다.
    /// 효과음 통로 여러 개를 돌려 쓰고, 자주 나는 소리(사격·고철·파괴)는 짧은 간격 안에 다시 내지 않으며 음높이를 조금씩 흔든다.
    /// 볼륨과 음소거는 설정(<see cref="CleanupSettings"/>, 기기 저장)을 따른다. 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupAudio : MonoBehaviour
    {
        private const int Voices = 12;
        private const float MusicVolume = 0.5f;

        // 소리별 파일 이름, 음량, 다시 낼 수 있는 최소 간격(초), 음높이 흔들림.
        // 음량 기준(11-29 조정). 배경음악(0.5) 실효 크기 약 0.10에 맞춰, 자주 겹치는 전투 소리는 그 절반 아래,
        // 업그레이드·보스·성장 같은 사건 소리는 배경음악과 비슷하게 둔다.
        private static readonly Dictionary<Sfx, (string File, float Volume, float Gap, float Jitter)> Table = new()
        {
            [Sfx.Laser] = ("sfx_laser", 0.13f, 0.07f, 0.06f),
            [Sfx.Focused] = ("sfx_focused", 0.18f, 0.08f, 0.04f),
            [Sfx.Pulse] = ("sfx_pulse", 0.2f, 0.08f, 0.05f),
            [Sfx.Chain] = ("sfx_chain", 0.2f, 0.08f, 0.08f),
            [Sfx.Twin] = ("sfx_twin", 0.14f, 0.08f, 0.05f),
            [Sfx.Cutter] = ("sfx_cutter", 0.2f, 0.1f, 0.06f),
            [Sfx.BreakLight] = ("sfx_break_light", 0.18f, 0.05f, 0.1f),
            [Sfx.BreakMetal] = ("sfx_break_metal", 0.18f, 0.05f, 0.08f),
            [Sfx.BreakHeavy] = ("sfx_break_heavy", 0.22f, 0.06f, 0.06f),
            [Sfx.Scrap] = ("sfx_scrap", 0.09f, 0.06f, 0.04f),
            [Sfx.Upgrade] = ("sfx_upgrade", 0.36f, 0.05f, 0f),
            [Sfx.StageClear] = ("sfx_stage_clear", 0.36f, 0.3f, 0f),
            [Sfx.Click] = ("sfx_click", 0.3f, 0.03f, 0f),
            [Sfx.BossAlarm] = ("sfx_boss_alarm", 0.3f, 1f, 0f),
            [Sfx.BossWarning] = ("sfx_boss_warning", 0.27f, 0.3f, 0f),
            [Sfx.Fragment] = ("sfx_fragment", 0.2f, 0.05f, 0.08f),
            [Sfx.BossKill] = ("sfx_boss_kill", 0.48f, 1f, 0f),
            [Sfx.BossFail] = ("sfx_boss_fail", 0.39f, 1f, 0f),
            [Sfx.Warp] = ("sfx_warp", 0.42f, 1f, 0f),
            [Sfx.ChipGain] = ("sfx_chip_gain", 0.36f, 0.5f, 0f),
            [Sfx.NewWeapon] = ("sfx_new_weapon", 0.42f, 0.3f, 0f),
            [Sfx.Merge] = ("sfx_merge", 0.36f, 0.2f, 0f),
            // 보스 종류(정거장 보호막, 화물선 수리 드론).
            [Sfx.ShieldUp] = ("sfx_shield_up", 0.33f, 0.5f, 0f),
            [Sfx.ShieldDown] = ("sfx_shield_down", 0.27f, 0.5f, 0f),
            [Sfx.DroneLaunch] = ("sfx_drone_launch", 0.3f, 0.3f, 0.05f),
            [Sfx.Heal] = ("sfx_heal", 0.16f, 0.5f, 0.03f),
            // 특수 잔해와 임무 보상.
            [Sfx.Explosion] = ("sfx_explosion", 0.3f, 0.08f, 0.08f),
            [Sfx.CrateOpen] = ("sfx_crate_open", 0.3f, 0.1f, 0.03f),
            [Sfx.Missile] = ("sfx_missile", 0.22f, 0.1f, 0.06f),
            [Sfx.Railgun] = ("sfx_railgun", 0.2f, 0.12f, 0.04f),
            [Sfx.Drone] = ("sfx_drone", 0.11f, 0.06f, 0.08f),
            [Sfx.Plasma] = ("sfx_plasma", 0.2f, 0.12f, 0.05f),
            [Sfx.Cryo] = ("sfx_cryo", 0.18f, 0.1f, 0.04f),
            [Sfx.Boomerang] = ("sfx_boomerang", 0.18f, 0.12f, 0.05f),
            [Sfx.Storm] = ("sfx_storm", 0.22f, 0.12f, 0.06f),
            [Sfx.MissionClaim] = ("sfx_mission_claim", 0.36f, 0.1f, 0f),
        };

        private readonly Dictionary<Sfx, AudioClip> clips = new();
        private readonly Dictionary<Sfx, float> lastPlayed = new();
        private readonly AudioSource[] voices = new AudioSource[Voices];
        private AudioSource music;
        private int nextVoice;

        public static CleanupAudio Instance { get; private set; }
        public bool SfxOn => CleanupSettings.Current.SfxOn;
        /// <summary>잠시 효과음을 막는다(저장하지 않음). 시작 화면이 덮는 동안 배경음악만 들리게 한다.</summary>
        public bool Muted { get; set; }
        public bool MusicOn => CleanupSettings.Current.MusicOn;
        /// <summary>검증용. 지금까지 실제로 재생한 효과음 수.</summary>
        public Dictionary<Sfx, int> PlayCounts { get; } = new();

        private void Awake()
        {
            Instance = this;
            foreach (var entry in Table)
            {
                AudioClip clip = Resources.Load<AudioClip>("Audio/" + entry.Value.File);
                if (clip)
                    clips[entry.Key] = clip;
            }
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
            }
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("Audio/bgm_space_cleanup");
            music.loop = true;
            music.playOnAwake = false;
            CleanupSettings.Changed += ApplySettings;
            ApplySettings();
        }

        /// <summary>설정의 배경음 볼륨·음소거를 적용한다. 효과음은 낼 때마다 설정 볼륨을 곱한다.</summary>
        private void ApplySettings()
        {
            CleanupSettings settings = CleanupSettings.Current;
            music.volume = MusicVolume * settings.MusicLevel;
            if (settings.MusicOn && music.clip && !music.isPlaying)
                music.Play();
            else if (!settings.MusicOn && music.isPlaying)
                music.Stop();
        }

        private void OnDestroy()
        {
            CleanupSettings.Changed -= ApplySettings;
            if (Instance == this)
                Instance = null;
        }

        /// <summary>효과음을 낸다. volume은 표의 음량에 곱한다.</summary>
        public static void Play(Sfx sound, float volume = 1f) => Instance?.PlayInternal(sound, volume);

        private void PlayInternal(Sfx sound, float volume)
        {
            if (!SfxOn || Muted || !clips.TryGetValue(sound, out AudioClip clip))
                return;
            (string _, float baseVolume, float gap, float jitter) = Table[sound];
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(sound, out float last) && now - last < gap)
                return;
            lastPlayed[sound] = now;
            AudioSource voice = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            voice.pitch = 1f + Random.Range(-jitter, jitter);
            voice.PlayOneShot(clip, baseVolume * volume * CleanupSettings.Current.SfxLevel);
            PlayCounts[sound] = PlayCounts.TryGetValue(sound, out int count) ? count + 1 : 1;
        }

        /// <summary>HUD 효과음 아이콘: 음소거 켜기·끄기(볼륨은 기억한다).</summary>
        public void ToggleSfx()
        {
            CleanupSettings.Current.ToggleSfx();
            if (SfxOn)
                PlayInternal(Sfx.Click, 1f);
        }

        /// <summary>HUD 배경음 아이콘: 음소거 켜기·끄기(볼륨은 기억한다).</summary>
        public void ToggleMusic() => CleanupSettings.Current.ToggleMusic();

        public static Sfx BreakSound(CleanupBalance.DebrisKind kind) => kind switch
        {
            CleanupBalance.DebrisKind.Light => Sfx.BreakLight,
            CleanupBalance.DebrisKind.Metal => Sfx.BreakMetal,
            _ => Sfx.BreakHeavy
        };

        public static Sfx WeaponSound(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Focused => Sfx.Focused,
            CleanupWeapon.Pulse => Sfx.Pulse,
            CleanupWeapon.Chain => Sfx.Chain,
            CleanupWeapon.Twin => Sfx.Twin,
            CleanupWeapon.Cutter => Sfx.Cutter,
            CleanupWeapon.Missile => Sfx.Missile,
            CleanupWeapon.Railgun => Sfx.Railgun,
            CleanupWeapon.Drone => Sfx.Drone,
            CleanupWeapon.Plasma => Sfx.Plasma,
            CleanupWeapon.Cryo => Sfx.Cryo,
            CleanupWeapon.Boomerang => Sfx.Boomerang,
            CleanupWeapon.Storm => Sfx.Storm,
            _ => Sfx.Laser
        };
    }
}
