using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 마지막 여행 챕터 다음부터 이어지는 태양계 순찰. 달~해왕성 챕터 데이터를 차례로 다시 쓰고(한 바퀴 50스테이지),
    /// HUD에는 "순찰 N · 구역 이름"으로 보인다. 저장 형식은 그대로이고 순찰 단계는 스테이지 번호로 계산한다.
    /// </summary>
    internal sealed class SolarPatrolTests
    {
        private static int Final => CleanupJourney.FinalStage;
        private static int Lap => CleanupJourney.PatrolLapStages;

        [Test]
        public void PatrolStartsAfterTheJourney()
        {
            Assert.AreEqual(CleanupJourney.FinalChapter * 5, Final);
            Assert.AreEqual(50, Lap);
            Assert.IsFalse(CleanupJourney.IsPatrol(Final));
            Assert.AreEqual($"{CleanupJourney.FinalChapter}-5", new StageInfo(Final).Name);
            Assert.IsTrue(CleanupJourney.IsPatrol(Final + 1));
        }

        [TestCase(1, "순찰 1", "달", 1)]
        [TestCase(5, "순찰 5", "달", 1)]
        [TestCase(6, "순찰 6", "금성", 1)]
        [TestCase(37, "순찰 37", "토성 관측 구역", 1)]
        [TestCase(50, "순찰 50", "해왕성", 1)]
        [TestCase(51, "순찰 51", "달", 2)]
        [TestCase(100, "순찰 100", "해왕성", 2)]
        [TestCase(101, "순찰 101", "달", 3)]
        public void PatrolNamesAndLaps(int step, string name, string chapterName, int lap)
        {
            int stage = Final + step;
            var info = new StageInfo(stage);
            Assert.AreEqual(name, info.Name);
            Assert.AreEqual(chapterName, info.ChapterName);
            Assert.AreEqual(lap, CleanupJourney.PatrolLap(stage));
        }

        [Test]
        public void LapStartsOnlyAtPatrolMoon()
        {
            var starts = Enumerable.Range(1, Final + 3 * Lap).Where(CleanupJourney.StartsLap).ToArray();
            CollectionAssert.AreEqual(new[] { Final + 1, Final + 51, Final + 101 }, starts);
        }

        [Test]
        public void PatrolStagesUseSourceChapterData()
        {
            for (int stage = Final + 1; stage <= Final + 2 * Lap; stage++)
            {
                int source = (stage - Final - 1) % Lap + 1 + (CleanupJourney.FirstDestinationChapter - 1) * CleanupStage.StagesPerChapter;
                var patrol = new StageInfo(stage);
                var original = new StageInfo(source);
                Assert.AreEqual(1, patrol.LayoutVersion, $"{stage}");
                Assert.AreSame(original.Definition, patrol.Definition, $"{stage} → {source}");
                Assert.AreEqual(original.Sub, patrol.Sub);
                // 배치 규칙(챕터 데이터)은 원본과 같고, 무작위 시드와 체력은 스테이지 번호를 따른다. 같은 스테이지는 늘 같은 배치다.
                Assert.AreEqual(StageLayoutTests.Describe(CleanupStage.Build(stage)), StageLayoutTests.Describe(CleanupStage.Build(stage)));
                Assert.AreEqual(original.Height, patrol.Height);
                Assert.AreEqual(original.Rows, patrol.Rows);
                Assert.Greater(patrol.HealthMultiplier, original.HealthMultiplier, "순찰은 체력 곡선이 이어진다.");
            }
        }

        [Test]
        public void PatrolBossesRepeatDestinationBosses()
        {
            Assert.AreEqual("고장 난 달 채굴기", new StageInfo(Final + 5).Boss.displayName);
            Assert.AreEqual("외곽 관측 기지 코어", new StageInfo(Final + Lap).Boss.displayName);
            Assert.AreEqual(BossKind.Charge, CleanupBoss.Kind(new StageInfo(Final + Lap)));
            // 2바퀴부터는 보스가 3구역씩 밀려 나온다(2바퀴 달 구역 = 화성 보스).
            Assert.AreEqual("화성 수송선 잔해", new StageInfo(Final + Lap + 5).Boss.displayName);
        }

        [Test]
        public void FirstLapKeepsZoneBosses()
        {
            for (int stage = Final + 5; stage <= Final + Lap; stage += 5)
            {
                Assert.IsFalse(CleanupJourney.RotatesBoss(stage));
                Assert.AreSame(new StageInfo(stage).Definition.boss, new StageInfo(stage).Boss);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(11)]
        public void LaterLapsRotateBossesThroughEveryDestination(int lap)
        {
            var names = new System.Collections.Generic.HashSet<string>();
            int lapStart = Final + (lap - 1) * Lap;
            for (int zone = 0; zone < 10; zone++)
            {
                int stage = lapStart + zone * 5 + 5;
                var info = new StageInfo(stage);
                Assert.AreEqual(zone, CleanupJourney.PatrolZone(stage));
                Assert.IsTrue(CleanupJourney.RotatesBoss(stage));
                Assert.IsNotNull(info.Boss, $"{stage}");
                int expected = CleanupJourney.FirstDestinationChapter + (zone + (lap - 1) * 3) % 10;
                Assert.AreSame(new StageInfo(expected * 5).Boss, info.Boss, $"{lap}바퀴 구역 {zone}");
                Assert.AreNotEqual(info.Boss.body, info.Definition.backdrop, "배경에 보스 몸체가 겹친다.");
                Assert.AreEqual(info.Boss.pattern, CleanupBoss.Kind(info));
                names.Add(info.Boss.displayName);
            }
            Assert.AreEqual(10, names.Count, "한 바퀴 안에 모든 목적지 보스가 한 번씩 나와야 한다.");
        }

        [Test]
        public void FirstLapCompletionGivesNoChipBonus()
        {
            CleanupRun run = TestRuns.Run(Final + Lap, runCleared: Final + Lap - 1);
            int chips = run.AdvanceStage(10);
            Assert.AreEqual(CleanupResearch.ChipsFor(new StageInfo(Final + Lap)), chips, "1바퀴 완주 보상은 오라 외형이다.");
        }

        [Test]
        public void SecondLapCompletionPaysBonusOnce()
        {
            int end = Final + 2 * Lap;
            CleanupRun run = TestRuns.Run(end, runCleared: end - 1);
            int parts = run.Parts, runChips = run.RunChips;
            int stageChips = CleanupResearch.ChipsFor(new StageInfo(end));
            int chips = run.AdvanceStage(10);
            Assert.AreEqual(stageChips + 100, chips);
            Assert.AreEqual(runChips + stageChips + 100, run.RunChips, "칩은 이번 회차 칩으로 받는다.");
            Assert.AreEqual(parts + stageChips + 100, run.Parts, "부품은 바로 들어온다.");

            // 이미 더 멀리 간 적이 있으면(귀환 뒤 다시 깸) 보너스는 없다.
            CleanupSaveData again = TestRuns.Save(end, runCleared: end - 1);
            again.BestIndex = end + 20;
            var second = new CleanupRun(again, 10);
            Assert.AreEqual(stageChips, second.AdvanceStage(10));
        }

        [Test]
        public void RecordNamesShowPatrolLap()
        {
            Assert.AreEqual($"{CleanupJourney.FinalChapter}-5", CleanupJourney.RecordName(Final));
            Assert.AreEqual("순찰 1 (1바퀴)", CleanupJourney.RecordName(Final + 1));
            Assert.AreEqual("순찰 87 (2바퀴)", CleanupJourney.RecordName(Final + 87));
            CollectionAssert.AreEqual(new[] { 1, 2 }, CleanupJourney.LapsCompleted(Final + 10, Final + Lap * 2 + 1));
            CollectionAssert.IsEmpty(CleanupJourney.LapsCompleted(Final + Lap + 1, Final + Lap * 2));
        }

        [Test]
        public void StrongSaveGetsLapBonusOffline()
        {
            int boss = Final + 2 * Lap;
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(boss).HealthMultiplier * 3d);
            CleanupGrid grid = CleanupStage.Build(boss - 1);
            var run = new CleanupRun(TestRuns.Save(boss - 1, upgrades: new[] { attack, 20, 10, 5 }, research: research), grid.Remaining);
            var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 30d * 60d);
            for (int guard = 0; guard < 50_000_000 && run.Stage <= boss; guard++)
                if (session.Step(0.02d))
                    break;
            Assert.AreEqual(boss + 1, run.Stage);
            int expected = CleanupResearch.ChipsFor(new StageInfo(boss - 1)) + CleanupResearch.ChipsFor(new StageInfo(boss)) + 100;
            Assert.AreEqual(expected, session.Result.Chips, "오프라인 정산에도 바퀴 완주 칩이 들어간다.");
        }

        [Test]
        public void LastBossClearEntersPatrolMoon()
        {
            CleanupRun run = TestRuns.Run(Final);
            run.AdvanceStage(CleanupStage.Build(Final + 1).Remaining);
            Assert.AreEqual(Final + 1, run.Stage);
            Assert.AreEqual(1, run.LayoutVersion);
            Assert.AreEqual("순찰 1", run.Info.Name);
            Assert.AreEqual("달", run.Info.ChapterName);
        }

        [Test]
        public void BossFailReturnsToPatrolChapterStart()
        {
            var info = new StageInfo(Final + 10);
            Assert.AreEqual("순찰 10", info.Name);
            Assert.AreEqual("순찰 6", info.ChapterStartName);
            Assert.AreEqual("4-1", new StageInfo(20).ChapterStartName);
            CleanupRun run = TestRuns.Run(Final + 10);
            Assert.AreEqual(Final + 6, run.ChapterStart);
        }

        [Test]
        public void LayoutZeroPatrolSaveIsReadable()
        {
            // 순찰 이전 규칙에서 66 이후는 공통 배치(버전 0)였다. 그 저장은 그 스테이지를 버전 0으로 마친다.
            int stage = Final + 3;
            CleanupGrid grid = CleanupStage.Build(stage, 0);
            CleanupSaveData data = TestRuns.Save(stage, layoutVersion: 0);
            data.cell = new StageInfo(stage, 0).StartCell;
            data.removed = grid.DebrisCells.Where(e => e.Key == e.Value.Origin).Select(e => e.Key).Take(3).ToArray();
            data.savedAtUtcMs = 1_700_000_000_000L;
            data.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(restored);
            var run = new CleanupRun(restored, grid.Remaining);
            Assert.AreEqual(0, run.LayoutVersion);
            Assert.AreEqual("순찰 3", run.Info.Name);
            run.AdvanceStage(CleanupStage.Build(stage + 1).Remaining);
            Assert.AreEqual(1, run.LayoutVersion, "다음 스테이지부터는 순찰 배치다.");
        }

        [Test]
        public void PatrolChipsArePaidOnceForFirstClear()
        {
            int stage = Final + 4;
            int first = TestRuns.Run(stage, runCleared: stage - 1).AdvanceStage(10);
            Assert.AreEqual(CleanupResearch.ChipsFor(new StageInfo(stage)), first);
            Assert.Greater(first, 0);
            // 같은 회차에서 이미 깬 스테이지(보스 실패 뒤 반복 청소)는 칩을 주지 않는다.
            Assert.AreEqual(0, TestRuns.Run(stage, runCleared: stage).AdvanceStage(10));
        }

        [Test]
        public void StrongSaveClearsPatrolBossOffline()
        {
            int boss = Final + Lap;
            int start = boss - 1;
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(boss).HealthMultiplier * 3d);
            CleanupGrid grid = CleanupStage.Build(start);
            var run = new CleanupRun(TestRuns.Save(start, upgrades: new[] { attack, 20, 10, 5 }, research: research), grid.Remaining);
            var session = new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, 30d * 60d);
            for (int guard = 0; guard < 50_000_000 && run.Stage <= boss; guard++)
                if (session.Step(0.02d))
                    break;
            Assert.AreEqual(boss + 1, run.Stage, "순찰 해왕성 보스를 넘지 못했다.");
            Assert.AreEqual(1, session.Result.BossKills);
            Assert.AreEqual("순찰 50", session.Result.LastBoss);
            Assert.AreEqual("순찰 51", run.Info.Name);
        }
    }
}
