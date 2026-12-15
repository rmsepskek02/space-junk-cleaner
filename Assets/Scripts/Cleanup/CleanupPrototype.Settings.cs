using System;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Services.Authentication;

namespace SpaceJunkCleaner
{
    /// <summary>설정 창 동작(12-15): 말풍선 안내 다시 보기와 저장 초기화.</summary>
    internal sealed partial class CleanupPrototype
    {
        /// <summary>말풍선 안내를 처음부터 다시 본다. 본 표시만 지우고 자동 뽑기·합성 설정은 그대로 둔다.</summary>
        private bool ReplayHints()
        {
            if (!ReloadWith(CleanupQa.ResetHints))
                return false;
            if (hud.IsHintOpen)
                hud.HideHint();
            SaveProgress(UtcNow());
            return true;
        }

        /// <summary>
        /// 저장 초기화. Google 계정 저장을 쓰는 중이면 클라우드를 먼저 새 진행으로 덮고, 성공했을 때만 기기 저장을 바꾼다.
        /// 게스트 저장이면 기기만 바꾼다. 설정 값(기기 PlayerPrefs)과 스토어 구매는 남는다.
        /// </summary>
        private async Task<(bool success, string message)> ResetProgress()
        {
            if (cloudSyncInProgress || autoBackupInProgress || settling != null || pausedAt.HasValue || phase == Phase.Warping ||
                hud.IsReturnSummaryOpen || hud.IsOfflineRewardDelivering || showingRewardAd)
                return (false, "지금 하던 일이 끝난 뒤 다시 시도해 주세요.");

            CleanupSaveData fresh = NewAccountProgress();
            // 초기화 표시. 같은 계정의 다른 기기가 옛 진행을 다시 올리지 않고 이 새 진행을 받게 한다.
            fresh.resetCount = run.ResetCount + 1;
            string player = saveSlots.ActivePlayer;
            if (player.Length != 0)
            {
                bool online = Application.internetReachability != NetworkReachability.NotReachable;
                var account = PlayGamesAuthentication.Instance;
                if (!online || !verifiedPlayGamesAccount || !account || !account.GoogleConnected ||
                    !AuthenticationService.Instance.IsAuthorized || !MatchesActiveSave(AuthenticationService.Instance.PlayerId))
                    return (false, "계정 저장을 초기화하려면 인터넷 연결과 Google 로그인이 필요해요.");
                cloudSyncInProgress = true;
                try
                {
                    await CleanupCloudSave.Synchronize(fresh, overwrite: true);
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"Cloud save reset failed ({error.GetType().Name}).");
                    return (false, "클라우드 저장을 지우지 못했어요. 진행은 그대로예요.");
                }
                finally
                {
                    cloudSyncInProgress = false;
                }
                if (!this)
                    return (false, "");
            }

            if (!save.Write(fresh))
                return (false, "기기 저장을 바꾸지 못했어요.");
            LoadAccountProgress(fresh);
            return (true, "새 진행으로 시작했어요.");
        }
    }
}
