using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 오프라인 정산(F4 일부). 온라인과 같은 목표 선택·시간 계산으로 잔해를 하나씩 치우고,
    /// 스테이지를 깨면 칩을 적립하고 다음 스테이지 배치를 만들어 이어 간다.
    /// 연구 효과(관통, 영구 공격력, 고철 분석, 자동 강화 장치)도 온라인과 같이 반영한다. 보스는 3단계에서 더한다.
    /// </summary>
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            public int Chips;
        }

        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var result = new Result();
            var path = new Queue<Vector2Int>();
            while (seconds >= run.AimTime)
            {
                if (grid.Remaining == 0)
                {
                    // 스테이지 완료. 실시간과 같이 다음 스테이지로 넘어간다.
                    grid = CleanupStage.Build(run.Stage + 1);
                    result.Chips += run.AdvanceStage(grid.Remaining);
                    removed.Clear();
                    cell = run.Info.StartCell;
                    result.StagesCleared++;
                    continue;
                }

                if (!grid.TryFindTarget(cell, path, out Vector2Int target))
                    break;

                double damage = run.WeaponDamage;
                int shots = (int)System.Math.Ceiling(grid.HealthAt(target) / damage);
                double cost = path.Count / (double)run.FlightSpeed + run.AimTime +
                    (shots - 1) * (double)run.ShotInterval(run.Weapon);
                if (seconds < cost)
                    break;

                while (path.TryDequeue(out Vector2Int next))
                    cell = next;

                // 같은 자리에서 shots번 쏘는 것을 한 번에 계산한다. 관통한 뒤 잔해도 shots번 맞은 만큼 피해를 받는다.
                int before = removed.Count;
                CleanupCombat.Strike(grid, run, removed, cell, target, shots * damage);
                result.Debris += removed.Count - before;
                if (run.AutoUpgrades)
                    run.AutoBuyUpgrades();
                seconds -= cost + CleanupBalance.DepartureTime;
            }
            return result;
        }
    }
}
