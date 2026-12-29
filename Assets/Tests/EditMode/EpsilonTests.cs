using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>에리다누스자리 엡실론(25챕터, 여정의 끝)과 먼지 띠 보스(12-29).</summary>
    internal sealed class EpsilonTests
    {
        private const int Boss = 125;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight) Open(int duster = 0, int analysis = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.Duster] = duster;
            data.research[(int)ResearchKind.BossTime] = analysis;
            CleanupGrid grid = CleanupStage.Build(Boss);
            foreach (Vector2Int cell in grid.DebrisCells.Select(e => e.Key).ToArray())
                if (!grid.IsBoss(cell))
                    grid.RemoveRestoredDebris(cell);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid));
        }

        [TestCase(0, 1.5d)]
        [TestCase(1, 1.8d)]
        [TestCase(2, 2.1d)]
        public void ClearedDustAddsTime(int duster, double each)
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open(duster);
            Assert.AreEqual(40d, fight.TimeLimit, 1e-9);
            Assert.AreEqual(5d, fight.NextEvent, 1e-9);
            CleanupBossFight.Changes changes = fight.Advance(grid, 5d, None);
            Assert.IsTrue(changes.Dusted);
            Assert.AreEqual(3, changes.Added.Count);
            Assert.AreEqual(3, fight.DustsLeft);
            Assert.AreEqual(0d, fight.DustHit(grid));
            foreach (Vector2Int dust in changes.Added)
            {
                Assert.IsTrue(grid.TryGetDebris(dust, out CleanupGrid.Debris debris));
                Assert.AreEqual(CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Light, new StageInfo(Boss)).Health, debris.MaxHealth);
            }
            grid.TryHit(changes.Added[0], 1e300d, out _, out _, out _);
            grid.TryHit(changes.Added[2], 1e300d, out _, out _, out _);
            var cleared = new List<Vector2Int>();
            Assert.AreEqual(2d * each, fight.DustHit(grid, cleared), 1e-9);
            CollectionAssert.AreEquivalent(new[] { changes.Added[0], changes.Added[2] }, cleared);
            Assert.AreEqual(40d + 2d * each, fight.TimeLimit, 1e-9);
            Assert.AreEqual(40d, fight.StartLimit, 1e-9);
            Assert.AreEqual(0d, fight.DustHit(grid), "한 번만 는다.");
        }

        [TestCase(0, 80d)]
        [TestCase(1, 88d)]
        [TestCase(2, 96d)]
        public void TimeStopsGrowingAndDustDoesNotFloodTheField(int duster, double longest)
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open(duster);
            for (double t = 5d; t < fight.TimeLimit; t += 5d)
            {
                foreach (Vector2Int dust in fight.Advance(grid, t, None).Added)
                    grid.TryHit(dust, 1e300d, out _, out _, out _);
                fight.DustHit(grid);
                Assert.LessOrEqual(fight.TimeLimit, longest);
            }
            Assert.AreEqual(longest, fight.TimeLimit, 1e-9);

            (grid, fight) = Open();
            for (double t = 5d; t < 40d; t += 5d)
                fight.Advance(grid, t, None);
            Assert.AreEqual(CleanupBoss.DustMost, fight.DustsLeft);
            Assert.AreEqual(40d, fight.TimeLimit, "못 치우면 40초 그대로다.");
        }

        [Test]
        public void BossAnalysisStillAddsTime()
        {
            (_, CleanupBossFight plain) = Open();
            (_, CleanupBossFight longer) = Open(analysis: 1);
            Assert.AreEqual(CleanupResearch.BossTimePerLevel, longer.TimeLimit - plain.TimeLimit, 1e-6);
        }

        [Test]
        public void JourneyEndsHere()
        {
            Assert.AreEqual(CleanupJourney.NewHomeChapter, CleanupJourney.FinalChapter);
            Assert.IsNull(CleanupJourney.NextDestination);
            var info = new StageInfo(Boss);
            Assert.AreEqual("에리다누스자리 엡실론", info.ChapterName);
            Assert.AreEqual("엡실론", info.ShortName);
            Assert.AreEqual("시리우스", new StageInfo(Boss - 5).ShortName, "짧은 이름이 없으면 이름 그대로.");
            CleanupChapter last = CleanupChapter.Find(25, CleanupChapter.LatestLayout(25));
            Assert.IsTrue(last.EndingBackdrop);
            Assert.IsTrue(last.LetterArt);
            Assert.AreEqual("이번에는 처음부터 치우면서 살아 볼게요.", CleanupJourney.Letter(25));
            Assert.AreEqual(25, CleanupAchievements.All.Single(a => a.Honor == "새 주소를 찾은 로봇").Target);
            Assert.IsFalse(CleanupChallenge.Fits(ChallengeRule.HalfTime, 25));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.LaserOff, 25));
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int, int) Settle(double budget)
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Boss);
                var run = new CleanupRun(data, grid.Remaining);
                var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, wins ? 90d : 300d);
                while (!session.Step(budget)) { }
                return (run.Stage, run.CreditedScrap, session.Result.Debris, session.Result.BossKills, session.Result.BossFails, run.TotalDebris);
            }
            var first = Settle(double.PositiveInfinity);
            Assert.AreEqual(first, Settle(double.PositiveInfinity));
            Assert.AreEqual(first, Settle(0.05d), "잘게 나눠 계산해도 같다.");
            if (wins)
                Assert.IsTrue(first.Item4 >= 1 && first.Item5 == 0, first.ToString());
            else
                Assert.GreaterOrEqual(first.Item5, 1);
        }

        [Test]
        public void DusterOpensHere()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.Duster));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Duster));
            Assert.AreEqual(BossKind.DustBelt, CleanupResearch.WeaknessPattern(ResearchKind.Duster));
            StringAssert.StartsWith("먼지마다 +1.5", new CleanupResearch().EffectText(ResearchKind.Duster));
            StringAssert.StartsWith("먼지 띠:", run.MeetBossPatterns());
        }
    }
}
