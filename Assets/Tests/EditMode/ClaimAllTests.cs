using System.Linq;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>임무 창 모두 받기와 숫자 줄임 표기(12-15).</summary>
    public sealed class ClaimAllTests
    {
        private const long Monday = 1_797_206_400_000L;

        [Test]
        public void DailyClaimAllOpensEveryReadyChestOnce()
        {
            CleanupRun run = TestRuns.Run(3);
            run.Online = true;
            run.Daily.Roll(Monday);
            Assert.IsEmpty(run.Daily.ClaimAllChests(run, false), "받을 것이 없으면 아무것도 안 바뀐다.");
            run.Daily.Add(DailyStat.Login);
            foreach (DailyStat stat in new[] { DailyStat.OnlineSeconds, DailyStat.Debris, DailyStat.Explosions, DailyStat.Crates, DailyStat.Stages, DailyStat.BossKills, DailyStat.Upgrades })
                run.Daily.Add(stat, 100_000);
            int ready = run.Daily.ClaimableCount(false);
            Assert.Greater(ready, 1);
            int parts = run.Parts;
            int chips = run.RunChips;
            var granted = run.Daily.ClaimAllChests(run, false);
            Assert.AreEqual(0, run.Daily.ClaimableCount(false));
            Assert.AreEqual(parts + granted.Where(r => r.Kind == DailyRewardKind.Parts).Sum(r => r.Amount), run.Parts);
            Assert.AreEqual(chips + granted.Where(r => r.Kind == DailyRewardKind.RunChips).Sum(r => r.Amount) * CleanupDaily.ChipUnit(run), run.RunChips);
            Assert.IsEmpty(run.Daily.ClaimAllChests(run, false), "한 번만");
            Assert.IsNotEmpty(CleanupDaily.SummedText(run, granted));
            Assert.LessOrEqual(CleanupDaily.SummedText(run, granted).Count, 5, "종류별로 합친다.");
        }

        [Test]
        public void GrowthClaimAllFollowsRepeatTiers()
        {
            CleanupRun run = TestRuns.Run(3);
            Assert.AreEqual(0, run.Missions.ClaimAll(run).Count);
            run.Missions.Add(MissionStat.Debris, 50_000);
            Assert.Greater(run.Missions.ClaimableCount(run), 0);
            int chips = run.Chips;
            int parts = run.Parts;
            var (gotChips, gotParts, count) = run.Missions.ClaimAll(run);
            Assert.GreaterOrEqual(count, 6, "잔해 반복 임무 500·2천·5천·1만·2만·4만을 이어서 받는다.");
            Assert.AreEqual(0, run.Missions.ClaimableCount(run));
            Assert.AreEqual(chips + gotChips, run.Chips);
            Assert.AreEqual(parts + gotParts, run.Parts);
        }

        [Test]
        public void AchievementClaimAllFollowsSeriesTiers()
        {
            CleanupRun run = TestRuns.Run(3);
            Assert.IsEmpty(run.Achievements.ClaimAll(run));
            run.Missions.Add(MissionStat.Debris, 10_000_000);
            int cells = run.Wallet.Cells;
            int fragments = run.Wallet.Fragments;
            var claimed = run.Achievements.ClaimAll(run);
            Assert.GreaterOrEqual(claimed.Count(a => a.Id.StartsWith("debris.")), 5, "청소 묶음 5단계를 모두 받는다.");
            Assert.AreEqual(0, run.Achievements.ClaimableCount(run));
            Assert.AreEqual(cells + claimed.Sum(a => a.Cells), run.Wallet.Cells);
            Assert.AreEqual(fragments + claimed.Sum(a => a.Fragments), run.Wallet.Fragments);
            Assert.IsTrue(claimed.All(a => run.Achievements.Claimed(a)));
        }

        [Test]
        public void ScreenNumbersUseShortUnits()
        {
            StringAssert.EndsWith("999", UiIcons.Cells(999));
            StringAssert.EndsWith("12.3K", UiIcons.Cells(12_345));
            StringAssert.EndsWith("1.5M", UiIcons.Fragments(1_500_000));
            Assert.AreEqual("978M", CleanupNumber.Format(978_840_044));
            StringAssert.Contains("1K", CleanupAchievements.Find("boss.4").Title);
        }
    }
}
