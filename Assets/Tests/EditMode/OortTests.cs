using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오르트 구름(17챕터)과 얼음 껍질 보스(12-27).</summary>
    internal sealed class OortTests
    {
        private const int Boss = 85;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight) Open(int breaker = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.IceBreaker] = breaker;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid));
        }

        private static void Equip(CleanupSaveData data, IReadOnlyList<CleanupWeapon> weapons)
        {
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            for (int i = 0; i < weapons.Count; i++)
            {
                data.weaponCopies[CleanupCombat.LevelCount * ((int)weapons[i] - 1)] = 1;
                data.auxiliary[i] = weapons[i];
            }
        }

        [TestCase(0, 20)]
        [TestCase(1, 16)]
        [TestCase(2, 12)]
        public void ShellTakesOneLayerPerHitWhateverTheDamage(int breaker, int layers)
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open(breaker);
            Assert.AreEqual(CleanupBoss.ShellFirst, fight.NextEvent, 1e-9);
            Assert.IsFalse(fight.ShellHit(grid, 1d), "아직 껍질이 없다.");
            Assert.IsTrue(fight.Advance(grid, CleanupBoss.ShellFirst, None).Shelled);
            Assert.AreEqual(layers, grid.BossShell);
            Assert.IsTrue(double.IsPositiveInfinity(fight.NextEvent), "벗기는 동안 새로 두르지 않는다.");
            double health = grid.BossHealth;
            for (int hit = 0; hit < layers; hit++)
            {
                Assert.IsFalse(fight.ShellHit(grid, 6d));
                Assert.IsFalse(grid.TryHit(grid.BossCenter, hit % 2 == 0 ? double.MaxValue : 1d, out _, out _, out _));
                Assert.AreEqual(layers - hit - 1, grid.BossShell);
            }
            Assert.AreEqual(health, grid.BossHealth);
            Assert.IsTrue(fight.ShellHit(grid, 9d));
            Assert.IsFalse(fight.ShellHit(grid, 9.5d), "한 번만 알린다.");
            Assert.AreEqual(9d + CleanupBoss.ShellRest, fight.NextEvent, 1e-9, "다 벗긴 때부터 쉰다.");
            grid.TryHit(grid.BossCenter, 1d, out _, out _, out _);
            Assert.Less(grid.BossHealth, health);
            Assert.IsTrue(fight.Advance(grid, fight.NextEvent, None).Shelled);
            Assert.AreEqual(layers, grid.BossShell);
        }

        [Test]
        public void ShellLeavesDebrisAndChillAlone()
        {
            (CleanupGrid grid, CleanupBossFight fight) = Open();
            fight.Advance(grid, CleanupBoss.ShellFirst, None);
            grid.Chill(grid.BossCenter, 0.5d);
            grid.TryHit(grid.BossCenter, 1d, out _, out _, out _);
            Assert.IsTrue(grid.IsChilled(grid.BossCenter), "껍질을 때렸는데 서리가 녹았다.");
            Vector2Int debris = grid.DebrisCells.First(e => !e.Value.IsBoss).Key;
            Assert.IsTrue(grid.TryHit(debris, double.MaxValue, out _, out _, out _));
            Assert.AreEqual(CleanupBoss.ShellLayers - 1, grid.BossShell);
        }

        [Test]
        public void SlowLaserStillGetsTimeToHit()
        {
            // 공격 속도 강화가 없는 기본 레이저 하나로 60초 동안 피해를 줄 수 있는 시간이 3분의 1을 넘는다.
            (CleanupGrid grid, CleanupBossFight fight) = Open();
            double open = 0d;
            const double shot = 0.66d;
            for (double t = 0d; t < CleanupBoss.TimeLimit; t += shot)
            {
                fight.Advance(grid, t, None);
                if (grid.BossShell == 0)
                    open += shot;
                grid.TryHit(grid.BossCenter, 1e-6d, out _, out _, out _);
                fight.ShellHit(grid, t);
            }
            Assert.Greater(open, 20d);
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int) Settle()
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                Equip(data, new[] { CleanupWeapon.Focused });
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
        public void BreakerOpensHereAndLaserFailureIsNotDrawn()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.IceBreaker));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.IceBreaker));
            Assert.AreEqual(BossKind.IceShell, CleanupResearch.WeaknessPattern(ResearchKind.IceBreaker));
            Assert.AreEqual(51, new CleanupResearch().Cost(ResearchKind.IceBreaker));
            Assert.AreEqual("혜성 핵 껍질 20 → 16겹", new CleanupResearch().EffectText(ResearchKind.IceBreaker));
            StringAssert.StartsWith("얼음 껍질:", run.MeetBossPatterns());
            Assert.IsFalse(CleanupChallenge.Fits(ChallengeRule.LaserOff, 17));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.HalfTime, 17));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.LaserOff, 16));
            Achievement last = CleanupAchievements.All.Single(a => a.Honor == "태양계 끝을 본 로봇");
            Assert.AreEqual((17L, 16L), (last.Target, last.Progress(TestRuns.Run(80))));
            Assert.AreEqual(17L, last.Progress(TestRuns.Run(81)));
        }
    }
}
