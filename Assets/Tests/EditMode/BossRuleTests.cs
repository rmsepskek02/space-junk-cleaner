using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보스 3종 규칙(폐위성 파편, 정거장 보호막, 화물선 드론)과 제한 시간 연구.</summary>
    internal sealed class BossRuleTests
    {
        [TestCase(5, BossKind.Satellite, "폭주 폐위성")]
        [TestCase(10, BossKind.Station, "고장 난 정거장 모듈")]
        [TestCase(15, BossKind.Cargo, "화물선 잔해")]
        public void EarthBossesRotateByChapter(int stage, BossKind kind, string name)
        {
            var info = new StageInfo(stage);
            Assert.IsTrue(info.IsBossStage);
            Assert.AreEqual(kind, CleanupBoss.Kind(info));
            Assert.AreEqual(name, CleanupBoss.Name(info));
        }

        [Test]
        public void LandingTimesFollowEachBossPeriod()
        {
            CollectionAssert.AreEqual(new[] { 7f, 13f, 19f }, Enumerable.Range(1, 3).Select(k => CleanupBoss.LandingTime(BossKind.Satellite, k)));
            CollectionAssert.AreEqual(new[] { 8f, 15f, 22f }, Enumerable.Range(1, 3).Select(k => CleanupBoss.LandingTime(BossKind.Cargo, k)));
            Assert.IsTrue(float.IsPositiveInfinity(CleanupBoss.LandingTime(BossKind.Station, 1)));
        }

        [TestCase(5.4, false)]
        [TestCase(5.5, true)]
        [TestCase(7.9, true)]
        [TestCase(8.0, false)]
        [TestCase(13.5, true)]
        [TestCase(-1.0, false)]
        public void StationShieldCoversLastTwoAndHalfSecondsOfEachPeriod(double t, bool up)
        {
            Assert.AreEqual(up, CleanupBoss.ShieldUp(BossKind.Station, t));
            Assert.IsFalse(CleanupBoss.ShieldUp(BossKind.Satellite, t));
            Assert.AreEqual(up ? 0.2d : 1d, CleanupBoss.DamageScale(BossKind.Station, t, 0.2d), 1e-12);
        }

        [Test]
        public void WeaknessResearchChangesBossEffects()
        {
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.ShieldBreak] = 1;
            research[(int)ResearchKind.DroneJam] = 1;
            research[(int)ResearchKind.FragmentGuard] = 1;
            research[(int)ResearchKind.BossTime] = 2;
            CleanupRun run = TestRuns.Run(10, research: research);
            Assert.AreEqual(0.4d, run.Research.ShieldDamageScale, 1e-12);
            Assert.AreEqual(0.7d, run.Research.DroneHealScale, 1e-12);
            Assert.AreEqual(1, run.Research.FragmentReduction);
            Assert.AreEqual(70f, run.Research.BossTimeLimit);
            Assert.AreEqual(60f, TestRuns.Run(10).Research.BossTimeLimit);
        }

        [Test]
        public void BossHealthIsScaledPerKind()
        {
            double Ratio(int stage) => CleanupStage.BossStats(new StageInfo(stage)).Health /
                CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, new StageInfo(stage)).Health;
            Assert.AreEqual(20d, Ratio(5), 0.01d);
            Assert.AreEqual(16d, Ratio(10), 0.01d);
            Assert.AreEqual(17d, Ratio(15), 0.01d);
        }

        [Test]
        public void SatelliteDropsTwoOrThreeLightOrMetalFragments()
        {
            var info = new StageInfo(5);
            var counts = new HashSet<int>();
            for (int seed = 0; seed < 200; seed++)
            {
                CleanupGrid grid = CleanupStage.Build(5);
                var forbidden = new HashSet<Vector2Int> { CleanupBoss.AttackRing(grid).First(grid.IsEmpty) };
                var picks = CleanupBoss.PickVolley(info, grid, forbidden, new System.Random(seed));
                counts.Add(picks.Count);
                foreach ((Vector2Int cell, CleanupBalance.DebrisKind kind) in picks)
                {
                    Assert.IsFalse(forbidden.Contains(cell));
                    Assert.That(kind, Is.EqualTo(CleanupBalance.DebrisKind.Light).Or.EqualTo(CleanupBalance.DebrisKind.Metal));
                }
                CleanupBoss.Land(BossKind.Satellite, grid, info, picks, forbidden);
                Assert.GreaterOrEqual(CleanupBoss.AttackRing(grid).Count(grid.IsEmpty), 1);
                // 파편 방호 1레벨이면 하나 줄어든다(같은 난수 순서).
                CleanupGrid guarded = CleanupStage.Build(5);
                Assert.AreEqual(picks.Count - 1, CleanupBoss.PickVolley(info, guarded, forbidden, new System.Random(seed), 1).Count);
            }
            CollectionAssert.AreEquivalent(new[] { 2, 3 }, counts);
        }

        [Test]
        public void CargoDropsTwoDronesUpToFourAndTheyHeal()
        {
            var info = new StageInfo(15);
            CleanupGrid grid = CleanupStage.Build(15);
            var forbidden = new HashSet<Vector2Int>();
            var random = new System.Random(1);
            var landedCounts = new List<int>();
            for (int volley = 0; volley < 3; volley++)
            {
                var picks = CleanupBoss.PickVolley(info, grid, forbidden, random);
                Assert.IsTrue(picks.All(p => p.Kind == CleanupBalance.DebrisKind.Light));
                landedCounts.Add(CleanupBoss.Land(BossKind.Cargo, grid, info, picks, forbidden).Count);
            }
            CollectionAssert.AreEqual(new[] { 2, 2, 0 }, landedCounts, "드론은 한 번에 2개, 최대 4개다.");
            Assert.AreEqual(CleanupBoss.MaxDrones, grid.DroneCount);
            Assert.AreEqual(grid.BossMaxHealth * 0.005d * 4 * 0.7d, CleanupBoss.HealRate(grid, 0.7d), 1e-9);

            grid.BossDamageScale = 1d;
            Vector2Int bossCell = grid.BossCenter;
            grid.TryHit(bossCell, grid.BossMaxHealth * 0.5d, out _, out _, out _);
            double damaged = grid.BossHealth;
            grid.HealBoss(CleanupBoss.HealRate(grid, 1d) * 10d);
            Assert.AreEqual(damaged + grid.BossMaxHealth * 0.005d * 4 * 10d, grid.BossHealth, 1e-6);
            grid.HealBoss(grid.BossMaxHealth);
            Assert.AreEqual(grid.BossMaxHealth, grid.BossHealth, 1e-9, "최대 체력을 넘어 회복했다.");
        }
    }
}
