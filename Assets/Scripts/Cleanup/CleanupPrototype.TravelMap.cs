namespace SpaceJunkCleaner
{
    /// <summary>
    /// 마지막 여행 챕터 보스를 처음 넘으면 여행 지도를 띄운다(온라인 격파와 오프라인 정산 모두).
    /// 태양계 순찰 두 번째 바퀴부터는 바퀴 첫 스테이지에 처음 들어갈 때 바퀴 배너를 띄운다(첫 바퀴는 여행 지도가 대신한다).
    /// </summary>
    internal sealed partial class CleanupPrototype
    {
        private bool travelMapPending;
        private int settleBest;
        private int settleJourney;
        /// <summary>오프라인 정산을 시작할 때 무기 레벨(특성 연구 해금 알림용).</summary>
        private int[] settleLevels;
        private int lapBannerPending;

        /// <summary>진행 전 여행 최고 기록과 비교해 여정을 처음 마쳤으면 지도를 예약한다.</summary>
        private void NoteJourney(int journeyBefore)
        {
            if (CleanupJourney.Completed(journeyBefore, run.JourneyBest))
                travelMapPending = endingPending = true;
        }

        /// <summary>새 최고 스테이지가 순찰 두 번째 바퀴 이후의 첫 스테이지면 바퀴 배너를 예약한다.</summary>
        private void NoteLap(int bestBefore)
        {
            if (run.BestStage > bestBefore && run.Stage == run.BestStage && CleanupJourney.StartsLap(run.Stage) &&
                CleanupJourney.PatrolLap(run.Stage) >= 2)
                lapBannerPending = CleanupJourney.PatrolLap(run.Stage);
        }

        public static string LapHeading(int lap) => $"태양계 순찰 {lap}바퀴";

        /// <summary>바퀴 배너 둘째 줄. 2바퀴는 1바퀴 완주 오라를, 3바퀴부터는 앞 바퀴 완주 보상(칩·부품)을 적는다.</summary>
        public static string LapLine(int lap, string zone) => lap >= 3
            ? $"{lap - 1}바퀴 완주 · {UiIcons.Chips(CleanupJourney.LapBonusChips, true)} · {UiIcons.Parts(CleanupJourney.LapBonusParts, true)}"
            : $"1바퀴 완주 · 새 오라 '{OrbitAuraName}' 획득";

        private static string OrbitAuraName => CleanupCosmetics.Find("aura.orbit").Name;

        /// <summary>보스 격파 배너, 복귀 요약, 시작 화면, 정산 중 화면이 모두 끝난 뒤 지도를 연다.</summary>
        private void TickTravelMap()
        {
            if (challenge != null)
                return;
            if (lapBannerPending > 0 && !SplashShowing && pendingSummary == null && settling == null && celebration &&
                !celebration.IsShowing && !hud.IsWindowOpen)
            {
                celebration.Show(LapHeading(lapBannerPending), LapLine(lapBannerPending, run.Info.ChapterName), 2.4f);
                lapBannerPending = 0;
            }
            if (!travelMapPending || endingPending || EndingPlaying || SplashShowing || pendingSummary != null || settling != null ||
                (celebration && celebration.IsShowing) || !hud.CanShowTravelMap)
                return;
            travelMapPending = false;
            hud.ShowTravelMap(CleanupJourney.Stops(), CleanupJourney.NextDestination, CleanupJourney.NextNote, CleanupJourney.StopsBeyond);
        }
    }
}
