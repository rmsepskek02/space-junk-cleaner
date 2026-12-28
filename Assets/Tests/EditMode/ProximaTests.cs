using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>프록시마(19챕터)와 폭발 보스(12-28).</summary>
    internal sealed class ProximaTests
    {
        private const int Boss = 95;
        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) Open(int sink = 0, ChallengeFight challenge = null)
        {
            CleanupSaveData data = TestRuns.Save(Boss);
            data.research[(int)ResearchKind.HeatSink] = sink;
            CleanupGrid grid = CleanupStage.Build(Boss);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid, challenge), run);
        }

        [TestCase(0, 0.1d, 3d)]
        [TestCase(1, 0.07d, 3.5d)]
        [TestCase(2, 0.04d, 4d)]
        public void EachFlareHeatsTheBossUpToFiveSteps(int sink, double cut, double rest)
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open(sink);
            Assert.AreEqual(1d, fight.DamageScale(7.9d), 1e-9);
            Assert.AreEqual(0d, fight.FlareWarning(7d), 1e-9);
            Assert.AreEqual(0.5d, fight.FlareWarning(7.5d), 1e-9);
            // 60초 안에 8·18·28·38·48·58초에 터진다.
            for (int i = 0; i < 6; i++)
            {
                double at = 8d + 10d * i;
                Assert.AreEqual(at, fight.NextEvent, 1e-9);
                Assert.IsFalse(fight.Advance(grid, at - 0.01d, None).Flared);
                Assert.IsTrue(fight.Advance(grid, at, None).Flared);
                int heat = Mathf.Min(5, i + 1);
                Assert.AreEqual(heat, fight.Heat);
                Assert.AreEqual(1.5d, fight.DamageScale(at), 1e-9);
                Assert.AreEqual(1.5d, fight.DamageScale(at + rest - 0.01d), 1e-9, "직후 기회 시간은 열과 상관없다.");
                Assert.AreEqual(1d - heat * cut, fight.DamageScale(at + rest), 1e-9);
            }
        }

        [Test]
        public void TenCoolingHitsLowerTheHeatOneStep()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = Open();
            for (int i = 0; i < 25; i++)
                grid.NoteBossCooled();
            Assert.IsFalse(fight.CoolHit(grid), "열이 없으면 세지 않는다.");
            fight.Advance(grid, 18d, None);
            Assert.AreEqual(2, fight.Heat);
            for (int step = 1; step >= 0; step--)
            {
                for (int i = 0; i < 9; i++)
                {
                    grid.NoteBossCooled();
                    Assert.IsFalse(fight.CoolHit(grid));
                }
                grid.NoteBossCooled();
                Assert.IsTrue(fight.CoolHit(grid));
                Assert.AreEqual(step, fight.Heat);
            }
            Assert.AreEqual(1d, fight.DamageScale(22d), 1e-9);
        }

        [Test]
        public void OnlyTheCoolingBeamOnTheBossCounts()
        {
            (CleanupGrid grid, _, CleanupRun run) = Open();
            Vector2Int debris = grid.DebrisCells.First(e => !e.Value.IsBoss).Key;
            Vector2Int beside = CleanupBoss.AttackRing(grid).First();
            var removed = new List<Vector2Int>();
            CleanupCombat.Fire(grid, run, removed, CleanupWeapon.Laser, beside, grid.BossCenter, null, null, null);
            Assert.AreEqual(0, grid.BossCoolHits);
            CleanupCombat.Fire(grid, run, removed, CleanupWeapon.Cryo, beside, grid.BossCenter, null, null, null);
            Assert.AreEqual(1, grid.BossCoolHits, "보스가 가장 튼튼한 잔해다.");
            grid.TryHit(debris, 1d, out _, out _, out _);
            Assert.AreEqual(1, grid.BossCoolHits);
        }

        /// <summary>온라인은 프레임마다, 오프라인은 사격 시각마다 같은 함수를 부른다. 부르는 간격이 달라도 폭발 시각, 열, 배율이 같다.</summary>
        [Test]
        public void FrameStepsAndShotStepsAgree()
        {
            (CleanupGrid a, CleanupBossFight online, _) = Open();
            (CleanupGrid b, CleanupBossFight offline, _) = Open();
            double frame = 0d;
            for (double shot = 1d; shot < 60d; shot += 1d)
            {
                for (; frame <= shot; frame += 1d / 64d)
                    online.Advance(a, frame, None);
                offline.Advance(b, shot, None);
                a.NoteBossCooled();
                b.NoteBossCooled();
                online.CoolHit(a);
                offline.CoolHit(b);
                Assert.AreEqual(online.Heat, offline.Heat, $"{shot}초");
                Assert.AreEqual(online.DamageScale(shot), offline.DamageScale(shot), 1e-9, $"{shot}초");
                Assert.AreEqual(online.NextEvent, offline.NextEvent, 1e-9);
            }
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
        public void SinkOpensHere()
        {
            Assert.IsFalse(TestRuns.Run(Boss - 1).ResearchUnlocked(ResearchKind.HeatSink));
            CleanupRun run = TestRuns.Run(Boss);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.HeatSink));
            Assert.AreEqual(BossKind.Flare, CleanupResearch.WeaknessPattern(ResearchKind.HeatSink));
            Assert.AreEqual("열마다 피해 감소 10 → 7%, 폭발 뒤 기회 3 → 3.5초", new CleanupResearch().EffectText(ResearchKind.HeatSink));
            StringAssert.StartsWith("폭발:", run.MeetBossPatterns());
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.LaserOff, 19));
            Assert.IsTrue(CleanupChallenge.Fits(ChallengeRule.HalfTime, 19));
        }
    }
}
