using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupHud
    {
        private Button deleteAccountButton;
        private GameObject deletionOverlay;
        private TextMeshProUGUI deletionTitle;
        private TextMeshProUGUI deletionBody;
        private TextMeshProUGUI deletionActionLabel;
        private Button deletionAction;
        private Button deletionCancel;
        private Button deletionHelp;
        private bool deletionBusy;
        private Func<bool> deletionPending;
        private Func<bool> awaitingNewGame;
        private string deletionTarget;
        private Func<string, Task<(bool success, string message)>> deleteAccount;
        private Func<Task<(bool success, string message)>> startAfterDeletion;

        public void ConfigureAccountDeletion(Func<bool> pending, Func<bool> awaiting, Func<string> activePlayer,
            Func<string, Task<(bool success, string message)>> delete, Func<Task<(bool success, string message)>> start)
        {
            deletionPending = pending;
            awaitingNewGame = awaiting;
            deleteAccount = delete;
            startAfterDeletion = start;
            (deleteAccountButton, _) = AddButton(accountPanel, "Delete account", Rail, () =>
            {
                deletionTarget = activePlayer();
                ShowAccountDeletion();
            });
            StretchRow((RectTransform)deleteAccountButton.transform, 0f, 119f, 159f, 28f);
            AddLabel(deleteAccountButton.transform, "계정 삭제 요청", 17, Short, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            RefreshAccountPanel();

            // 삭제 완료 화면은 삭제한 그 실행에서만 보인다. 다음 실행은 첫 로그인 화면의 "새 게임 시작"으로 시작한다(12-21).
            if (pending())
                ShowAccountDeletion();
        }

        private void BuildAccountDeletion()
        {
            RectTransform overlay = Overlay("Account deletion overlay", 0.85f);
            deletionOverlay = overlay.gameObject;
            RectTransform panel = AddFrame("Account deletion panel", overlay);
            StretchRow(panel, 0.5f, -164f, 164f, 25f);
            deletionTitle = AddLabel(panel, "", 24, Color.white, TextAlignmentOptions.Center, 1f, -54f, -14f, bold: true);
            deletionBody = AddLabel(panel, "", 17, Color.white, TextAlignmentOptions.Center, 1f, -182f, -62f);
            deletionBody.richText = false;
            deletionBody.textWrappingMode = TextWrappingModes.Normal;
            (deletionAction, _) = AddButton(panel, "Confirm account deletion", Rail, () => ConfirmAccountDeletion());
            StretchRow((RectTransform)deletionAction.transform, 0f, 116f, 165f, 28f);
            deletionActionLabel = AddLabel(deletionAction.transform, "", 19, Color.white, TextAlignmentOptions.Center,
                0.5f, -20f, 20f, bold: true);
            (deletionCancel, _) = AddButton(panel, "Cancel account deletion", Rail, () => deletionOverlay.SetActive(false));
            StretchRow((RectTransform)deletionCancel.transform, 0f, 65f, 108f, 28f);
            AddLabel(deletionCancel.transform, "취소", 17, Muted, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
            (deletionHelp, _) = AddButton(panel, "Account deletion help", Rail,
                () => Application.OpenURL(CleanupLinks.AccountDeletionHelpUrl));
            StretchRow((RectTransform)deletionHelp.transform, 0f, 15f, 57f, 28f);
            AddLabel(deletionHelp.transform, "계정 삭제 문의", 17, Muted, TextAlignmentOptions.Center, 0.5f, -20f, 20f, bold: true);
        }

        private void ShowAccountDeletion(string message = null)
        {
            if (!deletionOverlay)
                BuildAccountDeletion();
            deletionOverlay.transform.SetAsLastSibling();
            deletionOverlay.SetActive(true);

            bool finished = awaitingNewGame();
            bool pending = deletionPending();
            deletionCancel.gameObject.SetActive(!finished && !pending && !deletionBusy);
            deletionHelp.interactable = !deletionBusy;
            deletionAction.interactable = !deletionBusy;
            deletionTitle.text = finished ? "계정 삭제 완료" : "게임 계정 삭제";
            deletionActionLabel.text = finished ? "새 게임 시작" : pending ? "삭제 계속하기" : "게임 계정 삭제";

            string name = string.IsNullOrWhiteSpace(account.PlayProfileName) ? "현재 Play Games 계정" :
                account.PlayProfileName.Replace('\r', ' ').Replace('\n', ' ');
            deletionBody.text = message ?? (finished ? "게임 계정과 진행을 삭제했어요.\n새 게임 시작을 누르면 Play Games 계정을 확인해요." :
                pending ? "이 계정의 삭제가 아직 완료되지 않았어요.\n인터넷에 연결한 뒤 다시 시도해 주세요." :
                $"{name}\n진행, 무기, 연구, 재화와 외형이 삭제돼요.\n삭제한 진행은 복구할 수 없어요.\nGoogle 계정은 그대로 유지돼요.");
        }


        private async void ConfirmAccountDeletion()
        {
            if (deletionBusy)
                return;
            bool starting = awaitingNewGame();
            deletionBusy = true;
            ShowAccountDeletion(starting ? "Play Games 계정을 확인하는 중…" : "게임 계정을 삭제하는 중…");
            try
            {
                var result = await (starting ? startAfterDeletion() : deleteAccount(deletionTarget));
                deletionBusy = false;
                if (starting && result.success)
                {
                    deletionOverlay.SetActive(false);
                    CloseAccount();
                }
                else
                {
                    ShowAccountDeletion(result.success ? null : result.message);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Account deletion screen action failed ({error.GetType().Name}).");
                deletionBusy = false;
                ShowAccountDeletion("처리를 완료하지 못했어요. 다시 시도해 주세요.");
            }
            finally
            {
                deletionBusy = false;
            }
        }
    }
}
