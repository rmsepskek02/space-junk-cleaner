using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 출시 여정(지구 주변 → 해왕성)과 그 뒤의 태양계 순찰. 해왕성 외곽 관측 기지(13-5)를 처음 넘으면 여행 지도를 한 번 보여 주고
    /// 카이퍼대를 예고한다. 그다음 스테이지부터는 달~해왕성 챕터 데이터를 차례로 다시 쓰는 태양계 순찰이다(한 바퀴 50스테이지).
    /// 게임 안에서는 여행과 순찰을 이어진 번호 하나로 센다. 저장에는 여행 스테이지와 순찰 단계를 따로 적어(Split·Join, 형식 13)
    /// 해왕성 뒤에 새 챕터를 넣어도 순찰 기록이 밀리지 않게 한다.
    /// </summary>
    internal static class CleanupJourney
    {
        public const int FinalChapter = 13;
        /// <summary>챕터 데이터가 있는 첫 목적지(달). 순찰은 여기부터 FinalChapter까지 돈다.</summary>
        public const int FirstDestinationChapter = 4;
        public const int PatrolChapters = FinalChapter - FirstDestinationChapter + 1;
        public const string HomeName = "지구 주변";
        public const string NextDestination = "카이퍼대";

        /// <summary>여정의 마지막 보스 스테이지(13-5).</summary>
        public static int FinalStage => FinalChapter * CleanupStage.StagesPerChapter;

        public static int PatrolLapStages => PatrolChapters * CleanupStage.StagesPerChapter;

        public static bool IsPatrol(int stage) => stage > FinalStage;

        /// <summary>순찰 단계(해왕성 다음 스테이지가 1). 순찰이 아니면 0.</summary>
        public static int PatrolStep(int stage) => IsPatrol(stage) ? stage - FinalStage : 0;

        /// <summary>이어진 스테이지 번호를 저장용 여행 스테이지와 순찰 단계(순찰이 아니면 0)로 나눈다.</summary>
        public static (int Journey, int Patrol) Split(int stage) =>
            IsPatrol(stage) ? (FinalStage, PatrolStep(stage)) : (stage, 0);

        /// <summary>저장한 여행 스테이지와 순찰 단계를 이어진 스테이지 번호로 합친다.</summary>
        public static int Join(int journey, int patrol) => patrol > 0 ? FinalStage + patrol : journey;

        /// <summary>순찰 몇 바퀴째인가(1부터). 순찰이 아니면 0.</summary>
        public static int PatrolLap(int stage) => IsPatrol(stage) ? (PatrolStep(stage) - 1) / PatrolLapStages + 1 : 0;

        /// <summary>바퀴의 첫 스테이지(순찰 달 구역 1번)인가.</summary>
        public static bool StartsLap(int stage) => IsPatrol(stage) && (PatrolStep(stage) - 1) % PatrolLapStages == 0;

        /// <summary>순찰 바퀴를 처음 완주할 때 2바퀴 완주부터 주는 칩·부품(1바퀴 완주는 오라 외형).</summary>
        public const int LapBonusChips = 100;
        public const int LapBonusParts = 100;
        /// <summary>바퀴마다 보스 배정이 밀리는 구역 수. 10과 서로소라 10바퀴 동안 같은 배정이 다시 나오지 않는다.</summary>
        public const int BossRotationStep = 3;

        /// <summary>이 스테이지에 오기 전까지 완주한 바퀴 수.</summary>
        public static int CompletedLaps(int stage) => IsPatrol(stage) ? (PatrolStep(stage) - 1) / PatrolLapStages : 0;

        /// <summary>최고 스테이지가 bestBefore에서 bestAfter로 오를 때 새로 완주한 바퀴(작은 것부터).</summary>
        public static IEnumerable<int> LapsCompleted(int bestBefore, int bestAfter)
        {
            for (int lap = CompletedLaps(bestBefore) + 1; lap <= CompletedLaps(bestAfter); lap++)
                yield return lap;
        }

        /// <summary>순찰 구역 번호(0 = 달 ~ 9 = 해왕성).</summary>
        public static int PatrolZone(int stage) => ((PatrolStep(stage) - 1) % PatrolLapStages) / CleanupStage.StagesPerChapter;

        /// <summary>보스가 회전하는 스테이지인가(순찰 2바퀴부터의 보스 스테이지).</summary>
        public static bool RotatesBoss(int stage) => PatrolLap(stage) >= 2 && stage % CleanupStage.StagesPerChapter == 0;

        /// <summary>보스를 빌려 오는 목적지 챕터. 회전하지 않으면 그 구역의 원본 챕터.</summary>
        public static int BossChapter(int stage)
        {
            if (!IsPatrol(stage))
                return CleanupStage.ChapterOf(stage);
            int zone = PatrolZone(stage);
            if (RotatesBoss(stage))
                zone = (zone + (PatrolLap(stage) - 1) * BossRotationStep) % PatrolChapters;
            return FirstDestinationChapter + zone;
        }

        /// <summary>기록 표시 이름. 순찰이면 "순찰 37 (2바퀴)".</summary>
        public static string RecordName(int best) =>
            IsPatrol(best) ? $"순찰 {PatrolStep(best)} ({PatrolLap(best)}바퀴)" : new StageInfo(best).Name;

        /// <summary>챕터 데이터를 찾을 챕터. 순찰 챕터는 달~해왕성을 차례로 빌려 쓰고, 나머지는 그대로다.</summary>
        public static int SourceChapter(int chapter) => chapter <= FinalChapter
            ? chapter
            : FirstDestinationChapter + (chapter - FinalChapter - 1) % PatrolChapters;

        /// <summary>이번 진행으로 최고 스테이지가 마지막 보스 스테이지를 처음 넘었는가.</summary>
        public static bool Completed(int bestBefore, int bestAfter) => bestBefore <= FinalStage && bestAfter > FinalStage;

        /// <summary>지나온 목적지. 1~3챕터는 지구 주변 하나로, 4챕터부터는 챕터 데이터의 이름을 쓴다.</summary>
        public static IReadOnlyList<string> Stops()
        {
            var stops = new List<string> { HomeName };
            for (int chapter = 4; chapter <= FinalChapter; chapter++)
            {
                string name = new StageInfo((chapter - 1) * CleanupStage.StagesPerChapter + 1).ChapterName;
                if (!string.IsNullOrEmpty(name) && !stops.Contains(name))
                    stops.Add(name);
            }
            return stops;
        }
    }
}
