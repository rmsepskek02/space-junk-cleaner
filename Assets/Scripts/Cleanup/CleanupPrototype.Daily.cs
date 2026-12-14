using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 일일·주간 임무(12-14 2단계). 프레임마다 날·주가 바뀌었는지 보고, 앱을 켜 둔 시간을 센다.
    /// 오프라인 정산 중에는 <see cref="CleanupRun.Online"/>을 꺼서 정산의 청소·격파를 세지 않는다.
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private bool showingDailyAd;

        private void HookDaily()
        {
            hud.DailyChestClaimed += ClaimDailyChest;
            hud.DailyRerolled += RerollDaily;
            hud.PremiumUnlocked += UnlockPremium;
            hud.DailyAdClaimed += ClaimDailyAd;
        }

        private void TickDaily(float delta)
        {
            run.Online = settling == null;
            if (run.Daily.Roll(UtcNow()))
                SaveProgress(UtcNow());
            if (run.Online)
                run.Daily.AddOnline(delta);
        }

        private void AfterDailyChange()
        {
            SpendAndAnnounce();
            RefreshWeaponProgress();
            UpdateLens();
        }

        private void ClaimDailyChest(bool weekly, int chest)
        {
            if (!run.Daily.TryClaimChest(run, weekly, chest))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            AfterDailyChange();
        }

        private void RerollDaily(int slot)
        {
            if (!run.Daily.TryReroll(slot, run.Wallet))
                return;
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        private void UnlockPremium()
        {
            if (!run.Daily.TryUnlockPremium(run.Wallet))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            SaveProgress(UtcNow());
            hud.Refresh(run);
        }

        /// <summary>일일 추가 보상. 광고면 끝까지 본 뒤에만, 패스(개발 빌드는 테스트 패스)면 바로 준다.</summary>
        private async void ClaimDailyAd(bool withAd)
        {
            if (!run.Daily.AdAvailable || showingDailyAd)
                return;
            if (withAd)
            {
                if (!RewardedTestAd.Available)
                    return;
                showingDailyAd = true;
                bool earned;
                try
                {
                    earned = await RewardedTestAd.Show();
                }
                finally
                {
                    showingDailyAd = false;
                }
                if (!this || !earned)
                    return;
            }
            else if (!CleanupDaily.HasAdPass() && !Debug.isDebugBuild && !Application.isEditor)
                return;
            if (!run.Daily.TryClaimAd(run))
                return;
            CleanupAudio.Play(Sfx.MissionClaim);
            AfterDailyChange();
        }
    }
}
