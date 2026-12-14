using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보상 1회 지급. 대상마다 보상이 한 번만 확정되고, 받은 고철 합계가 지급 내역과 같다.</summary>
    internal sealed class RewardOnceTests
    {
        private static void AssertCreditsMatch(CleanupRun run, double scrapBefore, List<(Vector2Int Origin, double Credited)> credits,
            List<Vector2Int> removed)
        {
            Assert.AreEqual(credits.Count, credits.Select(c => c.Origin).Distinct().Count(), "같은 대상에 보상을 두 번 줬다.");
            CollectionAssert.AreEquivalent(credits.Select(c => c.Origin), removed, "지급 내역과 제거 목록이 다르다.");
            Assert.AreEqual(scrapBefore + credits.Sum(c => c.Credited), run.Scrap, 1e-9, "고철 증가가 지급 합계와 다르다.");
        }

        [Test]
        public void RepeatedHitsOnSameDebrisCreditOnce()
        {
            var grid = new CleanupGrid(5, 6);
            var target = new Vector2Int(2, 3);
            grid.Add(target, CleanupBalance.DebrisKind.Heavy, 10d, 8d);
            CleanupRun run = TestRuns.Run(1, upgrades: new[] { 2, 0, 0, 0 }, debris: 1); // 한 발 3
            var removed = new List<Vector2Int>();
            var credits = new List<(Vector2Int, double)>();
            for (int shot = 0; shot < 8; shot++)
                credits.AddRange(TestRuns.Fire(grid, run, removed, new Vector2Int(2, 2), target));

            Assert.AreEqual(1, credits.Count);
            Assert.AreEqual(8d, credits[0].Item2);
            AssertCreditsMatch(run, 0d, credits, removed);
            Assert.AreEqual(1, run.ClearedDebris);
            Assert.AreEqual(0, grid.Remaining);
        }

        [Test]
        public void PierceHitsEachDebrisBehindOnce()
        {
            var grid = new CleanupGrid(5, 8);
            grid.Add(new Vector2Int(2, 3), CleanupBalance.DebrisKind.Light, 2d, 3d);
            grid.Add(new Vector2Int(2, 4), CleanupBalance.DebrisKind.Light, 2d, 3d);
            grid.Add(new Vector2Int(2, 5), CleanupBalance.DebrisKind.Light, 2d, 3d);
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Pierce] = 2;
            CleanupRun run = TestRuns.Run(1, upgrades: new[] { 3, 0, 0, 0 }, research: research, debris: 3); // 4, 관통 2
            var removed = new List<Vector2Int>();
            var credits = TestRuns.Fire(grid, run, removed, new Vector2Int(2, 2), new Vector2Int(2, 3));

            Assert.AreEqual(3, credits.Count, "앞 잔해와 뒤 두 칸을 모두 치우지 않았다.");
            AssertCreditsMatch(run, 0d, credits, removed);
            Assert.AreEqual(0, TestRuns.Fire(grid, run, removed, new Vector2Int(2, 2), new Vector2Int(2, 3)).Count);
        }

        [Test]
        public void FuelChainCreditsSharedNeighbourOnce()
        {
            // 두 연료통과 둘 모두에 맞닿은 잔해. 폭발 두 번에 휘말려도 보상은 한 번이다.
            var grid = new CleanupGrid(7, 7);
            var fuelA = new Vector2Int(2, 3);
            var fuelB = new Vector2Int(3, 3);
            var shared = new Vector2Int(3, 4);
            var onlyB = new Vector2Int(4, 3);
            foreach (Vector2Int cell in new[] { fuelA, fuelB, shared, onlyB })
                grid.Add(cell, CleanupBalance.DebrisKind.Metal, 2d, 4d);
            grid.MakeSpecial(fuelA, DebrisSpecial.Fuel, 2d, 4d);
            grid.MakeSpecial(fuelB, DebrisSpecial.Fuel, 2d, 4d);
            CleanupRun run = TestRuns.Run(1, upgrades: new[] { 1, 0, 0, 0 }, debris: 4);
            var removed = new List<Vector2Int>();
            var explosions = new List<Vector2Int>();
            CleanupCombat.Exploded = explosions.Add;
            List<(Vector2Int, double)> credits;
            try
            {
                credits = TestRuns.Fire(grid, run, removed, new Vector2Int(2, 2), fuelA);
            }
            finally
            {
                CleanupCombat.Exploded = null;
            }

            CollectionAssert.AreEqual(new[] { fuelA, fuelB }, explosions);
            Assert.AreEqual(4, credits.Count);
            AssertCreditsMatch(run, 0d, credits, removed);
            Assert.AreEqual(0, grid.Remaining);
        }

        [Test]
        public void BossTakesOneHitPerShotAcrossItsNineCells()
        {
            var grid = new CleanupGrid(9, 9);
            var center = new Vector2Int(4, 5);
            grid.AddBoss(center, 100d, 50d);
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Pierce] = 2;
            CleanupRun run = TestRuns.Run(5, upgrades: new[] { 9, 0, 0, 0 }, research: research, debris: 1); // 10, 관통이 보스 칸을 다시 지난다
            var removed = new List<Vector2Int>();
            var credits = TestRuns.Fire(grid, run, removed, new Vector2Int(4, 3), new Vector2Int(4, 4));
            Assert.AreEqual(0, credits.Count);
            Assert.AreEqual(90d, grid.BossHealth, 1e-9, "한 사격에서 보스를 두 번 이상 맞혔다.");

            for (int shot = 0; shot < 20 && grid.HasBoss; shot++)
                credits.AddRange(TestRuns.Fire(grid, run, removed, new Vector2Int(4, 3), new Vector2Int(4, 4)));
            Assert.AreEqual(1, credits.Count);
            Assert.AreEqual(center, credits[0].Item1);
            AssertCreditsMatch(run, 0d, credits, removed);
            foreach (Vector2Int cell in CleanupGrid.BossCells(center))
                Assert.IsFalse(grid.ContainsDebris(cell));
            Assert.AreEqual(0, grid.Remaining);
        }

        [Test]
        public void CrateGivesPartOnFirstClearAndScrapOnRepeat()
        {
            CleanupRun first = TestRuns.Run(3, upgrades: new[] { 9, 0, 0, 0 });
            CleanupRun repeat = TestRuns.Run(3, upgrades: new[] { 9, 0, 0, 0 }, runCleared: 3);
            foreach ((CleanupRun run, bool firstClear) in new[] { (first, true), (repeat, false) })
            {
                var grid = new CleanupGrid(5, 5);
                var cell = new Vector2Int(2, 2);
                grid.Add(cell, CleanupBalance.DebrisKind.Metal, 3d, 4d);
                grid.MakeSpecial(cell, DebrisSpecial.Crate, 3d, 4d);
                int parts = run.Parts;
                var removed = new List<Vector2Int>();
                var credits = TestRuns.Fire(grid, run, removed, new Vector2Int(2, 1), cell);
                Assert.AreEqual(1, credits.Count);
                AssertCreditsMatch(run, 0d, credits, removed);
                double heavyReward = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, run.Info).Reward;
                if (firstClear)
                {
                    Assert.AreEqual(parts + 1, run.Parts, "처음 깨는 스테이지에서 부품을 받지 못했다.");
                    Assert.AreEqual(4d, credits[0].Item2);
                }
                else
                {
                    Assert.AreEqual(parts, run.Parts, "다시 깨는 스테이지에서 부품을 받았다.");
                    Assert.AreEqual(heavyReward * 2d, credits[0].Item2);
                }
            }
        }

        [Test]
        public void OfflineProgressKeepsDebrisCountsConsistent([Values(3, 7, 18)] int stage)
        {
            CleanupGrid grid = CleanupStage.Build(stage);
            int attack = (int)System.Math.Round(new StageInfo(stage).HealthMultiplier);
            var run = new CleanupRun(TestRuns.Save(stage, upgrades: new[] { attack, 10, 5, 0 }), grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            int total = grid.Remaining;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 20d);
            Assert.AreEqual(stage, run.Stage, "20초 안에 스테이지가 끝나 비교할 수 없다.");
            Assert.Greater(result.Debris, 0);
            Assert.AreEqual(total, run.ClearedDebris + grid.Remaining, "청소 수 + 남은 잔해가 스테이지 잔해 수와 다르다.");
            Assert.AreEqual(removed.Count, removed.Distinct().Count());
            Assert.AreEqual(run.ClearedDebris, removed.Count);
        }
    }
}
