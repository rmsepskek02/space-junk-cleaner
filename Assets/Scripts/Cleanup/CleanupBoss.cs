using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스전 규칙(F6). 60초 제한, 6초마다 1초 예고 뒤 파편 2~3개 낙하.
    /// 온라인과 오프라인이 같은 함수를 써서 결과가 어긋나지 않게 한다. 화면 연출은 CleanupBossView가 맡는다.
    /// </summary>
    internal static class CleanupBoss
    {
        public const float TimeLimit = 60f;
        public const float VolleyInterval = 6f;
        public const float Telegraph = 1f;
        public const int MaxFragments = 8;

        public static string Name(StageInfo stage) => "폭주 폐위성";

        /// <summary>k번째(1부터) 파편이 떨어지는 보스전 경과 시간. 예고는 그보다 1초 앞선다.</summary>
        public static float LandingTime(int volley) => volley * VolleyInterval + Telegraph;

        /// <summary>
        /// 떨어질 칸을 고른다. 보스 둘레의 빈 공격 자리 가운데 forbidden(로봇 칸과 가는 길)을 뺀 곳에서
        /// 2~3개를 고르되, 빈 공격 자리를 하나 이상 남기고 남은 파편이 8개를 넘지 않게 한다.
        /// </summary>
        public static List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> PickVolley(
            CleanupGrid grid, ICollection<Vector2Int> forbidden, System.Random random)
        {
            var picks = new List<(Vector2Int, CleanupBalance.DebrisKind)>();
            if (!grid.HasBoss)
                return picks;

            var empty = new List<Vector2Int>();
            foreach (Vector2Int cell in AttackRing(grid))
                if (grid.IsEmpty(cell) && !forbidden.Contains(cell))
                    empty.Add(cell);

            int ringOpen = 0;
            foreach (Vector2Int cell in AttackRing(grid))
                if (grid.IsEmpty(cell))
                    ringOpen++;
            int capacity = Mathf.Min(MaxFragments - grid.FragmentCount, Mathf.Min(empty.Count, ringOpen - 1));
            int count = Mathf.Min(random.Next(2, 4), capacity);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(i, empty.Count);
                (empty[i], empty[index]) = (empty[index], empty[i]);
                var kind = random.Next(0, 2) == 0 ? CleanupBalance.DebrisKind.Light : CleanupBalance.DebrisKind.Metal;
                picks.Add((empty[i], kind));
            }
            return picks;
        }

        /// <summary>예고한 칸에 파편을 떨어뜨린다. 그 사이 막힌 칸은 건너뛴다. 실제로 생긴 칸을 돌려준다.</summary>
        public static List<Vector2Int> Land(CleanupGrid grid, StageInfo stage,
            List<(Vector2Int Cell, CleanupBalance.DebrisKind Kind)> picks, ICollection<Vector2Int> forbidden)
        {
            var landed = new List<Vector2Int>();
            if (!grid.HasBoss)
                return landed;
            foreach ((Vector2Int cell, CleanupBalance.DebrisKind kind) in picks)
            {
                if (!grid.IsEmpty(cell) || forbidden.Contains(cell) || grid.FragmentCount >= MaxFragments)
                    continue;
                (double health, double reward) = CleanupStage.FragmentStats(kind, stage);
                grid.Add(cell, kind, health, reward, fragment: true);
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
