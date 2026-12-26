using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>안드로이드 뒤로 가기. 화면에서 맨 위에 있는 창 하나를 닫는다.</summary>
    internal sealed partial class CleanupHud
    {
        /// <summary>
        /// 맨 위 창을 닫았으면 참. 첫 로그인, 정산 중, 계정 삭제·초기화 진행 중에는 닫지 않는다.
        /// 복귀 요약은 광고 보상을 실수로 놓치지 않게 "계속하기"로만 닫는다.
        /// </summary>
        public bool CloseTopWindow()
        {
            if (IsAccountChoicePending)
                return false;
            // 뒤 순서의 창이 위에 보이므로 뒤에서부터 찾는다.
            for (int i = safeAreaRoot.childCount - 1; i >= 0; i--)
            {
                GameObject window = safeAreaRoot.GetChild(i).gameObject;
                if (!window.activeSelf)
                    continue;
                if (window == returnOverlay || window == settlingOverlay)
                    return false;
                if (window == travelMap)
                {
                    CloseTravelMap();
                    return true;
                }
                if (window == updateNotice)
                {
                    Object.Destroy(window);
                    updateNotice = null;
                    return true;
                }

                if (window == resetOverlay)
                    CloseResetConfirm();
                else if (window == settingsOverlay)
                    CloseSettings();
                else if (window == deletionOverlay)
                    window.SetActive(!deletionCancel.gameObject.activeSelf);
                else if (window == accountOverlay)
                {
                    if (!connectingAccount)
                        CloseAccount();
                }
                else if (window == confirmOverlay)
                    CloseReturnConfirm();
                else if (window == missionOverlay)
                    CloseMissions();
                else if (window == challengeOverlay)
                    CloseChallenge();
                else if (window == collectionOverlay)
                    CloseCollection();
                else if (window == shopOverlay)
                    CloseShop();
                else if (window == oddsOverlay)
                    CloseOdds();
                else if (window == titleOverlay)
                    CloseTitles();
                else if (window == qaOverlay)
                    CloseQa();
                else if (window == testPurchaseOverlay)
                    window.SetActive(false);
                else
                    continue;
                return !window.activeSelf;
            }
            return false;
        }
    }
}
