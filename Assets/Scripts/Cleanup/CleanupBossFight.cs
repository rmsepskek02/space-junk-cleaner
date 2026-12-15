using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 보스전 하나의 규칙 상태(12-15). 온라인(CleanupPrototype)과 오프라인 정산(CleanupOffline)이 같은 객체로 판정해
    /// 결과가 어긋나지 않게 한다. 시각 t는 보스 도전(처음 보스를 조준한 때)부터 잰 초.
    /// - 보호막(정거장): 피해 배율.
    /// - 회복: 수리 드론(화물선) + 폭주(수성, 남은 시간 20초부터).
    /// - 반사막(금성): 막이 켜진 동안 보스를 맞힌 횟수만큼 파편을 바로 놓는다.
    /// 예고 뒤 떨어지는 파편·드론·장벽은 CleanupBoss.PickVolley/Land가 맡는다.
    /// </summary>
    internal sealed class CleanupBossFight
    {
        private readonly StageInfo stage;
        private readonly CleanupResearch research;
        private readonly IReadOnlyList<BossKind> patterns;
        private int countedHits;
        private double reflectCharge;

        public CleanupBossFight(StageInfo stage, CleanupResearch research, CleanupGrid grid)
        {
            this.stage = stage;
            this.research = research;
            patterns = CleanupBoss.Patterns(stage);
            TimeLimit = research.BossTimeLimit;
            countedHits = grid?.BossHits ?? 0;
        }

        /// <summary>예고 뒤 떨어뜨리는 패턴(파편·드론·장벽). 기본 패턴.</summary>
        public BossKind Kind => patterns[0];
        public IReadOnlyList<BossKind> Patterns => patterns;
        public double TimeLimit { get; }

        public bool Has(BossKind kind)
        {
            foreach (BossKind pattern in patterns)
                if (pattern == kind)
                    return true;
            return false;
        }

        public bool ShieldUp(double t) => Has(BossKind.Station) && CleanupBoss.ShieldUp(BossKind.Station, t);

        /// <summary>반사막이 켜져 있는가. 주기의 끝 3초(처음 켜지는 때 6초).</summary>
        public bool ReflectUp(double t) =>
            Has(BossKind.Reflect) && t >= 0d && t % CleanupBoss.ReflectPeriod >= CleanupBoss.ReflectPeriod - CleanupBoss.ReflectDuration;

        /// <summary>폭주 중인가(남은 시간 20초부터).</summary>
        public bool Rampaging(double t) => Has(BossKind.Rampage) && t >= RampageStart && t < TimeLimit;

        public double RampageStart => System.Math.Max(0d, TimeLimit - CleanupBoss.RampageSeconds);

        /// <summary>시각 t에 보스가 받는 피해 배율.</summary>
        public double DamageScale(double t) => ShieldUp(t) ? research.ShieldDamageScale : 1d;

        /// <summary>from부터 to까지 보스가 회복하는 양(드론 수는 그동안 같다고 본다).</summary>
        public double HealBetween(CleanupGrid grid, double from, double to)
        {
            if (to <= from || !grid.HasBoss)
                return 0d;
            double amount = CleanupBoss.HealRate(grid, research.DroneHealScale) * (to - from);
            if (Has(BossKind.Rampage))
            {
                double overlap = System.Math.Min(to, TimeLimit) - System.Math.Max(from, RampageStart);
                if (overlap > 0d)
                    amount += grid.BossMaxHealth * CleanupBoss.RampageHeal * research.RampageHealScale * overlap;
            }
            return amount;
        }

        /// <summary>
        /// 지난 호출 뒤 보스를 맞힌 횟수를 센다. 시각 t에 반사막이 켜져 있으면 그 횟수만큼 반사 파편을 쌓고(3번에 1개, 반사 흡수 연구로 줄어든다)
        /// 다 찬 만큼 파편을 놓는다. 놓은 칸을 돌려준다.
        /// </summary>
        public IReadOnlyList<Vector2Int> Reflect(CleanupGrid grid, double t, ICollection<Vector2Int> forbidden, System.Random random)
        {
            int hits = grid.BossHits - countedHits;
            countedHits = grid.BossHits;
            if (hits <= 0 || !ReflectUp(t))
                return Empty;
            reflectCharge += hits * research.ReflectScale / CleanupBoss.HitsPerReflectFragment;
            int count = (int)System.Math.Floor(reflectCharge + 1e-9);
            if (count <= 0)
                return Empty;
            reflectCharge -= count;
            return CleanupBoss.Scatter(grid, stage, count, forbidden, random);
        }

        private static readonly Vector2Int[] Empty = System.Array.Empty<Vector2Int>();
    }
}
