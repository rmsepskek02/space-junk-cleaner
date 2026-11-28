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

        /// <summary>무기 기본 피해. 최종 피해 = 기본 피해 × 공격력 업그레이드 × 영구 공격력 연구(CleanupRun.WeaponDamage).</summary>
        public static double BaseDamage(CleanupWeapon weapon) => weapon == CleanupWeapon.Focused ? 3d : 1d;

        /// <summary>무기 기본 발사 간격. 공격 속도 업그레이드는 CleanupRun.ShotInterval에서 나눈다.</summary>
        public static float ShotInterval(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => 0.86f,
            CleanupWeapon.Focused => 1.1f,
            _ => CleanupBalance.ShotInterval
        };

        public static double SplashDamage(double damage) => damage > 1d ? damage - 1d : 1d;

        /// <summary>
        /// from 칸에서 target을 한 번 쏜다. target을 치웠으면 true.
        /// 관통 레이저 연구가 있으면 기본 레이저는 target 뒤 일직선 칸의 잔해에도 피해 × 50%를 준다(F3).
        /// 뒤 잔해를 맞힐 때마다 onPierced에 그 칸을 알린다. 보상은 잔해를 치운 순간 한 번만 확정한다.
        /// </summary>
        public static bool Strike(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int from, Vector2Int target,
            double damage, Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared = null, Action<Vector2Int> onPierced = null)
        {
            Vector2Int targetOrigin = grid.ContainsDebris(target) ? grid.OriginAt(target) : target;
            bool cleared = TryClear(grid, run, removed, target, damage, onCleared);
            if (run.Weapon == CleanupWeapon.Laser && run.Research.PierceCells > 0)
            {
                var direction = new Vector2Int(Math.Sign(target.x - from.x), Math.Sign(target.y - from.y));
                var hit = new HashSet<Vector2Int> { targetOrigin };
                Vector2Int behind = target;
                for (int i = 0; i < run.Research.PierceCells && direction != Vector2Int.zero; i++)
                {
                    behind += direction;
                    if (!grid.IsOpen(behind))
                        break;
                    // 이번 사격에서 이미 맞힌 대상(보스의 다른 칸)은 두 번 맞히지 않는다.
                    if (!grid.ContainsDebris(behind) || !hit.Add(grid.OriginAt(behind)))
                        continue;
                    onPierced?.Invoke(behind);
                    TryClear(grid, run, removed, behind, damage * CleanupResearch.PierceRatio, onCleared);
                }
            }

            if (!cleared)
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
            if (!grid.TryHit(target, damage, out double reward, out CleanupBalance.DebrisKind kind, out Vector2Int origin))
                return false;

            removed.Add(origin);
            double credited = run.CreditCleanup(reward);
            onCleared?.Invoke(origin, kind, credited);
            return true;
        }
    }
}
