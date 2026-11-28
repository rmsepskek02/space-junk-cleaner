using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 오프라인 정산(F4). 온라인과 같은 목표 선택·시간 계산으로 잔해를 하나씩 치우고,
    /// 스테이지를 깨면 칩을 적립하고 다음 스테이지 배치를 만들어 이어 간다.
    /// 보스전은 60초 제한과 6초마다 떨어지는 파편을 같은 규칙으로 판정한다. 지면 가장 싼 업그레이드부터
    /// 고철이 떨어질 때까지 사고 직전 스테이지를 반복 청소하며, 산 것이 있으면 반복 스테이지를 깬 뒤 재도전한다.
    /// 연구 효과(관통, 영구 공격력, 고철 분석, 자동 강화 장치)도 온라인과 같이 반영한다.
    /// </summary>
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            public int Chips;
            public int BossKills;
            public int BossFails;
            /// <summary>마지막으로 격파한 보스 스테이지 이름(F8). 없으면 null.</summary>
            public string LastBoss;
            public int[] UpgradesBefore;
        }

        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var result = new Result { UpgradesBefore = run.Upgrades.Levels };
            var path = new Queue<Vector2Int>();
            var random = new System.Random(run.Stage * 7349 + 101);
            var forbidden = new HashSet<Vector2Int>();
            double bossTime = 0d;
            int volley = 1;
            // 보스 도전은 처음 보스를 조준할 때 시작한다(온라인과 같다).
            bool engaged = false;

            while (seconds >= run.AimTime)
            {
                if (grid.Remaining == 0)
                {
                    ClearStage(ref grid, run, removed, ref cell, ref result);
                    bossTime = 0d;
                    volley = 1;
                    engaged = false;
                    continue;
                }

                if (!grid.TryFindTarget(cell, path, out Vector2Int target))
                    break;

                double damage = run.WeaponDamage;
                double travel = path.Count / (double)run.FlightSpeed + run.AimTime;
                double interval = run.ShotInterval(run.Weapon);
                int shots = (int)System.Math.Ceiling(grid.HealthAt(target) / damage);
                if (run.InBossFight && grid.HasBoss && grid.IsBoss(target))
                    engaged = true;
                bool fight = run.InBossFight && grid.HasBoss && engaged;
                if (fight && grid.IsBoss(target))
                {
                    // 보스는 다음 파편이 떨어질 때까지만 쏘고 다시 조준한다(온라인도 파편이 떨어지면 다시 조준한다).
                    double untilVolley = CleanupBoss.LandingTime(volley) - bossTime - travel;
                    int beforeVolley = untilVolley < 0d ? 1 : (int)(untilVolley / interval) + 1;
                    shots = System.Math.Min(shots, System.Math.Max(1, beforeVolley));
                }
                double cost = travel + (shots - 1) * interval;

                if (fight && bossTime + cost > CleanupBoss.TimeLimit)
                {
                    // 남은 제한 시간 안에 이 목표를 끝내지 못한다. 보스가 남아 있으므로 실패다.
                    double left = CleanupBoss.TimeLimit - bossTime;
                    if (seconds < left)
                        break;
                    seconds -= left;
                    FailBoss(ref grid, run, removed, ref cell, ref result);
                    bossTime = 0d;
                    volley = 1;
                    engaged = false;
                    continue;
                }
                if (seconds < cost)
                    break;

                while (path.TryDequeue(out Vector2Int next))
                    cell = next;

                // 같은 자리에서 shots번 쏘는 것을 한 번에 계산한다. 관통한 뒤 잔해도 shots번 맞은 만큼 피해를 받는다.
                int before = removed.Count;
                bool bossBefore = grid.HasBoss;
                CleanupCombat.Strike(grid, run, removed, cell, target, shots * damage);
                result.Debris += removed.Count - before;
                if (run.AutoUpgrades)
                    run.AutoBuyUpgrades();
                double spent = cost + CleanupBalance.DepartureTime;
                seconds -= spent;

                if (fight)
                {
                    bossTime += spent;
                    if (bossBefore && !grid.HasBoss)
                        continue;
                    // 그동안 떨어진 파편. 로봇이 서 있는 칸에는 떨어지지 않는다.
                    forbidden.Clear();
                    forbidden.Add(cell);
                    while (grid.HasBoss && bossTime >= CleanupBoss.LandingTime(volley))
                    {
                        var picks = CleanupBoss.PickVolley(grid, forbidden, random);
                        run.AddDebris(CleanupBoss.Land(grid, run.Info, picks, forbidden).Count);
                        volley++;
                    }
                }
            }
            return result;
        }

        private static void ClearStage(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, ref Result result)
        {
            if (run.Farming)
            {
                // 반복 스테이지를 깼다. 보스 실패 뒤라 남은 고철로 먼저 강화하고, 산 것이 있으면 재도전한다.
                run.AutoBuyUpgrades();
                if (run.UpgradedSinceFail)
                {
                    grid = CleanupStage.Build(run.Stage + 1);
                    run.AdvanceStage(grid.Remaining);
                }
                else
                {
                    grid = CleanupStage.Build(run.Stage);
                    run.RepeatFarm(grid.Remaining);
                }
            }
            else
            {
                if (run.Info.IsBossStage)
                {
                    result.BossKills++;
                    result.LastBoss = run.Info.Name;
                }
                grid = CleanupStage.Build(run.Stage + 1);
                result.Chips += run.AdvanceStage(grid.Remaining);
                result.StagesCleared++;
            }
            removed.Clear();
            cell = run.Info.StartCell;
        }

        private static void FailBoss(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, ref Result result)
        {
            result.BossFails++;
            grid = CleanupStage.Build(run.Stage - 1);
            run.FailBoss(grid.Remaining);
            // 보스 실패 직후에는 강화를 먼저 한다(F1·F4 합의). 산 것이 있으면 반복 스테이지를 깬 뒤 재도전한다.
            run.AutoBuyUpgrades();
            removed.Clear();
            cell = run.Info.StartCell;
        }
    }
}
