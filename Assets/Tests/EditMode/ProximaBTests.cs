using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>프록시마 b(20챕터)와 새벽 보스(12-29).</summary>
    internal sealed class ProximaBTests
    {
        private const int Boss = 100;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) Open(int compass = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.DawnCompass] = compass;
            CleanupGrid grid = CleanupStage.Build(Boss);
            foreach (Vector2Int cell in grid.DebrisCells.Where(e => !e.Value.IsBoss).Select(e => e.Key).ToArray())
                grid.RemoveRestoredDebris(cell);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), run);
        }

        [Test]
        public void DayGoesAroundTheBossClockwise()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            Assert.AreEqual(0, fight.DaySide(0d));
            Assert.AreEqual(0, fight.DaySide(2.49d));
            for (int turn = 1; turn <= 23; turn++)
            {
                double at = turn * 2.5d;
                Assert.AreEqual(at, fight.NextEvent, 1e-9);
                Assert.IsTrue(fight.Advance(grid, at, None).DayTurned);
                Assert.AreEqual(turn % 4, fight.DaySide(at));
            }
            CollectionAssert.AreEqual(new[] { Vector2Int.down, Vector2Int.left, Vector2Int.up, Vector2Int.right }, CleanupBoss.DaySides);
        }

        [TestCase(0, 1d)]
        [TestCase(1, 1.25d)]
        [TestCase(2, 1.5d)]
        public void DamageDependsOnWhereTheRobotStands(int compass, double dawn)
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open(compass);
            fight.NoteRobot(grid, grid.BossCenter + Vector2Int.down * 2);
            Assert.AreEqual(2d, fight.DamageScale(0d), 1e-9);
            Assert.AreEqual(2d, fight.DamageScale(dawn - 0.01d), 1e-9);
            Assert.AreEqual(1d, fight.DamageScale(dawn), 1e-9);
            Assert.AreEqual(0.3d, fight.DamageScale(2.5d), 1e-9, "낮이 넘어간 쪽은 밤이다.");
            fight.NoteRobot(grid, grid.BossCenter + Vector2Int.left * 2);
            Assert.AreEqual(2d, fight.DamageScale(2.5d), 1e-9);
            fight.NoteRobot(grid, grid.BossCenter + new Vector2Int(-2, -2));
            Assert.AreEqual(0.3d, fight.DamageScale(2.5d), 1e-9, "모서리는 어느 쪽도 아니다.");
        }

        [Test]
        public void RobotWalksFourCellsToTheNewDaySide()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            var path = new Queue<Vector2Int>();
            Vector2Int cell = grid.BossCenter + Vector2Int.down * 2;
            Assert.IsFalse(fight.WantsMove(grid, cell, 2.4d));
            for (int turn = 1; turn <= 8; turn++)
            {
                double at = turn * 2.5d;
                Assert.IsTrue(fight.WantsMove(grid, cell, at));
                path.Clear();
                fight.Guide(grid, cell, path, at);
                Assert.AreEqual(4, path.Count);
                foreach (Vector2Int step in path)
                {
                    Assert.AreEqual(1, Mathf.Abs(step.x - cell.x) + Mathf.Abs(step.y - cell.y));
                    Assert.IsTrue(grid.IsEmpty(step));
                    cell = step;
                }
                Assert.AreEqual(grid.BossCenter + CleanupBoss.DaySides[turn % 4] * 2, cell);
                Assert.IsFalse(fight.WantsMove(grid, cell, at));
            }
        }

        /// <summary>낮인 쪽이 막혀 있으면 그 자리에서 쏜다(30%). 끝없이 길을 찾지 않는다.</summary>
        [Test]
        public void BlockedSideKeepsTheRobotFiring()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            for (int y = -1; y <= 1; y++)
                grid.Block(grid.BossCenter + new Vector2Int(-2, y));
            Vector2Int cell = grid.BossCenter + Vector2Int.down * 2;
            var path = new Queue<Vector2Int>();
            Assert.IsTrue(fight.WantsMove(grid, cell, 2.5d));
            fight.Guide(grid, cell, path, 2.5d);
            Assert.AreEqual(0, path.Count);
            Assert.IsFalse(fight.WantsMove(grid, cell, 2.6d));
            Assert.IsTrue(fight.WantsMove(grid, cell, 5d), "다음 차례에는 다시 찾는다.");
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Boss).HealthMultiplier * strength);
            (int, double, long, int, int) Settle(double budget)
            {
                CleanupSaveData data = TestRuns.Save(Boss, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Boss);
                var run = new CleanupRun(data, grid.Remaining);
                var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, wins ? 90d : 300d);
                while (!session.Step(budget)) { }
                return (run.Stage, run.CreditedScrap, session.Result.Debris, session.Result.BossKills, session.Result.BossFails);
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
        public void CompassOpensHereAndTheLetterIsWritten()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.DawnCompass));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.DawnCompass));
            Assert.AreEqual(BossKind.Dawn, CleanupResearch.WeaknessPattern(ResearchKind.DawnCompass));
            Assert.AreEqual("새벽(피해 2배) 1 → 1.25초", new CleanupResearch().EffectText(ResearchKind.DawnCompass));
            StringAssert.StartsWith("새벽:", run.MeetBossPatterns());
            StringAssert.Contains("같이 치울래요?", CleanupJourney.Letter(20));
            Assert.IsNull(CleanupJourney.Letter(18));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.LaserOff, 20));
        }
    }
}
