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

        /// <summary>무기 기본 피해. 최종 피해 = 기본 피해 × 공격력 업그레이드 배율(CleanupRun.WeaponDamage).</summary>
        public static double BaseDamage(CleanupWeapon weapon) => weapon == CleanupWeapon.Focused ? 3d : 1d;

        /// <summary>무기 기본 발사 간격. 공격 속도 업그레이드는 CleanupRun.ShotInterval에서 나눈다.</summary>
        public static float ShotInterval(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => 0.86f,
            CleanupWeapon.Focused => 1.1f,
            _ => CleanupBalance.ShotInterval
        };

        public static double SplashDamage(double damage) => damage > 1d ? damage - 1d : 1d;

        public static bool Strike(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int target, double damage,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared = null)
        {
            if (!TryClear(grid, run, removed, target, damage, onCleared))
                return false;

            if (run.Weapon == CleanupWeapon.Pulse)
            {
                double splash = SplashDamage(run.WeaponDamage);
                foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                    TryClear(grid, run, removed, target + offset, splash, onCleared);
            }

            return true;
        }

        private static bool TryClear(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int target, double damage,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared)
        {
            if (!grid.TryHit(target, damage, out double reward, out CleanupBalance.DebrisKind kind))
                return false;

            removed.Add(target);
            double credited = run.CreditCleanup(reward);
            onCleared?.Invoke(target, kind, credited);
            return true;
        }
    }
}
