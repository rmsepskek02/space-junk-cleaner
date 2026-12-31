using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>떠돌이 행성(18챕터)과 어둠 보스(12-27).</summary>
    internal sealed class RoguePlanetTests
    {
        private const int Boss = 90;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight) Open(int scope = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.NightScope] = scope;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid));
        }

        private static List<Vector2Int> Lamps(CleanupGrid grid) =>
            CleanupBoss.AttackRing(grid).Where(c => grid.SpecialAt(c) == DebrisSpecial.Lamp).Distinct().ToList();

        private static void Break(CleanupGrid grid, Vector2Int cell) =>
            Assert.IsTrue(grid.TryHit(cell, double.MaxValue, out _, out _, out _));

        // 공격 자리를 비운다(보스전은 로봇이 둘레를 치운 뒤 시작한다).
        private static void ClearRing(CleanupGrid grid)
        {
            foreach (Vector2Int cell in CleanupBoss.AttackRing(grid).Distinct().ToList())
                if (!grid.IsEmpty(cell))
                    Break(grid, cell);
        }

        [TestCase(0, 0.3d, 1d)]
        [TestCase(1, 0.45d, 0.75d)]
        [TestCase(2, 0.6d, 0.5d)]
        public void DarkUntilEveryLampIsBroken(int scope, double scale, double lampHealth)
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open(scope);
            ClearRing(grid);
            Assert.AreEqual(CleanupBoss.DuskFirst, fight.NextEvent, 1e-9);
            Assert.AreEqual(1d, fight.DamageScale(1d), 1e-9);
            Assert.IsFalse(fight.LightHit(grid, 1d), "아직 어둡지 않다.");
            CleanupBossFight.Changes changes = fight.Advance(grid, CleanupBoss.DuskFirst, None);
            Assert.IsTrue(changes.Darkened);
            Assert.AreEqual(CleanupBoss.DuskLamps, changes.Added.Count);
            CollectionAssert.AreEquivalent(changes.Added, Lamps(grid));
            double heavy = CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Heavy, new StageInfo(Boss)).Health;
            foreach (Vector2Int lamp in changes.Added)
                Assert.AreEqual(heavy * lampHealth, grid.DebrisCells.Single(e => e.Key == lamp).Value.Health, heavy * 1e-9);
            Assert.IsTrue(double.IsPositiveInfinity(fight.NextEvent), "어두운 동안 또 어두워지지 않는다.");
            for (int left = CleanupBoss.DuskLamps; left > 0; left--)
            {
                Assert.AreEqual(left, fight.LampsLeft(grid));
                Assert.AreEqual(scale, fight.DamageScale(7d), 1e-9);
                Assert.IsFalse(fight.LightHit(grid, 7d));
                Break(grid, Lamps(grid)[0]);
            }
            Assert.IsTrue(fight.LightHit(grid, 9d));
            Assert.IsFalse(fight.LightHit(grid, 9.5d), "한 번만 알린다.");
            Assert.AreEqual(1d, fight.DamageScale(9.5d), 1e-9);
            Assert.AreEqual(9d + CleanupBoss.DuskRest, fight.NextEvent, 1e-9, "밝아진 때부터 쉰다.");
            Assert.IsTrue(fight.Advance(grid, fight.NextEvent, None).Darkened);
            Assert.AreEqual(CleanupBoss.DuskLamps, fight.LampsLeft(grid));
        }

        [Test]
        public void DarknessIsSkippedWhenNoLampFits()
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open();
            ClearRing(grid);
            // 로봇이 막은 칸으로 공격 자리를 모두 채운 것과 같다.
            var blocked = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            Assert.IsFalse(fight.Advance(grid, CleanupBoss.DuskFirst, blocked).Darkened);
            Assert.IsFalse(fight.Dark, "밝힐 방법이 없는 어둠이 생겼다.");
            Assert.AreEqual(CleanupBoss.DuskFirst + CleanupBoss.DuskRest, fight.NextEvent, 1e-9);
            // 남은 자리가 둘이면 하나를 비워 두고 하나만 놓는다.
            List<Vector2Int> ring = CleanupBoss.AttackRing(grid).Distinct().ToList();
            foreach (Vector2Int cell in ring.Skip(2))
                grid.Add(cell, CleanupBalance.DebrisKind.Light, 1d, 1d);
            Assert.IsTrue(fight.Advance(grid, fight.NextEvent, None).Darkened);
            Assert.AreEqual(1, fight.LampsLeft(grid));
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int) Settle()
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Boss);
                var run = new CleanupRun(data, grid.Remaining);
                Vector2Int cell = run.Info.StartCell;
                CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, new List<Vector2Int>(), ref cell, wins ? 90d : 300d);
                return (run.Stage, run.CreditedScrap, result.Debris, result.BossKills, result.BossFails);
            }
            var first = Settle();
            Assert.AreEqual(first, Settle());
            if (wins)
                Assert.IsTrue(first.Item4 >= 1 && first.Item5 == 0);
            else
                Assert.GreaterOrEqual(first.Item5, 1);
        }

        [Test]
        public void ScopeOpensHere()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.NightScope));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.NightScope));
            Assert.AreEqual(BossKind.Darkness, CleanupResearch.WeaknessPattern(ResearchKind.NightScope));
            StringAssert.StartsWith("어둠:", run.MeetBossPatterns());
            Assert.AreEqual("어두울 때 피해 30 → 45%, 등불 체력 100 → 75%", new CleanupResearch().EffectText(ResearchKind.NightScope));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.LaserOff, 18));
        }

        [Test]
        public void SmallDebrisHereCountsAsItsOwnKind()
        {
            CleanupRun run = TestRuns.Run(86);
            var cell = new Vector2Int(3, 7);
            foreach ((CleanupBalance.DebrisKind kind, string name) in new[] { (CleanupBalance.DebrisKind.Light, "Small"), (CleanupBalance.DebrisKind.Metal, "Metal") })
            {
                string id = $"place.Debris_Alien{name}_0{CleanupArt.VariantOf(cell, 2) + 1}";
                Assert.AreEqual(0, run.DebrisCounts.Count(id));
                run.DebrisCounts.NoteCleared(run, new CleanupGrid.Debris(kind, 1d, 1d, cell, false, false, false));
                Assert.AreEqual(1, run.DebrisCounts.Count(id));
            }
        }
    }
}
