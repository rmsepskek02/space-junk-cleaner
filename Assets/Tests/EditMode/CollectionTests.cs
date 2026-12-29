using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>잔해 도감(12-26).</summary>
    internal sealed class CollectionTests
    {
        private static CleanupSaveData Capture(CleanupRun run) =>
            CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1);

        private static CleanupGrid.Debris Debris(CleanupBalance.DebrisKind kind, Vector2Int cell, DebrisSpecial special = DebrisSpecial.None,
            bool boss = false, bool fragment = false, bool drone = false, bool barrier = false) =>
            new(kind, 1d, 1d, cell, boss, fragment, drone, special, barrier);

        private static int Counted(CleanupRun run) => Enumerable.Range(0, CleanupCollection.All.Count).Sum(run.Collection.Count);

        [Test]
        public void CatalogCoversEveryArtOnce()
        {
            IReadOnlyList<CollectionEntry> all = CleanupCollection.All;
            Assert.AreEqual(88, all.Count);
            Assert.AreEqual(12, CleanupCollection.GroupSize(CollectionGroup.Common));
            Assert.AreEqual(47, CleanupCollection.GroupSize(CollectionGroup.Destination));
            Assert.AreEqual(CleanupJourney.FinalChapter, CleanupCollection.GroupSize(CollectionGroup.Boss));
            Assert.AreEqual(6, CleanupCollection.GroupSize(CollectionGroup.Visitor));
            Assert.AreEqual(88, all.Select(e => e.Id).Distinct().Count());
            Assert.AreEqual(88, all.Select(e => e.Name).Distinct().Count());
            foreach (CollectionEntry entry in all)
            {
                Assert.IsTrue(entry.Art(), entry.Id);
                if (entry.Group != CollectionGroup.Visitor)
                    Assert.IsNotEmpty(entry.Description, entry.Id);
                Assert.IsNotEmpty(entry.Place, entry.Id);
            }
            Assert.AreEqual(88, all.Select(e => e.Art()).Distinct().Count());
            // 소형·금속·대형 그림 수가 늘면 도감도 늘려야 한다.
            foreach (CleanupBalance.DebrisKind kind in Enum.GetValues(typeof(CleanupBalance.DebrisKind)))
                Assert.IsNull(CleanupArt.DebrisVariant(kind, CleanupDebrisCounts.Variants));
            // 챕터 데이터의 잔해 그림이 모두 들어 있다.
            for (int stage = 1; stage <= CleanupJourney.FinalStage; stage++)
            {
                foreach (CleanupBalance.DebrisKind kind in Enum.GetValues(typeof(CleanupBalance.DebrisKind)))
                    foreach (Sprite own in new StageInfo(stage).Definition?.OwnDebris(kind) ?? Array.Empty<Sprite>())
                        Assert.IsTrue(all.Any(e => e.Art() == own), own.name);
            }
        }

        [Test]
        public void ClearingCountsTheRightKind()
        {
            CleanupRun run = TestRuns.Run(24);
            var cell = new Vector2Int(3, 7);
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Metal, cell));
            int metal = CleanupCollection.IndexOf("metal." + (CleanupArt.VariantOf(cell, 3) + 1));
            Assert.AreEqual(2, run.Collection.Count(metal));
            Assert.AreEqual(CleanupArt.Debris(CleanupBalance.DebrisKind.Metal, cell), CleanupCollection.All[metal].Art());
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell));
            Assert.AreEqual(1, run.Collection.Count(CleanupCollection.IndexOf("place.Debris_VenusPanel_01")));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, DebrisSpecial.Fuel));
            Assert.AreEqual(2, run.Collection.Count(CleanupCollection.IndexOf("special.fuel")), "지나온 곳에서 등록된 하나에 더해진다.");

            int before = Counted(run);
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, boss: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, fragment: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, drone: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, barrier: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, DebrisSpecial.Bomb));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, DebrisSpecial.Ice));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, cell, DebrisSpecial.Lamp));
            Assert.AreEqual(before, Counted(run), "보스전에서만 생기는 것은 세지 않는다.");
        }

        [Test]
        public void OfflineCleaningCountsEveryDebrisAndBoss()
        {
            CleanupSaveData data = TestRuns.Save(4, new[] { 100_000, 50, 50, 0 });
            CleanupGrid grid = CleanupStage.Build(4);
            var run = new CleanupRun(data, grid.Remaining);
            int bosses = run.Collection.Count(CleanupCollection.IndexOf("boss.1"));
            Assert.AreEqual(0, bosses);
            Assert.IsTrue(new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 600d).Step(double.PositiveInfinity));
            Assert.Greater(run.Stage, 6);
            Assert.AreEqual(1, run.Collection.Count(CleanupCollection.IndexOf("boss.1")));
            int bossKills = (int)run.Missions.Stat(MissionStat.BossKills);
            int debris = Enumerable.Range(0, CleanupCollection.All.Count).Where(i => CleanupCollection.All[i].Group != CollectionGroup.Boss).Sum(run.Collection.Count);
            // 잔해 기록에는 보스와 보스 파편도 들어가므로 그보다 많을 수 없다.
            Assert.LessOrEqual(debris, run.Missions.Stat(MissionStat.Debris) - bossKills);
            Assert.Greater(debris, run.Missions.Stat(MissionStat.Debris) * 0.7d);
        }

        [Test]
        public void OldSavesRegisterBeatenBossesAndStateSurvivesSaving()
        {
            CleanupRun run = TestRuns.Run(31);
            Assert.AreEqual(6, run.Collection.RegisteredCount(CollectionGroup.Boss));
            // 개수 기록이 없는 저장도 지나온 곳의 잔해는 등록돼 있다(12-26).
            Assert.AreEqual(12, run.Collection.RegisteredCount(CollectionGroup.Common));
            foreach (CollectionEntry entry in CleanupCollection.All.Where(e => e.Group == CollectionGroup.Destination))
                Assert.AreEqual(entry.Chapter <= 6, run.Collection.IsRegistered(CleanupCollection.IndexOf(entry.Id)), entry.Id);
            Assert.AreEqual(0, TestRuns.Run(1).Collection.RegisteredCount(CollectionGroup.Common));
            run.DebrisCounts.NoteBoss(CleanupJourney.FinalChapter + 1);
            Assert.AreEqual(2, run.Collection.Count(CleanupCollection.IndexOf("boss." + CleanupJourney.SourceChapter(CleanupJourney.FinalChapter + 1))),
                "순찰 보스는 원래 챕터로 센다.");
            Assert.AreEqual(2, run.Collection.Claim(run, CleanupCollection.IndexOf("boss.2")));

            CleanupSaveData data = CleanupSave.Decode(JsonUtility.ToJson(Capture(run)));
            var loaded = new CleanupRun(data, 10);
            for (int i = 0; i < CleanupCollection.All.Count; i++)
            {
                Assert.AreEqual(run.Collection.Count(i), loaded.Collection.Count(i));
                Assert.AreEqual(run.Collection.Claimed(i), loaded.Collection.Claimed(i));
            }
            data.collection = new[] { new CollectionSave { id = "없는 것", claimed = 2 }, new CollectionSave { id = "light.1", claimed = 9 }, default };
            var broken = new CleanupRun(data, 10);
            Assert.AreEqual(1, broken.Collection.Claimed(CleanupCollection.IndexOf("light.1")));
        }

        /// <summary>도감이 없던 첫 출시 저장의 개수를 그대로 이어받고, 밀린 단계를 한꺼번에 받는다.</summary>
        [Test]
        public void CountsFromBeforeTheCollectionAreCredited()
        {
            CleanupSaveData data = Capture(TestRuns.Run(31));
            data.collection = null;
            data.debrisCounts = new[]
            {
                new DebrisCount { id = "metal.2", count = 1_234 }, new DebrisCount { id = "place.Debris_VenusPanel_01", count = 150 }
            };
            var run = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(data)), 10);
            int metal = CleanupCollection.IndexOf("metal.2");
            Assert.AreEqual(1_234, run.Collection.Count(metal));
            Assert.AreEqual(2, run.Collection.Reached(metal));
            Assert.AreEqual(7, run.Collection.Claim(run, metal));
            Assert.AreEqual(2, run.Collection.Reached(CleanupCollection.IndexOf("place.Debris_VenusPanel_01")));
        }

        [Test]
        public void PlacesOutsidePatrolNeedFewer()
        {
            foreach (CollectionEntry entry in CleanupCollection.All.Where(e => e.Chapter > 0))
            {
                bool patrol = entry.Chapter >= CleanupJourney.FirstDestinationChapter && entry.Chapter <= 13;
                Assert.AreEqual(patrol, CleanupCollection.InPatrol(entry.Chapter), entry.Id);
                CollectionEntry regular = CleanupCollection.All.First(e => e.Group == entry.Group && e.Chapter == 4);
                if (!patrol)
                    Assert.Less(entry.Targets[2], regular.Targets[2], entry.Id);
            }
        }

        [Test]
        public void StepsPayFragmentsOnceAndGroupsOpenTitles()
        {
            CleanupSaveData data = TestRuns.Save(1);
            data.debrisCounts = CleanupCollection.All.Select(e => new DebrisCount { id = e.Id, count = 1_000_000 }).ToArray();
            var run = new CleanupRun(data, 10);
            Assert.IsTrue(run.Collection.AnyClaimable);
            Assert.AreEqual(17, run.Collection.Claim(run, 0));
            Assert.AreEqual(0, run.Collection.Claim(run, 0));
            Assert.AreEqual(17 * 87, run.Collection.ClaimAll(run));
            Assert.AreEqual(1496, run.Wallet.Fragments);
            Assert.IsFalse(run.Collection.AnyClaimable);
            foreach (Achievement achievement in CleanupAchievements.All.Where(a => a.Group == "잔해 도감"))
            {
                Assert.IsTrue(run.Achievements.TryClaim(run, achievement), achievement.Id);
                Assert.IsTrue(run.Achievements.HonorOwned(achievement.Honor));
            }
            Assert.AreEqual(1496, run.Wallet.Fragments, "칭호만 준다.");

            CleanupRun fresh = TestRuns.Run(1);
            fresh.DebrisCounts.NoteCleared(fresh, Debris(CleanupBalance.DebrisKind.Light, Vector2Int.zero));
            int light = Enumerable.Range(0, 3).Single(i => fresh.Collection.Count(i) == 1);
            Assert.AreEqual(2, fresh.Collection.Claim(fresh, light), "첫 단계만 받는다.");
        }

        /// <summary>진행 시뮬레이터로 챕터마다 도감이 얼마나 찼는지 잰다.</summary>
        [Test, Explicit("시뮬레이션")]
        public void MeasureCollectionPace()
        {
            var lines = new List<string>();
            var rare = new List<string>();
            var report = ProgressionSimulationTests.Simulate(1000d, 200, "순찰", (run, _, chapter) =>
            {
                string Group(CollectionGroup group)
                {
                    int[] counts = Enumerable.Range(0, CleanupCollection.All.Count).Where(i => CleanupCollection.All[i].Group == group).Select(run.Collection.Count).OrderBy(c => c).ToArray();
                    int[] steps = Enumerable.Range(0, CleanupCollection.All.Count).Where(i => CleanupCollection.All[i].Group == group).Select(run.Collection.Reached).ToArray();
                    return $"{steps.Count(s => s >= 1)}/{steps.Count(s => s >= 2)}/{steps.Count(s => s >= 3)} (중간 {counts[counts.Length / 2]}, 최대 {counts[^1]})";
                }
                int fragments = Enumerable.Range(0, CleanupCollection.All.Count).Sum(i => Enumerable.Range(0, run.Collection.Reached(i)).Sum(CleanupCollection.Reward));
                rare.Add($"| {chapter} | " + string.Join(" | ", Enumerable.Range(0, CleanupCollection.All.Count).Where(i => CleanupCollection.All[i].Chapter > 0 &&
                    !CleanupCollection.InPatrol(CleanupCollection.All[i].Chapter)).Select(i => $"{CleanupCollection.All[i].Id} {run.Collection.Count(i)}")));
                lines.Add($"{Group(CollectionGroup.Common)} | {Group(CollectionGroup.Destination)} | {Group(CollectionGroup.Boss)} | {fragments} |");
            });
            var text = new StringBuilder("| 챕터 | 시간 | 어디서나 | 목적지 | 보스 | 조각 |\n");
            for (int i = 0; i < lines.Count; i++)
                text.AppendLine($"| {report.Arrivals[i].Chapter} | {report.Arrivals[i].Hours:0.0} | {lines[i]}");
            Debug.Log("[COLLECTION]\n" + text + "순찰에 없는 것\n" + string.Join("\n", rare));
        }
    }
}
