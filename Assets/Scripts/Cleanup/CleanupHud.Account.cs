using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        private GameObject accountOverlay;
        private RectTransform accountPanel;
        private CleanupSplash startupSplash;
        private TextMeshProUGUI accountStatus;
        private TextMeshProUGUI accountGoogleLabel;
        private TextMeshProUGUI accountCloseLabel;
        private Button accountGoogle;
        private Button accountClose;
        private GuestAuthentication account;
        private Func<bool, Task<(bool success, string message)>> openGoogleAccount;
        private Func<Task<(bool success, string message)>> syncAccountSave;
        private Func<(bool success, string message)> openGuestAccount;
        private Func<bool> usingGoogleSave;
        private Func<bool> canLinkGuest;
        private Button accountSync;
        private Button accountGuest;
        private Button accountLink;
        private string syncStatus;
        private bool connectingAccount;
        private UnityAction firstAccountChosen;

        public bool IsAccountChoicePending { get; private set; }

        public void DiscardAccountReturnSummary()
        {
            CancelOfflineRewardFlight();
            ClearReturnSummary();
        }

        public void BuildAccountPanel(bool isFirstRun, CleanupSplash splash, UnityAction onFirstAccountChosen, Func<bool, Task<(bool success, string message)>> openGoogle,
            Func<Task<(bool success, string message)>> synchronize, Func<(bool success, string message)> openGuest,
            Func<bool> isGoogle, Func<Task<(bool success, string message)>> linkGuest, Func<bool> canLink)
        {
            account = GuestAuthentication.Instance;
            if (!account)
                return;

            IsAccountChoicePending = isFirstRun;
            firstAccountChosen = onFirstAccountChosen;
            syncAccountSave = synchronize;
            openGoogleAccount = openGoogle;
            openGuestAccount = openGuest;
            usingGoogleSave = isGoogle;
            canLinkGuest = canLink;


            (Button button, _) = AddButton(safeAreaRoot, "Account button", Rail, ShowAccount);
            var entry = (RectTransform)button.transform;
            entry.anchorMin = entry.anchorMax = entry.pivot = Vector2.one;
            entry.sizeDelta = new Vector2(54f, 44f);
            entry.anchoredPosition = new Vector2(-14f, -182f);
            AddLabel(entry, "계정", 16, Color.white, TextAlignmentOptions.Center, 0.5f, -14f, 14f, bold: true);

            RectTransform dim = AddPanel("Account overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.8f));
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.offsetMin = dim.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().raycastTarget = true;
            accountOverlay = dim.gameObject;

            accountPanel = AddFrame("Account panel", dim);
            RectTransform panel = accountPanel;
            StretchRow(panel, 0.5f, -187f, 187f, 30f);
            AddLabel(panel, "계정", 27, Color.white, TextAlignmentOptions.Center, 1f, -58f, -14f, bold: true);
            accountStatus = AddLabel(panel, "", 18, Color.white, TextAlignmentOptions.Center, 1f, -132f, -66f);
            (accountGoogle, _) = AddButton(panel, "Google Play Games", Mint, ConnectAccount);
            StretchRow((RectTransform)accountGoogle.transform, 0f, 73f, 118f, 28f);
            accountGoogleLabel = AddLabel(accountGoogle.transform, "", 20, Ink, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            (accountClose, _) = AddButton(panel, "Close account", Rail, ChooseGuestOrClose);
            StretchRow((RectTransform)accountClose.transform, 0f, 20f, 65f, 28f);
            accountCloseLabel = AddLabel(accountClose.transform, "", 20, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);

            (accountSync, _) = AddButton(panel, "Sync account", Rail, () => RunAccountAction(syncAccountSave));
            StretchRow((RectTransform)accountSync.transform, 0f, 126f, 171f, 28f);
            AddLabel(accountSync.transform, "저장 동기화", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            (accountGuest, _) = AddButton(panel, "Open guest", Rail, () => RunAccountAction(
                () => Task.FromResult(openGuestAccount())));
            StretchRow((RectTransform)accountGuest.transform, 0f, 179f, 224f, 28f);
            AddLabel(accountGuest.transform, "기기 게스트로 전환", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);

            (accountLink, _) = AddButton(panel, "Link guest", Rail, () => RunAccountAction(linkGuest));
            StretchRow((RectTransform)accountLink.transform, 0f, 126f, 171f, 28f);
            AddLabel(accountLink.transform, "현재 게스트를 Google에 연동", 18, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);

            if (isFirstRun && splash)
            {
                startupSplash = splash;
                startupSplash.WaitForAccountChoice();
                dim.SetParent(startupSplash.AccountChoiceRoot, false);
                dim.GetComponent<Image>().color = Color.clear;
                StretchRow(panel, 0.04f, 0f, 258f, 30f);
            }

            accountOverlay.SetActive(isFirstRun);
            RefreshAccountPanel();
        }

        private void ShowAccount()
        {
            accountOverlay.transform.SetAsLastSibling();
            accountOverlay.SetActive(true);
            RefreshAccountPanel();
        }

        public void NotifyCloudBackupConflict()
        {
            syncStatus = "다른 저장을 확인했어요. 저장 동기화를 눌러 주세요.";
            RefreshAccountPanel();
        }

        public void RefreshAccountPanel()
        {
            if (!accountOverlay || !accountOverlay.activeSelf)
                return;

            bool google = usingGoogleSave();
            accountLink.gameObject.SetActive(!IsAccountChoicePending && !google && canLinkGuest());
            accountLink.interactable = !account.Busy && !connectingAccount;
            accountSync.gameObject.SetActive(!IsAccountChoicePending && google);
            accountGuest.gameObject.SetActive(!IsAccountChoicePending && google);
            accountSync.interactable = accountGuest.interactable = !account.Busy && !connectingAccount;
            accountGoogle.gameObject.SetActive(true);
            accountGoogle.interactable = !account.Busy && !connectingAccount;
            accountClose.interactable = !connectingAccount;
            accountGoogleLabel.text = "Play Games로 로그인";
            accountCloseLabel.text = IsAccountChoicePending ? "게스트로 시작" : "닫기";
            accountStatus.text = syncStatus ?? account.Feedback ?? (google
                ? "Google 연결됨"
                : "게스트 진행은 이 기기에 저장돼요.");
        }

        private void ConnectAccount() => RunAccountAction(() => openGoogleAccount(true));

        private async void RunAccountAction(Func<Task<(bool success, string message)>> action)
        {
            connectingAccount = true;
            syncStatus = "계정 진행을 확인하는 중…";
            RefreshAccountPanel();
            try
            {
                var (completed, message) = await action();
                syncStatus = message;
                if (completed && IsAccountChoicePending)
                    CloseAccount();
            }
            finally
            {
                connectingAccount = false;
                RefreshAccountPanel();
            }
        }

        public Task<CleanupSaveData> ConfirmGuestTransfer(CleanupSaveData guest, CleanupSaveData google)
        {
            var choice = new TaskCompletionSource<CleanupSaveData>();
            RectTransform overlay = Overlay("Guest transfer review", 0.9f);
            RectTransform frame = AddFrame("Guest transfer", overlay);
            StretchRow(frame, 0.5f, -275f, 275f, 25f);
            AddLabel(frame, "이어갈 진행 선택", 27, Color.white, TextAlignmentOptions.Center,
                1f, -55f, -9f, bold: true);
            AddLabel(frame, "연동이 끝나면 기기 게스트 기록은 사라져요.", 17, Muted,
                TextAlignmentOptions.Center, 1f, -87f, -56f);

            CleanupSaveData selected = google == null ? guest : null;
            (Button confirm, _) = AddButton(frame, "Confirm guest transfer", Mint, () => Finish(selected));
            StretchRow((RectTransform)confirm.transform, 0f, 54f, 103f, 24f);
            var confirmText = AddLabel(confirm.transform, "선택한 진행으로 연동", 19, Ink,
                TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);

            (Image background, TextMeshProUGUI indicator) guestCard = default, googleCard = default;
            guestCard = AddTransferCard(frame, "기기 게스트", guest, 0f, 0.5f, () => Select(guest));
            googleCard = AddTransferCard(frame, "Google 계정", google, 0.5f, 1f, () => Select(google));
            Select(selected);

            (Button cancel, _) = AddButton(frame, "Cancel guest transfer", Rail, () => Finish(null));
            StretchRow((RectTransform)cancel.transform, 0f, 8f, 49f, 24f);
            AddLabel(cancel.transform, "취소", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -19f, 19f, bold: true);
            return choice.Task;

            void Select(CleanupSaveData progress)
            {
                selected = progress;
                confirm.interactable = selected != null;
                confirmText.text = selected == guest ? "게스트 기록으로 연동" :
                    selected != null ? "Google 기록으로 연동" : "기록을 선택해 주세요";
                Paint(guestCard, guest, Mint);
                Paint(googleCard, google, Violet);
            }

            void Paint((Image background, TextMeshProUGUI indicator) card, CleanupSaveData progress, Color accent)
            {
                bool active = progress != null && progress == selected;
                card.background.color = active ? Color.Lerp(Rail, accent, 0.30f) : Rail;
                card.indicator.color = active ? accent : Muted;
                card.indicator.text = active ? "선택됨" : progress == null ? "" : "선택하기";
            }

            void Finish(CleanupSaveData progress)
            {
                UnityEngine.Object.Destroy(overlay.gameObject);
                choice.TrySetResult(progress);
            }
        }

        private static (Image background, TextMeshProUGUI indicator) AddTransferCard(RectTransform frame, string title,
            CleanupSaveData progress, float left, float right, UnityAction select)
        {
            (Button button, Image background) = AddButton(frame, title, Rail, select);
            var panel = (RectTransform)button.transform;
            panel.anchorMin = new Vector2(left, 0f);
            panel.anchorMax = new Vector2(right, 1f);
            panel.offsetMin = new Vector2(left == 0f ? 18f : 5f, 115f);
            panel.offsetMax = new Vector2(right == 1f ? -18f : -5f, -95f);
            AddLabel(panel, title, 19, Color.white, TextAlignmentOptions.Center, 1f, -39f, -9f, bold: true);
            var indicator = AddLabel(panel, "", 17, Muted, TextAlignmentOptions.Center, 0f, 7f, 37f, bold: true);

            if (progress == null)
            {
                button.interactable = false;
                AddLabel(panel, "저장된 진행 없음", 17, Muted, TextAlignmentOptions.Center, 0.55f, -25f, 25f);
                return (background, indicator);
            }

            string current = new StageInfo(progress.stage).Name;
            string best = new StageInfo(progress.bestStage).Name;
            string time = DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(progress.savedAtUtcMs, 253402300799999L))
                .ToLocalTime().ToString("MM-dd HH:mm");
            int research = progress.research == null ? 0 : System.Linq.Enumerable.Sum(progress.research);

            AddLabel(panel, current, 32, Mint, TextAlignmentOptions.Center, 1f, -82f, -38f, bold: true);
            AddLabel(panel, $"최고 {best}", 17, Color.white, TextAlignmentOptions.Center, 1f, -106f, -80f);
            AddLabel(panel, $"연구 총 Lv.{research}", 16, Muted, TextAlignmentOptions.Center, 1f, -134f, -107f);
            AddTransferResource(panel, UiArt.IconScrap, "고철", CleanupNumber.Format(progress.scrapValue), -151f);
            AddTransferResource(panel, UiArt.IconParts, "부품", progress.parts.ToString(), -180f);
            AddTransferResource(panel, UiArt.IconChip, "칩", progress.chips.ToString(), -209f);

            if (progress.auxiliary != null)
            {
                float x = -16f;
                foreach (CleanupWeapon weapon in progress.auxiliary)
                {
                    if (weapon == CleanupWeapon.Laser)
                        continue;
                    var icon = AddIcon(panel, UiArt.WeaponIcon(weapon), new Vector2(0.5f, 1f), new Vector2(x, -241f));
                    if (icon)
                        icon.sizeDelta = new Vector2(24f, 24f);
                    x += 32f;
                }
            }
            AddLabel(panel, $"저장 {time}", 14, Muted, TextAlignmentOptions.Center, 1f, -274f, -254f);
            return (background, indicator);
        }

        private static void AddTransferResource(Transform parent, Sprite sprite, string label, string count, float y)
        {
            var icon = AddIcon(parent, sprite, new Vector2(0f, 1f), new Vector2(25f, y));
            if (icon)
                icon.sizeDelta = new Vector2(20f, 20f);

            var caption = AddLabel(parent, label, 15, Muted, TextAlignmentOptions.Left, 1f, y - 13f, y + 13f);
            caption.rectTransform.offsetMin = new Vector2(icon ? 43f : 16f, y - 13f);
            caption.rectTransform.offsetMax = new Vector2(-72f, y + 13f);
            var value = AddLabel(parent, count, 19, Color.white, TextAlignmentOptions.Right, 1f, y - 13f, y + 13f, bold: true);
            value.rectTransform.offsetMin = new Vector2(74f, y - 13f);
            value.rectTransform.offsetMax = new Vector2(-16f, y + 13f);
        }

        private void ChooseGuestOrClose()
        {
            if (IsAccountChoicePending)
            {
                RunAccountAction(() => Task.FromResult(openGuestAccount()));
                return;
            }
            CloseAccount();
        }

        private void CloseAccount()
        {
            if (IsAccountChoicePending)
            {
                IsAccountChoicePending = false;
                account.EnableLocalSession();
                firstAccountChosen();
                if (startupSplash)
                {
                    accountOverlay.SetActive(false);
                    accountOverlay.transform.SetParent(safeAreaRoot, false);
                    accountOverlay.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.07f, 0.8f);
                    StretchRow(accountPanel, 0.5f, -187f, 187f, 30f);
                    startupSplash.CompleteAccountChoice();
                    startupSplash = null;
                }
            }
            accountOverlay.SetActive(false);
        }
    }
}
