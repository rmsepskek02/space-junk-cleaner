using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class CleanupOffline
    {
        public static void Advance(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var path = new Queue<Vector2Int>();
            while (seconds >= CleanupBalance.AimTime && !run.IsComplete &&
                grid.TryFindTarget(cell, path, out Vector2Int target))
            {
                int shots = (grid.HealthAt(target) + run.LaserDamage - 1) / run.LaserDamage;
                double cost = path.Count / (double)CleanupBalance.FlightSpeed +
                    CleanupBalance.AimTime + (shots - 1) * (double)CleanupBalance.ShotInterval;
                if (seconds < cost)
                    break;

                while (path.TryDequeue(out Vector2Int next))
                    cell = next;

                grid.TryHit(target, shots * run.LaserDamage, out int reward);
                removed.Add(target);
                run.CreditCleanup(reward);
                seconds -= cost + CleanupBalance.DepartureTime;
            }
        }
    }
}
