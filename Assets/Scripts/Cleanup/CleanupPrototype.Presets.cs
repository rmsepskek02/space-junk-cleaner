using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>무기·외형 프리셋(12-15). 화면 버튼을 규칙(CleanupRun)에 잇고, 보스용 전환을 띠로 알린다.</summary>
    internal sealed partial class CleanupPrototype
    {
        private static readonly Color PresetNotice = new(1f, 0.55f, 0.6f);
        private static readonly Color Mint = new(0.43f, 1f, 0.85f);
        // 마지막으로 본 보스용 상태. 바뀌면 띠로 알린다(정산 중에는 알리지 않고 상태만 맞춘다).
        private bool bossLoadoutShown;
        private CleanupRun bossLoadoutRun;

        private void BindPresets()
        {
            hud.WeaponPresetApplied += ApplyWeaponPreset;
            hud.WeaponPresetSaved += SaveWeaponPreset;
            hud.BossPresetToggled += ToggleBossPreset;
            hud.CosmeticPresetApplied += ApplyCosmeticPreset;
            hud.CosmeticPresetSaved += SaveCosmeticPreset;
        }

        private void ApplyWeaponPreset(int slot)
        {
            if (run.ApplyWeaponPreset(slot))
                RefreshWeaponProgress();
        }

        private void SaveWeaponPreset(int slot)
        {
            if (!run.SaveWeaponPreset(slot))
                return;
            Notify($"무기 프리셋 {slot + 1}에 저장했어요", Mint);
            RefreshWeaponProgress();
        }

        private void ToggleBossPreset(int slot)
        {
            if (!run.Presets.ToggleBoss(slot))
                return;
            Notify(run.Presets.BossPreset == slot ? $"무기 프리셋 {slot + 1}번을 보스용으로 정했어요" : "보스용 지정을 풀었어요", Mint);
            RefreshWeaponProgress();
        }

        private void ApplyCosmeticPreset(int slot)
        {
            (bool applied, bool skipped) = run.ApplyCosmeticPreset(slot);
            if (!applied)
                return;
            if (skipped)
                Notify("없는 외형은 그대로 뒀어요", PresetNotice);
            ApplyCosmetics();
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        private void SaveCosmeticPreset(int slot)
        {
            if (!run.SaveCosmeticPreset(slot))
                return;
            Notify($"외형 프리셋 {slot + 1}에 저장했어요", Mint);
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        /// <summary>보스용 프리셋으로 바뀌거나 돌아왔으면 띠로 알리고 화면을 고친다(프레임마다).</summary>
        private void TickBossLoadout()
        {
            bool active = run.BossLoadoutActive;
            if (bossLoadoutRun != run || settling != null)
            {
                // 새로 읽은 진행이나 정산 중에는 알리지 않고 지금 상태를 기준으로 삼는다.
                bossLoadoutRun = run;
                bossLoadoutShown = active;
                return;
            }
            if (active == bossLoadoutShown)
                return;
            bossLoadoutShown = active;
            Notify(active ? "보스용 무기로 바꿨어요" : "원래 무기로 돌아왔어요", PresetNotice);
            hud.Refresh(run, stalled: phase == Phase.Stalled);
        }
    }
}
