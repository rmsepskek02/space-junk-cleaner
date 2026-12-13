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
        private long lastAutoBackupAt;
        private float nextCloudBackup;
        private bool autoBackupInProgress;
        private bool autoBackupNeedsSync;
        private bool startupAccountChecked;
        private bool verifiedPlayGamesAccount;

        private async void CheckPlayGamesAccountOnStartup()
        {
            var account = GuestAuthentication.Instance;
            if (startupAccountChecked || !account || account.Busy || saveSlots.ActivePlayer.Length == 0 ||
                SplashShowing || cloudSyncInProgress || settling != null || pausedAt.HasValue ||
                phase == Phase.Warping || Application.internetReachability == NetworkReachability.NotReachable)
                return;

            startupAccountChecked = true;
            await OpenPlayGamesAccount(false);
        }

        private async void TryAutoBackup()
        {
            if (!verifiedPlayGamesAccount || cloudSyncInProgress || autoBackupInProgress || autoBackupNeedsSync ||
                lastLocalSaveAt == lastAutoBackupAt || Time.realtimeSinceStartup < nextCloudBackup ||
                settling != null || pausedAt.HasValue || phase == Phase.Warping || SplashShowing)
                return;

            var account = GuestAuthentication.Instance;
            if (!account || !account.GoogleConnected || account.Busy ||
                Application.internetReachability == NetworkReachability.NotReachable)
                return;

            nextCloudBackup = Time.realtimeSinceStartup + 60f;
            var auth = AuthenticationService.Instance;
            if (!auth.IsAuthorized || !MatchesActiveSave(auth.PlayerId))
                return;

            long checkpoint = lastLocalSaveAt;
            var local = save.Load();
            if (local == null || local.savedAtUtcMs != checkpoint)
                return;

            autoBackupInProgress = true;
            try
            {
                var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local, automatic: true);
                if (!this)
                    return;
                if (remote != null || fingerprint == null)
                {
                    autoBackupNeedsSync = true;
                    hud.NotifyCloudBackupConflict();
                }
                else
                {
                    lastAutoBackupAt = checkpoint;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Automatic cloud backup failed ({error.GetType().Name}).");
            }
            finally
            {
                autoBackupInProgress = false;
            }
        }

        private bool MatchesActiveSave(string player)
        {
            string active = saveSlots.ActivePlayer;
            return active.Length != 0 && active == player;
        }

        private async Task<(bool success, string message)> SynchronizeAccountSave()
        {
            if (settling != null || pausedAt.HasValue || phase == Phase.Warping)
                return (false, "정산이나 이동이 끝난 뒤 다시 시도해 주세요.");

            if (autoBackupInProgress)
                return (false, "자동 백업이 끝난 뒤 다시 시도해 주세요.");

            cloudSyncInProgress = true;
            long comparedLocalAt = lastLocalSaveAt;
            try
            {
                string player = AuthenticationService.Instance.PlayerId;
                if (!verifiedPlayGamesAccount || !MatchesActiveSave(player))
                    return (false, "현재 저장의 Google 계정으로 다시 연결해 주세요.");
                var local = CleanupSave.Capture(run, grid, removed, cell, lastLocalSaveAt);
                var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local);
                if (!this || pausedAt.HasValue || settling != null || lastLocalSaveAt != comparedLocalAt)
                    return (false, "게임 화면에서 다시 동기화해 주세요.");
                if (remote == null)
                {
                    autoBackupNeedsSync = false;
                    if (fingerprint != null)
                        lastAutoBackupAt = comparedLocalAt;
                    return (true, "진행을 동기화했어요.");
                }
                if (!save.Write(remote))
                    return (false, "기기에 진행을 저장하지 못했어요.");

                if (fingerprint != null)
                    CleanupCloudSave.Acknowledge(player, fingerprint);
                autoBackupNeedsSync = false;
                lastAutoBackupAt = remote.savedAtUtcMs;
                LoadAccountProgress(remote);
                return (true, "계정에 저장된 진행을 불러왔어요.");
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Cloud save synchronization failed ({error.GetType().Name}).");
                return (false, "저장 동기화에 실패했어요. 계정 화면에서 다시 시도해 주세요.");
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }
        private async Task<(bool success, string message)> OpenPlayGamesAccount(bool interactive, bool transfer = false)
        {
            if (cloudSyncInProgress || autoBackupInProgress || settling != null || pausedAt.HasValue || phase == Phase.Warping)
                return (false, "현재 작업이 끝난 뒤 다시 시도해 주세요.");

            if (transfer && (saveSlots.ActivePlayer.Length != 0 || hud.IsAccountChoicePending))
                return (false, "게스트 진행에서 연결을 시작해 주세요.");

            if (!hud.IsAccountChoicePending && !save.Write(run, grid, removed, cell, lastLocalSaveAt))
                return (false, "현재 진행을 저장하지 못했어요.");

            cloudSyncInProgress = true;
            long checkpoint = lastLocalSaveAt;
            try
            {
                bool success = await GuestAuthentication.Instance.WithPlayGamesAccount(interactive, async (player, previousPlayer) =>
                {
                    if (!interactive && MatchesActiveSave(player))
                    {
                        verifiedPlayGamesAccount = true;
                        return true;
                    }
                    var target = saveSlots.OpenGoogle(player);
                    var local = target.Load();
                    if (saveSlots.HasUnassignedLegacy && player == previousPlayer)
                        local ??= CleanupSave.Capture(run, grid, removed, cell, lastLocalSaveAt);
                    CleanupSaveData selected;
                    string fingerprint;
                    if (transfer)
                    {
                        var (cloud, writeLock) = await CleanupCloudSave.ReadForTransfer(player);
                        if (!this || pausedAt.HasValue || lastLocalSaveAt != checkpoint)
                            return false;
                        var google = cloud != null && CleanupCloudSave.PreferRemote(local, cloud) ? cloud : local;
                        var guest = CleanupSave.Capture(run, grid, removed, cell, checkpoint);
                        selected = await hud.ConfirmGuestTransfer(guest, google);
                        if (selected == null || !this || pausedAt.HasValue || lastLocalSaveAt != checkpoint)
                            return false;
                        selected.savedAtUtcMs = UtcNow();
                        fingerprint = await CleanupCloudSave.CommitTransfer(player, writeLock, selected);
                    }
                    else
                    {
                        var result = await CleanupCloudSave.Synchronize(local);
                        selected = result.remote ?? local ?? NewAccountProgress();
                        fingerprint = result.fingerprint;
                    }
                    if (!this || pausedAt.HasValue || settling != null || lastLocalSaveAt != checkpoint ||
                        !target.Write(selected))
                        return false;

                    if (fingerprint != null)
                        CleanupCloudSave.Acknowledge(player, fingerprint);
                    CleanupSaveSlots.ActivateGoogle(player, retireGuest: transfer);
                    verifiedPlayGamesAccount = true;
                    startupAccountChecked = true;
                    save = target;
                    LoadAccountProgress(selected);
                    return true;
                });
                return success ? (true, "계정 진행을 불러왔어요.") :
                    (false, "계정 진행을 열지 못했어요. 현재 진행은 유지돼요.");
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }

        private (bool success, string message) OpenGuestAccount()
        {
            if (cloudSyncInProgress || autoBackupInProgress || settling != null || pausedAt.HasValue || phase == Phase.Warping)
                return (false, "현재 작업이 끝난 뒤 다시 시도해 주세요.");

            if (!hud.IsAccountChoicePending && !save.Write(run, grid, removed, cell, lastLocalSaveAt))
                return (false, "현재 진행을 저장하지 못했어요.");

            var target = saveSlots.OpenGuest();
            var progress = target.Load() ?? NewAccountProgress();
            if (!target.Write(progress))
                return (false, "게스트 진행을 열지 못했어요.");

            GuestAuthentication.Instance.ActivateGuest();
            CleanupSaveSlots.ActivateGuest();
            verifiedPlayGamesAccount = false;
            save = target;
            LoadAccountProgress(progress);
            return (true, "기기 게스트로 전환했어요.");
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
            autoBackupNeedsSync = false;
            lastAutoBackupAt = 0;
            nextCloudBackup = 0;
            lastLocalSaveAt = progress.savedAtUtcMs;
            grid = CleanupStage.Build(progress.stage, progress.layoutVersion);
            run = new CleanupRun(progress, grid.Remaining);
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
            ApplyOffline(progress.savedAtUtcMs, UtcNow());
            if (settling == null)
                ResumeAfterOffline();
        }

    }
}
