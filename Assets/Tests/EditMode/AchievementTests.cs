using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>업적·무기 숙련·칭호(12-15 5단계).</summary>
    public sealed class AchievementTests
    {
        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        private static string Series(Achievement achievement) => achievement.Id.Substring(0, achievement.Id.LastIndexOf('.'));

        [Test]
        public void CatalogIsWellFormed()
        {
            IReadOnlyList<Achievement> all = CleanupAchievements.All;
            Assert.AreEqual(all.Count, all.Select(a => a.Id).Distinct().Count(), "Id는 저장에 쓰므로 겹치지 않는다.");
            Assert.AreEqual(all.Count(a => a.Honor != null), all.Where(a => a.Honor != null).Select(a => a.Honor).Distinct().Count(),
                "칭호 이름은 겹치지 않는다.");
            foreach (IGrouping<string, Achievement> series in all.GroupBy(Series))
            {
                long previous = 0;
                foreach (Achievement achievement in series)
                {
                    Assert.Greater(achievement.Target, previous, achievement.Id);
                    Assert.IsTrue(achievement.Cells + achievement.Fragments > 0 || achievement.Honor != null, achievement.Id);
                    CollectionAssert.Contains(CleanupAchievements.Groups, achievement.Group, achievement.Id);
                    previous = achievement.Target;
                }
            }
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
            {
                var weapon = (CleanupWeapon)w;
                List<Achievement> mastery = all.Where(a => a.Id.StartsWith($"weapon.{weapon.ToString().ToLowerInvariant()}.")).ToList();
                Assert.AreEqual(4, mastery.Count, weapon.ToString());
                Assert.AreEqual($"{CleanupCombat.Name(weapon)} 명사수", mastery[^1].Honor, "마지막 단계는 칭호");
                Assert.IsTrue(mastery.Take(3).All(a => a.Honor == null));
            }
        }

        [Test]
        public void ClaimsOncePaysWalletAndShowsNextTier()
        {
            CleanupRun run = TestRuns.Run(3);
            Achievement first = CleanupAchievements.Find("debris.1");
            Assert.AreEqual(MissionState.InProgress, run.Achievements.State(run, first));
            Assert.IsFalse(run.Achievements.TryClaim(run, first));

            run.Missions.Add(MissionStat.Debris, 1_000);
            Assert.AreEqual(MissionState.Claimable, run.Achievements.State(run, first));
            Assert.AreEqual(first, run.Achievements.Ordered(run)[0], "받을 수 있는 업적이 맨 위");
            int cells = run.Wallet.Cells;
            int fragments = run.Wallet.Fragments;
            Assert.IsTrue(run.Achievements.TryClaim(run, first));
            Assert.AreEqual(cells + first.Cells, run.Wallet.Cells);
            Assert.AreEqual(fragments + first.Fragments, run.Wallet.Fragments);
            Assert.IsFalse(run.Achievements.TryClaim(run, first), "한 번만");
            Assert.AreEqual(MissionState.Done, run.Achievements.State(run, first));

            List<Achievement> ordered = run.Achievements.Ordered(run);
            Assert.AreEqual(1, ordered.Count(a => Series(a) == "debris" && run.Achievements.State(run, a) == MissionState.InProgress),
                "같은 묶음의 진행 중 줄은 하나");
            Assert.IsTrue(ordered.Any(a => a.Id == "debris.2"));
            Assert.IsFalse(ordered.Any(a => a.Id == "debris.3"));
            Assert.AreEqual(ordered.Count, ordered.Select(a => a.Id).Distinct().Count());
        }

        [Test]
        public void WeaponMasteryCountsAuxiliaryClearsOnly()
        {
            CleanupRun run = TestRuns.Run(3);
            for (int i = 0; i < 100; i++)
            {
                run.NoteWeaponClear(CleanupWeapon.Pulse);
                run.NoteWeaponClear(CleanupWeapon.Laser);
            }
            run.NoteWeaponClear(CleanupWeapon.Plasma);
            Assert.AreEqual(100, run.Missions.Stat(MissionStat.PulseDebris));
            Assert.AreEqual(1, run.Missions.Stat(MissionStat.PlasmaDebris));
            Assert.AreEqual(0, run.Missions.Stat(MissionStat.DailyFull), "주 레이저는 숙련에 세지 않는다.");
            Assert.AreEqual(MissionState.Claimable, run.Achievements.State(run, CleanupAchievements.Find("weapon.pulse.1")));
            Assert.AreEqual(MissionState.InProgress, run.Achievements.State(run, CleanupAchievements.Find("weapon.plasma.1")));
            for (int w = 1; w <= CleanupCombat.AuxiliaryCount; w++)
                Assert.AreEqual(MissionStat.PulseDebris + (w - 1), CleanupAchievements.WeaponStat((CleanupWeapon)w));
            Assert.AreEqual(MissionStat.StormDebris, CleanupAchievements.WeaponStat((CleanupWeapon)CleanupCombat.AuxiliaryCount));
        }

        [Test]
        public void FullDayCountsTowardAchievement()
        {
            CleanupRun run = TestRuns.Run(3);
            run.Daily.FullDayReached();
            Assert.AreEqual(1, run.Missions.Stat(MissionStat.DailyFull));
            Assert.AreEqual(MissionState.Claimable, run.Achievements.State(run, CleanupAchievements.Find("daily.1")));
        }

        [Test]
        public void TitlesUnlockByClaimAndSurviveSave()
        {
            CleanupRun run = TestRuns.Run(3);
            Achievement honorSource = CleanupAchievements.Find("debris.1");
            Assert.IsNotNull(honorSource.Honor);
            Assert.IsFalse(run.Achievements.SetTitle(honorSource.Honor), "잠긴 칭호는 달 수 없다.");
            Assert.IsEmpty(run.Achievements.Honors());

            run.Missions.Add(MissionStat.Debris, 1_000);
            Assert.IsTrue(run.Achievements.TryClaim(run, honorSource));
            CollectionAssert.AreEqual(new[] { honorSource.Honor }, run.Achievements.Honors());
            Assert.IsTrue(run.Achievements.SetTitle(honorSource.Honor));
            Assert.AreEqual(honorSource.Honor, run.Achievements.Title);

            CleanupRun loaded = RoundTrip(run);
            Assert.AreEqual(honorSource.Honor, loaded.Achievements.Title);
            Assert.AreEqual(MissionState.Done, loaded.Achievements.State(loaded, honorSource));
            Assert.IsTrue(loaded.Achievements.SetTitle(null));
            Assert.IsNull(loaded.Achievements.Title);
            Assert.IsNull(RoundTrip(loaded).Achievements.Title, "뗀 칭호는 빈 값으로 저장된다.");
        }

        [Test]
        public void UnknownIdsAndUnownedTitlesAreDroppedOnLoad()
        {
            CleanupRun run = TestRuns.Run(3);
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            saved.achievements = new[] { "debris.1", "removed.achievement" };
            saved.title = "보스 사냥꾼";
            var loaded = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
            CollectionAssert.AreEqual(new[] { "debris.1" }, loaded.Achievements.ClaimedIds());
            Assert.IsNull(loaded.Achievements.Title, "받지 않은 업적의 칭호는 달지 않는다.");
        }
    }
}
