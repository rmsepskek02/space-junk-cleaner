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
        private static readonly int[] DrawCosts = { 100, 400, 1500, 4000, 10000 };

        public static int DrawCost(int unlockedCount) =>
            unlockedCount < DrawCosts.Length ? DrawCosts[unlockedCount] : 0;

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
            bool bossHit = false;

            bool Strike(Vector2Int from, Vector2Int coordinate, double power, bool showHit = true)
            {
                if (grid.IsBoss(coordinate))
                {
                    if (bossHit)
                        return false;
                    bossHit = true;
                }
                return Hit(grid, run, removed, weapon, from, coordinate, power, showHit ? onHit : null, onCleared);
            }
            if (weapon == CleanupWeapon.Laser)
            {
                bool hasPrimary = grid.ContainsDebris(primary);
                Strike(origin, primary, damage);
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
                        Strike(primary, behind, damage * CleanupResearch.PierceRatio);
                    }
                }
                return;
            }

            if (weapon == CleanupWeapon.Cutter)
            {
                Vector2 forward = ((Vector2)(primary - origin)).normalized;
                Vector2Int? bossCell = null;
                bool hitDebris = false;
                for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                {
                    var offset = new Vector2Int(x, y);
                    if (offset.sqrMagnitude > 4 || Vector2.Dot(forward, ((Vector2)offset).normalized) < 0.5f)
                        continue;
                    Vector2Int candidate = origin + offset;
                    if (grid.IsBoss(candidate))
                    {
                        bossCell ??= candidate;
                        continue;
                    }
                    if (!grid.ContainsDebris(candidate))
                        continue;
                    Strike(origin, candidate, damage);
                    hitDebris = true;
                }
                if (!hitDebris && bossCell.HasValue)
                    Strike(origin, bossCell.Value, damage);
                return;
            }

            if (!FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int first))
                return;

            switch (weapon)
            {
                case CleanupWeapon.Pulse:
                    if (Strike(origin, first, damage))
                    {
                        onPulse?.Invoke(first);
                        foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                            Strike(first, first + offset, Math.Max(1d, damage - 1d), showHit: false);
                    }
                    break;
                case CleanupWeapon.Twin:
                    bool hasSecond = FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int second, first);
                    Strike(origin, first, damage);
                    if (hasSecond)
                        Strike(origin, second, damage);
                    break;
                case CleanupWeapon.Chain:
                    Strike(origin, first, damage);
                    if (FindAuxiliaryTarget(grid, weapon, first, first, out Vector2Int hop, first, range: 2))
                    {
                        Strike(first, hop, damage);
                        if (FindAuxiliaryTarget(grid, weapon, hop, hop, out Vector2Int last, hop, first, range: 2))
                            Strike(hop, last, damage);
                    }
                    break;
                default:
                    Strike(origin, first, damage);
                    break;
            }
        }

        public static Vector2Int PierceEnd(CleanupGrid grid, Vector2Int origin, Vector2Int primary, int maxCells)
        {
            Vector2Int direction = PierceDirection(origin, primary);
            Vector2Int end = primary;
            bool bossHit = grid.IsBoss(primary);
            if (direction == Vector2Int.zero)
                return end;
            for (int step = 1; step <= maxCells; step++)
            {
                Vector2Int behind = primary + direction * step;
                if (!grid.IsOpen(behind))
                    break;
                if (!grid.ContainsDebris(behind))
                    continue;
                if (grid.IsBoss(behind))
                {
                    if (bossHit)
                        continue;
                    bossHit = true;
                }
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
            bool bestIsBoss = false;
            for (int y = -range; y <= range; y++)
            for (int x = -range; x <= range; x++)
            {
                int distance = x * x + y * y;
                if (distance > range * range)
                    continue;
                Vector2Int candidate = origin + new Vector2Int(x, y);
                if (!grid.ContainsDebris(candidate) ||
                    (exclude.HasValue && grid.SameTarget(candidate, exclude.Value)) ||
                    (otherExclude.HasValue && grid.SameTarget(candidate, otherExclude.Value)))
                    continue;
                bool isBoss = grid.IsBoss(candidate);
                if (best != double.NegativeInfinity && bestIsBoss != isBoss)
                {
                    if (isBoss)
                        continue;
                    best = double.NegativeInfinity;
                }

                double priority = weapon switch
                {
                    CleanupWeapon.Focused => grid.HealthAt(candidate),
                    CleanupWeapon.Pulse => NeighborCount(grid, candidate),
                    _ => 0d
                };
                int bestDistance = (target - origin).sqrMagnitude;
                if (priority < best || (priority == best && candidate != primary &&
                    (target == primary || distance >= bestDistance)))
                    continue;
                best = priority;
                bestIsBoss = isBoss;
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

        private static bool Hit(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon,
            Vector2Int from, Vector2Int target, double damage, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared)
        {
            if (!grid.ContainsDebris(target))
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
