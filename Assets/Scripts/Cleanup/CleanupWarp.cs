using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 워프 좌표 연구(12-15). 귀환할 때 앞 챕터를 건너뛰고 고른 챕터 1스테이지에서 출발한다.
    /// 건너뛴 스테이지의 칩·부품은 좌표 기록 장치 비율만큼만 돌려받고, 대신 출발 고철을 더 받는다.
    /// </summary>
    internal static class CleanupWarp
    {
        /// <summary>출발 고철 비율(12-15 임시 값, 밸런싱에서 정한다).</summary>
        public const double StartScrapRatio = 0.8d;
        // 스테이지별 기본 고철 보상 합(배치가 스테이지 번호로 정해지므로 한 번만 계산한다).
        private static readonly double[] stageScrap = new double[CleanupJourney.FinalStage + 1];

        /// <summary>역대 최고로 보스를 깬 챕터(없으면 0). 최고 스테이지는 깨고 넘어간 다음 스테이지라 1을 뺀다.</summary>
        public static int BossClearedChapter(int bestStage) => Math.Max(0, bestStage - 1) / CleanupStage.StagesPerChapter;

        /// <summary>고를 수 있는 가장 먼 출발 챕터. 연구, 역대 보스 기록 + 1, 마지막 여행 챕터 가운데 가장 작은 값.</summary>
        public static int MaxChapter(CleanupResearch research, int journeyBest) =>
            Math.Max(1, Math.Min(Math.Min(research.WarpChapters, BossClearedChapter(journeyBest) + 1), CleanupJourney.FinalChapter));

        public static int StartStage(int chapter) => (Math.Max(1, chapter) - 1) * CleanupStage.StagesPerChapter + 1;

        /// <summary>chapter에서 출발하면 건너뛰는 스테이지에서 받았을 칩 합.</summary>
        public static int MissedChips(int chapter)
        {
            int total = 0;
            for (int stage = 1; stage < StartStage(chapter); stage++)
                total += CleanupResearch.ChipsFor(new StageInfo(stage));
            return total;
        }

        /// <summary>건너뛰는 스테이지에서 받았을 부품 합(스테이지마다 칩 × 부품 공방 배율 내림).</summary>
        public static int MissedParts(int chapter, double partsMultiplier)
        {
            int total = 0;
            for (int stage = 1; stage < StartStage(chapter); stage++)
                total += (int)Math.Floor(CleanupResearch.ChipsFor(new StageInfo(stage)) * partsMultiplier);
            return total;
        }

        public static int Recovered(int missed, double ratio) => (int)Math.Floor(missed * Math.Clamp(ratio, 0d, 1d) + 1e-9);

        /// <summary>
        /// 워프 출발 고철(출격 준비 고철 제외). 건너뛴 스테이지를 한 번씩 깼을 때 받았을 고철(잔해·보스 기본 보상 합 ×
        /// 고철 분석 연구 배율)의 80%(12-15 사용자 결정). 회차 강화(고철 획득)·부스터는 넣지 않는다.
        /// </summary>
        public static double StartScrap(int chapter, double scrapMultiplier)
        {
            double total = 0d;
            for (int stage = 1; stage < StartStage(chapter); stage++)
                total += StageScrap(stage);
            return Math.Floor(total * scrapMultiplier * StartScrapRatio);
        }

        /// <summary>그 스테이지 배치의 잔해·보스 기본 고철 보상 합. 보스 파편·특수 잔해 효과는 넣지 않는다.</summary>
        public static double StageScrap(int stage)
        {
            if (stage < 1 || stage >= stageScrap.Length)
                return 0d;
            if (stageScrap[stage] > 0d)
                return stageScrap[stage];
            double total = 0d;
            foreach (var entry in CleanupStage.Build(stage).DebrisCells)
                total += entry.Value.Reward;
            return stageScrap[stage] = total;
        }
    }
}
