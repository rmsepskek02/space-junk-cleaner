using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 출시 여정(지구 주변 → 해왕성). 해왕성 외곽 관측 기지(13-5)를 처음 넘으면 여행 지도를 한 번 보여 주고 카이퍼대를 예고한다.
    /// 저장 형식은 바꾸지 않는다. 최고 스테이지가 마지막 보스 스테이지를 넘는 순간으로 판단한다.
    /// </summary>
    internal static class CleanupJourney
    {
        public const int FinalChapter = 13;
        public const string HomeName = "지구 주변";
        public const string NextDestination = "카이퍼대";

        /// <summary>여정의 마지막 보스 스테이지(13-5).</summary>
        public static int FinalStage => FinalChapter * CleanupStage.StagesPerChapter;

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
