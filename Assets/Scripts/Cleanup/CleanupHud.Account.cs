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
        private Button accountGoogle;
        private Button accountClose;
        private PlayGamesAuthentication account;
        private Func<bool, Task<(bool success, string message)>> openGoogleAccount;
        private Func<Task<(bool success, string message)>> syncAccountSave;
        private Func<bool> usingGoogleSave;
        private Button accountSync;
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
            Func<Task<(bool success, string message)>> synchronize, Func<bool> isGoogle)
        {
            account = PlayGamesAuthentication.Instance;
            if (!account)
                return;

            IsAccountChoicePending = isFirstRun;
            firstAccountChosen = onFirstAccountChosen;
            syncAccountSave = synchronize;
            openGoogleAccount = openGoogle;
            usingGoogleSave = isGoogle;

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
            StretchRow(panel, 0.5f, -150f, 150f, 30f);
            AddLabel(panel, "계정", 27, Color.white, TextAlignmentOptions.Center, 1f, -58f, -14f, bold: true);
            accountStatus = AddLabel(panel, "", 18, Color.white, TextAlignmentOptions.Center, 1f, -132f, -66f);
            (accountGoogle, _) = AddButton(panel, "Google Play Games", Mint, ConnectAccount);
            StretchRow((RectTransform)accountGoogle.transform, 0f, 73f, 118f, 28f);
            accountGoogleLabel = AddLabel(accountGoogle.transform, "", 20, Ink, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            (accountClose, _) = AddButton(panel, "Close account", Rail, CloseAccount);
            StretchRow((RectTransform)accountClose.transform, 0f, 20f, 65f, 28f);
            AddLabel(accountClose.transform, "닫기", 20, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);

            (accountSync, _) = AddButton(panel, "Sync account", Rail, () => RunAccountAction(syncAccountSave));
            StretchRow((RectTransform)accountSync.transform, 0f, 126f, 171f, 28f);
            AddLabel(accountSync.transform, "저장 동기화", 19, Color.white, TextAlignmentOptions.Center,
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
            accountSync.gameObject.SetActive(!IsAccountChoicePending && google);
            accountSync.interactable = !account.Busy && !connectingAccount;
            accountGoogle.gameObject.SetActive(true);
            accountGoogle.interactable = !account.Busy && !connectingAccount;
            accountClose.gameObject.SetActive(!IsAccountChoicePending);
            accountClose.interactable = !connectingAccount;
            accountGoogleLabel.text = "Play Games로 로그인";
            accountStatus.text = syncStatus ?? (google
                ? "Play Games 계정으로 플레이 중"
                : Application.internetReachability == NetworkReachability.NotReachable
                    ? "첫 로그인에는 인터넷 연결이 필요해요."
                    : "Play Games에 로그인하면 진행을 이어갈 수 있어요.");
        }

        private void ConnectAccount() => StartPlayGamesSignIn(interactive: true);

        public void StartPlayGamesSignIn(bool interactive) => RunAccountAction(() => openGoogleAccount(interactive));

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
