using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        private GameObject testPurchaseOverlay;
        private TextMeshProUGUI testPurchaseStatus;
        private TextMeshProUGUI testPurchaseBalance;
        private TextMeshProUGUI testPurchasePrice;
        private Button testPurchaseButton;
        private Button testPurchaseRetry;

        public void BuildTestPurchase(UnityAction buy, UnityAction retry)
        {
            (Button entry, _) = AddButton(safeAreaRoot, "Test purchase entry", Rail, () =>
            {
                testPurchaseOverlay.transform.SetAsLastSibling();
                testPurchaseOverlay.SetActive(true);
            });
            var rect = (RectTransform)entry.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(100f, 42f);
            rect.anchoredPosition = new Vector2(-14f, -232f);
            AddLabel(entry.transform, "구매 테스트", 15, Color.white, TextAlignmentOptions.Center, 0.5f, -14f, 14f, bold: true);

            RectTransform overlay = Overlay("Test purchase overlay", 0.8f);
            testPurchaseOverlay = overlay.gameObject;
            RectTransform frame = AddFrame("Test purchase", overlay);
            StretchRow(frame, 0.5f, -160f, 160f, 24f);
            AddLabel(frame, $"테스트 크레딧 {TestPurchaseCatalog.CreditsPerPurchase}개", 25, Color.white, TextAlignmentOptions.Center, 1f, -54f, -12f, bold: true);
            testPurchaseBalance = AddLabel(frame, "", 19, Mint, TextAlignmentOptions.Center, 1f, -88f, -57f);
            testPurchaseStatus = AddLabel(frame, "", 17, Color.white, TextAlignmentOptions.Center, 1f, -125f, -92f);
            AddLabel(frame, "결제창에서 테스트 결제 수단을 확인해 주세요.", 15, Muted, TextAlignmentOptions.Center, 1f, -150f, -126f);
            (testPurchaseButton, _) = AddButton(frame, "Buy test credit", Mint, buy);
            StretchRow((RectTransform)testPurchaseButton.transform, 0f, 102f, 146f, 25f);
            testPurchasePrice = AddLabel(testPurchaseButton.transform, "", 19, Ink, TextAlignmentOptions.Center, 0.5f, -18f, 18f, bold: true);
            (testPurchaseRetry, _) = AddButton(frame, "Fetch pending test purchases", Rail, retry);
            StretchRow((RectTransform)testPurchaseRetry.transform, 0f, 56f, 97f, 25f);
            AddLabel(testPurchaseRetry.transform, "구매 상태 다시 확인", 18, Color.white, TextAlignmentOptions.Center, 0.5f, -18f, 18f);
            (Button close, _) = AddButton(frame, "Close test purchase", Rail, () => testPurchaseOverlay.SetActive(false));
            StretchRow((RectTransform)close.transform, 0f, 11f, 51f, 25f);
            AddLabel(close.transform, "닫기", 18, Color.white, TextAlignmentOptions.Center, 0.5f, -18f, 18f);
            testPurchaseOverlay.SetActive(false);
            UpdateTestPurchase(TestPurchaseStatus.Idle, null, null, false);
        }

        public void UpdateTestPurchase(TestPurchaseStatus status, string price, int? credits, bool canBuy)
        {
            if (!testPurchaseOverlay)
                return;
            testPurchaseButton.interactable = canBuy && !string.IsNullOrEmpty(price);
            testPurchaseRetry.interactable = status is not (TestPurchaseStatus.Loading or TestPurchaseStatus.Purchasing or TestPurchaseStatus.Verifying or TestPurchaseStatus.Confirming);
            testPurchasePrice.text = string.IsNullOrEmpty(price) ? "상품 가격 확인 중" : $"테스트 구매 · {price}";
            testPurchaseBalance.text = credits.HasValue ? $"보유 테스트 크레딧 {credits}" : "크레딧을 확인할 수 없어요.";
            testPurchaseStatus.text = status switch
            {
                TestPurchaseStatus.Loading => "상품과 미처리 주문을 확인하는 중…",
                TestPurchaseStatus.Ready => "테스트 구매를 시작할 수 있어요.",
                TestPurchaseStatus.Purchasing => "Google Play 결제창을 기다리는 중…",
                TestPurchaseStatus.Deferred => "처리 대기 중인 주문이 있어요.",
                TestPurchaseStatus.Verifying => "서버에서 구매를 확인하는 중…",
                TestPurchaseStatus.Confirming => "크레딧을 지급했어요. 주문을 완료하는 중…",
                TestPurchaseStatus.Confirmed => "테스트 구매를 완료했어요.",
                TestPurchaseStatus.Cancelled => "구매를 취소했어요.",
                TestPurchaseStatus.Failed => "처리하지 못했어요. 구매 상태를 다시 확인해 주세요.",
                TestPurchaseStatus.Unavailable => "테스트 상품을 불러오지 못했어요.",
                _ => "계정과 테스트 서버 연결을 확인해 주세요."
            };
        }
    }
}
