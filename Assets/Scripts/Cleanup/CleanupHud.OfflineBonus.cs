using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        private RectTransform returnSummaryFrame;
        private RectTransform offlineRewardFlight;
        private Vector2 rewardFlightFrom;
        private float rewardFlightAge;
        private double rewardInFlight;
        private string rewardBossToAnnounce;
        private Button returnContinue;
        private Button rewardAd;
        private Button rewardPass;
        private TextMeshProUGUI rewardStatus;
        private UnityAction<bool> claimOfflineBonus;
        private OfflineBonusOffer shownOfflineBonus;

        public void ConfigureOfflineBonus(UnityAction<bool> claim) => claimOfflineBonus = claim;

        private void BuildOfflineBonus(RectTransform summary)
        {
            returnSummaryFrame = summary;
            (rewardAd, _) = AddButton(summary, "Test reward ad", Mint, () => claimOfflineBonus?.Invoke(true));
            (rewardPass, _) = AddButton(summary, "Test reward pass", Violet, () => claimOfflineBonus?.Invoke(false));
            PlaceOfflineBonusButton(rewardAd, 0f, 0.5f, "광고 보고 2배", Ink);
            PlaceOfflineBonusButton(rewardPass, 0.5f, 1f, "테스트 패스로 2배", Ink);
            rewardStatus = AddLabel(summary, "", 16, Muted, TextAlignmentOptions.Center,
                0f, 122f, 152f);
            ShowOfflineBonus(null);
        }

        private void PlaceOfflineBonusButton(Button button, float left, float right, string title, Color textColor)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(left, 0f);
            rect.anchorMax = new Vector2(right, 0f);
            rect.offsetMin = new Vector2(left == 0f ? 20f : 5f, 73f);
            rect.offsetMax = new Vector2(right == 1f ? -20f : -5f, 119f);
            AddLabel(button.transform, title, 17, textColor, TextAlignmentOptions.Center,
                0.5f, -19f, 19f, bold: true);
        }

        public void ShowOfflineBonus(OfflineBonusOffer offer)
        {
            shownOfflineBonus = offer;
            bool visible = offer?.CanClaim == true && (Debug.isDebugBuild || Application.isEditor);
            bool showAd = visible && RewardedTestAd.Available;
            rewardAd.gameObject.SetActive(showAd);
            rewardPass.gameObject.SetActive(visible);
            var passRect = (RectTransform)rewardPass.transform;
            passRect.anchorMin = new Vector2(showAd ? 0.5f : 0f, 0f);
            passRect.offsetMin = new Vector2(showAd ? 5f : 20f, 73f);
            rewardStatus.gameObject.SetActive(visible);
            float halfHeight = visible ? 205f : 168f;
            StretchRow(returnSummaryFrame, 0.5f, -halfHeight, halfHeight, 28f);
            SetOfflineBonusStatus(visible ? OfflineBonusText(offer) : "");
        }

        private static string OfflineBonusText(OfflineBonusOffer offer)
        {
            string text = $"고철 +{CleanupNumber.Format(offer.Scrap)}";
            if (offer.Parts > 0)
                text += $" · 부품 +{CleanupNumber.Format(offer.Parts)}";
            if (offer.Chips > 0)
                text += $" · 적립 칩 +{CleanupNumber.Format(offer.Chips)}";
            return text + " 추가 받기";
        }

        public void SetOfflineBonusStatus(string message, bool busy = false)
        {
            rewardStatus.text = message;
            bool enabled = !busy && shownOfflineBonus?.CanClaim == true;
            rewardAd.interactable = enabled;
            rewardPass.interactable = enabled;
            returnContinue.interactable = !busy;
        }

        public bool IsOfflineRewardDelivering => offlineRewardFlight;

        public void DeliverOfflineReward(double amount)
        {
            Vector2 origin = ScreenCenter(returnScrap.rectTransform);
            rewardBossToAnnounce = awayLastBoss;
            ClearReturnSummary();
            rewardInFlight = amount;
            rewardFlightAge = 0f;
            var flight = new GameObject("Offline reward flight", typeof(RectTransform));
            offlineRewardFlight = (RectTransform)flight.transform;
            offlineRewardFlight.SetParent(safeAreaRoot, false);
            offlineRewardFlight.sizeDelta = new Vector2(150f, 64f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, origin, null, out rewardFlightFrom);
            offlineRewardFlight.localPosition = rewardFlightFrom;

            RectTransform icon = AddIcon(offlineRewardFlight, UiArt.IconScrap,
                new Vector2(0.5f, 0.5f), new Vector2(-34f, 0f));
            if (icon)
                icon.sizeDelta = new Vector2(38f, 38f);
            var amountLabel = AddLabel(offlineRewardFlight, $"+{CleanupNumber.Format(amount)}", 26, Mint,
                TextAlignmentOptions.Center, 0.5f, -28f, 28f, bold: true);
            amountLabel.font = UiFonts.BoldOutline;
            amountLabel.rectTransform.offsetMin = new Vector2(55f, amountLabel.rectTransform.offsetMin.y);
        }

        private void AnimateOfflineReward(float delta)
        {
            if (!offlineRewardFlight)
                return;

            rewardFlightAge += delta;
            float progress = Mathf.Clamp01(rewardFlightAge / 0.7f);
            float eased = progress * progress * (3f - 2f * progress);
            var destination = scrapIcon ? scrapIcon : scrap.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safeAreaRoot, ScreenCenter(destination), null, out Vector2 target);
            offlineRewardFlight.localPosition = Vector2.Lerp(rewardFlightFrom, target, eased) +
                Vector2.left * (Mathf.Sin(eased * Mathf.PI) * 66f);
            offlineRewardFlight.localScale = Vector3.one * Mathf.Lerp(1f, 0.42f, eased);

            if (progress < 1f)
                return;
            string boss = rewardBossToAnnounce;
            CancelOfflineRewardFlight();
            if (lastRun != null)
                Refresh(lastRun, lastStalled);
            SummaryClosed?.Invoke(boss);
        }

        private void CancelOfflineRewardFlight()
        {
            if (offlineRewardFlight)
                UnityEngine.Object.Destroy(offlineRewardFlight.gameObject);
            offlineRewardFlight = null;
            rewardInFlight = 0d;
            rewardBossToAnnounce = null;
        }

        private static Vector2 ScreenCenter(RectTransform rect) =>
            RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));

        private void ClearReturnSummary()
        {
            awayDebris = 0;
            awayScrap = 0d;
            awayCapped = false;
            awayCapMinutes = 0;
            awayDraws = 0;
            awayMerges = 0;
            awayUpgradeScrap = 0d;
            awayWeapons = 0;
            awayChips = 0;
            awayParts = 0;
            awayKills = 0;
            awayFails = 0;
            awayFrom = null;
            awayLastBoss = null;
            ShowOfflineBonus(null);
            returnOverlay.SetActive(false);
        }
    }
}
