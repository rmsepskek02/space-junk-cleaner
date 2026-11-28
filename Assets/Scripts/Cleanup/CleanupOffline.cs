using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 오프라인 정산(F4 일부). 온라인과 같은 목표 선택·시간 계산으로 잔해를 하나씩 치우고,
    /// 스테이지를 깨면 칩을 적립하고 다음 스테이지 배치를 만들어 이어 간다.
    /// 연구 효과(관통, 영구 공격력, 고철 분석, 자동 강화 장치)도 온라인과 같이 반영한다. 보스는 3단계에서 더한다.
    /// </summary>
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            public double DrawScrap;
            public int AcquiredWeapons;
            public int Chips;
            public double UpgradeScrap;
        }

        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var result = new Result();
            int ownedAtStart = run.OwnedWeapons;
            var path = new Queue<Vector2Int>();
            var shots = new CleanupShots();
            double elapsed = 0d;
            ApplyAutomaticSpending(run, ref result);

            while (elapsed < seconds)
            {
                if (grid.Remaining == 0)
                {
                    elapsed += CleanupBalance.StageClearPause;
                    if (elapsed > seconds)
                        break;
                    grid = CleanupStage.Build(run.Stage + 1);
                    result.Chips += run.AdvanceStage(grid.Remaining);
                    removed.Clear();
                    cell = run.Info.StartCell;
                    result.StagesCleared++;
                    continue;
                }

                if (!grid.TryFindTarget(cell, path, out Vector2Int target))
                    break;

                double stepTime = 1d / run.FlightSpeed;
                while (path.Count > 0 && elapsed + stepTime <= seconds)
                {
                    cell = path.Dequeue();
                    elapsed += stepTime;
                }
                if (path.Count > 0)
                    break;

                shots.Begin(elapsed, run.AimTime);
                int before = removed.Count;
                while (grid.ContainsDebris(target))
                {
                    double next = shots.Next(run);
                    if (next > seconds)
                        break;
                    elapsed = next;
                    shots.FireDue(elapsed, grid, run, removed, cell, target);
                    ApplyAutomaticSpending(run, ref result);
                }

                result.Debris += removed.Count - before;
                if (grid.ContainsDebris(target))
                    break;
                elapsed += CleanupBalance.DepartureTime;
            }
            result.AcquiredWeapons = run.OwnedWeapons & ~ownedAtStart;
            return result;
        }

        private static void ApplyAutomaticSpending(CleanupRun run, ref Result result)
        {
            var spending = run.SpendAutomatically();
            result.DrawScrap += spending.DrawScrap;
            result.UpgradeScrap += spending.UpgradeScrap;
        }
    }
}
