using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            public double DrawScrap;
            public int AcquiredWeapons;
        }

        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var result = new Result();
            int ownedAtStart = run.OwnedWeapons;
            var path = new Queue<Vector2Int>();
            var shots = new CleanupShots();
            double elapsed = 0d;
            result.DrawScrap += run.AutoDrawAvailable();

            while (elapsed < seconds)
            {
                if (grid.Remaining == 0)
                {
                    elapsed += CleanupBalance.StageClearPause;
                    if (elapsed > seconds)
                        break;
                    grid = CleanupStage.Build(run.Stage + 1);
                    run.AdvanceStage(grid.Remaining);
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
                    result.DrawScrap += run.AutoDrawAvailable();
                }

                result.Debris += removed.Count - before;
                if (grid.ContainsDebris(target))
                    break;
                elapsed += CleanupBalance.DepartureTime;
            }
            result.AcquiredWeapons = run.OwnedWeapons & ~ownedAtStart;
            return result;
        }
    }
}
