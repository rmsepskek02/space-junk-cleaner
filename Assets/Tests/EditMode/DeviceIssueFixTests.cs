using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>실기기 이슈 AND-T14~T22 수정(12-15).</summary>
    public sealed class DeviceIssueFixTests
    {
        private const long Monday = 1_797_206_400_000L;

        [TestCase(999d, "999")]
        [TestCase(999_999d, "999K")]
        [TestCase(12_345d, "12.3K")]
        [TestCase(1e12, "1T")]
        [TestCase(999.9e12, "999T")]
        [TestCase(1e15, "1aa")]
        [TestCase(1.5e18, "1.5ab")]
        [TestCase(1e36, "1ah")]
        public void LargeNumbersUseTwoLetterUnitsAfterTrillion(double value, string expected) =>
            Assert.AreEqual(expected, CleanupNumber.Format(value));

        [Test]
        public void EveryFiniteNumberStaysShort()
        {
            // AND-T14·T15: 고철 10^24T(10^36)에서 HUD·버튼 글자가 넘쳤다. 어떤 값이든 7자 안이다.
            for (double value = 1d; !double.IsInfinity(value); value *= 7.3d)
                Assert.LessOrEqual(CleanupNumber.Format(value).Length, 7, value.ToString("E3"));
            Assert.LessOrEqual(CleanupNumber.Format(double.MaxValue).Length, 7);
            Assert.AreEqual("aa", CleanupNumber.Suffix(5));
            Assert.AreEqual("az", CleanupNumber.Suffix(30));
            Assert.AreEqual("ba", CleanupNumber.Suffix(31));
        }

        [Test]
        public void ResearchMultipliersStayShortAtHugeLevels()
        {
            Assert.AreEqual("1.25", CleanupNumber.Multiplier(1.25d));
            var levels = new int[CleanupResearch.Count];
            levels[(int)ResearchKind.Power] = 300;
            levels[(int)ResearchKind.Analysis] = 300;
            levels[(int)ResearchKind.Launch] = 100000;
            CleanupResearch research = TestRuns.Run(3, research: levels).Research;
            foreach (ResearchKind kind in new[] { ResearchKind.Power, ResearchKind.Analysis, ResearchKind.Launch })
                Assert.LessOrEqual(research.EffectText(kind).Length, 30, research.EffectText(kind));
        }

        [Test]
        public void UpgradeCostBeyondDoubleCannotBeBought()
        {
            // AND-T15: 공격력 Lv 978,840,044에서 비용이 무한대가 되어 "부족 ∞"로 보였다. 화면은 "최대"로 보이고 살 수 없다.
            CleanupSaveData data = TestRuns.Save(3, upgrades: new[] { 978_840_044, 0, 0, 0 });
            data.scrapValue = double.MaxValue;
            var big = new CleanupRun(data, CleanupStage.Build(3).Remaining);
            Assert.IsTrue(double.IsInfinity(big.Upgrades.Cost(UpgradeKind.Attack, 1)));
            Assert.AreEqual(0, big.Upgrades.Affordable(UpgradeKind.Attack, big.Scrap));
            Assert.AreEqual(0, big.TryBuyUpgrade(UpgradeKind.Attack, 1));
        }

        [Test]
        public void CreditedScrapCountsGainsLostInHugeBalance()
        {
            // AND-T20: 보유 고철 10^36에서는 작은 증가분이 보유량 차이로는 0이다. 번 고철은 따로 센다.
            CleanupSaveData data = TestRuns.Save(3);
            data.scrapValue = 1e36;
            var rich = new CleanupRun(data, CleanupStage.Build(3).Remaining);
            double before = rich.Scrap, credited = rich.CreditedScrap;
            double gained = rich.CreditCleanup(100d);
            Assert.Greater(gained, 0d);
            Assert.AreEqual(before, rich.Scrap, "보유량 차이로는 증가분이 보이지 않는다(재현 조건).");
            Assert.AreEqual(gained, rich.CreditedScrap - credited);
        }

        [Test]
        public void RerolledMissionDoesNotComeBackTheSameDay()
        {
            // AND-T21: 교체로 빼낸 임무가 다음 교체에 다시 나왔다.
            CleanupRun run = TestRuns.Run(3);
            run.Online = true;
            run.Daily.Roll(Monday);
            run.Wallet.AddCells(1000);
            var removed = new List<int>();
            int pool = CleanupDaily.RandomPool.Length;
            int fresh = pool - CleanupDaily.RandomCount;
            for (int i = 0; i < fresh; i++)
            {
                int slot = i % CleanupDaily.RandomCount;
                int old = run.Daily.Picks[slot];
                Assert.IsTrue(run.Daily.TryReroll(slot, run.Wallet));
                removed.Add(old);
                CollectionAssert.IsEmpty(run.Daily.Picks.Intersect(removed), $"{i + 1}번째 교체");
            }
            // 처음 보지 못한 후보를 다 쓴 뒤에도 바로 전에 빼낸 임무는 나오지 않는다.
            for (int i = 0; i < 6; i++)
            {
                int last = removed[removed.Count - 1];
                int old = run.Daily.Picks[0];
                Assert.IsTrue(run.Daily.TryReroll(0, run.Wallet));
                Assert.AreNotEqual(last, run.Daily.Picks[0]);
                Assert.AreEqual(CleanupDaily.RandomCount, run.Daily.Picks.Distinct().Count());
                removed.Add(old);
            }
        }

        [Test]
        public void RerollHistorySurvivesSaveAndResetsNextDay()
        {
            CleanupRun run = TestRuns.Run(3);
            run.Online = true;
            run.Daily.Roll(Monday);
            int old = run.Daily.Picks[0];
            Assert.IsTrue(run.Daily.TryReroll(0, run.Wallet));
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, Monday);
            Assert.AreEqual(1 << old, saved.dailyRemoved);
            Assert.AreEqual(old + 1, saved.dailyLastRemoved);
            var loaded = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
            loaded.Wallet.AddCells(100);
            Assert.IsTrue(loaded.Daily.TryReroll(1, loaded.Wallet));
            CollectionAssert.DoesNotContain(loaded.Daily.Picks, old, "다시 읽어도 빼낸 임무는 나오지 않는다.");
            loaded.Daily.Roll(Monday + 86_400_000L);
            saved = CleanupSave.Capture(loaded, grid, new List<Vector2Int>(), loaded.Info.StartCell, Monday + 86_400_000L);
            Assert.AreEqual(0, saved.dailyRemoved);
            Assert.AreEqual(0, saved.dailyLastRemoved);
        }

        [Test]
        public void ResearchTextsAvoidGlyphsMissingFromFont()
        {
            // AND-T30: 메이플스토리 폰트에는 빼기 기호(U+2212)가 없어 네모로 보인다.
            foreach (int level in new[] { 0, 1, 99 })
            {
                var levels = new int[CleanupResearch.Count];
                foreach (ResearchKind kind in System.Enum.GetValues(typeof(ResearchKind)))
                    levels[(int)kind] = level;
                var research = new CleanupResearch();
                research.Restore(levels);
                foreach (ResearchKind kind in System.Enum.GetValues(typeof(ResearchKind)))
                    StringAssert.DoesNotContain("\u2212", research.EffectText(kind), kind.ToString());
            }
        }

        [TestCase(60, 10d)]
        [TestCase(30, 20d)]
        [TestCase(0, 10d)]
        [TestCase(-1, 10d)]
        [TestCase(120, 8d)]
        public void SettlementFrameBudgetFollowsTargetFrameRate(int frameRate, double expected) =>
            Assert.AreEqual(expected, CleanupOffline.FrameBudgetMs(frameRate), 1e-9);
    }
}
