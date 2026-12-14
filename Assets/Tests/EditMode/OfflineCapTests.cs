using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>출시 오프라인 정산 상한(게임 기획서 11.4). 기본 8시간, 장기 정산 연구 단계마다 +1시간, 최대 12시간.</summary>
    internal sealed class OfflineCapTests
    {
        private static CleanupResearch ResearchWithLongSettle(int level)
        {
            var levels = new int[CleanupResearch.Count];
            levels[(int)ResearchKind.LongSettle] = level;
            var research = new CleanupResearch();
            research.Restore(levels);
            return research;
        }

        [Test]
        public void CapGrowsOneHourPerLongSettleLevel([Range(0, 4)] int level)
        {
            Assert.AreEqual((8 + level) * 3600d, ResearchWithLongSettle(level).OfflineCapSeconds);
        }

        [Test]
        public void LongSettleHasFourLevels()
        {
            Assert.IsFalse(ResearchWithLongSettle(3).IsMaxed(ResearchKind.LongSettle));
            Assert.IsTrue(ResearchWithLongSettle(4).IsMaxed(ResearchKind.LongSettle));
        }

        [Test]
        public void EffectTextUsesHours()
        {
            Assert.AreEqual("오프라인 정산 최대 8시간 → 9시간", ResearchWithLongSettle(0).EffectText(ResearchKind.LongSettle));
            Assert.AreEqual("오프라인 정산 최대 11시간 → 12시간", ResearchWithLongSettle(3).EffectText(ResearchKind.LongSettle));
            Assert.AreEqual("오프라인 정산 최대 12시간(최대)", ResearchWithLongSettle(4).EffectText(ResearchKind.LongSettle));
        }

        [TestCase(8d * 3600d, "8시간")]
        [TestCase(30d * 60d, "30분")]
        [TestCase(8.5d * 3600d, "8시간 30분")]
        [TestCase(0d, "0분")]
        public void DurationText(double seconds, string expected)
        {
            Assert.AreEqual(expected, CleanupResearch.Duration(seconds));
        }
    }
}
