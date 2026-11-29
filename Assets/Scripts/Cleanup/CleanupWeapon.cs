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

        // 영구 레벨(11-29, F7 개정). 같은 무기·같은 레벨 두 개를 합치면 다음 레벨. 상한은 없고 내부에는 30레벨까지 기록한다
        // (Lv.30에는 Lv.1 복제본 5억 개가 필요해 닿지 않는다). 코드의 level은 0부터(0 = Lv.1).
        public const int LevelCount = 30;
        /// <summary>레벨 하나마다 피해 배율.</summary>
        public const double LevelGrowth = 1.2d;
        /// <summary>특성이 한 단계씩 강해지는 레벨(0부터): Lv.3, Lv.6, Lv.9.</summary>
        private static readonly int[] TraitLevels = { 2, 5, 8 };
        public static string LevelName(int level) => $"Lv.{level + 1}";
        public static double LevelMultiplier(int level) => Math.Pow(LevelGrowth, level);
        /// <summary>레벨의 특성 단계(0 = 기본, 1 = Lv.3, 2 = Lv.6, 3 = Lv.9 이상).</summary>
        public static int TraitTier(int level)
        {
            int tier = 0;
            foreach (int threshold in TraitLevels)
                if (level >= threshold)
                    tier++;
            return tier;
        }

        /// <summary>다음 특성 단계가 열리는 레벨(0부터). 더 없으면 -1.</summary>
        public static int NextTraitLevel(int level)
        {
            foreach (int threshold in TraitLevels)
                if (level < threshold)
                    return threshold;
            return -1;
        }

        /// <summary>특성 단계 하나의 설명(무기 탭 상세). tier는 1~3.</summary>
        public static string TraitText(CleanupWeapon weapon, int tier) => (weapon, tier) switch
        {
            (CleanupWeapon.Pulse, 1) => "충격파가 대각선까지 퍼짐",
            (CleanupWeapon.Pulse, 2) => "충격파 피해 감소 없음",
            (CleanupWeapon.Pulse, _) => "두 칸 떨어진 십자에 절반 피해",
            (CleanupWeapon.Focused, 1) => "사거리 4칸",
            (CleanupWeapon.Focused, 2) => "사거리 5칸",
            (CleanupWeapon.Focused, _) => "맞힌 잔해 뒤 한 칸 관통",
            (CleanupWeapon.Twin, 1) => "세 줄 발사",
            (CleanupWeapon.Twin, 2) => "네 줄 발사",
            (CleanupWeapon.Twin, _) => "다섯 줄 발사",
            (CleanupWeapon.Chain, 1) => "방전이 한 번 더 튐",
            (CleanupWeapon.Chain, 2) => "방전이 또 한 번 더 튐",
            (CleanupWeapon.Chain, _) => "방전이 3칸까지 튐",
            (CleanupWeapon.Cutter, 1) => "반지름 3칸",
            (CleanupWeapon.Cutter, 2) => "앞쪽 반원 전체를 벰",
            (CleanupWeapon.Cutter, _) => "반지름 4칸",
            _ => ""
        };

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
            // 레벨에 따라 특성이 Lv.3·6·9에서 한 단계씩 강해진다(F7 개정).
            int tier = run.TraitTier(weapon);
            bool enhanced = tier >= 1;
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
                int radius = tier >= 3 ? 4 : enhanced ? 3 : 2;
                // Lv.6부터 앞쪽 반원 전체(내적 0 이상), 그 전에는 앞쪽 120도.
                float arc = tier >= 2 ? 0f : 0.5f;
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    var offset = new Vector2Int(x, y);
                    if (offset == Vector2Int.zero)
                        continue;
                    if (offset.sqrMagnitude > radius * radius || Vector2.Dot(forward, ((Vector2)offset).normalized) < arc)
                        continue;
                    Hit(grid, run, removed, weapon, origin, origin + offset, damage, onHit, onCleared);
                }
                return;
            }

            int range = weapon == CleanupWeapon.Focused ? (tier >= 2 ? 5 : enhanced ? 4 : 3) : 3;
            if (!FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int first, range: range))
                return;

            switch (weapon)
            {
                case CleanupWeapon.Pulse:
                    if (Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared))
                    {
                        onPulse?.Invoke(first);
                        // Lv.6부터 주변 피해도 감산 없이 본 피해.
                        double splash = tier >= 2 ? damage : Math.Max(1d, damage - 1d);
                        foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                            Hit(grid, run, removed, weapon, first, first + offset, splash, null, onCleared);
                        if (enhanced)
                            foreach (Vector2Int offset in Diagonals)
                                Hit(grid, run, removed, weapon, first, first + offset, splash, null, onCleared);
                        if (tier >= 3)
                            foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                                Hit(grid, run, removed, weapon, first, first + offset * 2, damage * 0.5d, null, onCleared);
                    }
                    break;
                case CleanupWeapon.Twin:
                {
                    // 두 줄에서 시작해 Lv.3·6·9마다 한 줄씩 늘어난다. 서로 다른 대상을 고른다.
                    int lines = 2 + tier;
                    twinTargets.Clear();
                    twinTargets.Add(first);
                    while (twinTargets.Count < lines &&
                           FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int more, null, null, 3, twinTargets))
                        twinTargets.Add(more);
                    foreach (Vector2Int target in twinTargets)
                        Hit(grid, run, removed, weapon, origin, target, damage, onHit, onCleared);
                    break;
                }
                case CleanupWeapon.Chain:
                {
                    // 첫 대상에서 두 번 튀고, Lv.3·6에서 한 번씩 더 튄다. Lv.9부터 튀는 거리 3칸.
                    int hops = 2 + Math.Min(tier, 2);
                    int hopRange = tier >= 3 ? 3 : 2;
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    Vector2Int previous = first;
                    Vector2Int before = first;
                    for (int i = 0; i < hops; i++)
                    {
                        if (!FindAuxiliaryTarget(grid, weapon, previous, previous, out Vector2Int next, previous, before, hopRange))
                            break;
                        Hit(grid, run, removed, weapon, previous, next, damage, onHit, onCleared);
                        before = previous;
                        previous = next;
                    }
                    break;
                }
                default:
                    bool focusedHit = grid.ContainsDebris(first);
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    // 집중 레이저 Lv.9: 맞힌 잔해 뒤 한 칸도 같은 피해로 관통한다.
                    if (weapon == CleanupWeapon.Focused && tier >= 3 && focusedHit)
                    {
                        Vector2Int direction = PierceDirection(origin, first);
                        if (direction != Vector2Int.zero && grid.IsOpen(first + direction))
                            Hit(grid, run, removed, weapon, first, first + direction, damage, onHit, onCleared);
                    }
                    break;
            }
        }

        private static readonly List<Vector2Int> twinTargets = new();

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
            Vector2Int primary, out Vector2Int target, Vector2Int? exclude = null, Vector2Int? otherExclude = null, int range = 3,
            ICollection<Vector2Int> excludeMany = null)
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
                if (candidate == exclude || candidate == otherExclude || !grid.ContainsDebris(candidate) ||
                    (excludeMany != null && excludeMany.Contains(candidate)))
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
            DebrisSpecial special = grid.SpecialAt(target);
            if (!grid.TryHit(target, damage, out double reward, out CleanupBalance.DebrisKind kind, out Vector2Int origin))
                return false;

            removed.Add(origin);
            if (special == DebrisSpecial.Crate)
            {
                // 보급 상자. 처음 깨는 스테이지면 부품 +1, 다시 깨는 스테이지면 부품 대신 큰 고철(대형 잔해 보상 ×2).
                bool parts = run.OpenCrate();
                if (!parts)
                    reward = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, run.Info).Reward * 2d;
                CrateOpened?.Invoke(origin, parts);
            }
            double credited = run.CreditCleanup(reward);
            onCleared?.Invoke(origin, kind, credited);
            if (special == DebrisSpecial.Fuel)
            {
                // 연료통 폭발. 주변 8칸에 대형 잔해 체력의 60% 피해. 휘말린 연료통도 같은 함수로 터져 연쇄된다.
                Exploded?.Invoke(origin);
                run.NoteExplosion();
                double blast = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, run.Info).Health * CleanupStage.FuelBlastRatio;
                foreach (Vector2Int offset in Around)
                    Hit(grid, run, removed, weapon, origin, origin + offset, blast, null, onCleared);
            }
            return true;
        }

        private static readonly Vector2Int[] Around =
        {
            new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1)
        };

        /// <summary>
        /// 온라인 화면 연출용. 사격 중 연료통이 터지거나 보급 상자가 열리면 부른다.
        /// 온라인 사격 동안에만 설정하고 오프라인 정산에서는 비워 둔다(규칙에는 관여하지 않는다).
        /// </summary>
        public static Action<Vector2Int> Exploded;
        public static Action<Vector2Int, bool> CrateOpened;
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
