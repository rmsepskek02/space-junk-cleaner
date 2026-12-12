using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>보스 종류. 챕터 번호로 돌아가며 정한다(1·4·7 폐위성, 2·5·8 정거장, 3·6·9 화물선).</summary>
    internal enum BossKind { Satellite = 0, Station = 1, Cargo = 2 }

    /// <summary>
    /// 보스전 규칙(F6). 60초 제한. 종류마다 공격 방식이 다르다.
    /// - 폭주 폐위성: 6초마다 1초 예고 뒤 둘레 공격 자리에 파편 2~3개.
    /// - 고장 난 정거장 모듈: 8초마다 2.5초 보호막, 그동안 받는 피해 80% 감소.
    /// - 화물선 잔해: 7초마다 1초 예고 뒤 수리 드론 2개(최대 4개). 드론 하나마다 초당 최대 체력 0.5% 회복.
    /// 온라인과 오프라인이 같은 함수를 써서 결과가 어긋나지 않게 한다. 화면 연출은 CleanupBossView가 맡는다.
    /// </summary>
    internal static class CleanupBoss
    {
        public const float TimeLimit = 60f;
        public const float Telegraph = 1f;
        public const int MaxFragments = 8;
        public const int MaxDrones = 4;
        public const float ShieldPeriod = 8f;
        public const float ShieldDuration = 2.5f;
        public const double ShieldDamageScale = 0.2d;
        /// <summary>드론 하나가 초당 회복시키는 최대 체력 비율.</summary>
        public const double HealPerDrone = 0.005d;

        public static BossKind Kind(StageInfo stage) => stage.Boss?.pattern ?? (BossKind)((stage.Chapter - 1) % 3);

        public static string Name(StageInfo stage) => stage.Boss?.displayName ?? Name(Kind(stage));

        public static string Name(BossKind kind) => kind switch
        {
            BossKind.Station => "고장 난 정거장 모듈",
            BossKind.Cargo => "화물선 잔해",
            _ => "폭주 폐위성"
        };

        /// <summary>보스 도전 띠 아래에 붙이는 한 줄 안내.</summary>
        public static string Hint(BossKind kind) => kind switch
        {
            BossKind.Station => "보호막 주의",
            BossKind.Cargo => "수리 드론 먼저",
            _ => "파편 주의"
        };

        /// <summary>같은 강화에서 잡는 시간이 비슷하도록 맞춘 체력 배율(폐위성 기준).</summary>
        public static double HealthScale(BossKind kind) => kind switch
        {
            BossKind.Station => 0.8d,
            BossKind.Cargo => 0.85d,
            _ => 1d
        };

        /// <summary>파편·드론을 떨어뜨리는 보스인가.</summary>
        public static bool HasVolleys(BossKind kind) => kind != BossKind.Station;

        private static float VolleyInterval(BossKind kind) => kind == BossKind.Cargo ? 7f : 6f;

        /// <summary>k번째(1부터) 낙하가 일어나는 보스전 경과 시간. 예고는 그보다 1초 앞선다. 낙하가 없는 보스는 무한대.</summary>
        public static float LandingTime(BossKind kind, int volley) =>
            HasVolleys(kind) ? volley * VolleyInterval(kind) + Telegraph : float.PositiveInfinity;

        /// <summary>보스전 경과 시간 t에 보호막이 켜져 있는가. 주기의 끝 2.5초 동안 켜진다(처음 켜지는 때 5.5초).</summary>
        public static bool ShieldUp(BossKind kind, double t) =>
            kind == BossKind.Station && t >= 0d && t % ShieldPeriod >= ShieldPeriod - ShieldDuration;

        /// <summary>보스전 경과 시간 t에 보스가 받는 피해 배율. 보호막 동안 shieldScale(기본 0.2, 보호막 파쇄 연구로 오른다).</summary>
        public static double DamageScale(BossKind kind, double t, double shieldScale) => ShieldUp(kind, t) ? shieldScale : 1d;

        /// <summary>드론 수에 따른 초당 회복량. scale은 드론 교란 연구 배율.</summary>
        public static double HealRate(CleanupGrid grid, double scale) => grid.BossMaxHealth * HealPerDrone * grid.DroneCount * scale;

        /// <summary>
        /// 떨어질 칸을 고른다. 보스 둘레의 빈 공격 자리 가운데 forbidden(로봇 칸과 가는 길)을 뺀 곳에서 고르되,
        /// 빈 공격 자리를 하나 이상 남긴다. 폐위성은 파편 2~3개(남은 파편 8개 이하), 화물선은 드론 2개(남은 드론 4개 이하, 작은 잔해 체력).
        /// </summary>
        public static List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> PickVolley(
            StageInfo stage, CleanupGrid grid, ICollection<Vector2Int> forbidden, System.Random random, int fragmentReduction = 0)
        {
            BossKind boss = Kind(stage);
            ChapterBoss definition = stage.Boss;
            var picks = new List<(Vector2Int, CleanupBalance.DebrisKind)>();
            if (!grid.HasBoss || !HasVolleys(boss))
                return picks;
            var empty = new List<Vector2Int>();
            foreach (Vector2Int cell in AttackRing(grid))
                if (grid.IsEmpty(cell) && !forbidden.Contains(cell))
                    empty.Add(cell);
            int ringOpen = 0;
            foreach (Vector2Int cell in AttackRing(grid))
                if (grid.IsEmpty(cell))
                    ringOpen++;
            bool drones = boss == BossKind.Cargo;
            int room = drones ? MaxDrones - grid.DroneCount : MaxFragments - grid.FragmentCount;
            int capacity = Mathf.Min(room, Mathf.Min(empty.Count, ringOpen - 1));
            // 폐위성 파편 수는 파편 방호 연구만큼 줄어든다(난수는 같은 순서로 뽑는다).
            int min = definition?.minimumFragments ?? 2;
            int max = Mathf.Max(min, definition?.maximumFragments ?? 3);
            int wanted = drones ? 2 : Mathf.Max(0, random.Next(min, max + 1) - fragmentReduction);
            int count = Mathf.Min(wanted, capacity);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(i, empty.Count);
                (empty[i], empty[index]) = (empty[index], empty[i]);
                var kind = drones ? CleanupBalance.DebrisKind.Light
                    : definition?.fragmentKind ?? (random.Next(0, 2) == 0 ? CleanupBalance.DebrisKind.Light : CleanupBalance.DebrisKind.Metal);
                picks.Add((empty[i], kind));
            }
            return picks;
        }

        /// <summary>예고한 칸에 파편이나 드론을 떨어뜨린다. 그 사이 막힌 칸은 건너뛴다. 실제로 생긴 칸을 돌려준다.</summary>
        public static List<Vector2Int> Land(BossKind boss, CleanupGrid grid, StageInfo stage,
            List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> picks, ICollection<Vector2Int> forbidden)
        {
            var landed = new List<Vector2Int>();
            if (!grid.HasBoss)
                return landed;
            bool drones = boss == BossKind.Cargo;
            foreach ((Vector2Int cell, CleanupBalance.DebrisKind kind) in picks)
            {
                if (!grid.IsEmpty(cell) || forbidden.Contains(cell))
                    continue;
                if (drones ? grid.DroneCount >= MaxDrones : grid.FragmentCount >= MaxFragments)
                    continue;
                (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
                grid.Add(cell, kind, health, reward, fragment: true, drone: drones);
                landed.Add(cell);
            }
            return landed;
        }

        /// <summary>보스 칸과 상하좌우로 맞닿은 격자 안 칸(공격 자리).</summary>
        public static IEnumerable<Vector2Int> AttackRing(CleanupGrid grid)
        {
            Vector2Int center = grid.BossCenter;
            for (int i = -1; i <= 1; i++)
            {
                foreach (Vector2Int cell in new[]
                         {
                             center + new Vector2Int(i, 2), center + new Vector2Int(i, -2),
                             center + new Vector2Int(-2, i), center + new Vector2Int(2, i)
                         })
                    if (grid.IsOpen(cell))
                        yield return cell;
            }
        }
    }
}
