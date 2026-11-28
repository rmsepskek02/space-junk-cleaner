using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal enum CleanupWeapon { Laser = 0, Pulse = 1, Focused = 2, Chain = 3, Twin = 4, Cutter = 5 }

    internal static class CleanupCombat
    {
        public const int AuxiliaryCount = 5;
        public const int SlotCount = 3;
        public const int AllAuxiliary = (1 << (AuxiliaryCount + 1)) - 2;
        // 무기 부품 뽑기 비용(F7). 처음 다섯 종 해금 1·2·4·6·8개, 그 뒤 복제 뽑기 5개.
        private static readonly int[] DrawCosts = { 1, 2, 4, 6, 8 };
        public const int DuplicateDrawCost = 5;

        public static int DrawCost(int unlockedCount) =>
            unlockedCount < DrawCosts.Length ? DrawCosts[unlockedCount] : DuplicateDrawCost;

        // 등급 D·C·B·A·S. 등급마다 기본 피해 ×2, B 등급부터 특성 강화.
        public const int GradeCount = 5;
        public const int EnhancedGrade = 2;
        private static readonly string[] GradeNames = { "D", "C", "B", "A", "S" };
        public static string GradeName(int grade) => GradeNames[Math.Clamp(grade, 0, GradeCount - 1)];
        public static double GradeMultiplier(int grade) => Math.Pow(2d, grade);

        public static string Name(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => "펄스 발사기",
            CleanupWeapon.Focused => "집중 레이저",
            CleanupWeapon.Chain => "연쇄 방전기",
            CleanupWeapon.Twin => "쌍발 레이저",
            CleanupWeapon.Cutter => "회전 커터",
            _ => "기본 레이저"
        };

        public static double BaseDamage(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Focused => 3d,
            CleanupWeapon.Twin => 0.75d,
            CleanupWeapon.Cutter => 1.25d,
            _ => 1d
        };

        public static float ShotInterval(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => 0.86f,
            CleanupWeapon.Focused => 1.1f,
            CleanupWeapon.Chain => 1.2f,
            CleanupWeapon.Twin => 0.9f,
            CleanupWeapon.Cutter => 1.05f,
            _ => CleanupBalance.ShotInterval
        };

        public static void Fire(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon,
            Vector2Int origin, Vector2Int primary, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared, Action<Vector2Int> onPulse)
        {
            double damage = run.DamageFor(weapon);
            // B 등급 이상이면 특성이 한 단계 강해진다(F7).
            bool enhanced = run.Enhanced(weapon);
            struck.Clear();
            if (weapon == CleanupWeapon.Laser)
            {
                bool hasPrimary = grid.ContainsDebris(primary);
                Hit(grid, run, removed, weapon, origin, primary, damage, onHit, onCleared);
                if (hasPrimary)
                {
                    Vector2Int direction = PierceDirection(origin, primary);
                    if (direction == Vector2Int.zero)
                        return;
                    for (int step = 1; step <= run.Research.PierceCells; step++)
                    {
                        Vector2Int behind = primary + direction * step;
                        if (!grid.IsOpen(behind))
                            break;
                        Hit(grid, run, removed, weapon, primary, behind, damage * CleanupResearch.PierceRatio,
                            onHit, onCleared);
                    }
                }
                return;
            }

            if (weapon == CleanupWeapon.Cutter)
            {
                Vector2 forward = ((Vector2)(primary - origin)).normalized;
                int radius = enhanced ? 3 : 2;
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    var offset = new Vector2Int(x, y);
                    if (offset.sqrMagnitude > radius * radius || Vector2.Dot(forward, ((Vector2)offset).normalized) < 0.5f)
                        continue;
                    Hit(grid, run, removed, weapon, origin, origin + offset, damage, onHit, onCleared);
                }
                return;
            }

            int range = weapon == CleanupWeapon.Focused && enhanced ? 4 : 3;
            if (!FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int first, range: range))
                return;

            switch (weapon)
            {
                case CleanupWeapon.Pulse:
                    if (Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared))
                    {
                        onPulse?.Invoke(first);
                        foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                            Hit(grid, run, removed, weapon, first, first + offset, Math.Max(1d, damage - 1d), null, onCleared);
                        if (enhanced)
                            foreach (Vector2Int offset in Diagonals)
                                Hit(grid, run, removed, weapon, first, first + offset, Math.Max(1d, damage - 1d), null, onCleared);
                    }
                    break;
                case CleanupWeapon.Twin:
                    bool hasSecond = FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int second, first);
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    if (hasSecond)
                        Hit(grid, run, removed, weapon, origin, second, damage, onHit, onCleared);
                    if (hasSecond && enhanced &&
                        FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int third, first, second))
                        Hit(grid, run, removed, weapon, origin, third, damage, onHit, onCleared);
                    break;
                case CleanupWeapon.Chain:
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    if (FindAuxiliaryTarget(grid, weapon, first, first, out Vector2Int hop, first, range: 2))
                    {
                        Hit(grid, run, removed, weapon, first, hop, damage, onHit, onCleared);
                        if (FindAuxiliaryTarget(grid, weapon, hop, hop, out Vector2Int last, hop, first, range: 2))
                        {
                            Hit(grid, run, removed, weapon, hop, last, damage, onHit, onCleared);
                            if (enhanced && FindAuxiliaryTarget(grid, weapon, last, last, out Vector2Int extra, last, hop, range: 2))
                                Hit(grid, run, removed, weapon, last, extra, damage, onHit, onCleared);
                        }
                    }
                    break;
                default:
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    break;
            }
        }

        private static readonly Vector2Int[] Diagonals =
            { new(1, 1), new(-1, 1), new(1, -1), new(-1, -1) };

        public static Vector2Int PierceEnd(CleanupGrid grid, Vector2Int origin, Vector2Int primary, int maxCells)
        {
            Vector2Int direction = PierceDirection(origin, primary);
            Vector2Int end = primary;
            if (direction == Vector2Int.zero)
                return end;
            for (int step = 1; step <= maxCells; step++)
            {
                Vector2Int behind = primary + direction * step;
                if (!grid.IsOpen(behind))
                    break;
                if (grid.ContainsDebris(behind))
                    end = behind;
            }
            return end;
        }

        private static Vector2Int PierceDirection(Vector2Int origin, Vector2Int primary) =>
            new(Math.Sign(primary.x - origin.x), Math.Sign(primary.y - origin.y));

        private static bool FindAuxiliaryTarget(CleanupGrid grid, CleanupWeapon weapon, Vector2Int origin,
            Vector2Int primary, out Vector2Int target, Vector2Int? exclude = null, Vector2Int? otherExclude = null, int range = 3)
        {
            target = default;
            double best = double.NegativeInfinity;
            for (int y = -range; y <= range; y++)
            for (int x = -range; x <= range; x++)
            {
                int distance = x * x + y * y;
                if (distance > range * range)
                    continue;
                Vector2Int candidate = origin + new Vector2Int(x, y);
                if (candidate == exclude || candidate == otherExclude || !grid.ContainsDebris(candidate))
                    continue;

                double priority = weapon switch
                {
                    CleanupWeapon.Focused => grid.HealthAt(candidate),
                    CleanupWeapon.Pulse => NeighborCount(grid, candidate),
                    _ => 0d
                };
                // 보조 무기도 사거리 안의 주변 잔해를 보스보다 먼저 노린다(F1·F6 합의). 잔해가 없을 때만 보스를 친다.
                if (grid.IsBoss(candidate))
                    priority -= 1e15;
                int bestDistance = (target - origin).sqrMagnitude;
                if (priority < best || (priority == best && candidate != primary &&
                    (target == primary || distance >= bestDistance)))
                    continue;
                best = priority;
                target = candidate;
            }
            return best != double.NegativeInfinity;
        }

        private static int NeighborCount(CleanupGrid grid, Vector2Int cell)
        {
            int count = 0;
            foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                if (grid.ContainsDebris(cell + offset))
                    count++;
            return count;
        }

        // 지금 처리 중인 사격에서 맞힌 대상의 기준 칸. Fire를 시작할 때 비운다.
        private static readonly HashSet<Vector2Int> struck = new();

        private static bool Hit(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon,
            Vector2Int from, Vector2Int target, double damage, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared)
        {
            // 한 번의 사격에서 같은 대상(보스의 9칸)은 한 번만 맞힌다.
            if (!grid.ContainsDebris(target) || !struck.Add(grid.OriginAt(target)))
                return false;
            onHit?.Invoke(weapon, from, target);
            if (!grid.TryHit(target, damage, out double reward, out CleanupBalance.DebrisKind kind, out Vector2Int origin))
                return false;

            removed.Add(origin);
            double credited = run.CreditCleanup(reward);
            onCleared?.Invoke(origin, kind, credited);
            return true;
        }
    }

    internal sealed class CleanupShots
    {
        private readonly double[] availableAt = new double[CleanupCombat.SlotCount];
        private readonly CleanupWeapon[] scheduled = new CleanupWeapon[CleanupCombat.SlotCount];
        private double aimedAt;

        public void Begin(double now, double aimTime) => aimedAt = now + aimTime;

        public void Reset()
        {
            Array.Clear(availableAt, 0, availableAt.Length);
            Array.Clear(scheduled, 0, scheduled.Length);
        }

        public double Next(CleanupRun run)
        {
            double next = double.PositiveInfinity;
            for (int slot = 0; slot < CleanupCombat.SlotCount; slot++)
            {
                CleanupWeapon weapon = run.WeaponAt(slot);
                if (slot != 0 && weapon == CleanupWeapon.Laser)
                    continue;
                next = Math.Min(next, Math.Max(aimedAt, ReadyAt(slot, weapon)));
            }
            return next;
        }

        public void FireDue(double now, CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            Vector2Int origin, Vector2Int primary, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit = null,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared = null, Action<Vector2Int> onPulse = null)
        {
            if (now < aimedAt)
                return;
            for (int slot = 0; slot < CleanupCombat.SlotCount; slot++)
            {
                CleanupWeapon weapon = run.WeaponAt(slot);
                if ((slot != 0 && weapon == CleanupWeapon.Laser) || now < ReadyAt(slot, weapon))
                    continue;
                scheduled[slot] = weapon;
                availableAt[slot] = now + run.ShotInterval(weapon);
                CleanupCombat.Fire(grid, run, removed, weapon, origin, primary, onHit, onCleared, onPulse);
            }
        }

        private double ReadyAt(int slot, CleanupWeapon weapon) => scheduled[slot] == weapon ? availableAt[slot] : 0d;
    }
}
