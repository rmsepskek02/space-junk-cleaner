using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype
    {
        private void ConfigureAccountDeletion() => hud.ConfigureAccountDeletion(
            () => saveSlots.DeletingPlayer.Length != 0, () => saveSlots.AwaitingNewGame, () => saveSlots.ActivePlayer,
            DeleteCurrentAccount, () => OpenPlayGamesAccount(interactive: true));

        private async Task<(bool success, string message)> DeleteCurrentAccount(string expectedPlayer)
        {
            if (cloudSyncInProgress || autoBackupInProgress || settling != null || pausedAt.HasValue ||
                phase == Phase.Warping || showingRewardAd || hud.IsOfflineRewardDelivering)
                return (false, "진행 중인 작업이 끝난 뒤 다시 시도해 주세요.");
            var account = PlayGamesAuthentication.Instance;
            if (!account || account.Busy)
                return (false, "계정 확인이 끝난 뒤 다시 시도해 주세요.");

            string player = saveSlots.DeletingPlayer;
            bool pending = player.Length != 0;
            if (!saveSlots.ServerDeleted && Application.internetReachability == NetworkReachability.NotReachable)
                return (false, "인터넷에 연결한 뒤 다시 시도해 주세요.");
            if (!pending && (!MatchesActiveSave(expectedPlayer) || !verifiedPlayGamesAccount || !account.GoogleConnected ||
                !AuthenticationService.Instance.IsAuthorized || !MatchesActiveSave(AuthenticationService.Instance.PlayerId)))
                return (false, "현재 Play Games 계정을 확인한 뒤 다시 시도해 주세요.");

            cloudSyncInProgress = true;
            try
            {
                if (!pending)
                {
                    player = saveSlots.ActivePlayer;
                    saveSlots.BeginAccountDeletion(player, AuthenticationService.Instance.Profile);
                }
                if (saveSlots.ActivePlayer != player)
                    return (false, "삭제를 요청한 게임 계정을 확인할 수 없어요. 계정 삭제 문의를 이용해 주세요.");
                if (!saveSlots.ServerDeleted)
                {
                    await account.DeleteGameAccount(player, saveSlots.DeletingProfile);
                    saveSlots.MarkServerDeleted();
                }
                CleanupCloudSave.ForgetBaseline(player);
                saveSlots.CompleteAccountDeletion(player);

                pendingSummary = null;
                offlineBonus = null;
                verifiedPlayGamesAccount = false;
                startupAccountChecked = true;
                lastAutoBackupAt = 0;
                cloudCheckRequested = false;
                autoBackupNeedsSync = false;
                hud.DiscardAccountReturnSummary();
                return (true, "게임 계정을 삭제했어요.");
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Game account deletion could not complete ({error.GetType().Name}).");
                return (false, "삭제 완료를 확인하지 못했어요.\n다시 시도하거나 계정 삭제 문의를 이용해 주세요.");
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }
    }
}
