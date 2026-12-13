using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Authentication;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype
    {
        private bool cloudSyncInProgress;
        private long lastLocalSaveAt;
        private long lastAutoBackupAt;
        private float nextCloudBackup;
        private bool autoBackupInProgress;
        private bool autoBackupNeedsSync;

        private async void TryAutoBackup()
        {
            if (cloudSyncInProgress || autoBackupInProgress || autoBackupNeedsSync ||
                lastLocalSaveAt == lastAutoBackupAt || Time.realtimeSinceStartup < nextCloudBackup ||
                settling != null || pausedAt.HasValue || phase == Phase.Warping || SplashShowing)
                return;

            var account = GuestAuthentication.Instance;
            if (!account || !account.GoogleConnected || account.Busy ||
                Application.internetReachability == NetworkReachability.NotReachable)
                return;

            nextCloudBackup = Time.realtimeSinceStartup + 60f;
            if (!AuthenticationService.Instance.IsAuthorized)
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

        private async Task<string> SynchronizeAccountSave(bool firstRun)
        {
            if (settling != null || pausedAt.HasValue || phase == Phase.Warping)
                return "정산이나 이동이 끝난 뒤 다시 시도해 주세요.";

            if (autoBackupInProgress)
                return "자동 백업이 끝난 뒤 다시 시도해 주세요.";

            cloudSyncInProgress = true;
            long comparedLocalAt = lastLocalSaveAt;
            try
            {
                var local = firstRun ? null : CleanupSave.Capture(run, grid, removed, cell, lastLocalSaveAt);
                string player = AuthenticationService.Instance.PlayerId;
                var (remote, fingerprint) = await CleanupCloudSave.Synchronize(local);
                if (!this || pausedAt.HasValue || settling != null || lastLocalSaveAt != comparedLocalAt)
                    return "게임 화면에서 다시 동기화해 주세요.";
                if (remote == null)
                {
                    autoBackupNeedsSync = false;
                    if (fingerprint != null)
                        lastAutoBackupAt = comparedLocalAt;
                    return firstRun ? null : "진행을 동기화했어요.";
                }
                if (!save.Write(remote))
                    return "기기에 진행을 저장하지 못했어요.";

                CleanupCloudSave.Acknowledge(player, fingerprint);
                autoBackupNeedsSync = false;
                lastAutoBackupAt = remote.savedAtUtcMs;
                lastLocalSaveAt = remote.savedAtUtcMs;
                grid = CleanupStage.Build(remote.stage, remote.layoutVersion);
                run = new CleanupRun(remote, grid.Remaining);
                cell = remote.cell;
                removed.Clear();
                removed.AddRange(remote.removed);
                foreach (var position in removed)
                    grid.RemoveRestoredDebris(position);

                pendingSummary = null;
                recentStages.Clear();
                stalledGlow = false;
                hud.CloseReturnConfirm();
                ApplyOffline(remote.savedAtUtcMs, UtcNow());
                if (settling == null)
                    ResumeAfterOffline();
                return "계정에 저장된 진행을 불러왔어요.";
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Cloud save synchronization failed ({error.GetType().Name}).");
                return "저장 동기화에 실패했어요. 계정 화면에서 다시 시도해 주세요.";
            }
            finally
            {
                cloudSyncInProgress = false;
            }
        }
    }
}
