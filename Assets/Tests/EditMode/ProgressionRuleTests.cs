using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>칩·부품 지급, 귀환, 연구 구매, 무기 뽑기와 합치기.</summary>
    internal sealed class ProgressionRuleTests
    {
        [TestCase(3, 1)]
        [TestCase(5, 3)]
        [TestCase(10, 6)]
        [TestCase(18, 4)]
        public void FirstClearGivesChipsAndParts(int stage, int chips)
        {
            CleanupRun run = TestRuns.Run(stage);
            Assert.AreEqual(chips, run.AdvanceStage(10));
            Assert.AreEqual(chips, run.RunChips);
            Assert.AreEqual(chips, run.Parts);
            Assert.AreEqual(stage + 1, run.Stage);
            Assert.AreEqual(stage + 1, run.BestStage);
        }

        [Test]
        public void TuningBossScaleOverrideAppliesOnlyToItsChapter()
        {
            var moonBoss = new StageInfo(CleanupJourney.FirstDestinationChapter * CleanupStage.StagesPerChapter);
            var venusBoss = new StageInfo((CleanupJourney.FirstDestinationChapter + 1) * CleanupStage.StagesPerChapter);
            double moon = CleanupBoss.HealthScale(moonBoss), venus = CleanupBoss.HealthScale(venusBoss);
            try
            {
                CleanupTuning.BossScaleOverrides[CleanupJourney.FirstDestinationChapter] = 2d;
                Assert.AreEqual(2d, CleanupBoss.HealthScale(moonBoss), 1e-12);
                Assert.AreEqual(venus, CleanupBoss.HealthScale(venusBoss), 1e-12);
            }
            finally
            {
                CleanupTuning.Reset();
            }
            Assert.AreEqual(moon, CleanupBoss.HealthScale(moonBoss), 1e-12);
            Assert.IsTrue(CleanupTuning.IsDefault);
        }

        [Test]
        public void TuningStaysAtGameDefaults()
        {
            // 조정값(12-18)은 시뮬레이터 스윕 전용이다. 게임은 기본값(체력 ×1.44, 공격력 1+L, 선형 연구 비용)이어야 한다.
            Assert.IsTrue(CleanupTuning.IsDefault);
            Assert.AreEqual(1.44d, CleanupStage.HealthGrowth);
            Assert.AreEqual(1, CleanupTuning.ScaledLevel(1));
            Assert.AreEqual(1.35d, CleanupTuning.DefaultResearchCostExponent);
            Assert.AreEqual(14, CleanupTuning.ScaledLevel(7));
            var upgrades = new CleanupUpgrades();
            upgrades.Restore(new[] { 3, 0, 0, 0 });
            Assert.AreEqual(4d, upgrades.DamageMultiplier, 1e-12);
        }

        [Test]
        public void ReclearingGivesNoChips()
        {
            CleanupRun run = TestRuns.Run(3, runCleared: 4);
            Assert.AreEqual(0, run.AdvanceStage(10));
            Assert.AreEqual(0, run.RunChips);
            Assert.AreEqual(0, run.Parts);
        }

        [Test]
        public void ReturnNeedsThreeChipsAndResetsTheRun()
        {
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Launch] = 1;
            research[(int)ResearchKind.Power] = 2;
            CleanupSaveData save = TestRuns.Save(8, upgrades: new[] { 5, 4, 3, 2 }, research: research);
            save.runChips = 2;
            save.chips = 1;
            save.scrapValue = 999d;
            save.returns = 1;
            var run = new CleanupRun(save, 10);
            Assert.IsFalse(run.CanReturn);
            Assert.AreEqual(0, run.Return(10));
            Assert.AreEqual(8, run.Stage);

            save.runChips = 3;
            run = new CleanupRun(save, 10);
            Assert.IsTrue(run.CanReturn);
            Assert.AreEqual(3, run.Return(12));
            Assert.AreEqual(4, run.Chips);
            Assert.AreEqual(0, run.RunChips);
            Assert.AreEqual(2, run.Returns);
            Assert.AreEqual(1, run.Stage);
            Assert.AreEqual(0, run.RunCleared);
            Assert.AreEqual(100d, run.Scrap, "출발 자금 연구 1레벨이면 고철 100으로 시작한다.");
            CollectionAssert.AreEqual(new int[CleanupUpgrades.Count], run.Upgrades.Levels);
            Assert.AreEqual(2, run.Research.Level(ResearchKind.Power), "연구가 남지 않았다.");
            Assert.AreEqual(8, run.BestStage);
            Assert.AreEqual(12, run.TotalDebris);
        }

        [Test]
        public void ResearchCostsChipsAndStopsAtMax()
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.chips = 4;
            var run = new CleanupRun(save, 10);
            Assert.AreEqual(1, run.Research.Cost(ResearchKind.Power));
            Assert.IsTrue(run.TryBuyResearch(ResearchKind.Power));
            Assert.AreEqual(3, run.Research.Cost(ResearchKind.Power));
            Assert.IsTrue(run.TryBuyResearch(ResearchKind.Power));
            Assert.AreEqual(0, run.Chips);
            Assert.IsFalse(run.TryBuyResearch(ResearchKind.Power), "칩이 모자란데 연구했다.");
            Assert.AreEqual(1.5625d, run.Research.DamageMultiplier, 1e-12);

            var maxed = new int[CleanupResearch.Count];
            maxed[(int)ResearchKind.LongSettle] = CleanupResearch.MaxLevel(ResearchKind.LongSettle);
            CleanupSaveData rich = TestRuns.Save(1, research: maxed);
            rich.chips = 999;
            run = new CleanupRun(rich, 10);
            Assert.AreEqual(0, run.Research.Cost(ResearchKind.LongSettle));
            Assert.IsFalse(run.TryBuyResearch(ResearchKind.LongSettle));
            Assert.AreEqual(999, run.Chips);
        }

        [Test]
        public void AutoUpgradeResearchTurnsItOn()
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.chips = 100;
            var run = new CleanupRun(save, 10);
            Assert.IsFalse(run.AutoUpgrades);
            Assert.IsTrue(run.TryBuyResearch(ResearchKind.AutoUpgrade));
            Assert.IsTrue(run.AutoUpgrades);
        }

        private static List<CleanupWeapon> DrawAll(int parts, out CleanupRun run)
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.parts = parts;
            save.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            run = new CleanupRun(save, 10);
            var drawn = new List<CleanupWeapon>();
            CleanupWeapon weapon;
            while ((weapon = run.TryDraw()) != CleanupWeapon.Laser)
                drawn.Add(weapon);
            return drawn;
        }

        [Test]
        public void DrawsGiveThreeWeaponsCheaplyThenRepeatBySeed()
        {
            // 처음 세 번은 부품 1개로 새 무기(3), 그 뒤로는 5씩(12-14 개정).
            List<CleanupWeapon> drawn = DrawAll(3 + 5 * 4, out CleanupRun run);
            Assert.AreEqual(7, drawn.Count);
            Assert.AreEqual(3, drawn.Take(3).Distinct().Count(), "처음 세 번에 서로 다른 새 무기가 나오지 않았다.");
            Assert.AreEqual(0, run.Parts);
            Assert.AreEqual(drawn[0], run.WeaponAt(1), "첫 무기를 빈 슬롯에 장착하지 않았다.");
            Assert.AreEqual(drawn[1], run.WeaponAt(2));
            CollectionAssert.AreEqual(drawn, DrawAll(3 + 5 * 4, out _), "같은 시드에서 뽑기 결과가 다르다.");
        }

        [Test]
        public void MergeTurnsPairsIntoNextLevel()
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.ownedWeapons = 1 << (int)CleanupWeapon.Chain;
            save.auxiliary = new[] { CleanupWeapon.Chain, CleanupWeapon.Laser };
            save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            save.weaponCopies[((int)CleanupWeapon.Chain - 1) * CleanupCombat.LevelCount] = 5;
            var run = new CleanupRun(save, 10);
            Assert.AreEqual(0, run.LevelOf(CleanupWeapon.Chain));
            Assert.AreEqual(2, run.MergeableCount);
            // Lv.1 5개 → Lv.1 1개 + Lv.2 2개 → Lv.2 0개 + Lv.3 1개.
            Assert.AreEqual(3, run.MergeAll());
            Assert.AreEqual(1, run.Copies(CleanupWeapon.Chain, 0));
            Assert.AreEqual(0, run.Copies(CleanupWeapon.Chain, 1));
            Assert.AreEqual(1, run.Copies(CleanupWeapon.Chain, 2));
            Assert.AreEqual(2, run.LevelOf(CleanupWeapon.Chain));
            Assert.AreEqual(0, run.MergeAll());
        }
    }
}
