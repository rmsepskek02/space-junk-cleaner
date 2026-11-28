using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum CleanupWeapon { Laser = 0, Pulse = 1, Focused = 2 }

    internal static class CleanupCombat
    {
        public const int PulseUnlockCost = 40;
        public const int FocusedUnlockCost = 80;

        public static int UnlockCost(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => PulseUnlockCost,
            CleanupWeapon.Focused => FocusedUnlockCost,
            _ => 0
        };

        public static int Damage(CleanupWeapon weapon, int level) => weapon == CleanupWeapon.Focused ? level + 2 : level;

        public static float ShotInterval(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => 0.86f,
            CleanupWeapon.Focused => 1.1f,
            _ => CleanupBalance.ShotInterval
        };

        public static int SplashDamage(int damage) => damage > 1 ? damage - 1 : 1;

        public static bool Strike(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int target, int damage,
            Action<Vector2Int, CleanupBalance.DebrisKind, int> onCleared = null)
        {
            if (!TryClear(grid, run, removed, target, damage, onCleared))
                return false;

            if (run.Weapon == CleanupWeapon.Pulse)
            {
                int splash = SplashDamage(run.LaserDamage);
                foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                    TryClear(grid, run, removed, target + offset, splash, onCleared);
            }

            return true;
        }

        private static bool TryClear(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int target, int damage,
            Action<Vector2Int, CleanupBalance.DebrisKind, int> onCleared)
        {
            if (!grid.TryHit(target, damage, out int reward, out CleanupBalance.DebrisKind kind))
                return false;

            removed.Add(target);
            run.CreditCleanup(reward);
            onCleared?.Invoke(target, kind, reward);
            return true;
        }
    }
}
