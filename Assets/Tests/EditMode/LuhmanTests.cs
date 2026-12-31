using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>루만 16(23챕터)과 구름 옷 보스(12-29).</summary>
    internal sealed class LuhmanTests
    {
        private const int Boss = 115;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupShots Shots) Open(int pinwheel = 0)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.Pinwheel] = pinwheel;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), new CleanupShots());
        }

        [Test]
        public void CloudFollowsTheWeaponThatHurtMostInTheLastTenSeconds()
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupShots shots) = Open();
            void Deal(double a, double b, double c)
            {
                shots.BossDamageBySlot[0] += a;
                shots.BossDamageBySlot[1] += b;
                shots.BossDamageBySlot[2] += c;
                fight.NoteShots(shots);
            }
            Assert.AreEqual(-1, fight.CloudedSlot, "첫 10초에는 구름이 없다.");
            Assert.AreEqual(10d, fight.NextEvent, 1e-9);
            Deal(5d, 9d, 3d);
            Assert.IsTrue(fight.Advance(grid, 10d, None).WindTurned);
            Assert.AreEqual(1, fight.CloudedSlot);
            fight.Tune(shots, 10d);
            Assert.AreEqual(1, shots.CloudedSlot);
            Assert.AreEqual(0.5d, shots.CloudedScale, 1e-9);
            Deal(5d, 4.5d, 3d);
            fight.Advance(grid, 20d, None);
            Assert.AreEqual(0, fight.CloudedSlot, "지난 10초만 견준다(합계가 아니다).");
            fight.Advance(grid, 30d, None);
            Assert.AreEqual(-1, fight.CloudedSlot, "보스를 못 때렸으면 구름이 걷힌다.");
            for (int turn = 4; turn <= 5; turn++)
                Assert.IsTrue(fight.Advance(grid, turn * 10d, None).WindTurned);
            Assert.IsFalse(fight.Advance(grid, 60d, None).WindTurned, "시간이 끝나면 바뀌지 않는다.");
        }

        [TestCase(0, 0.5d)]
        [TestCase(1, 0.65d)]
        [TestCase(2, 0.8d)]
        public void CloudedSlotDealsLessToTheBossOnly(int pinwheel, double scale)
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupShots shots) = Open(pinwheel);
            CleanupRun run = TestRuns.Run(Boss);
            Vector2Int spot = grid.BossCenter + Vector2Int.down * 2;
            var removed = new List<Vector2Int>();
            double Shoot(double now)
            {
                double before = grid.BossDamageTaken;
                shots.Begin(now, 0d);
                shots.FireDue(now, grid, run, removed, spot, grid.BossCenter + Vector2Int.down);
                return grid.BossDamageTaken - before;
            }
            double full = Shoot(0d);
            Assert.Greater(full, 0d);
            Assert.AreEqual(full, shots.BossDamageBySlot[0], full * 1e-9);
            fight.NoteShots(shots);
            fight.Advance(grid, 10d, None);
            fight.Tune(shots, 10d);
            Assert.AreEqual(full * scale, Shoot(10d), full * 1e-9);
            shots.Reset();
            Assert.AreEqual(-1, shots.CloudedSlot);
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
        public void DamageFromAnEarlierFightIsNotCounted()
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupShots shots) = Open();
            shots.BossDamageBySlot[2] = 100d;
            fight.Tune(shots, 0d);
            shots.BossDamageBySlot[0] += 1d;
            fight.NoteShots(shots);
            fight.Advance(grid, 10d, None);
            Assert.AreEqual(0, fight.CloudedSlot);
        }

        [Test]
        public void ChallengeDoesNotTurnTheLaserOffHere()
        {
            Assert.IsFalse(CleanupChallenge.Fits(ChallengeRule.LaserOff, 23));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.HalfTime, 23));
        }

        [Test]
        public void PinwheelOpensHereAndThePostcardIsWritten()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.Pinwheel));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Pinwheel));
            Assert.AreEqual(BossKind.CloudCoat, CleanupResearch.WeaknessPattern(ResearchKind.Pinwheel));
            StringAssert.StartsWith("구름에 막힌 무기 피해", new CleanupResearch().EffectText(ResearchKind.Pinwheel));
            StringAssert.StartsWith("구름 옷:", run.MeetBossPatterns());
            Assert.AreEqual("여기는 날씨가 자꾸 바뀌어요. 지붕을 열두 번 고쳤어요.", CleanupJourney.Letter(23));
        }
    }
}
