using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>여행 지도가 뜨는 조건과 지나온 목적지 목록.</summary>
    internal sealed class CleanupJourneyTests
    {
        [Test]
        public void FinalStageIsNeptuneBoss()
        {
            Assert.AreEqual(65, CleanupJourney.FinalStage);
            var info = new StageInfo(CleanupJourney.FinalStage);
            Assert.IsTrue(info.IsBossStage);
            Assert.AreEqual("해왕성", info.ChapterName);
        }

        [TestCase(65, 66, true)]
        [TestCase(40, 70, true)]
        [TestCase(64, 65, false)]
        [TestCase(66, 67, false)]
        [TestCase(66, 66, false)]
        public void OpensOnlyWhenBestStageFirstPassesNeptune(int before, int after, bool expected)
        {
            Assert.AreEqual(expected, CleanupJourney.Completed(before, after));
        }

        [Test]
        public void StopsFollowTheLaunchRoute()
        {
            CollectionAssert.AreEqual(new[]
            {
                "지구 주변", "달", "금성", "수성", "화성", "소행성대", "목성", "토성 고리", "토성 관측 구역", "천왕성", "해왕성"
            }, CleanupJourney.Stops());
        }

        [Test]
        public void FirstClearOpensButClearAfterReturnDoesNot()
        {
            int final = CleanupJourney.FinalStage;
            CleanupRun first = TestRuns.Run(final);
            int before = first.BestStage;
            first.AdvanceStage(CleanupStage.Build(final + 1).Remaining);
            Assert.IsTrue(CleanupJourney.Completed(before, first.BestStage), "처음 넘을 때 열리지 않는다.");

            // 귀환 뒤 다시 해왕성까지 온 회차. 최고 스테이지는 귀환해도 남는다.
            CleanupSaveData again = TestRuns.Save(final, runCleared: final - 1);
            again.BestIndex = final + 7;
            CleanupRun second = new(again, 10);
            before = second.BestStage;
            second.AdvanceStage(CleanupStage.Build(final + 1).Remaining);
            Assert.IsFalse(CleanupJourney.Completed(before, second.BestStage), "다시 깼는데 또 열린다.");
        }
    }
}
