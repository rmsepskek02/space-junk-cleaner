using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>바너드별(22챕터)과 두꺼운 문 보스(12-29).</summary>
    internal sealed class BarnardTests
    {
        private const int Boss = 110;

        private static (CleanupGrid Grid, CleanupBossFight Fight) Open(int key = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.MasterKey] = key;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            var fight = new CleanupBossFight(run.Info, run.Research, grid);
            fight.Prepare(grid, run.Info.StartCell);
            return (grid, fight);
        }

        private static double Lost(CleanupGrid grid, double ratio)
        {
            double before = grid.BossHealth;
            grid.TryHit(grid.BossCenter, grid.BossMaxHealth * ratio, out _, out _, out _);
            return (before - grid.BossHealth) / grid.BossMaxHealth;
        }

        [TestCase(0, 1d)]
        [TestCase(1, 0.7d)]
        [TestCase(2, 0.4d)]
        public void DoorTakesTheSameAmountFromEveryHit(int key, double left)
        {
            (CleanupGrid grid, _) = Open(key);
            double cut = CleanupBoss.DoorCut * left;
            Assert.AreEqual(cut, grid.BossArmor / grid.BossMaxHealth, 1e-9);
            Assert.AreEqual(9d * cut, Lost(grid, 10d * cut), 1e-9, "센 공격은 거의 그대로");
            Assert.AreEqual(0, grid.BossGlances);
            Assert.AreEqual(0.5d * cut, Lost(grid, 1.5d * cut), 1e-9);
            Assert.AreEqual(1, grid.BossGlances, "절반도 못 들어가면 튕긴 것으로 센다.");
            Assert.AreEqual(0.05d * cut, Lost(grid, 0.5d * cut), 1e-9, "아무리 약해도 10%는 들어간다.");
        }

        [Test]
        public void DoorOnlyGuardsTheBoss()
        {
            (CleanupGrid grid, _) = Open();
            Vector2Int cell = grid.DebrisCells.First(e => !e.Value.IsBoss).Key;
            grid.TryGetDebris(cell, out CleanupGrid.Debris debris);
            double before = debris.Health;
            grid.TryHit(cell, before * 0.5d, out _, out _, out _);
            Assert.AreEqual(before * 0.5d, debris.Health, before * 1e-9);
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
        public void KeyOpensHereAndThePostcardIsWritten()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.MasterKey));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.MasterKey));
            Assert.AreEqual(BossKind.ThickDoor, CleanupResearch.WeaknessPattern(ResearchKind.MasterKey));
            StringAssert.StartsWith("문이 막는 피해", new CleanupResearch().EffectText(ResearchKind.MasterKey));
            StringAssert.StartsWith("두꺼운 문:", run.MeetBossPatterns());
            Assert.AreEqual("하룻밤만 묵고 가요. 짐이 또 늘었어요.", CleanupJourney.Letter(22));
        }
    }
}
