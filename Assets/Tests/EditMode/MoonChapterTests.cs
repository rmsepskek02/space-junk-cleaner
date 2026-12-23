using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 달 4챕터 규칙 확인(실기기 기록 MOON-02~04 중 Editor에서 판정할 수 있는 부분).
    /// 4-3 연료통 연쇄 순서, 4-5 고장 난 달 채굴기의 낙하 주기와 실패 뒤 재도전, 배치 변경 전 저장 이어하기.
    /// </summary>
    internal sealed class MoonChapterTests
    {
        private const int Crater = 18;   // 4-3
        private const int Landing = 20;  // 4-5
        private const int DrawSeed = 20261214;

        private static CleanupSaveData SaveAt(int stage, int layoutVersion, int attack, int runCleared)
        {
            return new CleanupSaveData
            {
                version = CleanupSave.Version,
                layoutVersion = layoutVersion,
                stage = stage,
                bestStage = stage,
                runCleared = runCleared,
                drawSeed = DrawSeed,
                autoDraw = true,
                autoMerge = true,
                removed = new Vector2Int[0],
                upgrades = new[] { attack, 20, 10, 5 },
            };
        }

        private static List<Vector2Int> FuelCells(CleanupGrid grid)
        {
            var cells = new List<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                if (entry.Key == entry.Value.Origin && grid.SpecialAt(entry.Key) == DebrisSpecial.Fuel)
                    cells.Add(entry.Key);
            return cells;
        }

        // ---- MOON-02 연료통 연쇄 ----

        [Test]
        public void CraterHasAdjacentFuelPairThatChainsInOrder()
        {
            CleanupGrid grid = CleanupStage.Build(Crater);
            List<Vector2Int> fuel = FuelCells(grid);
            (Vector2Int first, Vector2Int second) = (default, default);
            bool found = false;
            foreach (Vector2Int a in fuel)
            foreach (Vector2Int b in fuel)
                if (!found && (b - a == Vector2Int.right || b - a == Vector2Int.up))
                {
                    (first, second, found) = (a, b, true);
                }
            Assert.IsTrue(found, "4-3 최신 배치에 맞닿은 연료통 두 개가 없다.");

            // 연료통(금속 체력)을 한 발에 깨는 공격력. 폭발 피해(대형 체력의 60%)는 연료통 체력보다 크다.
            var info = new StageInfo(Crater);
            Assert.Greater(CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, info).Health * CleanupStage.FuelBlastRatio,
                CleanupStage.Stats(CleanupBalance.DebrisKind.Metal, info).Health);
            int attack = (int)System.Math.Ceiling(info.HealthMultiplier * 4d);
            var run = new CleanupRun(SaveAt(Crater, info.LayoutVersion, attack, Crater - 1), grid.Remaining);
            var removed = new List<Vector2Int>();
            var explosions = new List<Vector2Int>();
            int before = grid.Remaining;
            var depths = new List<int>();
            CleanupCombat.Exploded = cell =>
            {
                explosions.Add(cell);
                depths.Add(CleanupCombat.BlastDepth);
            };
            try
            {
                CleanupCombat.Fire(grid, run, removed, CleanupWeapon.Laser, first + Vector2Int.left, first,
                    null, null, null);
            }
            finally
            {
                CleanupCombat.Exploded = null;
            }

            Assert.GreaterOrEqual(explosions.Count, 2, "연쇄 폭발이 일어나지 않았다.");
            Assert.AreEqual(first, explosions[0], "처음 터진 연료통이 맞힌 연료통이 아니다.");
            Assert.AreEqual(second, explosions[1], "맞닿은 두 번째 연료통이 바로 이어서 터지지 않았다.");
            // AND-T31: 화면은 이 단계로 연쇄를 차례로 보여 준다.
            Assert.AreEqual(0, depths[0], "직접 맞힌 연료통은 바로 터져야 한다.");
            Assert.AreEqual(1, depths[1], "휘말린 연료통은 한 단계 늦어야 한다.");
            Assert.AreEqual(0, CleanupCombat.BlastDepth, "사격이 끝나면 단계가 0으로 돌아와야 한다.");
            CollectionAssert.Contains(removed, first);
            CollectionAssert.Contains(removed, second);
            Assert.Greater(removed.Count, 2, "폭발에 휘말린 주변 잔해가 없다.");
            Assert.AreEqual(before - removed.Count, grid.Remaining);
        }

        // ---- MOON-03 고장 난 달 채굴기 ----

        [Test]
        public void MinerUsesBarrierPattern()
        {
            // 12-15 목적지 보스 전용 패턴: 달 채굴기는 암석 장벽.
            var info = new StageInfo(Landing);
            Assert.IsTrue(info.IsBossStage);
            Assert.AreEqual("고장 난 달 채굴기", CleanupBoss.Name(info));
            Assert.AreEqual(BossKind.Barrier, CleanupBoss.Kind(info));
            Assert.IsNotNull(info.Boss);

            // 10초 주기, 1초 예고 뒤 장벽. 60초 안에 5번(11, 21, … 51초).
            Assert.AreEqual(60f, CleanupBoss.TimeLimit);
            var landings = Enumerable.Range(1, 6).Select(k => CleanupBoss.LandingTime(BossKind.Barrier, k)).ToArray();
            CollectionAssert.AreEqual(new[] { 11f, 21f, 31f, 41f, 51f, 61f }, landings);
            var run = new CleanupRun(SaveAt(Landing, info.LayoutVersion, 1, Landing - 1), 0);
            Assert.AreEqual(CleanupBoss.TimeLimit, run.Research.BossTimeLimit, 1e-6, "연구 없는 제한 시간이 60초가 아니다.");
        }

        [Test]
        public void MinerRaisesHardBarriersAwayFromRobotAndKeepsAnAttackCell()
        {
            var info = new StageInfo(Landing);
            double heavy = CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Heavy, info).Health;
            for (int seed = 0; seed < 50; seed++)
            {
                CleanupGrid grid = CleanupStage.Build(Landing);
                List<Vector2Int> ring = CleanupBoss.AttackRing(grid).ToList();
                Vector2Int robot = ring.First(grid.IsEmpty);
                var forbidden = new HashSet<Vector2Int> { robot };
                var random = new System.Random(seed);
                for (int volley = 0; volley < 3; volley++)
                {
                    var picks = CleanupBoss.PickVolley(info, grid, forbidden, random);
                    Assert.LessOrEqual(picks.Count, CleanupBoss.BarrierPerVolley);
                    foreach ((Vector2Int cell, CleanupBalance.DebrisKind kind) in picks)
                    {
                        Assert.AreNotEqual(robot, cell, $"seed {seed}: 로봇 칸에 장벽이 선다.");
                        Assert.AreEqual(CleanupBalance.DebrisKind.Heavy, kind);
                        CollectionAssert.Contains(ring, cell);
                    }
                    List<Vector2Int> landed = CleanupBoss.Land(BossKind.Barrier, grid, info, picks, forbidden);
                    foreach (Vector2Int cell in landed)
                    {
                        Assert.IsTrue(grid.IsBarrier(cell));
                        Assert.AreEqual(heavy * CleanupBoss.BarrierHealth, grid.HealthAt(cell), 1e-6);
                    }
                    Assert.LessOrEqual(grid.BarrierCount, CleanupBoss.MaxBarriers);
                    Assert.GreaterOrEqual(ring.Count(grid.IsEmpty), 1, $"seed {seed}: 공격 자리가 남지 않았다.");
                }
                Assert.AreEqual(0, grid.FragmentCount, "장벽은 파편 수에 들지 않는다.");
            }
            // 첫 장벽은 3개 선다(빈 공격 자리가 충분할 때).
            CleanupGrid first = CleanupStage.Build(Landing);
            Assert.AreEqual(CleanupBoss.BarrierPerVolley,
                CleanupBoss.PickVolley(info, first, new HashSet<Vector2Int>(), new System.Random(1)).Count);
        }

        [Test]
        public void MinerFailureFarmsChapterThenRetries()
        {
            // 공격력이 낮은 저장으로 4-5에 도전한다. 실패 → 4-1부터 반복 청소 → 강화 뒤 4-5 재도전이 이어져야 한다.
            int layout = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(Landing));
            CleanupGrid grid = CleanupStage.Build(Landing, layout);
            // 잔해는 치우되 보스(대형 체력의 20배 안팎)는 60초 안에 못 잡는 공격력.
            int attack = (int)System.Math.Round(new StageInfo(Landing, layout).HealthMultiplier * 0.15d);
            var run = new CleanupRun(SaveAt(Landing, layout, attack, Landing - 1), grid.Remaining);
            var removed = new List<Vector2Int>();
            // 실제 정산처럼 한 정산(Session)을 잘게 나눠 진행하며 지나간 스테이지를 기록한다.
            var session = new CleanupOffline.Session(grid, run, removed, run.Info.StartCell, 6 * 60 * 60d);
            var visited = new List<string>();
            int fails = 0, kills = 0;
            for (int guard = 0; guard < 50_000_000 && kills == 0 && fails < 2; guard++)
            {
                bool done = session.Step(0.02d);
                fails = session.Result.BossFails;
                kills = session.Result.BossKills;
                string where = (run.Farming ? "farm " : "") + run.Info.Name;
                if (visited.Count == 0 || visited[visited.Count - 1] != where)
                    visited.Add(where);
                if (done)
                    break;
            }
            string path = string.Join(" → ", visited);
            TestContext.WriteLine(path);
            Assert.GreaterOrEqual(fails, 1, "약한 저장인데 실패하지 않았다: " + path);
            Assert.IsTrue(fails >= 2 || kills >= 1, "실패 뒤 두 번째 도전이 없었다: " + path);
            StringAssert.Contains("4-5 → farm 4-1 → farm 4-2 → farm 4-3 → farm 4-4 → 4-5", path,
                "실패 뒤 4-1~4-4 반복 청소를 거쳐 4-5에 다시 도전하지 않았다.");
        }

        // ---- MOON-04 배치 변경 전 저장 이어하기 ----

        [Test]
        public void VersionNineSaveMigratesToLayoutZero()
        {
            CleanupSaveData data = Baseline();
            data.version = 9;
            data.layoutVersion = 1;
            CleanupSaveData decoded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(decoded);
            Assert.AreEqual(CleanupSave.Version, decoded.version);
            Assert.AreEqual(0, decoded.layoutVersion);
        }

        [Test]
        public void OldLayoutSaveContinuesThenNextStageUsesLatestLayout()
        {
            Assert.GreaterOrEqual(CleanupChapter.LatestLayout(4), 1);
            CleanupGrid old = CleanupStage.Build(Crater, 0);
            var cleared = old.DebrisCells.Where(e => e.Key == e.Value.Origin && !e.Value.IsBoss)
                .Select(e => e.Key).OrderBy(c => c.y).ThenBy(c => c.x).Take(5).ToArray();

            CleanupSaveData data = Baseline();
            data.stage = Crater;
            data.bestStage = Crater;
            data.runCleared = Crater - 1;
            data.layoutVersion = 0;
            data.removed = cleared;
            data.cell = new StageInfo(Crater, 0).StartCell;
            data.upgrades = new[] { (int)System.Math.Round(new StageInfo(Crater).HealthMultiplier), 20, 10, 5 };
            CleanupSaveData restored = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(restored, "배치 버전 0 저장을 읽지 못했다.");
            Assert.AreEqual(0, restored.layoutVersion);

            // CleanupPrototype.Awake와 같은 순서로 복원한다.
            CleanupGrid grid = CleanupStage.Build(restored.stage, restored.layoutVersion);
            var run = new CleanupRun(restored, grid.Remaining);
            var removed = new List<Vector2Int>(restored.removed);
            foreach (Vector2Int c in removed)
                grid.RemoveRestoredDebris(c);
            Vector2Int cell = restored.cell;
            Assert.AreEqual(0, run.LayoutVersion);
            Assert.AreEqual(old.Remaining - cleared.Length, grid.Remaining);
            Assert.AreNotEqual(StageLayoutTests.Describe(CleanupStage.Build(Crater, 1)), StageLayoutTests.Describe(CleanupStage.Build(Crater, 0)));
            int remainingOld = grid.Remaining;

            var session = new CleanupOffline.Session(grid, run, removed, cell, 60 * 60d);
            for (int guard = 0; guard < 50_000_000 && run.Stage == Crater; guard++)
            {
                bool done = session.Step(0.02d);
                if (run.Stage == Crater)
                {
                    Assert.AreEqual(0, run.LayoutVersion, "4-3 도중 배치 버전이 바뀌었다.");
                    Assert.AreEqual(removed.Count, removed.Distinct().Count(), "같은 잔해를 두 번 치웠다.");
                    foreach (Vector2Int c in cleared)
                        Assert.IsFalse(session.Grid.ContainsDebris(c), "저장에서 치운 잔해가 다시 생겼다.");
                }
                if (done)
                    break;
            }
            grid = session.Grid;
            int debris = session.Result.Debris;
            int chips = session.Result.Chips;
            Assert.AreEqual(Crater + 1, run.Stage, "4-3을 깨지 못했다.");
            // 전환한 호출에서 4-4 잔해를 치웠을 수 있으므로 그만큼 뺀다(전환 때 removed를 비운다).
            Assert.AreEqual(remainingOld, debris - removed.Count, "4-3에서 치운 잔해 수가 남은 잔해와 다르다.");
            Assert.AreEqual(CleanupResearch.ChipsFor(new StageInfo(Crater, 0)), chips, "4-3 칩을 한 번만 받지 않았다.");
            Assert.AreEqual(CleanupChapter.LatestLayout(4), run.LayoutVersion, "4-4가 최신 배치를 쓰지 않는다.");

            CleanupGrid latest = CleanupStage.Build(Crater + 1, run.LayoutVersion);
            foreach (var entry in grid.DebrisCells)
            {
                Assert.IsTrue(latest.ContainsDebris(entry.Key), $"{entry.Key}: 4-4 최신 배치에 없는 잔해.");
                Assert.AreEqual(latest.OriginAt(entry.Key), entry.Value.Origin);
            }
            Assert.AreEqual(latest.Remaining - removed.Count, grid.Remaining);
        }

        private static CleanupSaveData Baseline()
        {
            CleanupGrid grid = CleanupStage.Build(1);
            var run = new CleanupRun(null, grid.Remaining);
            return CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
        }
    }
}
