using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오프라인 정산을 작은 단위로 나눠 끝까지 계산한 결과가 한 번에 계산한 결과와 같다(기술서 10.3).</summary>
    internal sealed class OfflineSettlementTests
    {
        private const int DrawSeed = 20261212;

        private sealed class Outcome
        {
            public CleanupOffline.Result Result;
            public CleanupRun Run;
            public CleanupGrid Grid;
            public Vector2Int Cell;
            public List<Vector2Int> Removed;
            public int Steps = 1;
        }

        private static Outcome Settle(int stage, double seconds, bool chunked)
        {
            int layout = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(stage));
            var saved = new CleanupSaveData
            {
                version = CleanupSave.Version,
                layoutVersion = layout,
                stage = stage,
                bestStage = stage,
                drawSeed = DrawSeed,
                autoDraw = true,
                autoMerge = true,
                removed = new Vector2Int[0],
                // 스테이지 체력 배율(1.44^(n-1))만큼 공격력을 줘 앞 스테이지와 비슷한 속도로 청소하게 한다.
                upgrades = new[] { (int)System.Math.Round(new StageInfo(stage, layout).HealthMultiplier), 20, 10, 5 },
            };
            CleanupGrid grid = CleanupStage.Build(stage, layout);
            var run = new CleanupRun(saved, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result;
            int steps = 1;
            if (chunked)
            {
                var session = new CleanupOffline.Session(grid, run, removed, cell, seconds);
                int guard = 0;
                // 아주 작은 예산으로 여러 번 나눠 계산한다. 예산이 0이면 진행하지 않으므로 0보다 크게 둔다.
                while (!session.Step(0.02d))
                    Assert.Less(++guard, 50_000_000, "정산이 끝나지 않는다.");
                Assert.Greater(session.Steps, 1, "나눠 계산하지 않았다.");
                steps = session.Steps;
                grid = session.Grid;
                cell = session.Cell;
                result = session.Result;
            }
            else
            {
                result = CleanupOffline.Advance(ref grid, run, removed, ref cell, seconds);
            }
            return new Outcome { Result = result, Run = run, Grid = grid, Cell = cell, Removed = removed, Steps = steps };
        }

        private static string Describe(Outcome outcome)
        {
            CleanupOffline.Result r = outcome.Result;
            CleanupRun run = outcome.Run;
            var text = new StringBuilder();
            text.Append(string.Format(CultureInfo.InvariantCulture,
                "debris={0} stages={1} draws={2} merges={3} acquired={4} chips={5} crateParts={6} upgradeScrap={7:R} " +
                "bossKills={8} bossFails={9} lastBoss={10} levelsBefore=[{11}] upgradesBefore=[{12}]\n",
                r.Debris, r.StagesCleared, r.Draws, r.Merges, r.AcquiredWeapons, r.Chips, r.CrateParts, r.UpgradeScrap,
                r.BossKills, r.BossFails, r.LastBoss, Join(r.LevelsBefore), Join(r.UpgradesBefore)));
            text.Append(string.Format(CultureInfo.InvariantCulture,
                "run stage={0} layout={1} cleared={2}/{3} scrap={4:R} upgrades=[{5}] runChips={6} parts={7} draws={8} " +
                "owned={9} farming={10} levels=[{11}]\n",
                run.Stage, run.LayoutVersion, run.ClearedDebris, run.TotalDebris, run.Scrap, Join(run.Upgrades.Levels),
                run.RunChips, run.Parts, run.DrawCount, run.OwnedWeapons, run.Farming, Join(CleanupOffline.Levels(run))));
            text.Append($"cell={outcome.Cell} removed=[{string.Join(" ", outcome.Removed)}]\n");
            text.Append(StageLayoutTests.Describe(outcome.Grid));
            return text.ToString();
        }

        private static string Join(int[] values) => values == null ? "null" : string.Join(",", values);

        [TestCase(1, 300d)]
        [TestCase(1, 1800d)]
        [TestCase(13, 300d)]
        [TestCase(18, 300d)]
        [TestCase(1, 8d * 3600d)] // 출시 기본 상한
        [TestCase(18, 12d * 3600d)] // 장기 정산 연구 최대 상한
        public void ChunkedSettlementMatchesSinglePass(int stage, double seconds)
        {
            Outcome single = Settle(stage, seconds, chunked: false);
            Outcome chunked = Settle(stage, seconds, chunked: true);
            Assert.GreaterOrEqual(single.Result.Debris, 10, "정산 동안 치운 잔해가 너무 적어 비교 의미가 없다.");
            TestContext.Out.WriteLine($"stage={stage} seconds={seconds} debris={single.Result.Debris} " +
                $"stagesCleared={single.Result.StagesCleared} bossKills={single.Result.BossKills} " +
                $"bossFails={single.Result.BossFails} endStage={single.Run.Stage} chunkSteps={chunked.Steps}");
            Assert.AreEqual(Describe(single), Describe(chunked));
        }
    }
}
