using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        public bool CanShowUpdateNotice => !IsAccountChoicePending && !IsReturnSummaryOpen &&
            !IsReturnConfirmOpen && !settlingOverlay.activeSelf &&
            (!accountOverlay || !accountOverlay.activeSelf);

        private GameObject updateNotice;

        public void ShowUpdateNotice()
        {
            RectTransform overlay = Overlay("Update notice overlay", 0.8f);
            updateNotice = overlay.gameObject;
            RectTransform panel = AddFrame("Update notice", overlay);
            StretchRow(panel, 0.5f, -132f, 132f, 28f);
            AddLabel(panel, "새 버전이 있어요", 26, Color.white, TextAlignmentOptions.Center,
                1f, -62f, -16f, bold: true);
            AddLabel(panel, $"현재 버전 {Application.version}\nGoogle Play에서 업데이트할 수 있어요.", 18,
                Color.white, TextAlignmentOptions.Center, 1f, -150f, -68f);

            (Button later, _) = AddButton(panel, "Continue without update", Rail,
                () => Object.Destroy(overlay.gameObject));
            PlaceHalf((RectTransform)later.transform, 0);
            AddLabel(later.transform, "나중에", 21, Color.white, TextAlignmentOptions.Center,
                0.5f, -24f, 24f, bold: true);

            (Button update, _) = AddButton(panel, "Open store", Mint, () =>
            {
                Object.Destroy(overlay.gameObject);
                Application.OpenURL("https://play.google.com/store/apps/details?id=" + Application.identifier);
            });
            PlaceHalf((RectTransform)update.transform, 1);
            AddLabel(update.transform, "업데이트", 21, Ink, TextAlignmentOptions.Center,
                0.5f, -24f, 24f, bold: true);
        }
    }
}
