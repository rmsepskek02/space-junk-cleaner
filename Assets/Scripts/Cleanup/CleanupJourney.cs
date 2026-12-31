using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 여정(지구 주변 → 해왕성 → 카이퍼대 → 태양권 경계 → 오르트 구름 → 떠돌이 행성 → 프록시마 → 프록시마 b → 알파 센타우리 → 바너드별 → 루만 16 → 시리우스 → 에리다누스자리 엡실론)과 그 뒤의 태양계 순찰. 마지막 보스를 처음 넘으면 여행 지도를 한 번 보여 주고
    /// 다음 목적지를 예고한다. 그다음 스테이지부터는 달~해왕성 챕터 데이터를 차례로 다시 쓰는 태양계 순찰이다(한 바퀴 50스테이지).
    /// 순찰 구역과 순찰 난이도는 출시 때(해왕성이 끝) 기준으로 고정해, 여정에 챕터가 늘어도 같은 순찰 단계가 달라지지 않는다.
    /// 게임 안에서는 여행과 순찰을 이어진 번호 하나로 센다. 저장에는 여행 스테이지와 순찰 단계를 따로 적어(Split·Join, 형식 13)
    /// 해왕성 뒤에 새 챕터를 넣어도 순찰 기록이 밀리지 않게 한다.
    /// </summary>
    internal static class CleanupJourney
    {
        public const int FinalChapter = 25;
        /// <summary>답장을 쓴 친구 로봇을 만나는 챕터(알파 센타우리).</summary>
        public const int FriendChapter = 21;
        /// <summary>이웃들의 새 주소(에리다누스자리 엡실론). 여정의 끝.</summary>
        public const int NewHomeChapter = 25;
        /// <summary>카이퍼대 업데이트의 마지막 챕터(아로코트).</summary>
        public const int KuiperChapter = 15;
        /// <summary>태양계의 마지막 챕터(오르트 구름). 그 뒤는 여행 지도의 "태양계 밖" 쪽이다.</summary>
        public const int LastSolarChapter = 17;
        /// <summary>챕터 데이터가 있는 첫 목적지(달). 순찰은 여기부터 해왕성까지 돈다.</summary>
        public const int FirstDestinationChapter = 4;
        /// <summary>순찰이 도는 마지막 챕터(해왕성). 여정이 늘어도 바꾸지 않는다.</summary>
        public const int LastPatrolChapter = 13;
        public const int PatrolChapters = LastPatrolChapter - FirstDestinationChapter + 1;
        public const string HomeName = "지구 주변";
        /// <summary>여행 지도에 예고할 다음 목적지. 여정의 끝(이웃들의 새 주소)에 닿았으므로 없다.</summary>
        public const string NextDestination = null;
        /// <summary>여행 지도의 안내문. 새 주소에 닿은 뒤에는 집으로 돌아가 순찰한다.</summary>
        public const string NextNote = "이웃들은 잘 지내요.\n이제 집으로 돌아가 하늘을 돌봐요.";

        /// <summary>그 챕터 보스를 이기면 뜨는 한 줄(답장·엽서). 없으면 null.</summary>
        public static string Letter(int chapter)
        {
            string letter = CleanupChapter.Find(chapter, CleanupChapter.LatestLayout(chapter))?.Letter;
            return string.IsNullOrEmpty(letter) ? null : letter;
        }

        /// <summary>여정의 마지막 보스 스테이지.</summary>
        public static int FinalStage => FinalChapter * CleanupStage.StagesPerChapter;

        /// <summary>첫 출시 버전의 마지막 여행 스테이지(13-5). 순찰 난이도와 옛 저장을 읽는 기준이라 바꾸지 않는다.</summary>
        public const int LaunchFinalStage = LastPatrolChapter * CleanupStage.StagesPerChapter;

        public static int PatrolLapStages => PatrolChapters * CleanupStage.StagesPerChapter;

        public static bool IsPatrol(int stage) => stage > FinalStage;

        /// <summary>순찰 단계(해왕성 다음 스테이지가 1). 순찰이 아니면 0.</summary>
        public static int PatrolStep(int stage) => IsPatrol(stage) ? stage - FinalStage : 0;

        /// <summary>
        /// 체력·보상·칩과 배치 난수에 쓰는 난이도 번호. 여행은 스테이지 번호 그대로이고, 순찰 N은 늘 13-5 다음 N번째다.
        /// 그래서 여정에 챕터가 늘어도 같은 순찰 단계는 난이도와 배치가 같다.
        /// </summary>
        public static int Level(int stage) => IsPatrol(stage) ? LaunchFinalStage + PatrolStep(stage) : stage;

        /// <summary>
        /// 저장의 여행 최고 기록을 읽는다(순찰 기록이 있을 때). 출시 버전은 순찰에 들어가면 13-5로 적었으므로 13-5를 깬 것(14-1)으로 본다.
        /// 지금 버전은 여정을 마치면 FinalStage + 1로 적는다.
        /// </summary>
        public static int JourneyBest(int bestStage, int bestPatrol) =>
            System.Math.Min(FinalStage + 1, bestPatrol > 0 && bestStage == LaunchFinalStage ? bestStage + 1 : bestStage);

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

        /// <summary>이번 진행으로 여행 최고 기록(CleanupRun.JourneyBest)이 마지막 보스 스테이지를 처음 넘었는가.</summary>
        public static bool Completed(int bestBefore, int bestAfter) => bestBefore <= FinalStage && bestAfter > FinalStage;

        /// <summary>
        /// 새로 닿은 목적지 가운데 도착 장면이 있는 챕터(없으면 0). 여행 최고 기록이 그 챕터 첫 스테이지에 처음 이른 때다.
        /// entered는 방금 그 스테이지에 들어갔는가: 업데이트 전에 앞 챕터까지 마친 저장은 기록이 이미 거기 있으므로 들어갈 때 알린다.
        /// </summary>
        public static int Arrived(int journeyBefore, int journeyAfter, int entered = 0)
        {
            for (int chapter = FinalChapter; chapter > LastSolarChapter; chapter--)
            {
                int first = (chapter - 1) * CleanupStage.StagesPerChapter + 1;
                if ((journeyBefore < first && journeyAfter >= first) || (entered == first && journeyAfter == first))
                    return CleanupChapter.Find(chapter, CleanupChapter.LatestLayout(chapter))?.ArrivalArt ? chapter : 0;
            }
            return 0;
        }

        /// <summary>지나온 목적지 가운데 태양계 밖의 수(Stops의 뒤쪽).</summary>
        public static int StopsBeyond => FinalChapter - LastSolarChapter;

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
