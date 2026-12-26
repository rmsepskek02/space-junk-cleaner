using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>치운 잔해의 종류별 개수 기록(12-26).</summary>
    internal sealed class DebrisCountTests
    {
        private static CleanupGrid.Debris Debris(CleanupBalance.DebrisKind kind, Vector2Int cell, DebrisSpecial special = DebrisSpecial.None,
            bool boss = false, bool fragment = false, bool drone = false, bool barrier = false) =>
            new(kind, 1d, 1d, cell, boss, fragment, drone, special, barrier);

        private static CleanupSaveData Capture(CleanupRun run) =>
            CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1);

        private static int Total(CleanupRun run) => run.DebrisCounts.Capture().Sum(line => line.count);

        [Test]
        public void CountsTheKindThatIsShown()
        {
            // 5-4는 금성 태양전지판이 나오는 곳.
            CleanupRun run = TestRuns.Run(24);
            foreach (CleanupBalance.DebrisKind kind in new[] { CleanupBalance.DebrisKind.Light, CleanupBalance.DebrisKind.Metal })
                for (int x = 0; x < 9; x++)
                {
                    var cell = new Vector2Int(x, 7);
                    string id = CleanupDebrisCounts.PlainId(kind, CleanupArt.VariantOf(cell, CleanupDebrisCounts.Variants));
                    int before = run.DebrisCounts.Count(id);
                    run.DebrisCounts.NoteCleared(run, Debris(kind, cell));
                    Assert.AreEqual(before + 1, run.DebrisCounts.Count(id));
                    Assert.AreEqual(CleanupArt.Debris(kind, cell), CleanupArt.DebrisVariant(kind, CleanupArt.VariantOf(cell, CleanupDebrisCounts.Variants)));
                }
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one));
            Assert.AreEqual(1, run.DebrisCounts.Count("place." + new StageInfo(24).Definition.heavyDebris.name));
            foreach (CleanupBalance.DebrisKind kind in Enum.GetValues(typeof(CleanupBalance.DebrisKind)))
                Assert.IsNull(CleanupArt.DebrisVariant(kind, CleanupDebrisCounts.Variants), "그림 수가 바뀌면 종류도 늘려야 한다.");

            int total = Total(run);
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one, boss: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one, fragment: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one, drone: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one, barrier: true));
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Heavy, Vector2Int.one, DebrisSpecial.Bomb));
            Assert.AreEqual(total, Total(run), "보스전에서만 생기는 것은 세지 않는다.");
        }

        [Test]
        public void OfflineCleaningCountsDebrisAndBosses()
        {
            CleanupGrid grid = CleanupStage.Build(4);
            var run = new CleanupRun(TestRuns.Save(4, new[] { 100_000, 50, 50, 0 }), grid.Remaining);
            Assert.IsTrue(new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 600d).Step(double.PositiveInfinity));
            Assert.Greater(run.Stage, 6);
            Assert.AreEqual(1, run.DebrisCounts.Count(CleanupDebrisCounts.BossId(1)));
            // 전체 잔해 기록에는 보스와 보스 파편도 들어 있다.
            Assert.LessOrEqual(Total(run), run.Missions.Stat(MissionStat.Debris));
            Assert.Greater(Total(run), run.Missions.Stat(MissionStat.Debris) * 0.7d);
        }

        [Test]
        public void PatrolBossCountsAsOriginalBoss()
        {
            CleanupRun run = TestRuns.Run(1);
            int patrol = CleanupJourney.FinalChapter + 1;
            run.DebrisCounts.NoteBoss(patrol);
            Assert.AreEqual(1, run.DebrisCounts.Count(CleanupDebrisCounts.BossId(CleanupJourney.SourceChapter(patrol))));
        }

        [Test]
        public void SavesKeepCountsReturnsAndUnknownKinds()
        {
            CleanupRun run = TestRuns.Run(24);
            run.DebrisCounts.NoteCleared(run, Debris(CleanupBalance.DebrisKind.Light, Vector2Int.zero, DebrisSpecial.Fuel));
            CleanupSaveData data = Capture(run);
            data.debrisCounts = data.debrisCounts.Concat(new[]
            {
                new DebrisCount { id = "place.나중에_생긴_잔해", count = 7 }, new DebrisCount { id = "light.1", count = -2 }, default
            }).ToArray();
            data = CleanupSave.Decode(JsonUtility.ToJson(data));
            var loaded = new CleanupRun(data, 10);
            Assert.AreEqual(1, loaded.DebrisCounts.Count(CleanupDebrisCounts.Fuel));
            Assert.AreEqual(7, loaded.DebrisCounts.Count("place.나중에_생긴_잔해"));
            Assert.AreEqual(0, loaded.DebrisCounts.Count("light.1"));
            Assert.AreEqual(2, Capture(loaded).debrisCounts.Length);

            loaded.GrantRunChips(1000);
            loaded.Return(CleanupStage.Build(1).Remaining);
            Assert.AreEqual(1, loaded.DebrisCounts.Count(CleanupDebrisCounts.Fuel), "귀환해도 남는다.");

            data.debrisCounts = null;
            Assert.IsEmpty(new CleanupRun(data, 10).DebrisCounts.Capture(), "기록이 없는 저장도 열린다.");
        }
    }
}
