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
                int damage = run.WeaponDamage;
                int shots = (grid.HealthAt(target) + damage - 1) / damage;
                double cost = path.Count / (double)CleanupBalance.FlightSpeed +
                    CleanupBalance.AimTime + (shots - 1) * (double)CleanupCombat.ShotInterval(run.Weapon);
                if (seconds < cost)
                    break;

                while (path.TryDequeue(out Vector2Int next))
                    cell = next;

                CleanupCombat.Strike(grid, run, removed, target, shots * damage);
                seconds -= cost + CleanupBalance.DepartureTime;
            }
        }
    }
}
