using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>시리우스(24챕터)와 눈부심 보스(12-29).</summary>
    internal sealed class SiriusTests
    {
        private const int Boss = 120;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) Open(int shades = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.Sunglasses] = shades;
            CleanupGrid grid = CleanupStage.Build(Boss);
            foreach (Vector2Int cell in new List<Vector2Int>(System.Linq.Enumerable.Select(grid.DebrisCells, e => e.Key)))
                if (!grid.IsBoss(cell))
                    grid.RemoveRestoredDebris(cell);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), run);
        }

        private static double Away(CleanupGrid grid, Vector2Int cell)
        {
            Vector2Int offset = cell - grid.BossCenter;
            return new Vector2(Mathf.Max(0, Mathf.Abs(offset.x) - 1), Mathf.Max(0, Mathf.Abs(offset.y) - 1)).magnitude;
        }

        [Test]
        public void GlareComesAtSevenThenEveryTenSeconds()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            foreach ((double t, bool on) in new[] { (0d, false), (6.9d, false), (7d, true), (10.9d, true), (11d, false), (16.9d, false), (17d, true), (21d, false), (57.5d, true) })
            {
                Assert.AreEqual(on, fight.Glaring(t), t.ToString());
                Assert.AreEqual(on ? 1.5d : 1d, fight.DamageScale(t), 1e-9, t.ToString());
            }
            Assert.AreEqual(0d, fight.GlareWarning(5.9d), 1e-9);
            Assert.AreEqual(0.5d, fight.GlareWarning(6.5d), 1e-9);
            Assert.AreEqual(0d, fight.GlareWarning(8d), 1e-9);
            foreach (double at in new[] { 7d, 11d, 17d, 21d })
            {
                Assert.AreEqual(at, fight.NextEvent, 1e-9);
                Assert.IsTrue(fight.Advance(grid, at, None).GlareTurned);
            }
        }

        [TestCase(0, 4)]
        [TestCase(1, 3)]
        [TestCase(2, 2)]
        public void RobotStepsBackAndReturns(int shades, int cells)
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open(shades);
            Vector2Int near = grid.BossCenter + Vector2Int.down * 2;
            Assert.IsFalse(fight.WantsMove(grid, near, 6d));
            Assert.IsTrue(fight.WantsMove(grid, near, 7d));
            var path = new Queue<Vector2Int>();
            fight.Guide(grid, near, path, 7d);
            Assert.Greater(path.Count, 0);
            Vector2Int far = near;
            while (path.Count > 0)
                far = path.Dequeue();
            Assert.That(Away(grid, far), Is.GreaterThan(cells - 1d).And.LessThanOrEqualTo(cells));
            Assert.IsFalse(fight.WantsMove(grid, far, 8d));
            Assert.IsTrue(grid.TryFindTarget(far, path, out _));
            fight.Guide(grid, far, path, 8d);
            Assert.AreEqual(0, path.Count, "제자리면 다가가지 않는다.");
            Assert.IsTrue(fight.WantsMove(grid, far, 11d), "빛이 꺼지면 다시 다가간다.");
        }

        [TestCase(CleanupWeapon.Missile, 0, true)]
        [TestCase(CleanupWeapon.Drone, 0, true)]
        [TestCase(CleanupWeapon.Twin, 0, false)]
        [TestCase(CleanupWeapon.Twin, 1, true)]
        [TestCase(CleanupWeapon.Cutter, 1, false)]
        public void OnlyFarWeaponsReach(CleanupWeapon weapon, int shades, bool reaches)
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open(shades);
            CleanupSaveData data = TestRuns.Save(Boss);
            data.ownedWeapons = 1 << (int)weapon;
            data.auxiliary = new[] { weapon, CleanupWeapon.Laser };
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.weaponCopies[((int)weapon - 1) * CleanupCombat.LevelCount] = 1;
            data.research[(int)ResearchKind.Sunglasses] = shades;
            var run = new CleanupRun(data, grid.Remaining);
            var path = new Queue<Vector2Int>();
            Vector2Int cell = grid.BossCenter + Vector2Int.down * 2;
            fight.Guide(grid, cell, path, 7d);
            while (path.Count > 0)
                cell = path.Dequeue();
            var shots = new CleanupShots { FarOnly = true };
            shots.Begin(0d, 0d);
            shots.FireDue(0d, grid, run, new List<Vector2Int>(), cell, grid.BossCenter + Vector2Int.down);
            Assert.AreEqual(reaches, grid.BossDamageTaken > 0d);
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
        public void LaserOnlyRobotComesBackAfterEachGlare()
        {
            // 보조 무기가 없으면 빛나는 동안 쏠 것이 없다. 그 때문에 바로 진 것으로 끝나면 안 된다.
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * 4d);
            CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 15, 10, 0 }, research: research);
            data.autoDraw = data.autoMerge = false;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 120d);
            while (!session.Step(double.PositiveInfinity)) { }
            Assert.AreEqual(0, session.Result.BossFails);
            Assert.GreaterOrEqual(session.Result.BossKills, 1);
        }

        [Test]
        public void SunglassesOpenHereAndThePostcardIsWritten()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.Sunglasses));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Sunglasses));
            Assert.AreEqual(BossKind.Glare, CleanupResearch.WeaknessPattern(ResearchKind.Sunglasses));
            StringAssert.StartsWith("눈부실 때 물러나는 거리", new CleanupResearch().EffectText(ResearchKind.Sunglasses));
            StringAssert.StartsWith("눈부심:", run.MeetBossPatterns());
            Assert.AreEqual("너무 밝아 잠을 못 자요. 무거운 짐은 두고 가요.", CleanupJourney.Letter(24));
        }
    }
}
