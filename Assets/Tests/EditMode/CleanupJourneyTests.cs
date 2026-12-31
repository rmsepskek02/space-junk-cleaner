using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>여행 지도가 뜨는 조건과 지나온 목적지 목록.</summary>
    internal sealed class CleanupJourneyTests
    {
        [Test]
        public void FinalStageIsTheLastJourneyBoss()
        {
            Assert.AreEqual(125, CleanupJourney.FinalStage);
            var info = new StageInfo(CleanupJourney.FinalStage);
            Assert.IsTrue(info.IsBossStage);
            Assert.AreEqual("에리다누스자리 엡실론", info.ChapterName);
        }

        [TestCase(0, 1, true)]
        [TestCase(-25, 1, true)]
        [TestCase(-1, 0, false)]
        [TestCase(1, 1, false)]
        public void OpensOnlyWhenJourneyFirstPassesTheLastBoss(int before, int after, bool expected)
        {
            Assert.AreEqual(expected, CleanupJourney.Completed(CleanupJourney.FinalStage + before, CleanupJourney.FinalStage + after));
        }

        [Test]
        public void StopsFollowTheRoute()
        {
            CollectionAssert.AreEqual(new[]
            {
                "지구 주변", "달", "금성", "수성", "화성", "소행성대", "목성", "토성 고리", "토성 관측 구역", "천왕성", "해왕성", "명왕성", "아로코트", "태양권 경계", "오르트 구름", "떠돌이 행성", "프록시마", "프록시마 b", "알파 센타우리", "바너드별", "루만 16", "시리우스", "에리다누스자리 엡실론"
            }, CleanupJourney.Stops());
            Assert.AreEqual(8, CleanupJourney.StopsBeyond, "태양계 밖은 떠돌이 행성부터다.");
        }

        [TestCase(85, 86, 86, 18)]
        [TestCase(85, 86, 0, 18)]
        [TestCase(80, 90, 0, 18)]
        [TestCase(86, 86, 86, 18)]
        [TestCase(86, 86, 0, 0)]
        [TestCase(86, 87, 87, 0)]
        [TestCase(88, 88, 86, 0)]
        [TestCase(80, 81, 81, 0)]
        [TestCase(90, 91, 91, 19)]
        [TestCase(95, 96, 96, 20)]
        [TestCase(100, 101, 101, 21)]
        [TestCase(105, 106, 106, 22)]
        [TestCase(110, 111, 111, 23)]
        [TestCase(115, 116, 116, 24)]
        [TestCase(120, 121, 121, 25)]
        [TestCase(91, 91, 91, 19)]
        [TestCase(91, 92, 92, 0)]
        [TestCase(85, 93, 0, 19)]
        public void ArrivalIsNotedOnceForPlacesBeyondTheSolarSystem(int before, int after, int entered, int chapter)
        {
            Assert.AreEqual(chapter, CleanupJourney.Arrived(before, after, entered));
        }

        [Test]
        public void FirstClearOpensButClearAfterReturnDoesNot()
        {
            int final = CleanupJourney.FinalStage;
            CleanupRun first = TestRuns.Run(final);
            int before = first.JourneyBest;
            first.AdvanceStage(CleanupStage.Build(final + 1).Remaining);
            Assert.IsTrue(CleanupJourney.Completed(before, first.JourneyBest), "처음 넘을 때 열리지 않는다.");

            // 귀환 뒤 다시 마지막 보스까지 온 회차. 최고 스테이지는 귀환해도 남는다.
            CleanupSaveData again = TestRuns.Save(final, runCleared: final - 1);
            again.BestIndex = final + 7;
            CleanupRun second = new(again, 10);
            before = second.JourneyBest;
            second.AdvanceStage(CleanupStage.Build(final + 1).Remaining);
            Assert.IsFalse(CleanupJourney.Completed(before, second.JourneyBest), "다시 깼는데 또 열린다.");
        }
    }
}
