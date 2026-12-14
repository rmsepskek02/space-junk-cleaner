using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype
    {
        private OfflineBonusOffer offlineBonus;
        private bool showingRewardAd;
        private OfflineBonusOffer earnedAdOffer;

        private void PresentOfflineBonus(double earned, int parts, int chips)
        {
            offlineBonus = OfflineBonusOffer.Merge(offlineBonus, earned, parts, chips);
            hud.ShowOfflineBonus(offlineBonus);
        }

        private async void ClaimOfflineBonus(bool withAd)
        {
            var offer = offlineBonus;
            if (offer?.CanClaim != true || showingRewardAd || !hud.IsReturnSummaryOpen)
                return;

            if (withAd && earnedAdOffer != offer)
            {
                if (!RewardedTestAd.Available)
                    return;

                showingRewardAd = true;
                hud.SetOfflineBonusStatus("테스트 광고를 불러오는 중…", busy: true);
                bool earned;
                try
                {
                    earned = await RewardedTestAd.Show();
                }
                finally
                {
                    showingRewardAd = false;
                }

                if (!this || offlineBonus != offer || !hud.IsReturnSummaryOpen)
                    return;
                if (!earned)
                {
                    hud.SetOfflineBonusStatus("광고 보상을 받지 못했어요. 다시 시도할 수 있어요.");
                    return;
                }
                earnedAdOffer = offer;
            }

            if (offer.TryClaim(SaveOfflineBonus))
            {
                offlineBonus = null;
                earnedAdOffer = null;
                hud.DeliverOfflineReward(offer.Scrap);
                hud.Refresh(run);
            }
            else
                hud.SetOfflineBonusStatus("추가 보상을 저장하지 못했어요. 다시 시도해 주세요.");
        }

        private bool SaveOfflineBonus(OfflineBonusOffer offer)
        {
            double amount = offer.Scrap;
            if (settling != null || hud.IsAccountChoicePending || cloudSyncInProgress || pausedAt.HasValue)
                return false;

            long now = UtcNow();
            var checkpoint = CleanupSave.Capture(run, grid, removed, cell, now);
            double awarded = checkpoint.scrapValue + amount;
            if (double.IsInfinity(awarded) || awarded < checkpoint.scrapValue)
                return false;

            checkpoint.scrapValue = awarded;
            checkpoint.parts = (int)System.Math.Min(int.MaxValue, (long)checkpoint.parts + offer.Parts);
            checkpoint.runChips = (int)System.Math.Min(int.MaxValue, (long)checkpoint.runChips + offer.Chips);
            if (!save.Write(checkpoint))
                return false;

            run.SetScrapAfterOfflineBonus(awarded);
            run.GrantParts(offer.Parts);
            run.GrantRunChips(offer.Chips);
            lastLocalSaveAt = now;
            return true;
        }
    }
}
