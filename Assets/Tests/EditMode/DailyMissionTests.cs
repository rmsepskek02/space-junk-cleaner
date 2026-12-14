using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>일일·주간 임무(12-14 2단계).</summary>
    public sealed class DailyMissionTests
    {
        // 2026-12-14 월요일 UTC 0시.
        private const long Monday = 1_797_206_400_000L;
        private const long Day = 86_400_000L;

        private static CleanupRun OnlineRun(long now = Monday)
        {
            CleanupRun run = TestRuns.Run(3);
            run.Online = true;
            run.Daily.Roll(now);
            return run;
        }

        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        [Test]
        public void ResetsAtUtcMidnightAndMondayForWeek()
        {
            Assert.AreEqual(System.DayOfWeek.Monday, System.DateTimeOffset.FromUnixTimeMilliseconds(Monday).UtcDateTime.DayOfWeek);
            Assert.AreEqual(CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday)), CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday + 6 * Day + Day - 1)));
            Assert.AreEqual(CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday)) + 1, CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday + 7 * Day)));
            Assert.AreEqual(CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday)) - 1, CleanupDaily.WeekOf(CleanupDaily.DayOf(Monday - 1)));

            CleanupRun run = OnlineRun();
            run.Daily.Add(DailyStat.Debris, 50);
            Assert.IsFalse(run.Daily.Roll(Monday + Day - 1), "같은 날");
            Assert.IsFalse(run.Daily.Roll(Monday - Day), "시각이 뒤로 가도 초기화하지 않는다.");
            Assert.AreEqual(50, run.Daily.DailyStatValue(DailyStat.Debris));
            Assert.IsTrue(run.Daily.Roll(Monday + Day));
            Assert.AreEqual(0, run.Daily.DailyStatValue(DailyStat.Debris));
            Assert.AreEqual(50, run.Daily.WeeklyStatValue(DailyStat.Debris), "주간은 같은 주에 이어진다.");
            Assert.IsTrue(run.Daily.Roll(Monday + 7 * Day));
            Assert.AreEqual(0, run.Daily.WeeklyStatValue(DailyStat.Debris));
        }

        [Test]
        public void RandomMissionsAreDistinctAndSeededByDay()
        {
            var a = new CleanupDaily();
            var b = new CleanupDaily();
            a.Roll(Monday + 3 * Day);
            b.Roll(Monday + 3 * Day);
            CollectionAssert.AreEqual(a.Picks, b.Picks);
            Assert.AreEqual(CleanupDaily.RandomCount, a.Picks.Distinct().Count());
            bool differs = false;
            for (int d = 0; d < 10 && !differs; d++)
            {
                var c = new CleanupDaily();
                c.Roll(Monday + d * Day);
                differs = !c.Picks.SequenceEqual(a.Picks);
            }
            Assert.IsTrue(differs, "날마다 바뀐다.");
        }

        [Test]
        public void EveryDailyMissionFillsJustByStayingOnline()
        {
            // 보스 격파·강화처럼 조건부인 기록은 일일 임무에 쓰지 않는다(사용자 결정).
            var passive = new[] { DailyStat.Login, DailyStat.OnlineSeconds, DailyStat.Debris, DailyStat.Explosions, DailyStat.Crates, DailyStat.Stages };
            foreach (DailyTask task in CleanupDaily.FixedTasks.Concat(CleanupDaily.RandomPool))
                CollectionAssert.Contains(passive, task.Stat, task.Title);
            // 무작위가 가장 낮은 점수 조합이어도 100점에 닿는다.
            int fixedPoints = CleanupDaily.FixedTasks.Sum(t => t.Points);
            int lowest = CleanupDaily.RandomPool.Select(t => t.Points).OrderBy(p => p).Take(CleanupDaily.RandomCount).Sum();
            Assert.GreaterOrEqual(fixedPoints + lowest, CleanupDaily.ChestCount * CleanupDaily.ChestStep);
        }

        [Test]
        public void OfflineSettlementDoesNotCountTowardDaily()
        {
            CleanupRun run = OnlineRun();
            run.Online = false;
            run.CreditCleanup(1d);
            run.NoteExplosion();
            Assert.AreEqual(0, run.Daily.DailyStatValue(DailyStat.Debris));
            Assert.AreEqual(0, run.Daily.DailyStatValue(DailyStat.Explosions));
            Assert.Greater(run.Missions.Stat(MissionStat.Debris), 0, "성장 임무는 그대로 센다.");
            run.Online = true;
            run.CreditCleanup(1d);
            Assert.AreEqual(1, run.Daily.DailyStatValue(DailyStat.Debris));
        }

        [Test]
        public void OnlineTimeCountsLoginAndSeconds()
        {
            CleanupRun run = OnlineRun();
            for (int i = 0; i < 100; i++)
                run.Daily.AddOnline(0.5d);
            Assert.AreEqual(1, run.Daily.DailyStatValue(DailyStat.Login));
            Assert.AreEqual(50, run.Daily.DailyStatValue(DailyStat.OnlineSeconds));
            Assert.IsTrue(run.Daily.DailyDone(0), "접속하기");
            Assert.AreEqual(CleanupDaily.FixedTasks[0].Points, run.Daily.DailyPoints);
        }

        [Test]
        public void ChestsOpenAtPointsOnceAndGiveRewards()
        {
            CleanupRun run = OnlineRun();
            Assert.IsFalse(run.Daily.TryClaimChest(run, false, 0));
            run.Daily.Add(DailyStat.Login);
            run.Daily.Add(DailyStat.OnlineSeconds, 30 * 60);
            run.Daily.Add(DailyStat.Debris, 300);
            // 고정 3개 50점(무작위 중 켜 두기 10분이 뽑혔으면 함께 채워진다).
            int expected = Enumerable.Range(0, CleanupDaily.DailyTaskCount).Where(run.Daily.DailyDone).Sum(i => run.Daily.DailyTask(i).Points);
            Assert.AreEqual(expected, run.Daily.DailyPoints);
            Assert.GreaterOrEqual(expected, 50);
            Assert.IsTrue(run.Daily.ChestReady(false, 1));
            Assert.IsFalse(run.Daily.ChestReady(false, 4));
            int parts = run.Parts;
            Assert.IsTrue(run.Daily.TryClaimChest(run, false, 1));
            Assert.AreEqual(parts + CleanupDaily.DailyChests[1][0].Amount, run.Parts);
            Assert.IsFalse(run.Daily.TryClaimChest(run, false, 1), "한 번만");
            Assert.AreEqual(expected >= 60 ? 2 : 1, run.Daily.ClaimableCount(false));

            int chips = run.RunChips;
            run.Daily.Add(DailyStat.Explosions, 1000);
            run.Daily.Add(DailyStat.Crates, 1000);
            run.Daily.Add(DailyStat.Stages, 1000);
            run.Daily.Add(DailyStat.Debris, 1000);
            run.Daily.Add(DailyStat.OnlineSeconds, 3600);
            Assert.IsTrue(run.Daily.TryClaimChest(run, false, 2));
            Assert.AreEqual(chips + CleanupDaily.DailyChests[2][0].Amount * CleanupDaily.ChipUnit(run), run.RunChips, "칩은 적립 칩으로");
            Assert.IsTrue(run.Daily.TryClaimChest(run, false, 4));
            Assert.AreEqual(5, run.Wallet.Cells);
            Assert.AreEqual(1, run.Daily.WeeklyStatValue(DailyStat.FullDays), "100점 날은 주간에 하루로 센다.");
        }

        [Test]
        public void RerollIsFreeOnceThenCostsCells()
        {
            CleanupRun run = OnlineRun();
            int before = run.Daily.Picks[0];
            Assert.AreEqual(0, run.Daily.RerollCost);
            Assert.IsTrue(run.Daily.TryReroll(0, run.Wallet));
            Assert.AreNotEqual(before, run.Daily.Picks[0]);
            Assert.AreEqual(CleanupDaily.RandomCount, run.Daily.Picks.Distinct().Count());
            Assert.AreEqual(CleanupPrices.MissionRerollCells, run.Daily.RerollCost);
            Assert.IsFalse(run.Daily.TryReroll(0, run.Wallet), "셀이 없으면 못 바꾼다.");
            run.Wallet.AddCells(CleanupPrices.MissionRerollCells);
            Assert.IsTrue(run.Daily.TryReroll(1, run.Wallet));
            Assert.AreEqual(0, run.Wallet.Cells);
        }

        [Test]
        public void CompletedMissionCannotBeRerolled()
        {
            CleanupRun run = OnlineRun();
            DailyTask task = run.Daily.RandomTask(0);
            run.Daily.Add(task.Stat, task.Target);
            Assert.IsFalse(run.Daily.CanReroll(0));
            Assert.IsFalse(run.Daily.TryReroll(0, run.Wallet));
        }

        [Test]
        public void AdBonusFiveTimesInOrder()
        {
            CleanupRun run = OnlineRun();
            for (int i = 0; i < CleanupDaily.AdsPerDay; i++)
            {
                Assert.AreEqual(CleanupDaily.AdRewards[i].Kind, run.Daily.NextAdReward.Kind);
                Assert.IsTrue(run.Daily.TryClaimAd(run), $"{i + 1}번째");
            }
            Assert.IsFalse(run.Daily.TryClaimAd(run));
            run.Daily.Roll(Monday + Day);
            Assert.IsTrue(run.Daily.AdAvailable, "다음 날 다시");
        }

        [Test]
        public void PremiumWeeklyAddsRewardsForCellsWithoutPermanentCurrency()
        {
            foreach (DailyReward[] chest in CleanupDaily.PremiumChests)
                foreach (DailyReward reward in chest)
                    Assert.IsFalse(reward.Kind is DailyRewardKind.Parts or DailyRewardKind.Cells, "영구 재화·셀은 셀로 사지 않는다.");
            CleanupRun run = OnlineRun();
            Assert.IsFalse(run.Daily.TryUnlockPremium(run.Wallet));
            run.Wallet.AddCells(CleanupDaily.PremiumWeeklyCells);
            run.Daily.Add(DailyStat.Debris, 5000);
            Assert.IsTrue(run.Daily.TryClaimChest(run, true, 0));
            Assert.IsTrue(run.Daily.TryUnlockPremium(run.Wallet));
            Assert.AreEqual(0, run.Wallet.Cells);
            Assert.IsTrue(run.Daily.PremiumReady(0), "이미 연 상자의 프리미엄도 받는다.");
            Assert.IsTrue(run.Daily.TryClaimChest(run, true, 0));
            Assert.AreEqual(0, run.Daily.ClaimableCount(true));
            run.Daily.Roll(Monday + 7 * Day);
            Assert.IsFalse(run.Daily.Premium, "주가 바뀌면 닫힌다.");
        }

        [Test]
        public void DailyStateSurvivesSave()
        {
            CleanupRun run = OnlineRun(Monday + 2 * Day);
            run.Daily.Add(DailyStat.Debris, 321);
            run.Daily.TryReroll(2, run.Wallet);
            run.Daily.TryClaimAd(run);
            run.Daily.Add(DailyStat.Login);
            run.Daily.TryClaimChest(run, false, 0);
            CleanupRun again = RoundTrip(run);
            Assert.AreEqual(run.Daily.Day, again.Daily.Day);
            Assert.AreEqual(run.Daily.Week, again.Daily.Week);
            CollectionAssert.AreEqual(run.Daily.Picks, again.Daily.Picks);
            Assert.AreEqual(321, again.Daily.DailyStatValue(DailyStat.Debris));
            Assert.AreEqual(1, again.Daily.Rerolls);
            Assert.AreEqual(1, again.Daily.AdsToday);
            Assert.AreEqual(run.Daily.DailyChestsClaimed, again.Daily.DailyChestsClaimed);
            Assert.IsFalse(again.Daily.Roll(Monday + 2 * Day + 1000), "같은 날이면 이어서");
        }

        [Test]
        public void OldSaveStartsFresh()
        {
            var run = new CleanupRun(TestRuns.Save(3), 10);
            Assert.AreEqual(-1, run.Daily.Day);
            Assert.IsTrue(run.Daily.Roll(Monday));
            Assert.AreEqual(CleanupDaily.RandomCount, run.Daily.Picks.Distinct().Count());
        }

        [Test]
        public void TaskCompletedFiresOnceWhenTargetIsCrossed()
        {
            CleanupRun run = OnlineRun();
            var events = new List<(bool Weekly, string Title)>();
            run.Daily.TaskCompleted = (weekly, title) => events.Add((weekly, title));

            run.Daily.Add(DailyStat.Debris, 299);
            Assert.IsFalse(events.Contains((false, "잔해 300개 청소")));
            run.Daily.Add(DailyStat.Debris, 1);
            Assert.AreEqual(1, events.Count(e => e == (false, "잔해 300개 청소")), "목표를 넘는 순간 한 번");
            run.Daily.Add(DailyStat.Debris, 50);
            Assert.AreEqual(1, events.Count(e => e == (false, "잔해 300개 청소")), "이미 채운 임무는 다시 알리지 않는다.");

            run.Daily.Add(DailyStat.Debris, 5_000);
            Assert.AreEqual(1, events.Count(e => e == (true, "잔해 5,000개 청소")), "주간 임무도 한 번");
            Assert.IsTrue(events.All(e => !e.Weekly || e.Title != "일일 100점 5일"));
        }
}
}
