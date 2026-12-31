using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    // 보조 무기는 값 1부터 차례로 더한다(저장 순서). 새 무기는 끝에 붙인다(12-14: 6~9, 12-26: 10~12 추가).
    internal enum CleanupWeapon
    {
        Laser = 0, Pulse = 1, Focused = 2, Chain = 3, Twin = 4, Cutter = 5,
        Missile = 6, Railgun = 7, Drone = 8, Plasma = 9,
        Cryo = 10, Boomerang = 11, Storm = 12
    }

    internal static class CleanupCombat
    {
        public const int AuxiliaryCount = 12;
        public const int SlotCount = 3;
        public const int AllAuxiliary = (1 << (AuxiliaryCount + 1)) - 2;

        // 무기 부품 뽑기(12-14 개정). 가진 무기가 3종이 될 때까지는 부품 1개로 반드시 새 무기,
        // 그 뒤로는 부품 5개로 25% 새 무기(없는 무기끼리 같은 확률), 75% 가진 무기 복제(가진 무기끼리 같은 확률).
        // 무기를 더해도 규칙은 그대로이고 새 무기가 나올 확률이 무기 수에 따라 나뉠 뿐이다.
        public const int GuaranteedWeapons = 3;
        public const int StarterDrawCost = 1;
        public const int RegularDrawCost = 5;
        public const double NewWeaponChance = 0.25d;

        public static int DrawCost(int unlockedCount) =>
            unlockedCount < GuaranteedWeapons ? StarterDrawCost : RegularDrawCost;

        /// <summary>지금 뽑기에서 아직 없는 무기가 나올 확률(0~1).</summary>
        public static double NewWeaponOdds(int unlockedCount) =>
            unlockedCount >= AuxiliaryCount ? 0d : unlockedCount < GuaranteedWeapons ? 1d : NewWeaponChance;

        /// <summary>무기 하나가 나올 확률. 가진 무기는 복제 확률을, 없는 무기는 새 무기 확률을 나눠 가진다.</summary>
        public static double DrawOdds(int unlockedCount, bool owned)
        {
            double newOdds = NewWeaponOdds(unlockedCount);
            return owned
                ? (unlockedCount == 0 ? 0d : (1d - newOdds) / unlockedCount)
                : (unlockedCount >= AuxiliaryCount ? 0d : newOdds / (AuxiliaryCount - unlockedCount));
        }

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

        /// <summary>특성 단계 하나의 설명(무기 탭 상세). tier는 1~3(레벨), 4~5(특성 연구, 12-15).</summary>
        public static string TraitText(CleanupWeapon weapon, int tier) => (weapon, tier) switch
        {
            (CleanupWeapon.Pulse, 4) => "두 칸 십자도 본 피해",
            (CleanupWeapon.Pulse, 5) => "충격파 5×5 전체",
            (CleanupWeapon.Focused, 4) => "사거리 6칸",
            (CleanupWeapon.Focused, 5) => "맞힌 잔해 뒤 두 칸 관통",
            (CleanupWeapon.Twin, 4) => "여섯 줄 발사",
            (CleanupWeapon.Twin, 5) => "일곱 줄 발사",
            (CleanupWeapon.Chain, 4) => "방전이 한 번 더 튐",
            (CleanupWeapon.Chain, 5) => "방전이 4칸까지 튀고 한 번 더 튐",
            (CleanupWeapon.Cutter, 4) => "반지름 5칸",
            (CleanupWeapon.Cutter, 5) => "둘레 전체를 벰",
            (CleanupWeapon.Missile, 4) => "미사일 세 발",
            (CleanupWeapon.Missile, 5) => "폭발 5×5",
            (CleanupWeapon.Railgun, 4) => "길이 16칸",
            (CleanupWeapon.Railgun, 5) => "두 번째 대상으로 한 줄 더",
            (CleanupWeapon.Drone, 4) => "드론 5대",
            (CleanupWeapon.Drone, 5) => "드론 6대",
            (CleanupWeapon.Plasma, 4) => "장판 7×7",
            (CleanupWeapon.Plasma, 5) => "장판 피해 ×2",
            (CleanupWeapon.Cryo, 4) => "얼린 잔해 추가 피해 100%",
            (CleanupWeapon.Cryo, 5) => "주변 8칸을 모두 얼림",
            (CleanupWeapon.Boomerang, 4) => "8칸까지 날아감",
            (CleanupWeapon.Boomerang, 5) => "톱날 세 개",
            (CleanupWeapon.Storm, 4) => "번개 여덟 곳",
            (CleanupWeapon.Storm, 5) => "주변 피해가 대각선까지 퍼짐",
            (CleanupWeapon.Cryo, 1) => "사거리 5칸",
            (CleanupWeapon.Cryo, 2) => "얼린 잔해 추가 피해 75%",
            (CleanupWeapon.Cryo, _) => "상하좌우도 함께 얼림",
            (CleanupWeapon.Boomerang, 1) => "6칸까지 날아감",
            (CleanupWeapon.Boomerang, 2) => "돌아올 때 피해 ×1.5",
            (CleanupWeapon.Boomerang, _) => "톱날 두 개",
            (CleanupWeapon.Storm, 1) => "번개 다섯 곳",
            (CleanupWeapon.Storm, 2) => "번개 여섯 곳",
            (CleanupWeapon.Storm, _) => "맞은 곳 상하좌우에 절반 피해",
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
            (CleanupWeapon.Missile, 1) => "폭발이 대각선까지 퍼짐",
            (CleanupWeapon.Missile, 2) => "미사일 두 발",
            (CleanupWeapon.Missile, _) => "폭발 피해 감소 없음",
            (CleanupWeapon.Railgun, 1) => "길이 8칸",
            (CleanupWeapon.Railgun, 2) => "관통 피해 감소 없음",
            (CleanupWeapon.Railgun, _) => "길이 12칸",
            (CleanupWeapon.Drone, 1) => "드론 3대",
            (CleanupWeapon.Drone, 2) => "사거리 6칸",
            (CleanupWeapon.Drone, _) => "드론 4대",
            (CleanupWeapon.Plasma, 1) => "장판이 십자 2칸까지",
            (CleanupWeapon.Plasma, 2) => "장판 5×5",
            (CleanupWeapon.Plasma, _) => "장판 피해 ×1.5",
            _ => ""
        };

        public static string Name(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => "펄스 발사기",
            CleanupWeapon.Focused => "집중 레이저",
            CleanupWeapon.Chain => "연쇄 방전기",
            CleanupWeapon.Twin => "쌍발 레이저",
            CleanupWeapon.Cutter => "회전 커터",
            CleanupWeapon.Missile => "유도 미사일",
            CleanupWeapon.Railgun => "레일건",
            CleanupWeapon.Drone => "청소 드론",
            CleanupWeapon.Plasma => "플라스마 장판",
            CleanupWeapon.Cryo => "냉각 빔",
            CleanupWeapon.Boomerang => "부메랑 톱날",
            CleanupWeapon.Storm => "낙뢰 폭풍",
            _ => "기본 레이저"
        };

        /// <summary>무기 한 줄 소개(확률 창, 새 무기 안내).</summary>
        public static string Summary(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => "잔해가 몰린 곳에 충격파",
            CleanupWeapon.Focused => "튼튼한 잔해에 강한 한 방",
            CleanupWeapon.Chain => "가까운 잔해로 번개가 튐",
            CleanupWeapon.Twin => "서로 다른 잔해 두 곳을 동시에",
            CleanupWeapon.Cutter => "로봇 앞을 톱날로 휩씀",
            CleanupWeapon.Missile => "튼튼한 잔해에 폭발 미사일",
            CleanupWeapon.Railgun => "한 줄로 길게 꿰뚫음",
            CleanupWeapon.Drone => "약한 잔해를 빠르게 마무리",
            CleanupWeapon.Plasma => "몰린 곳에 넓은 장판",
            CleanupWeapon.Cryo => "얼려서 다음 공격을 더 아프게",
            CleanupWeapon.Boomerang => "날아갔다 돌아오며 두 번 벰",
            CleanupWeapon.Storm => "흩어진 잔해 여러 곳에 번개",
            _ => "로봇이 고른 목표를 쏨"
        };

        public static double BaseDamage(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Focused => 3d,
            CleanupWeapon.Twin => 0.75d,
            CleanupWeapon.Cutter => 1.25d,
            CleanupWeapon.Missile => 2d,
            CleanupWeapon.Railgun => 1.5d,
            CleanupWeapon.Drone => 0.5d,
            CleanupWeapon.Plasma => 0.8d,
            CleanupWeapon.Cryo => 1.2d,
            CleanupWeapon.Boomerang => 0.7d,
            CleanupWeapon.Storm => 0.9d,
            _ => 1d
        };

        public static float ShotInterval(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Pulse => 0.86f,
            CleanupWeapon.Focused => 1.1f,
            CleanupWeapon.Chain => 1.2f,
            CleanupWeapon.Twin => 0.9f,
            CleanupWeapon.Cutter => 1.05f,
            CleanupWeapon.Missile => 1.4f,
            CleanupWeapon.Railgun => 1.6f,
            CleanupWeapon.Drone => 0.55f,
            CleanupWeapon.Plasma => 1.3f,
            CleanupWeapon.Cryo => 1f,
            CleanupWeapon.Boomerang => 1.25f,
            CleanupWeapon.Storm => 1.3f,
            _ => CleanupBalance.ShotInterval
        };

        public static void Fire(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon,
            Vector2Int origin, Vector2Int primary, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared, Action<Vector2Int> onPulse)
        {
            double damage = run.DamageFor(weapon);
            // 치명타 연구(12-14). 발사 하나 전체가 치명타가 된다.
            if (run.RollCritical())
            {
                damage *= CleanupResearch.CriticalMultiplier;
                CriticalFired?.Invoke(primary);
            }
            // 레벨에 따라 특성이 Lv.3·6·9에서 한 단계씩 강해진다(F7 개정).
            int tier = run.TraitTier(weapon);
            bool enhanced = tier >= 1;
            struck.Clear();
            BlastDepth = 0;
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
                int radius = tier >= 4 ? 5 : tier >= 3 ? 4 : enhanced ? 3 : 2;
                // Lv.6부터 앞쪽 반원 전체(내적 0 이상), 그 전에는 앞쪽 120도. 특성 연구 5단계는 둘레 전체.
                float arc = tier >= 5 ? -2f : tier >= 2 ? 0f : 0.5f;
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

            int range = weapon switch
            {
                CleanupWeapon.Focused => tier >= 4 ? 6 : tier >= 2 ? 5 : enhanced ? 4 : 3,
                CleanupWeapon.Missile => 5,
                CleanupWeapon.Drone => tier >= 2 ? 6 : 4,
                CleanupWeapon.Plasma => 4,
                CleanupWeapon.Cryo => enhanced ? 5 : 4,
                CleanupWeapon.Storm => StormRange,
                _ => 3
            };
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
                                Hit(grid, run, removed, weapon, first, first + offset * 2, tier >= 4 ? damage : damage * 0.5d, null, onCleared);
                        // 특성 연구 5단계: 5×5 남은 칸 전체에 본 피해.
                        if (tier >= 5)
                            for (int y = -2; y <= 2; y++)
                            for (int x = -2; x <= 2; x++)
                                Hit(grid, run, removed, weapon, first, first + new Vector2Int(x, y), damage, null, onCleared);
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
                case CleanupWeapon.Missile:
                {
                    // 체력이 가장 높은 잔해에 미사일. 맞힌 곳 둘레에 폭발 피해.
                    // Lv.6부터 첫 폭발이 끝난 뒤 남은 잔해 가운데 가장 튼튼한 곳에 한 발 더 쏜다.
                    // 특성 연구 4단계는 세 발, 5단계는 폭발 5×5.
                    double blast = tier >= 3 ? damage : damage * MissileBlastRatio;
                    bool wide = tier >= 5;
                    Missile(grid, run, removed, origin, first, damage, blast, enhanced, wide, onHit, onCleared);
                    if (tier >= 2 && FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int second, first, null, range))
                    {
                        Missile(grid, run, removed, origin, second, damage, blast, enhanced, wide, onHit, onCleared);
                        if (tier >= 4 && FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int third, second, null, range))
                            Missile(grid, run, removed, origin, third, damage, blast, enhanced, wide, onHit, onCleared);
                    }
                    break;
                }
                case CleanupWeapon.Railgun:
                {
                    // 첫 대상 방향으로 직선을 그어 길이 안의 잔해를 모두 꿰뚫는다. Lv.6 전에는 하나 뚫을 때마다 80%.
                    int length = RailLength(tier);
                    double falloff = tier >= 2 ? 1d : RailFalloff;
                    Rail(grid, run, removed, origin, first, length, damage, falloff, onHit, onCleared);
                    // 특성 연구 5단계: 남은 잔해 가운데 두 번째 대상으로 한 줄 더(미사일 Lv.6 방식).
                    if (tier >= 5 && FindAuxiliaryTarget(grid, weapon, origin, primary, out Vector2Int secondRail, first, null, range))
                        Rail(grid, run, removed, origin, secondRail, length, damage, falloff, onHit, onCleared);
                    break;
                }
                case CleanupWeapon.Drone:
                {
                    // 체력이 가장 낮은 잔해 여러 곳(기본 2, Lv.3 3, Lv.9 4)을 한꺼번에 마무리한다.
                    int drones = tier >= 5 ? 6 : tier >= 4 ? 5 : tier >= 3 ? 4 : enhanced ? 3 : 2;
                    multiTargets.Clear();
                    multiTargets.Add(first);
                    // 첫 대상을 고를 때 모은 후보(candidates)에서 이어 고른다. 아직 아무도 맞지 않아 후보는 그대로다.
                    while (multiTargets.Count < drones &&
                           SelectCandidate(candidates, origin, primary, out Vector2Int more, null, null, multiTargets))
                        multiTargets.Add(more);
                    foreach (Vector2Int target in multiTargets)
                        Hit(grid, run, removed, weapon, origin, target, damage, onHit, onCleared);
                    break;
                }
                case CleanupWeapon.Plasma:
                {
                    // 잔해가 가장 몰린 칸을 중심으로 장판. 기본 3×3, Lv.3 십자 2칸 추가, Lv.6 5×5, Lv.9 피해 ×1.5.
                    double pool = tier >= 5 ? damage * 2d : tier >= 3 ? damage * 1.5d : damage;
                    foreach (Vector2Int offset in PlasmaArea(tier))
                        Hit(grid, run, removed, weapon, first, first + offset, pool, onHit, onCleared);
                    break;
                }
                case CleanupWeapon.Cryo:
                {
                    // 가장 튼튼한 잔해를 맞히고 얼린다. 얼린 잔해는 다음 공격 한 번을 더 아프게 받는다(CleanupGrid.Chill).
                    // Lv.9는 상하좌우, 특성 연구 5단계는 주변 8칸도 얼린다(피해는 없음).
                    double bonus = ChillBonus(tier);
                    if (grid.IsBoss(first))
                        grid.NoteBossCooled();
                    Hit(grid, run, removed, weapon, origin, first, damage, onHit, onCleared);
                    grid.Chill(first, bonus);
                    if (tier >= 3)
                        foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                            grid.Chill(first + offset, bonus);
                    if (tier >= 5)
                        foreach (Vector2Int offset in Diagonals)
                            grid.Chill(first + offset, bonus);
                    break;
                }
                case CleanupWeapon.Boomerang:
                {
                    // 톱날이 날아가며 한 번, 돌아오며 한 번 벤다. 보스도 가고 오며 한 번씩만 맞는다(톱날이 늘어도 같다).
                    int saws = tier >= 5 ? 3 : tier >= 3 ? 2 : 1;
                    int length = BoomerangLength(tier);
                    sawPath.Clear();
                    Vector2Int target = first;
                    for (int saw = 0; saw < saws; saw++)
                    {
                        // 두 번째부터는 앞 톱날이 지나간 뒤 남은 잔해 쪽으로 날린다.
                        if (saw > 0 && !FindAuxiliaryTarget(grid, weapon, origin, primary, out target, null, null, range, sawPath))
                            break;
                        int start = sawPath.Count;
                        sawPath.AddRange(RailCells(grid, origin, target, length));
                        for (int i = start; i < sawPath.Count; i++)
                            Hit(grid, run, removed, weapon, origin, sawPath[i], damage, onHit, onCleared);
                    }
                    struck.Clear();
                    double back = tier >= 2 ? damage * BoomerangReturnRatio : damage;
                    for (int i = sawPath.Count - 1; i >= 0; i--)
                        Hit(grid, run, removed, weapon, origin, sawPath[i], back, null, onCleared);
                    break;
                }
                case CleanupWeapon.Storm:
                {
                    // 사거리 안 무작위 잔해 여러 곳. 주변 잔해를 먼저 고르고 자리가 남을 때만 보스를 친다.
                    PickStormTargets(grid, run, StormBolts(tier));
                    foreach (Vector2Int target in multiTargets)
                        Hit(grid, run, removed, weapon, origin, target, damage, onHit, onCleared);
                    // Lv.9부터 상하좌우, 특성 연구 5단계는 대각선까지 절반 피해. 번개를 모두 친 뒤에 퍼진다.
                    if (tier >= 3)
                        foreach (Vector2Int target in multiTargets)
                        {
                            foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                                Hit(grid, run, removed, weapon, target, target + offset, damage * StormSplashRatio, null, onCleared);
                            if (tier >= 5)
                                foreach (Vector2Int offset in Diagonals)
                                    Hit(grid, run, removed, weapon, target, target + offset, damage * StormSplashRatio, null, onCleared);
                        }
                    break;
                }
                case CleanupWeapon.Chain:
                {
                    // 첫 대상에서 두 번 튀고, Lv.3·6에서 한 번씩 더 튄다. Lv.9부터 튀는 거리 3칸.
                    // 특성 연구 4단계 한 번 더, 5단계 거리 4칸에 한 번 더.
                    int hops = 2 + Math.Min(tier, 2) + (tier >= 4 ? 1 : 0) + (tier >= 5 ? 1 : 0);
                    int hopRange = tier >= 5 ? 4 : tier >= 3 ? 3 : 2;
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
                    // 집중 레이저 Lv.9: 맞힌 잔해 뒤 한 칸(특성 연구 5단계는 두 칸)도 같은 피해로 관통한다.
                    if (weapon == CleanupWeapon.Focused && tier >= 3 && focusedHit)
                    {
                        Vector2Int direction = PierceDirection(origin, first);
                        int behind = tier >= 5 ? 2 : 1;
                        for (int step = 1; direction != Vector2Int.zero && step <= behind; step++)
                        {
                            Vector2Int cell = first + direction * step;
                            if (!grid.IsOpen(cell))
                                break;
                            Hit(grid, run, removed, weapon, first, cell, damage, onHit, onCleared);
                        }
                    }
                    break;
            }
        }

        private static readonly List<Vector2Int> twinTargets = new();

        /// <summary>유도 미사일 폭발 피해 비율(Lv.9 전).</summary>
        public const double MissileBlastRatio = 0.4d;

        private static void Missile(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int origin, Vector2Int target,
            double damage, double blast, bool diagonals, bool wide, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared)
        {
            const CleanupWeapon weapon = CleanupWeapon.Missile;
            Hit(grid, run, removed, weapon, origin, target, damage, onHit, onCleared);
            foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                Hit(grid, run, removed, weapon, target, target + offset, blast, null, onCleared);
            if (diagonals)
                foreach (Vector2Int offset in Diagonals)
                    Hit(grid, run, removed, weapon, target, target + offset, blast, null, onCleared);
            // 특성 연구 5단계: 폭발이 5×5로 퍼진다.
            if (wide)
                for (int y = -2; y <= 2; y++)
                for (int x = -2; x <= 2; x++)
                    Hit(grid, run, removed, weapon, target, target + new Vector2Int(x, y), blast, null, onCleared);
        }

        /// <summary>레일건 한 줄. 첫 대상 방향으로 길이 안의 잔해를 꿰뚫는다(관통할 때마다 falloff).</summary>
        private static void Rail(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int origin, Vector2Int target,
            int length, double damage, double falloff, Action<CleanupWeapon, Vector2Int, Vector2Int> onHit,
            Action<Vector2Int, CleanupBalance.DebrisKind, double> onCleared)
        {
            const CleanupWeapon weapon = CleanupWeapon.Railgun;
            double current = damage;
            // 연출(ShowHit)이 같은 RailCells 목록을 다시 쓰므로 사격용 복사본을 돈다.
            railPath.Clear();
            railPath.AddRange(RailCells(grid, origin, target, length));
            foreach (Vector2Int cell in railPath)
            {
                bool had = grid.ContainsDebris(cell) && !struck.Contains(grid.OriginAt(cell));
                Hit(grid, run, removed, weapon, origin, cell, current, onHit, onCleared);
                if (had)
                    current *= falloff;
            }
        }
        /// <summary>얼린 잔해가 다음 공격에서 더 받는 피해 비율. 기본 50%, Lv.6 75%, 특성 연구 4단계 100%.</summary>
        public static double ChillBonus(int tier) => tier >= 4 ? 1d : tier >= 2 ? 0.75d : 0.5d;

        /// <summary>부메랑 톱날이 날아가는 거리(칸). 기본 4, Lv.3 6, 특성 연구 4단계 8.</summary>
        public static int BoomerangLength(int tier) => tier >= 4 ? 8 : tier >= 1 ? 6 : 4;
        /// <summary>Lv.6부터 돌아올 때 피해 배율.</summary>
        public const double BoomerangReturnRatio = 1.5d;

        /// <summary>낙뢰 폭풍 번개 수. 기본 4, Lv.3 5, Lv.6 6, 특성 연구 4단계 8.</summary>
        public static int StormBolts(int tier) => tier >= 4 ? 8 : 4 + Math.Min(tier, 2);
        /// <summary>낙뢰가 맞은 곳 주변에 주는 피해 비율(Lv.9부터).</summary>
        public const double StormSplashRatio = 0.5d;
        private const int StormRange = 4;

        /// <summary>
        /// 낙뢰가 떨어질 칸을 multiTargets에 고른다. FindAuxiliaryTarget이 모은 후보(훑는 순서가 늘 같다)에서
        /// 뽑기 시드로 정한 난수로 골라 온라인·오프라인이 같은 규칙이다. 보스(9칸)는 한 번만 고른다.
        /// </summary>
        private static void PickStormTargets(CleanupGrid grid, CleanupRun run, int bolts)
        {
            multiTargets.Clear();
            for (int pass = 0; pass < 2 && multiTargets.Count < bolts; pass++)
            {
                bool boss = pass == 1;
                stormPool.Clear();
                foreach ((Vector2Int cell, _, _) in candidates)
                    if (grid.IsBoss(cell) == boss)
                        stormPool.Add(cell);
                while (stormPool.Count > 0 && multiTargets.Count < bolts)
                {
                    int index = run.RollStorm(stormPool.Count);
                    Vector2Int cell = stormPool[index];
                    multiTargets.Add(cell);
                    Vector2Int origin = grid.OriginAt(cell);
                    stormPool.RemoveAll(other => grid.OriginAt(other) == origin);
                }
            }
        }

        private static readonly List<Vector2Int> stormPool = new();
        private static readonly List<Vector2Int> sawPath = new();
        private static readonly List<Vector2Int> multiTargets = new();
        private static readonly List<Vector2Int> railCells = new();
        private static readonly List<Vector2Int> railPath = new();
        private static readonly List<Vector2Int> plasmaArea = new();

        /// <summary>레일건 한 칸 뚫을 때마다 남는 피해 비율(Lv.6 전).</summary>
        public const double RailFalloff = 0.8d;

        /// <summary>레일건 길이(칸). 기본 6, Lv.3 8, Lv.9 12, 특성 연구 4단계 16.</summary>
        public static int RailLength(int tier) => tier >= 4 ? 16 : tier >= 3 ? 12 : tier >= 1 ? 8 : 6;

        /// <summary>
        /// 레일건이 지나는 칸. origin에서 target 쪽으로 length칸까지 반 칸씩 나아가며 지나는 칸을 순서대로 모은다.
        /// 격자 밖이나 막힌 칸에서 멈춘다.
        /// </summary>
        public static List<Vector2Int> RailCells(CleanupGrid grid, Vector2Int origin, Vector2Int target, int length)
        {
            railCells.Clear();
            Vector2 direction = target - origin;
            if (direction == Vector2.zero)
                return railCells;
            direction.Normalize();
            for (int step = 1; step <= length * 2; step++)
            {
                Vector2 point = (Vector2)origin + direction * (step * 0.5f);
                var cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y));
                if (cell == origin || (railCells.Count > 0 && railCells[railCells.Count - 1] == cell))
                    continue;
                if (!grid.IsOpen(cell))
                    break;
                railCells.Add(cell);
            }
            return railCells;
        }

        /// <summary>플라스마 장판이 덮는 칸(중심 기준). 기본 3×3, Lv.3 십자 2칸 추가, Lv.6부터 5×5, 특성 연구 4단계 7×7.</summary>
        public static List<Vector2Int> PlasmaArea(int tier)
        {
            plasmaArea.Clear();
            int radius = tier >= 4 ? 3 : tier >= 2 ? 2 : 1;
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
                plasmaArea.Add(new Vector2Int(x, y));
            if (tier == 1)
                foreach (Vector2Int offset in CleanupGrid.NeighborOffsets)
                    plasmaArea.Add(offset * 2);
            return plasmaArea;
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
            Vector2Int primary, out Vector2Int target, Vector2Int? exclude = null, Vector2Int? otherExclude = null, int range = 3,
            ICollection<Vector2Int> excludeMany = null)
        {
            CollectCandidates(grid, weapon, origin, range, candidates);
            return SelectCandidate(candidates, origin, primary, out target, exclude, otherExclude, excludeMany);
        }

        // 보조 무기 후보(사거리 안 잔해 칸, 우선순위, 거리). 훑는 순서를 지켜 고르는 결과가 칸을 매번 훑을 때와 같다.
        // 드론처럼 한 사격에 여러 대상을 고를 때 사거리를 한 번만 훑는다(AND-T22).
        private static readonly List<(Vector2Int Cell, double Priority, int Distance)> candidates = new();

        private static void CollectCandidates(CleanupGrid grid, CleanupWeapon weapon, Vector2Int origin, int range,
            List<(Vector2Int Cell, double Priority, int Distance)> list)
        {
            list.Clear();
            int side = 2 * range + 1;
            if (grid.DebrisCellCount < side * side)
            {
                // 잔해가 사거리 칸 수보다 적으면(보스전 등) 잔해 칸만 모아 훑는 순서(y, x 오름차순)로 늘어놓는다.
                grid.DebrisCellsNear(origin, range, nearCells);
                nearCells.Sort(ScanOrder);
                foreach (Vector2Int cell in nearCells)
                    AddCandidate(grid, weapon, origin, range, cell, list);
                return;
            }
            for (int y = -range; y <= range; y++)
            for (int x = -range; x <= range; x++)
                AddCandidate(grid, weapon, origin, range, origin + new Vector2Int(x, y), list);
        }

        private static readonly List<Vector2Int> nearCells = new();
        private static readonly Comparison<Vector2Int> ScanOrder = (a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);

        private static void AddCandidate(CleanupGrid grid, CleanupWeapon weapon, Vector2Int origin, int range, Vector2Int candidate,
            List<(Vector2Int Cell, double Priority, int Distance)> list)
        {
            Vector2Int offset = candidate - origin;
            int distance = offset.x * offset.x + offset.y * offset.y;
            if (distance > range * range || !grid.TryGetDebris(candidate, out double health, out bool boss))
                return;
            double priority = weapon switch
            {
                CleanupWeapon.Focused or CleanupWeapon.Missile or CleanupWeapon.Cryo => health,
                CleanupWeapon.Drone => -health,
                CleanupWeapon.Pulse => NeighborCount(grid, candidate),
                CleanupWeapon.Plasma => NeighborCount(grid, candidate) + DiagonalCount(grid, candidate),
                _ => 0d
            };
            // 보조 무기도 사거리 안의 주변 잔해를 보스보다 먼저 노린다(F1·F6 합의). 잔해가 없을 때만 보스를 친다.
            if (boss)
                priority -= 1e15;
            list.Add((candidate, priority, distance));
        }

        private static bool SelectCandidate(List<(Vector2Int Cell, double Priority, int Distance)> list, Vector2Int origin,
            Vector2Int primary, out Vector2Int target, Vector2Int? exclude, Vector2Int? otherExclude, ICollection<Vector2Int> excludeMany)
        {
            target = default;
            double best = double.NegativeInfinity;
            foreach ((Vector2Int candidate, double priority, int distance) in list)
            {
                if (candidate == exclude || candidate == otherExclude || (excludeMany != null && excludeMany.Contains(candidate)))
                    continue;
                int bestDistance = (target - origin).sqrMagnitude;
                if (priority < best || (priority == best && candidate != primary &&
                    (target == primary || distance >= bestDistance)))
                    continue;
                best = priority;
                target = candidate;
            }
            return best != double.NegativeInfinity;
        }

        private static int DiagonalCount(CleanupGrid grid, Vector2Int cell)
        {
            int count = 0;
            foreach (Vector2Int offset in Diagonals)
                if (grid.ContainsDebris(cell + offset))
                    count++;
            return count;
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
            grid.TryGetDebris(target, out CleanupGrid.Debris debris);
            if (!grid.TryHit(target, damage, out double reward, out CleanupBalance.DebrisKind kind, out Vector2Int origin))
                return false;

            removed.Add(origin);
            run.NoteWeaponClear(weapon);
            run.DebrisCounts.NoteCleared(run, debris);
            if (special is DebrisSpecial.Crate or DebrisSpecial.DataChip)
            {
                // 보급 상자(부품)·데이터 칩 보관함(적립 칩). 처음 깨는 스테이지면 바로 받고,
                // 다시 깨는 스테이지면 큰 고철(대형 잔해 보상 ×2)과 함께 게이지가 1/4씩 차 4번째에 받는다.
                SpecialPayout payout = run.OpenSpecial(special);
                if (!payout.FirstClear)
                    reward = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, run.Info).Reward * 2d;
                CrateOpened?.Invoke(origin, special, payout);
            }
            double credited = run.CreditCleanup(reward);
            onCleared?.Invoke(origin, kind, credited);
            if (special is DebrisSpecial.Fuel or DebrisSpecial.Bomb)
            {
                // 연료통 폭발. 주변 8칸에 대형 잔해 체력의 60% 피해. 휘말린 연료통도 같은 함수로 터져 연쇄된다.
                // 시한 폭탄(화성 보스, 12-15)은 시간 안에 터뜨리면 같은 방식으로 대형 잔해 체력의 2배 피해(옆 보스도 맞는다).
                Exploded?.Invoke(origin);
                double heavy = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, run.Info).Health;
                double blast;
                if (special == DebrisSpecial.Fuel)
                {
                    run.NoteExplosion();
                    blast = heavy * CleanupStage.FuelBlastRatio * run.Research.FuelBlastMultiplier;
                }
                else
                {
                    blast = heavy * CleanupBoss.BombBlastRatio;
                }
                BlastDepth++;
                foreach (Vector2Int offset in Around)
                    Hit(grid, run, removed, weapon, origin, origin + offset, blast, null, onCleared);
                BlastDepth--;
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
        /// <summary>
        /// 지금 부르는 onCleared·Exploded·CrateOpened가 몇 번째 폭발에 휘말린 것인지(직접 맞힌 대상은 0).
        /// 규칙은 한 번에 계산하고, 화면만 이 값으로 연쇄를 차례로 보여 준다(AND-T31).
        /// </summary>
        public static int BlastDepth { get; private set; }
        public static Action<Vector2Int, DebrisSpecial, SpecialPayout> CrateOpened;
        /// <summary>치명타가 난 발사의 첫 대상 칸(화면에서 "치명타" 글을 띄운다).</summary>
        public static Action<Vector2Int> CriticalFired;
    }

    internal sealed class CleanupShots
    {
        private readonly double[] availableAt = new double[CleanupCombat.SlotCount];
        private readonly CleanupWeapon[] scheduled = new CleanupWeapon[CleanupCombat.SlotCount];
        private double aimedAt;

        /// <summary>얼어서 쏘지 못하는 보조 무기 칸(명왕성 보스). 없으면 0.</summary>
        public int FrozenSlot { get; set; }

        /// <summary>보스와 공명하는 칸(태양권 경계 보스). 없으면 -1.</summary>
        public int TunedSlot { get; set; } = -1;
        /// <summary>공명 중 차례가 아닌 칸의 보스 피해 배율.</summary>
        public double DetunedScale { get; set; } = 1d;

        /// <summary>로봇이 물러나 있어 기본 레이저가 보스에 닿지 않는다(시리우스 보스의 눈부심). 보조 무기는 사거리로 저절로 갈린다.</summary>
        public bool FarOnly { get; set; }

        /// <summary>구름에 막힌 칸(루만 16 보스). 없으면 -1.</summary>
        public int CloudedSlot { get; set; } = -1;
        /// <summary>구름에 막힌 칸의 보스 피해 배율.</summary>
        public double CloudedScale { get; set; } = 1d;
        /// <summary>칸마다 보스에게 준 피해의 합. 구름이 막을 칸을 고를 때 CleanupBossFight가 구간마다 견준다.</summary>
        public double[] BossDamageBySlot { get; } = new double[CleanupCombat.SlotCount];

        public void Begin(double now, double aimTime) => aimedAt = now + aimTime;

        public void Reset()
        {
            Array.Clear(availableAt, 0, availableAt.Length);
            Array.Clear(scheduled, 0, scheduled.Length);
            FrozenSlot = 0;
            TunedSlot = -1;
            CloudedSlot = -1;
            FarOnly = false;
        }

        public double Next(CleanupRun run)
        {
            double next = double.PositiveInfinity;
            for (int slot = 0; slot < CleanupCombat.SlotCount; slot++)
            {
                CleanupWeapon weapon = run.WeaponAt(slot);
                if (Silent(slot, weapon, run))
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
                if (Silent(slot, weapon, run) || now < ReadyAt(slot, weapon))
                    continue;
                scheduled[slot] = weapon;
                availableAt[slot] = now + run.ShotInterval(weapon);
                // 공명은 보스가 받는 피해에만 칸마다 곱한다.
                double bossScale = grid.BossDamageScale;
                if (TunedSlot >= 0)
                    grid.BossDamageScale = bossScale * (slot == TunedSlot ? CleanupBoss.ResonanceDamage : DetunedScale);
                if (slot == CloudedSlot)
                    grid.BossDamageScale *= CloudedScale;
                double dealt = grid.BossDamageTaken;
                CleanupCombat.Fire(grid, run, removed, weapon, origin, primary, onHit, onCleared, onPulse);
                BossDamageBySlot[slot] += Math.Max(0d, grid.BossDamageTaken - dealt);
                grid.BossDamageScale = bossScale;
            }
        }

        /// <summary>쏘지 않는 칸인가. 빈 보조 칸, 언 칸, 레이저 고장 조건이나 물러난 동안의 기본 레이저.</summary>
        private bool Silent(int slot, CleanupWeapon weapon, CleanupRun run) =>
            slot == 0 ? run.LaserOff || FarOnly : weapon == CleanupWeapon.Laser || slot == FrozenSlot;

        private double ReadyAt(int slot, CleanupWeapon weapon) => scheduled[slot] == weapon ? availableAt[slot] : 0d;
    }
}
