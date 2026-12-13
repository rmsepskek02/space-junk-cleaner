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
        private Func<bool, Task<(bool success, string message)>> syncAccountSave;
        private string syncStatus;
        private bool connectingAccount;
        private UnityAction firstAccountChosen;

        public bool IsAccountChoicePending { get; private set; }

        public void BuildAccountPanel(bool isFirstRun, CleanupSplash splash, UnityAction onFirstAccountChosen, Func<bool, Task<(bool success, string message)>> synchronize)
        {
            account = GuestAuthentication.Instance;
            if (!account)
                return;

            IsAccountChoicePending = isFirstRun;
            firstAccountChosen = onFirstAccountChosen;
            syncAccountSave = synchronize;
            if (!isFirstRun)
                account.EnableLocalSession();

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
            StretchRow(panel, 0.5f, -132f, 132f, 30f);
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

            accountGoogle.gameObject.SetActive(true);
            accountGoogle.interactable = !account.Busy && !connectingAccount;
            accountClose.interactable = !connectingAccount;
            accountGoogleLabel.text = account.GoogleConnected ? "저장 동기화" : IsAccountChoicePending ? "Google Play Games로 로그인" : "Google 계정 연결";
            accountCloseLabel.text = IsAccountChoicePending ? "게스트로 시작" : "닫기";
            accountStatus.text = syncStatus ?? account.Feedback ?? (account.GoogleConnected
                ? "Google 연결됨"
                : "게스트 진행은 이 기기에 저장돼요.");
        }

        private async void ConnectAccount()
        {
            connectingAccount = true;
            syncStatus = null;
            RefreshAccountPanel();
            bool connected = account.GoogleConnected || await account.ConnectPlayGames(!IsAccountChoicePending);
            bool completed = false;
            if (connected)
            {
                syncStatus = "진행을 동기화하는 중…";
                RefreshAccountPanel();
                (completed, syncStatus) = await syncAccountSave(IsAccountChoicePending);
            }
            connectingAccount = false;
            if (completed && IsAccountChoicePending)
                CloseAccount();
            RefreshAccountPanel();
        }

        private void ChooseGuestOrClose()
        {
            if (IsAccountChoicePending)
                account.UseNewGuestSession();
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
                    StretchRow(accountPanel, 0.5f, -132f, 132f, 30f);
                    startupSplash.CompleteAccountChoice();
                    startupSplash = null;
                }
            }
            accountOverlay.SetActive(false);
        }
    }
}
