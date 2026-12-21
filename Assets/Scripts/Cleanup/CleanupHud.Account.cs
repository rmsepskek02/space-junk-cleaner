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
        private Button accountGoogle;
        private Button accountClose;
        private PlayGamesAuthentication account;
        private Func<bool, Task<(bool success, string message)>> openGoogleAccount;
        private Func<Task<(bool success, string message)>> syncAccountSave;
        private Func<bool> usingGoogleSave;
        private Button accountSync;
        private string syncStatus;
        private string loginNotice;
        private bool cloudSaveFailed;
        private bool loginFailed;
        private bool connectingAccount;
        // 계정 삭제 뒤 다음 실행의 첫 로그인 화면. 자동 로그인 없이 "새 게임 시작"을 눌러야 로그인한다.
        private bool newGameAfterDeletion;
        private TextMeshProUGUI accountGoogleLabel;
        private UnityAction firstAccountChosen;

        public bool IsAccountChoicePending { get; private set; }

        public void DiscardAccountReturnSummary()
        {
            CancelOfflineRewardFlight();
            ClearReturnSummary();
        }

        public void BuildAccountPanel(bool isFirstRun, bool afterDeletion, CleanupSplash splash, UnityAction onFirstAccountChosen, Func<bool, Task<(bool success, string message)>> openGoogle,
            Func<Task<(bool success, string message)>> synchronize, Func<bool> isGoogle)
        {
            account = PlayGamesAuthentication.Instance;
            if (!account)
                return;

            IsAccountChoicePending = isFirstRun;
            newGameAfterDeletion = isFirstRun && afterDeletion;
            firstAccountChosen = onFirstAccountChosen;
            syncAccountSave = synchronize;
            openGoogleAccount = openGoogle;
            usingGoogleSave = isGoogle;

            // 12-15: HUD "계정" 버튼은 "설정" 버튼으로 바뀌었다. 계정 창은 설정 창의 "계정 관리"로 연다(CleanupHud.Settings).

            RectTransform dim = AddPanel("Account overlay", safeAreaRoot, new Color(0.02f, 0.04f, 0.07f, 0.8f));
            dim.anchorMin = Vector2.zero;
            dim.anchorMax = Vector2.one;
            dim.offsetMin = dim.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().raycastTarget = true;
            accountOverlay = dim.gameObject;

            accountPanel = AddFrame("Account panel", dim);
            RectTransform panel = accountPanel;
            StretchRow(panel, 0.5f, -150f, 150f, 30f);
            AddLabel(panel, "계정", 27, Color.white, TextAlignmentOptions.Center, 1f, -58f, -14f, bold: true);
            accountStatus = AddLabel(panel, "", 18, Color.white, TextAlignmentOptions.Center, 1f, -132f, -66f);
            accountStatus.richText = false;
            accountStatus.overflowMode = TextOverflowModes.Ellipsis;
            (accountGoogle, _) = AddButton(panel, "Google Play Games", Mint, ConnectAccount);
            StretchRow((RectTransform)accountGoogle.transform, 0f, 73f, 118f, 28f);
            accountGoogleLabel = AddLabel(accountGoogle.transform, "로그인 다시 시도", 20, Ink, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            (accountClose, _) = AddButton(panel, "Close account", Rail, CloseAccount);
            StretchRow((RectTransform)accountClose.transform, 0f, 20f, 65f, 28f);
            AddLabel(accountClose.transform, "닫기", 20, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);

            (accountSync, _) = AddButton(panel, "Sync account", Rail, RetryAccountSave);
            StretchRow((RectTransform)accountSync.transform, 0f, 73f, 118f, 28f);
            AddLabel(accountSync.transform, "다시 시도", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            if (isFirstRun && splash)
            {
                startupSplash = splash;
                startupSplash.WaitForAccountChoice();
                dim.SetParent(startupSplash.AccountChoiceRoot, false);
                dim.GetComponent<Image>().color = Color.clear;
                StretchRow(panel, 0.06f, 0f, 195f, 30f);
                StretchRow((RectTransform)accountGoogle.transform, 0f, 20f, 65f, 28f);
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

        public void ShowCloudSaveStatus(string message, bool failed = false)
        {
            syncStatus = message;
            cloudSaveFailed = failed;
            RefreshAccountPanel();
        }

        public void RefreshAccountPanel()
        {
            if (settingsAccountStatus && IsSettingsOpen)
                settingsAccountStatus.text = AccountSummary();
            if (!accountOverlay || !accountOverlay.activeSelf)
                return;

            bool online = Application.internetReachability != NetworkReachability.NotReachable;
            bool google = usingGoogleSave();
            accountGoogle.gameObject.SetActive(online && (loginFailed || newGameAfterDeletion) && !connectingAccount);
            accountGoogleLabel.text = newGameAfterDeletion && !loginFailed ? "새 게임 시작" : "로그인 다시 시도";
            accountGoogle.interactable = !account.Busy;
            accountSync.gameObject.SetActive(online && !IsAccountChoicePending && google && cloudSaveFailed && !loginFailed && !connectingAccount);
            accountSync.interactable = !account.Busy;
            accountClose.gameObject.SetActive(!IsAccountChoicePending);
            accountClose.interactable = !connectingAccount;
            if (deleteAccountButton)
            {
                deleteAccountButton.gameObject.SetActive(google && !IsAccountChoicePending);
                deleteAccountButton.interactable = !connectingAccount && !account.Busy;
            }

            string state = !online ? (newGameAfterDeletion ? "게임 계정을 삭제했어요.\n인터넷에 연결한 뒤 새 게임을 시작해 주세요." :
                    IsAccountChoicePending ? "첫 로그인에는 인터넷 연결이 필요해요.\n연결되면 자동으로 로그인해요." : "오프라인 · 기기 저장 사용 중") :
                connectingAccount || loginFailed ? loginNotice :
                newGameAfterDeletion ? "게임 계정을 삭제했어요.\n새 게임 시작을 누르면 Play Games 계정을 확인해요." :
                syncStatus ?? "계정 확인 중…";
            string profile = string.IsNullOrWhiteSpace(account.PlayProfileName) ? "Play Games 계정" :
                account.PlayProfileName.Replace('\r', ' ').Replace('\n', ' ');
            accountStatus.text = google && !IsAccountChoicePending ? $"{profile}\n{state}" : state;
        }

        private void ConnectAccount() => StartPlayGamesSignIn(interactive: true);

        public async void StartPlayGamesSignIn(bool interactive)
        {
            if (connectingAccount)
                return;
            connectingAccount = true;
            loginNotice = "Play Games 계정을 확인하는 중…";
            RefreshAccountPanel();
            try
            {
                var (completed, message) = await openGoogleAccount(interactive);
                loginFailed = !completed;
                loginNotice = message;
                if (completed && IsAccountChoicePending)
                    CloseAccount();
            }
            finally
            {
                connectingAccount = false;
                RefreshAccountPanel();
            }
        }

        private async void RetryAccountSave()
        {
            if (connectingAccount)
                return;
            connectingAccount = true;
            loginNotice = "저장 확인 중…";
            RefreshAccountPanel();
            try
            {
                var (completed, message) = await syncAccountSave();
                ShowCloudSaveStatus(message, failed: !completed);
            }
            finally
            {
                connectingAccount = false;
                RefreshAccountPanel();
            }
        }

        private void CloseAccount()
        {
            if (IsAccountChoicePending)
            {
                IsAccountChoicePending = false;
                newGameAfterDeletion = false;
                account.EnableLocalSession();
                firstAccountChosen();
                if (startupSplash)
                {
                    accountOverlay.SetActive(false);
                    accountOverlay.transform.SetParent(safeAreaRoot, false);
                    accountOverlay.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.07f, 0.8f);
                    StretchRow(accountPanel, 0.5f, -150f, 150f, 30f);
                    StretchRow((RectTransform)accountGoogle.transform, 0f, 73f, 118f, 28f);
                    startupSplash.CompleteAccountChoice();
                    startupSplash = null;
                }
            }
            accountOverlay.SetActive(false);
        }
    }
}
