using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보스 도전 규칙(12-26).</summary>
    internal sealed class BossChallengeTests
    {
        private const long DayMs = 86_400_000L;

        private static CleanupSaveData Copy(CleanupRun run) =>
            CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1);

        private static readonly MethodInfo Advance =
            typeof(CleanupOffline.Session).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo Elapsed =
            typeof(CleanupOffline.Session).GetField("elapsed", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>도전 한 판을 화면 없이 끝까지 싸운다. 이겼는지와 걸린 시간(날아가는 시간 포함).</summary>
        internal static (bool Won, double Seconds) Fight(CleanupRun home, int chapter, ChallengeRule rule, ChallengeLevel level)
        {
            var fight = new ChallengeFight(chapter, rule, level, CleanupChallenge.HardestBoss(home));
            CleanupGrid grid = CleanupChallenge.Build(fight);
            CleanupRun run = CleanupChallenge.StartRun(Copy(home), home, fight, grid);
            var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), fight.Stage.StartCell, 300d);
            while (session.Result.BossFails == 0 && session.Grid.HasBoss && (bool)Advance.Invoke(session, null)) { }
            return (session.Result.BossFails == 0 && !session.Grid.HasBoss, (double)Elapsed.GetValue(session));
        }

        [Test]
        public void OpensAfterFirstBossAndChangesEveryDay()
        {
            CleanupRun before = TestRuns.Run(5);
            before.Daily.Roll(20000 * DayMs);
            Assert.IsFalse(before.Daily.RollChallenge(before));
            Assert.AreEqual(0, before.Daily.ChallengeChapter);
            Assert.IsFalse(before.Daily.TakeChallengeReward());

            CleanupRun run = TestRuns.Run(31);
            int last = 0;
            var chapters = new HashSet<int>();
            var rules = new HashSet<ChallengeRule>();
            for (int day = 20000; day < 20060; day++)
            {
                run.Daily.Roll(day * DayMs);
                Assert.IsTrue(run.Daily.RollChallenge(run));
                Assert.IsFalse(run.Daily.RollChallenge(run), "하루에 한 번만 정한다.");
                Assert.That(run.Daily.ChallengeChapter, Is.InRange(1, 6), "이긴 보스만 나온다.");
                Assert.AreNotEqual(last, run.Daily.ChallengeChapter, "어제와 다른 보스가 나온다.");
                Assert.IsTrue(CleanupChallenge.Fits(run.Daily.ChallengeRule, run.Daily.ChallengeChapter));
                Assert.AreNotEqual(ChallengeRule.LaserOff, run.Daily.ChallengeRule, "보조 무기가 하나도 없으면 레이저 고장은 나오지 않는다.");
                Assert.AreEqual(3, run.Daily.ChallengeRewardsLeft);
                Assert.IsTrue(run.Daily.TakeChallengeReward());
                last = run.Daily.ChallengeChapter;
                chapters.Add(last);
                rules.Add(run.Daily.ChallengeRule);
            }
            Assert.AreEqual(6, chapters.Count);
            Assert.AreEqual(3, rules.Count);
            Assert.IsTrue(Enumerable.Range(0, 60).Any(day => CleanupChallenge.Pick(day, 6, 0, true).Rule == ChallengeRule.LaserOff));
        }

        [Test]
        public void OnlyThreeWinsPayEachDayAndAreSaved()
        {
            CleanupRun run = TestRuns.Run(31);
            run.Daily.Roll(20000 * DayMs);
            run.Daily.RollChallenge(run);
            for (int i = 0; i < 2; i++)
                Assert.IsTrue(run.Daily.TakeChallengeReward());

            CleanupSaveData data = CleanupSave.Decode(JsonUtility.ToJson(Copy(run)));
            var loaded = new CleanupRun(data, 10);
            Assert.AreEqual(run.Daily.ChallengeChapter, loaded.Daily.ChallengeChapter);
            Assert.AreEqual(run.Daily.ChallengeRule, loaded.Daily.ChallengeRule);
            Assert.AreEqual(1, loaded.Daily.ChallengeRewardsLeft);
            Assert.IsTrue(loaded.Daily.TakeChallengeReward());
            Assert.IsFalse(loaded.Daily.TakeChallengeReward(), "네 번째 승리부터는 보상이 없다.");
            Assert.IsFalse(loaded.Daily.RollChallenge(loaded), "다시 켜도 오늘의 도전은 그대로다.");
            loaded.Daily.Roll(20001 * DayMs);
            Assert.IsTrue(loaded.Daily.RollChallenge(loaded));
            Assert.AreEqual(3, loaded.Daily.ChallengeRewardsLeft);

            data.challengeChapter = 99;
            data.challengeRule = -4;
            Assert.AreEqual(0, new CleanupRun(data, 10).Daily.ChallengeChapter, "잘못된 값은 버린다.");
        }

        [Test]
        public void RulesChangeTheFight()
        {
            CleanupRun home = TestRuns.Run(31);
            StageInfo hardest = CleanupChallenge.HardestBoss(home);
            Assert.AreEqual(30, hardest.Index);
            CleanupBossFight Boss(ChallengeRule rule, int chapter)
            {
                var fight = new ChallengeFight(chapter, rule, ChallengeLevel.Normal, hardest);
                Assert.AreEqual(hardest.Level, fight.Stage.Level);
                Assert.AreEqual(chapter, fight.Stage.Chapter);
                return new CleanupBossFight(fight.Stage, home.Research, CleanupChallenge.Build(fight), fight);
            }

            Assert.AreEqual(home.Research.BossTimeLimit / 2d, Boss(ChallengeRule.HalfTime, 4).TimeLimit, 1e-6);
            CleanupBossFight shield = Boss(ChallengeRule.Shield, 4);
            Assert.AreEqual(BossKind.Barrier, shield.Kind, "원래 공격이 먼저다.");
            Assert.IsTrue(shield.ShieldUp(6d));
            Assert.IsTrue(Boss(ChallengeRule.Rampage, 4).Rampaging(home.Research.BossTimeLimit - 5d));
            Assert.IsFalse(CleanupChallenge.Fits(ChallengeRule.Shield, 2), "정거장은 이미 보호막을 쓴다.");
            Assert.IsFalse(CleanupChallenge.Fits(ChallengeRule.LaserOff, 14), "빙결 보스에게 레이저까지 끄지 않는다.");
            for (int chapter = 1; chapter <= CleanupJourney.FinalChapter; chapter++)
                Assert.GreaterOrEqual(Enumerable.Range(0, CleanupChallenge.RuleCount).Count(i => CleanupChallenge.Fits((ChallengeRule)i, chapter)), 3);
        }

        [Test]
        public void LaserOffFiresOnlyAuxiliaryWeapons()
        {
            CleanupSaveData data = TestRuns.Save(31);
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.weaponCopies[0] = 1;
            data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Laser };
            var home = new CleanupRun(data, 10);
            var fight = new ChallengeFight(1, ChallengeRule.LaserOff, ChallengeLevel.Easy, CleanupChallenge.HardestBoss(home));
            CleanupGrid grid = CleanupChallenge.Build(fight);
            CleanupRun run = CleanupChallenge.StartRun(Copy(home), home, fight, grid);
            var fired = new HashSet<CleanupWeapon>();
            var shots = new CleanupShots();
            Vector2Int from = fight.Stage.BossCenter + new Vector2Int(0, -2);
            shots.Begin(0d, 0f);
            for (double t = shots.Next(run); t < 5d; t = shots.Next(run))
                shots.FireDue(t, grid, run, new List<Vector2Int>(), from, fight.Stage.BossCenter + Vector2Int.down, (weapon, _, _) => fired.Add(weapon));
            CollectionAssert.AreEquivalent(new[] { CleanupWeapon.Pulse }, fired);
            Assert.IsFalse(home.LaserOff);
        }

        [Test]
        public void HardestBossFollowsPatrolAndLentUpgradesNeverLowerOwn()
        {
            Assert.AreEqual(5, CleanupChallenge.HardestBoss(TestRuns.Run(6)).Index);
            Assert.AreEqual(5, CleanupChallenge.HardestBoss(TestRuns.Run(10)).Index);
            // 순찰 초반은 마지막 여행 보스보다 쉬우므로 여행 보스를 쓴다.
            Assert.AreEqual(CleanupJourney.FinalStage, CleanupChallenge.HardestBoss(TestRuns.Run(CleanupJourney.FinalStage + 6)).Index);
            Assert.AreEqual(CleanupJourney.FinalStage + 100, CleanupChallenge.HardestBoss(TestRuns.Run(CleanupJourney.FinalStage + 101)).Index);

            CleanupRun home = TestRuns.Run(31, new[] { 5000, 0, 0, 0 });
            var fight = new ChallengeFight(3, ChallengeRule.HalfTime, ChallengeLevel.Normal, CleanupChallenge.HardestBoss(home));
            CleanupGrid grid = CleanupChallenge.Build(fight);
            CleanupRun run = CleanupChallenge.StartRun(Copy(home), home, fight, grid);
            Assert.AreEqual(5000, run.Upgrades.Level(UpgradeKind.Attack));
            Assert.Greater(run.Upgrades.Level(UpgradeKind.AttackSpeed), 0);
            Assert.AreEqual(0, home.Upgrades.Level(UpgradeKind.AttackSpeed), "원래 진행의 강화는 그대로다.");
            Assert.IsTrue(run.InBossFight);
        }

        [Test]
        public void FightDoesNotTouchHomeAndEveryBossEnds()
        {
            CleanupSaveData data = TestRuns.Save(CleanupJourney.FinalStage + 1);
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.weaponCopies[0] = data.weaponCopies[CleanupCombat.LevelCount] = 1;
            data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
            var home = new CleanupRun(data, 10);
            string before = JsonUtility.ToJson(Copy(home));
            for (int chapter = 1; chapter <= CleanupJourney.FinalChapter; chapter++)
                for (int rule = 0; rule < CleanupChallenge.RuleCount; rule++)
                    if (CleanupChallenge.Fits((ChallengeRule)rule, chapter))
                        Assert.Less(Fight(home, chapter, (ChallengeRule)rule, ChallengeLevel.Hard).Seconds, 120d);
            Assert.AreEqual(before, JsonUtility.ToJson(Copy(home)));
        }

        [Test]
        public void RewardsAreFragmentsAndPartsOnly()
        {
            int previous = 0;
            for (int i = 0; i < CleanupChallenge.LevelCount; i++)
            {
                DailyReward[] rewards = CleanupChallenge.RewardsFor((ChallengeLevel)i);
                Assert.IsTrue(rewards.All(r => r.Kind is DailyRewardKind.Fragments or DailyRewardKind.Parts));
                Assert.Greater(rewards.Sum(r => r.Amount), previous);
                previous = rewards.Sum(r => r.Amount);
            }
        }

        /// <summary>진행 시뮬레이터가 챕터에 처음 닿을 때마다, 강화를 모두 잃은 직후(귀환 직후)의 승률과 시간을 잰다.</summary>
        [Test, Explicit("시뮬레이션")]
        public void MeasureWinRates()
        {
            var text = new StringBuilder("| 닿은 챕터 | 조건 | 쉬움 | 보통 | 어려움 |\n| --- | --- | --- | --- | --- |\n");
            ProgressionSimulationTests.Simulate(400d, CleanupJourney.LaunchFinalStage, "끝", (run, grid, chapter) =>
            {
                if (chapter < 2)
                    return;
                CleanupSaveData data = JsonUtility.FromJson<CleanupSaveData>(JsonUtility.ToJson(
                    CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1)));
                data.upgrades = new int[CleanupUpgrades.Count];
                var home = new CleanupRun(data, 10);
                for (int r = 0; r < CleanupChallenge.RuleCount; r++)
                {
                    var rule = (ChallengeRule)r;
                    text.Append($"| {chapter} | {CleanupChallenge.Name(rule)} |");
                    foreach (ChallengeLevel level in Enum.GetValues(typeof(ChallengeLevel)))
                    {
                        int[] bosses = Enumerable.Range(1, chapter - 1).Where(c => CleanupChallenge.Fits(rule, c)).ToArray();
                        var results = bosses.Select(c => Fight(home, c, rule, level)).ToArray();
                        var won = results.Where(x => x.Won).ToArray();
                        text.Append($" {won.Length}/{results.Length} ({(won.Length > 0 ? won.Average(x => x.Seconds) : 0d):0}초) |");
                    }
                    text.AppendLine();
                }
            });
            TestContext.WriteLine(text.ToString());
            Debug.Log("[CHALLENGE]\n" + text);
        }
    }
}
