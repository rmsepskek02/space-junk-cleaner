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
    /// - 시한 폭탄(화성): 던진 폭탄의 시간이 다 되면 그 자리에 대형 잔해 무더기, 보스 회복(Advance).
    /// - 좌우 이동(목성): 일정 간격으로 보스를 한 칸 옆으로 옮긴다(Advance).
    /// 예고 뒤 떨어지는 파편·드론·장벽은 CleanupBoss.PickVolley/Land가 맡는다.
    /// </summary>
    internal sealed class CleanupBossFight
    {
        private readonly StageInfo stage;
        private readonly CleanupResearch research;
        private readonly IReadOnlyList<BossKind> patterns;
        private int countedHits;
        private double reflectCharge;
        // 시한 폭탄 칸과 터지는 시각(보스전 경과 초).
        private readonly Dictionary<Vector2Int, double> bombs = new();
        // 좌우 이동: 다음에 움직일 차례(1부터)와 방향(+1 오른쪽, −1 왼쪽).
        private int swayStep = 1;
        private int swayDirection = 1;

        /// <summary>Advance가 바꾼 것. 온라인은 화면을 고치고, 오프라인은 조준을 다시 한다.</summary>
        public sealed class Changes
        {
            public readonly List<Vector2Int> Removed = new();
            public readonly List<Vector2Int> Added = new();
            public bool BossMoved;
            public bool Healed;
            public bool Any => Removed.Count > 0 || Added.Count > 0 || BossMoved || Healed;
        }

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

        /// <summary>새로 떨어진 칸 가운데 시한 폭탄을 시각 t부터 센다.</summary>
        public void ArmBombs(CleanupGrid grid, IEnumerable<Vector2Int> landed, double t)
        {
            foreach (Vector2Int cell in landed)
                if (grid.SpecialAt(cell) == DebrisSpecial.Bomb)
                    bombs[cell] = t + research.BombSeconds;
        }

        /// <summary>아직 시간이 남은 폭탄 칸과 시간이 다 되는 시각(화면 깜빡임용). 이미 터뜨린 칸이 섞여 있을 수 있다.</summary>
        public IEnumerable<KeyValuePair<Vector2Int, double>> Bombs => bombs;

        /// <summary>남아 있는 폭탄이 터지는 시각(테스트·화면용). 없으면 무한대.</summary>
        public double BombDeadline(Vector2Int cell) => bombs.TryGetValue(cell, out double at) ? at : double.PositiveInfinity;

        private double SwayInterval => CleanupBoss.SwayStep / System.Math.Max(0.1d, research.SwaySpeedScale);

        private double SwayAt => Has(BossKind.Sway) ? swayStep * SwayInterval : double.PositiveInfinity;

        private (double At, Vector2Int Cell) FirstBomb
        {
            get
            {
                (double at, Vector2Int cell) first = (double.PositiveInfinity, default);
                foreach (KeyValuePair<Vector2Int, double> bomb in bombs)
                    if (bomb.Value < first.at || (bomb.Value == first.at && Before(bomb.Key, first.cell)))
                        first = (bomb.Value, bomb.Key);
                return first;
            }
        }

        private static bool Before(Vector2Int a, Vector2Int b) => a.y < b.y || (a.y == b.y && a.x < b.x);

        /// <summary>다음 시간 사건(폭탄 시간 끝, 좌우 이동) 시각. 없으면 무한대.</summary>
        public double NextEvent => System.Math.Min(SwayAt, FirstBomb.At);

        /// <summary>
        /// 시각 t까지의 시간 사건을 차례대로 처리한다(같은 시각이면 이동 먼저). forbidden(로봇 칸과 가는 길)에는 잔해·보스를 두지 않는다.
        /// </summary>
        public Changes Advance(CleanupGrid grid, double t, ICollection<Vector2Int> forbidden)
        {
            var changes = new Changes();
            while (grid.HasBoss)
            {
                double sway = SwayAt;
                (double bombAt, Vector2Int bombCell) = FirstBomb;
                double at = System.Math.Min(sway, bombAt);
                if (at > t || at >= TimeLimit)
                    break;
                if (sway <= bombAt)
                {
                    swayStep++;
                    Sway(grid, forbidden, changes);
                }
                else
                {
                    bombs.Remove(bombCell);
                    Expire(grid, bombCell, forbidden, changes);
                }
            }
            return changes;
        }

        // 폭탄 시간이 다 됐다: 폭탄을 치우고 그 자리와 옆 빈 칸 두 곳에 대형 잔해, 보스 회복.
        private void Expire(CleanupGrid grid, Vector2Int cell, ICollection<Vector2Int> forbidden, Changes changes)
        {
            if (grid.SpecialAt(cell) != DebrisSpecial.Bomb)
                return;
            grid.RemoveRestoredDebris(cell);
            changes.Removed.Add(cell);
            (double health, double reward) = CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Heavy, stage);
            grid.Add(cell, CleanupBalance.DebrisKind.Heavy, health, reward, fragment: true);
            changes.Added.Add(cell);
            var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            int extra = 0;
            foreach (Vector2Int offset in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
            {
                Vector2Int next = cell + offset;
                if (extra >= CleanupBoss.BombPileExtra || !grid.IsEmpty(next) || forbidden.Contains(next) || ring.Contains(next))
                    continue;
                grid.Add(next, CleanupBalance.DebrisKind.Heavy, health, reward, fragment: true);
                changes.Added.Add(next);
                extra++;
            }
            grid.HealBoss(grid.BossMaxHealth * CleanupBoss.BombHeal);
            changes.Healed = true;
        }

        // 좌우 이동: 지금 방향으로 한 칸. 끝이거나 막히면 반대로 한 칸, 그것도 막히면 제자리.
        private void Sway(CleanupGrid grid, ICollection<Vector2Int> forbidden, Changes changes)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector2Int center = grid.BossCenter + new Vector2Int(swayDirection, 0);
                if (center.x >= 2 && center.x <= grid.Width - 3 && grid.CanMoveBoss(center) && !Touches(center, forbidden))
                {
                    grid.MoveBoss(center);
                    changes.BossMoved = true;
                    return;
                }
                swayDirection = -swayDirection;
            }
        }

        private static bool Touches(Vector2Int center, ICollection<Vector2Int> forbidden)
        {
            foreach (Vector2Int cell in CleanupGrid.BossCells(center))
                if (forbidden.Contains(cell))
                    return true;
            return false;
        }

        private static readonly Vector2Int[] Empty = System.Array.Empty<Vector2Int>();
    }
}
