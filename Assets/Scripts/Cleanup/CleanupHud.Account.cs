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

        public void DiscardAccountReturnSummary() => returnOverlay.SetActive(false);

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
            StretchRow(frame, 0.5f, -230f, 230f, 25f);
            AddLabel(frame, "Google에 게스트 진행 연동", 23, Color.white, TextAlignmentOptions.Center,
                1f, -54f, -10f, bold: true);
            AddLabel(frame, "연동이 끝나면 기기 게스트 진행이 사라져요.", 16, Color.white,
                TextAlignmentOptions.Center, 1f, -97f, -56f);

            CleanupSaveData selected = google == null ? guest : null;
            AddLabel(frame, TransferSummary("기기 게스트", guest), 16, Color.white,
                TextAlignmentOptions.TopLeft, 1f, -226f, -105f);
            AddLabel(frame, google == null ? "Google 계정에 저장된 진행이 없어요." : TransferSummary("Google 계정", google),
                16, Color.white, TextAlignmentOptions.TopLeft, 1f, -350f, -230f);
            (Button confirm, _) = AddButton(frame, "Confirm guest transfer", Mint, () => Finish(selected));
            StretchRow((RectTransform)confirm.transform, 0f, 50f, 91f, 28f);
            var confirmText = AddLabel(confirm.transform, "게스트 진행 연동", 19, Ink,
                TextAlignmentOptions.Center, 0.5f, -19f, 19f, bold: true);
            confirm.interactable = selected != null;

            if (google != null)
            {
                AddChoice("게스트 기록 선택", guest, 0f, 0.5f);
                AddChoice("Google 기록 선택", google, 0.5f, 1f);
            }

            (Button cancel, _) = AddButton(frame, "Cancel guest transfer", Rail, () => Finish(null));
            StretchRow((RectTransform)cancel.transform, 0f, 4f, 45f, 28f);
            AddLabel(cancel.transform, "취소", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -19f, 19f, bold: true);
            return choice.Task;

            void AddChoice(string text, CleanupSaveData progress, float left, float right)
            {
                (Button button, _) = AddButton(frame, text, Rail, () =>
                {
                    selected = progress;
                    confirm.interactable = true;
                    confirmText.text = progress == guest ? "게스트 기록으로 연동" : "Google 기록으로 연동";
                });
                var row = (RectTransform)button.transform;
                row.anchorMin = new Vector2(left, 0f);
                row.anchorMax = new Vector2(right, 0f);
                row.offsetMin = new Vector2(6f, 99f);
                row.offsetMax = new Vector2(-6f, 141f);
                AddLabel(button.transform, text, 16, Color.white, TextAlignmentOptions.Center,
                    0.5f, -17f, 17f, bold: true);
            }

            void Finish(CleanupSaveData progress)
            {
                UnityEngine.Object.Destroy(overlay.gameObject);
                choice.TrySetResult(progress);
            }
        }

        private static string TransferSummary(string title, CleanupSaveData progress)
        {
            string current = new StageInfo(progress.stage).Name;
            string best = new StageInfo(progress.bestStage).Name;
            string time = DateTimeOffset.FromUnixTimeMilliseconds(Math.Min(progress.savedAtUtcMs, 253402300799999L)).ToLocalTime().ToString("MM-dd HH:mm");
            int research = progress.research == null ? 0 : System.Linq.Enumerable.Sum(progress.research);
            int weapons = progress.auxiliary == null ? 0 : Array.FindAll(progress.auxiliary, w => w != CleanupWeapon.Laser).Length;
            return $"{title}\n현재 {current} · 최고 {best} · 저장 {time}\n보조 무기 {weapons}개 장착 · 연구 총 {research}레벨\n고철 {progress.scrapValue:G4} · 부품 {progress.parts} · 연구 칩 {progress.chips}";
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
