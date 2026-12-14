namespace SpaceJunkCleaner
{
    /// <summary>해왕성 외곽 관측 기지를 처음 넘으면 여행 지도를 띄운다(온라인 격파와 오프라인 정산 모두).</summary>
    internal sealed partial class CleanupPrototype
    {
        private bool travelMapPending;
        private int settleBest;

        /// <summary>진행 전 최고 스테이지와 비교해 여정을 처음 마쳤으면 지도를 예약한다.</summary>
        private void NoteJourney(int bestBefore)
        {
            if (CleanupJourney.Completed(bestBefore, run.BestStage))
                travelMapPending = true;
        }

        /// <summary>보스 격파 배너, 복귀 요약, 시작 화면, 정산 중 화면이 모두 끝난 뒤 지도를 연다.</summary>
        private void TickTravelMap()
        {
            if (!travelMapPending || SplashShowing || pendingSummary != null || settling != null ||
                (celebration && celebration.IsShowing) || !hud.CanShowTravelMap)
                return;
            travelMapPending = false;
            hud.ShowTravelMap(CleanupJourney.Stops(), CleanupJourney.NextDestination);
        }
    }
}
