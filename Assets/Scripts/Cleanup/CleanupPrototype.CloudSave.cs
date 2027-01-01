using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Authentication;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype
    {
        private CleanupSaveSlots saveSlots;
        private bool cloudSyncInProgress;
        private long lastLocalSaveAt;
        private readonly CleanupAccountBackup accountBackup = new();
        private bool autoBackupInProgress => accountBackup.InProgress;
        private bool startupAccountChecked;
        private bool verifiedPlayGamesAccount;

        private void RequestCloudCheck() => accountBackup.RequestCheck();

        private void CheckPlayGamesAccountOnStartup()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable && !verifiedPlayGamesAccount && !cloudSyncInProgress)
                startupAccountChecked = false;
            var account = PlayGamesAuthentication.Instance;
            if (saveSlots.AccountDeletionBlocksPlay || startupAccountChecked || !account || account.Busy ||
                (SplashShowing && !hud.IsAccountChoicePending) || cloudSyncInProgress || settling != null || pausedAt.HasValue ||
                phase == Phase.Warping || Application.internetReachability == NetworkReachability.NotReachable)
                return;

            startupAccountChecked = true;
            hud.StartPlayGamesSignIn(interactive: false);
        }

        private async void TryAutoBackup()
        {
            bool online = Application.internetReachability != NetworkReachability.NotReachable;
            accountBackup.ObserveNetwork(online);

            if (!online || !verifiedPlayGamesAccount || cloudSyncInProgress || autoBackupInProgress ||
                !accountBackup.IsDue(lastLocalSaveAt, Time.realtimeSinceStartup) ||
                settling != null || pausedAt.HasValue || phase == Phase.Warping || SplashShowing)
                return;

            var account = PlayGamesAuthentication.Instance;
            if (!account || !account.GoogleConnected || account.Busy)
                return;

            var auth = AuthenticationService.Instance;
            if (!auth.IsAuthorized || !MatchesActiveSave(auth.PlayerId))
                return;

            if (accountBackup.NeedsSync)
            {
                if (hud.IsReturnSummaryOpen || hud.IsOfflineRewardDelivering || showingRewardAd || pendingSummary != null)
                    return;
                accountBackup.DelayNextCheck(Time.realtimeSinceStartup);
                await SynchronizeAccountSave();
                return;
            }

            accountBackup.DelayNextCheck(Time.realtimeSinceStartup);
            long checkpoint = lastLocalSaveAt;
            var local = save.Load();
            if (local == null || local.savedAtUtcMs != checkpoint)
                return;

            accountBackup.Begin();
            hud.ShowCloudSaveStatus("저장 확인 중…");
            try
            {
                var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local, automatic: true);
                if (!this)
                    return;
                if (remote != null)
                {
                    accountBackup.RemoteProgressFound();
                }
                else if (fingerprint == null)
                {
                    accountBackup.CheckAgainAfterDelay();
                    hud.ShowCloudSaveStatus("계정 저장을 확인하지 못했어요.", failed: true);
                }
                else
                {
                    accountBackup.ConfirmBackup(checkpoint);
                    hud.ShowCloudSaveStatus("저장 완료");
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning(SyncFailure("Automatic cloud backup failed", error));
                if (this)
                {
                    accountBackup.CheckAgainAfterDelay();
                    hud.ShowCloudSaveStatus("저장 동기화에 실패했어요.", failed: true);
                }
            }
            finally
            {
                accountBackup.End();
            }
        }

        private bool MatchesActiveSave(string player)
        {
            string active = saveSlots.ActivePlayer;
            return active.Length != 0 && active == player;
        }

        private async Task<(bool success, string message)> SynchronizeAccountSave()
        {
            if (cloudSyncInProgress || settling != null || pausedAt.HasValue || phase == Phase.Warping ||
                hud.IsReturnSummaryOpen || hud.IsOfflineRewardDelivering || showingRewardAd)
                return (false, "현재 작업이 끝난 뒤 다시 시도해 주세요.");

            if (autoBackupInProgress)
                return (false, "자동 백업이 끝난 뒤 다시 시도해 주세요.");

            cloudSyncInProgress = true;
            long comparedLocalAt = lastLocalSaveAt;
            hud.ShowCloudSaveStatus("저장 확인 중…");
            try
            {
                string player = AuthenticationService.Instance.PlayerId;
                if (!verifiedPlayGamesAccount || !MatchesActiveSave(player))
                    return (false, "현재 저장의 Google 계정으로 다시 연결해 주세요.");
                var local = CaptureProgress(lastLocalSaveAt);
                var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local, automatic: true, compareChangedRecord: true);
                if (!this || pausedAt.HasValue || settling != null || lastLocalSaveAt != comparedLocalAt)
                    return (false, "게임 화면에서 다시 동기화해 주세요.");
                if (remote == null)
                {
                    accountBackup.ClearPendingSync();
                    if (fingerprint == null)
                    {
                        accountBackup.CheckAgainAfterDelay();
                        hud.ShowCloudSaveStatus("계정 저장을 확인하지 못했어요.", failed: true);
                        return (false, "계정 저장을 확인하지 못했어요.");
                    }
                    accountBackup.ConfirmSync(comparedLocalAt);
                    hud.ShowCloudSaveStatus("저장 완료");
                    return (true, "저장 완료");
                }
                if (!save.Write(remote))
                    throw new InvalidOperationException("Could not persist the selected account save.");

                if (fingerprint != null)
                    CleanupCloudSave.Acknowledge(player, fingerprint);
                bool resetElsewhere = remote.resetCount > run.ResetCount;

                LoadAccountProgress(remote);
                if (resetElsewhere)
                {
                    // 같은 계정의 다른 기기에서 저장을 초기화했다(12-15). 옛 진행 대신 새 진행을 받았음을 알린다.
                    const string message = "다른 기기에서 초기화한 진행을 불러왔어요";
                    Notify(message, new Color(1f, 0.55f, 0.6f));
                    hud.ShowCloudSaveStatus(message);
                    return (true, message);
                }
                hud.ShowCloudSaveStatus("저장 완료");
                return (true, "저장 완료");
            }
            catch (Exception error)
            {
                Debug.LogWarning(SyncFailure("Cloud save synchronization failed", error));
                if (this)
                    hud.ShowCloudSaveStatus("저장 동기화에 실패했어요.", failed: true);
                return (false, "저장 동기화에 실패했어요.");
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }
        private async Task<(bool success, string message)> OpenPlayGamesAccount(bool interactive)
        {
            if (saveSlots.DeletingPlayer.Length != 0 || (saveSlots.AwaitingNewGame && !interactive))
                return (false, "계정 삭제 화면에서 계속해 주세요.");
            if (cloudSyncInProgress || autoBackupInProgress || settling != null || pausedAt.HasValue || phase == Phase.Warping)
            {
                LoginStopped($"busy (sync {cloudSyncInProgress}, backup {autoBackupInProgress}, settling {settling != null}, paused {pausedAt.HasValue}, warping {phase == Phase.Warping})");
                return (false, "현재 작업이 끝난 뒤 다시 시도해 주세요.");
            }

            if (!saveSlots.AccountDeletionBlocksPlay && !hud.IsAccountChoicePending && !save.Write(CaptureProgress(lastLocalSaveAt)))
                return (false, "현재 진행을 저장하지 못했어요.");

            cloudSyncInProgress = true;
            long checkpoint = lastLocalSaveAt;
            try
            {
                bool success = await PlayGamesAuthentication.Instance.WithPlayGamesAccount(interactive, saveSlots.HasUnassignedLegacy, async (player, previousPlayer) =>
                {
                    if (!interactive && !hud.IsAccountChoicePending && MatchesActiveSave(player))
                    {
                        verifiedPlayGamesAccount = true;
                        RequestCloudCheck();
                        return true;
                    }
                    var target = saveSlots.OpenGoogle(player);
                    var local = target.Load();
                    if (saveSlots.HasUnassignedLegacy && player == previousPlayer)
                        local ??= CaptureProgress(lastLocalSaveAt);
                    var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local, automatic: true, compareChangedRecord: true);
                    if (local != null && remote == null && fingerprint == null)
                        return LoginStopped("local save not uploaded");
                    var selected = remote ?? local ?? NewAccountProgress();
                    if (!this || pausedAt.HasValue || settling != null || lastLocalSaveAt != checkpoint)
                        return LoginStopped($"state changed (paused {pausedAt.HasValue}, settling {settling != null}, saved {lastLocalSaveAt != checkpoint})");
                    if (!target.Write(selected))
                        return LoginStopped("account save write failed");

                    if (fingerprint != null)
                        CleanupCloudSave.Acknowledge(player, fingerprint);
                    CleanupSaveSlots.ActivateGoogle(player);
                    verifiedPlayGamesAccount = true;
                    startupAccountChecked = true;
                    save = target;
                    LoadAccountProgress(selected);
                    RequestCloudCheck();
                    return true;
                });
                return success ? (true, "계정 진행을 불러왔어요.") :
                    (false, saveSlots.AwaitingNewGame ? "Play Games 계정을 확인하지 못했어요.\n잠시 뒤 다시 시도해 주세요." :
                        "계정 진행을 열지 못했어요. 현재 진행은 유지돼요.");
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }

        /// <summary>
        /// 동기화 실패 로그 문구. 개발 빌드에서는 실패 단계와 응답 코드(예외 메시지)까지 남긴다(12-23 조사).
        /// 배포 빌드는 예외 종류만 남긴다.
        /// </summary>
        internal static string SyncFailure(string what, Exception error) =>
            Debug.isDebugBuild ? $"{what} ({error.GetType().Name}: {error.Message})" : $"{what} ({error.GetType().Name}).";

        /// <summary>계정 진행을 열지 못한 단계를 개발 빌드 로그에 남긴다(logcat의 "Account activation stopped").</summary>
        private static bool LoginStopped(string step)
        {
            if (Debug.isDebugBuild)
                Debug.LogWarning($"Account activation stopped: {step}.");
            return false;
        }

        private CleanupSaveData NewAccountProgress()
        {
            var newGrid = CleanupStage.Build(1);
            var newRun = new CleanupRun(null, newGrid.Remaining);
            return CleanupSave.Capture(newRun, newGrid, new System.Collections.Generic.List<Vector2Int>(),
                newRun.Info.StartCell, UtcNow());
        }

        private void LoadAccountProgress(CleanupSaveData progress)
        {
            accountBackup.ResetAfterLoadingProgress();
            lastLocalSaveAt = progress.savedAtUtcMs;
            AbortChallenge();
            grid = CleanupStage.Build(progress.StageIndex, progress.layoutVersion);
            run = new CleanupRun(progress, grid.Remaining);
            ApplyCosmetics();
            cell = progress.cell;
            removed.Clear();
            removed.AddRange(progress.removed);
            foreach (var position in removed)
                grid.RemoveRestoredDebris(position);

            pendingSummary = null;
            recentStages.Clear();
            stalledGlow = false;
            hud.CloseReturnConfirm();
            offlineBonus = null;
            hud.DiscardAccountReturnSummary();
            hud.ForgetWardrobeDrawn();
            ApplyOffline(progress.savedAtUtcMs, UtcNow());
            if (settling == null)
                ResumeAfterOffline();
        }

    }
}
