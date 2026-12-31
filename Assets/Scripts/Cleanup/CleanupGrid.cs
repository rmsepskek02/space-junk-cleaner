using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>특수 잔해. 연료통은 부서지면 주변 8칸에 폭발 피해, 보급 상자는 부품(처음 깨는 스테이지) 또는 고철을 준다.</summary>
    internal enum DebrisSpecial { None, Fuel, Crate, DataChip, Bomb, Ice, Lamp, Dust }

    /// <summary>
    /// 스테이지 격자. 칸마다 잔해 하나를 가리키며, 보스는 3×3칸 9칸이 같은 잔해 하나를 가리킨다(F6).
    /// 피해와 보상은 잔해(대상) 단위로 한 번만 확정한다.
    /// </summary>
    internal sealed class CleanupGrid
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.left, Vector2Int.right, Vector2Int.down
        };

        internal static IReadOnlyList<Vector2Int> NeighborOffsets => Directions;

        private readonly Dictionary<Vector2Int, Debris> debris = new();
        private readonly HashSet<Vector2Int> walls = new();
        private readonly int width;
        private readonly int height;
        private Debris boss;
        // 분열 보스(토성 고리·해왕성)가 나뉜 뒤, 또는 쌍둥이 보스(아로코트)의 두 번째 작은 보스. 나뉘기 전에는 null.
        private Debris twin;
        private double bossMaxHealth;
        private double bossReward;
        private int objects;
        // 경로 찾기에 쓰는 모음. 오프라인 정산은 잔해마다 경로를 찾으므로 매번 새로 만들지 않고 비워 다시 쓴다.
        private readonly Queue<Vector2Int> frontier = new();
        private readonly Dictionary<Vector2Int, Vector2Int> parent = new();
        private readonly Stack<Vector2Int> reversePath = new();

        public CleanupGrid(int width, int height)
        {
            this.width = width;
            this.height = height;
        }

        /// <summary>남은 잔해 수. 보스는 하나로 센다.</summary>
        public int Remaining => objects;
        /// <summary>칸별 잔해. 보스는 Origin 칸 하나로만 내보낸다.</summary>
        public IEnumerable<KeyValuePair<Vector2Int, Debris>> DebrisCells
        {
            get
            {
                foreach (KeyValuePair<Vector2Int, Debris> entry in debris)
                    if (entry.Value.Origin == entry.Key)
                        yield return entry;
            }
        }

        public int Width => width;
        public int Height => height;
        public bool HasBoss => Alive(boss) || Alive(twin);
        /// <summary>보스 가운데 칸. 분열한 뒤에는 살아 있는 작은 보스 칸(앞쪽 먼저).</summary>
        public Vector2Int BossCenter => Alive(boss) || !Alive(twin) ? boss?.Origin ?? default : twin.Origin;
        /// <summary>남은 보스 체력. 분열한 뒤에는 작은 보스 둘의 합.</summary>
        public double BossHealth => (Alive(boss) ? boss.Health : 0d) + (Alive(twin) ? twin.Health : 0d);
        /// <summary>처음 보스의 최대 체력(분열 뒤에도 그대로, 체력 바와 회복 비율의 기준).</summary>
        public double BossMaxHealth => boss != null ? bossMaxHealth : 0d;
        /// <summary>분열했는가.</summary>
        public bool IsSplit => twin != null;
        /// <summary>살아 있는 보스 칸. 분열 전에는 가운데 칸 하나, 분열 뒤에는 작은 보스마다 하나.</summary>
        public IEnumerable<Vector2Int> BossParts
        {
            get
            {
                if (Alive(boss))
                    yield return boss.Origin;
                if (Alive(twin))
                    yield return twin.Origin;
            }
        }
        /// <summary>보스(작은 보스) 한 칸의 체력 비율. 없으면 0.</summary>
        public double PartHealthRatio(Vector2Int cell) =>
            debris.TryGetValue(cell, out Debris value) && value.IsBoss ? value.Health / value.MaxHealth : 0d;
        /// <summary>보스에 준 피해 누적(보호막 등 배율 반영, 남은 체력까지). 충전 공격 끊기를 잰다.</summary>
        public double BossDamageTaken { get; private set; }

        private bool Alive(Debris part) => part != null && debris.TryGetValue(part.Origin, out Debris value) && value == part;
        /// <summary>보스가 받는 피해 배율. 정거장 모듈 보호막 동안 0.2, 평소 1.</summary>
        public double BossDamageScale { get; set; } = 1d;

        /// <summary>보스가 한 번 맞을 때마다 덜어 내는 피해(바너드별의 두꺼운 문). 사격 앞에 CleanupBossFight가 정한다.</summary>
        public double BossArmor { get; set; }

        /// <summary>문에 막혀 절반도 들어가지 않은 공격 수(화면의 "팅"에 쓴다).</summary>
        public int BossGlances { get; private set; }

        /// <summary>냉각 빔으로 보스를 맞힌 누적 횟수(과열된 답신기의 열을 식힌다).</summary>
        public int BossCoolHits { get; private set; }
        public void NoteBossCooled() => BossCoolHits++;

        /// <summary>남아 있는 수리 드론 수(화물선 보스).</summary>
        public int DroneCount
        {
            get
            {
                int count = 0;
                foreach (KeyValuePair<Vector2Int, Debris> entry in debris)
                    if (entry.Value.IsDrone)
                        count++;
                return count;
            }
        }

        /// <summary>보스 체력을 회복한다(최대 체력을 넘지 않는다).</summary>
        public void HealBoss(double amount)
        {
            if (!HasBoss || amount <= 0d)
                return;
            if (!IsSplit)
            {
                boss.Heal(amount);
                return;
            }
            // 분열 뒤에는 살아 있는 작은 보스들에 최대 체력 비율대로 나눈다.
            double total = (Alive(boss) ? boss.MaxHealth : 0d) + (Alive(twin) ? twin.MaxHealth : 0d);
            if (Alive(boss))
                boss.Heal(amount * boss.MaxHealth / total);
            if (Alive(twin))
                twin.Heal(amount * twin.MaxHealth / total);
        }

        /// <summary>
        /// 3×3 보스를 가운데 줄 왼쪽·오른쪽 칸의 작은 보스 둘(각 한 칸, 체력 partHealth)로 나눈다. 보상은 반씩.
        /// 나눴으면 true와 두 칸을 돌려준다.
        /// </summary>
        public bool Split(double partHealth, out Vector2Int left, out Vector2Int right)
        {
            Vector2Int center = boss?.Origin ?? default;
            left = center + Vector2Int.left;
            right = center + Vector2Int.right;
            if (IsSplit || !Alive(boss) || partHealth <= 0d)
                return false;
            foreach (Vector2Int cell in BossCells(center))
                debris.Remove(cell);
            boss = new Debris(CleanupBalance.DebrisKind.Heavy, partHealth, bossReward / 2d, left, true, false, false, small: true);
            twin = new Debris(CleanupBalance.DebrisKind.Heavy, partHealth, bossReward / 2d, right, true, false, false, small: true);
            debris.Add(left, boss);
            debris.Add(right, twin);
            objects++;
            return true;
        }

        /// <summary>
        /// 쌍둥이 보스(아로코트)에서 부서진 한쪽을 최대 체력의 ratio만큼 되살린다. 보상은 처음 부쉈을 때 이미 줬으므로 0이다.
        /// 한쪽만 살아 있고 그 칸이 비어 있을 때만 되살린다. 되살렸으면 true와 칸.
        /// </summary>
        public bool Revive(double ratio, ICollection<Vector2Int> forbidden, out Vector2Int cell)
        {
            cell = DownPart ?? default;
            if (DownPart is not Vector2Int || !IsEmpty(cell) || forbidden.Contains(cell))
                return false;
            if (Alive(boss))
                debris.Add(cell, twin = twin.Revived(ratio));
            else
                debris.Add(cell, boss = boss.Revived(ratio));
            objects++;
            return true;
        }

        /// <summary>둘로 나뉜 보스 가운데 한쪽만 부서졌으면 부서진 칸. 아니면 null.</summary>
        public Vector2Int? DownPart => !IsSplit || Alive(boss) == Alive(twin) ? null : Alive(boss) ? twin.Origin : boss.Origin;

        public bool IsDrone(Vector2Int cell) => debris.TryGetValue(cell, out Debris value) && value.IsDrone;

        /// <summary>암석 장벽 보스(달)가 세운 장벽 잔해인가.</summary>
        public bool IsBarrier(Vector2Int cell) => debris.TryGetValue(cell, out Debris value) && value.IsBarrier;

        /// <summary>남아 있는 장벽 잔해 수.</summary>
        public int BarrierCount
        {
            get
            {
                int count = 0;
                foreach (Debris value in debris.Values)
                    if (value.IsBarrier)
                        count++;
                return count;
            }
        }

        /// <summary>남아 있는 시한 폭탄 수(화성 보스).</summary>
        public int BombCount
        {
            get
            {
                int count = 0;
                foreach (Debris value in debris.Values)
                    if (value.Special == DebrisSpecial.Bomb)
                        count++;
                return count;
            }
        }

        /// <summary>보스가 아닌 잔해를 빈 칸으로 옮긴다(남은 체력 유지, 중력 보스). 옮겼으면 true.</summary>
        public bool MoveDebris(Vector2Int from, Vector2Int to)
        {
            if (!debris.TryGetValue(from, out Debris value) || value.IsBoss || !IsEmpty(to))
                return false;
            debris.Remove(from);
            debris.Add(to, value.MovedTo(to));
            return true;
        }

        /// <summary>보스가 center로 옮겨 갈 수 있는가(새 9칸이 격자 안이고 보스 자신 말고는 비어 있음).</summary>
        public bool CanMoveBoss(Vector2Int center)
        {
            if (!HasBoss || IsSplit)
                return false;
            foreach (Vector2Int cell in BossCells(center))
                if (!IsOpen(cell) || (debris.TryGetValue(cell, out Debris value) && !value.IsBoss))
                    return false;
            return true;
        }

        /// <summary>보스를 center로 옮긴다(좌우 이동 보스). 체력은 그대로.</summary>
        public bool MoveBoss(Vector2Int center)
        {
            if (!CanMoveBoss(center))
                return false;
            foreach (Vector2Int cell in BossCells(boss.Origin))
                debris.Remove(cell);
            boss = boss.MovedTo(center);
            foreach (Vector2Int cell in BossCells(center))
                debris.Add(cell, boss);
            return true;
        }

        /// <summary>보스를 맞힌 횟수(이 격자에서 센 누적). 반사막 보스(금성)가 반사막 동안 맞은 횟수를 센다.</summary>
        public int BossHits { get; private set; }

        /// <summary>보스를 감싼 얼음 껍질의 남은 겹(오르트 구름). 있는 동안 보스는 피해 대신 한 번에 한 겹을 잃는다.</summary>
        public int BossShell { get; set; }

        public DebrisSpecial SpecialAt(Vector2Int cell) => debris.TryGetValue(cell, out Debris value) ? value.Special : DebrisSpecial.None;

        /// <summary>스테이지를 만들 때 일반 잔해 하나를 특수 잔해로 바꾼다.</summary>
        public void MakeSpecial(Vector2Int cell, DebrisSpecial special, double health, double reward)
        {
            if (!debris.TryGetValue(cell, out Debris old) || old.IsBoss)
                return;
            debris[cell] = new Debris(old.Kind, health, reward, cell, false, old.IsFragment, old.IsDrone, special, old.IsBarrier);
        }

        /// <summary>떨어진 보스 파편 중 남아 있는 수.</summary>
        public int FragmentCount
        {
            get
            {
                int count = 0;
                foreach (Debris value in debris.Values)
                    if (value.IsFragment)
                        count++;
                return count;
            }
        }

        public void Add(Vector2Int cell, CleanupBalance.DebrisKind kind, double health, double reward, bool fragment = false,
            bool drone = false, bool barrier = false, DebrisSpecial special = DebrisSpecial.None)
        {
            debris.Add(cell, new Debris(kind, health, reward, cell, false, fragment, drone, special, barrier));
            objects++;
        }

        /// <summary>center를 가운데로 하는 3×3칸 보스를 놓는다.</summary>
        public void AddBoss(Vector2Int center, double health, double reward)
        {
            boss = new Debris(CleanupBalance.DebrisKind.Heavy, health, reward, center, true, false, false);
            twin = null;
            bossMaxHealth = health;
            bossReward = reward;
            foreach (Vector2Int cell in BossCells(center))
                debris.Add(cell, boss);
            objects++;
        }

        public static IEnumerable<Vector2Int> BossCells(Vector2Int center)
        {
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    yield return center + new Vector2Int(x, y);
        }

        public void Block(Vector2Int cell) => walls.Add(cell);
        public bool ContainsDebris(Vector2Int cell) => debris.ContainsKey(cell);
        public bool TryGetDebris(Vector2Int cell, out Debris value) => debris.TryGetValue(cell, out value);
        public bool IsBoss(Vector2Int cell) => debris.TryGetValue(cell, out Debris value) && value.IsBoss;
        /// <summary>두 칸이 같은 잔해(예: 같은 보스)를 가리키면 true.</summary>
        public bool SameTarget(Vector2Int a, Vector2Int b) =>
            debris.TryGetValue(a, out Debris first) && debris.TryGetValue(b, out Debris second) && first == second;
        /// <summary>빔이 지나갈 수 있는 칸(격자 안, 벽 아님).</summary>
        public bool IsOpen(Vector2Int cell) => InBounds(cell) && !walls.Contains(cell);
        /// <summary>잔해도 벽도 없는 칸.</summary>
        public bool IsEmpty(Vector2Int cell) => IsOpen(cell) && !debris.ContainsKey(cell);
        public double HealthAt(Vector2Int cell) => debris[cell].Health;
        /// <summary>잔해가 차지한 칸 수(보스처럼 여러 칸인 잔해는 칸마다 센다).</summary>
        public int DebrisCellCount => debris.Count;

        /// <summary>origin에서 가로·세로 range칸 안의 잔해 칸을 into에 담는다(순서는 정하지 않는다).</summary>
        public void DebrisCellsNear(Vector2Int origin, int range, List<Vector2Int> into)
        {
            into.Clear();
            foreach (Vector2Int cell in debris.Keys)
                if (System.Math.Abs(cell.x - origin.x) <= range && System.Math.Abs(cell.y - origin.y) <= range)
                    into.Add(cell);
        }

        /// <summary>잔해가 있으면 체력과 보스 여부를 한 번의 조회로 돌려준다(보조 무기 조준용).</summary>
        public bool TryGetDebris(Vector2Int cell, out double health, out bool boss)
        {
            if (debris.TryGetValue(cell, out Debris value))
            {
                health = value.Health;
                boss = value.IsBoss;
                return true;
            }
            health = 0d;
            boss = false;
            return false;
        }
        public Vector2Int OriginAt(Vector2Int cell) => debris[cell].Origin;

        public void RemoveRestoredDebris(Vector2Int cell)
        {
            if (!debris.TryGetValue(cell, out Debris value))
                return;
            Remove(value);
        }

        public void ResetDamage()
        {
            foreach (Debris target in debris.Values)
                target.ResetHealth();
            ChillVersion++;
        }

        /// <summary>
        /// 잔해에 피해를 준다. 치웠으면 true와 보상, 종류, 그 잔해의 기준 칸(origin)을 돌려준다.
        /// 보스는 9칸이 같은 대상이라 어느 칸을 맞혀도 체력 하나가 줄고, 치우면 9칸을 함께 비운다.
        /// </summary>
        public bool TryHit(Vector2Int cell, double damage, out double reward, out CleanupBalance.DebrisKind kind, out Vector2Int origin)
        {
            reward = 0;
            kind = default;
            origin = cell;
            if (damage <= 0 || !debris.TryGetValue(cell, out Debris target))
                return false;
            origin = target.Origin;
            if (target.IsBoss && BossShell > 0)
            {
                BossHits++;
                BossShell--;
                return false;
            }
            // 냉각 빔으로 얼린 잔해는 이번 공격 한 번을 더 아프게 받고 녹는다.
            if (target.Chill > 0d)
            {
                damage *= 1d + target.Chill;
                target.Chill = 0d;
                ChillVersion++;
            }
            if (target.IsBoss)
            {
                damage *= BossDamageScale;
                if (BossArmor > 0d)
                {
                    double through = System.Math.Max(damage * CleanupBoss.DoorMinimum, damage - BossArmor);
                    if (through < damage * 0.5d)
                        BossGlances++;
                    damage = through;
                }
                BossHits++;
                BossDamageTaken += System.Math.Min(damage, target.Health);
            }
            if (!target.TakeDamage(damage))
                return false;

            Remove(target);
            reward = target.Reward;
            kind = target.Kind;
            return true;
        }

        /// <summary>얼린 보스가 더 받는 피해는 다른 잔해의 절반이다.</summary>
        public const double BossChillRatio = 0.5d;

        /// <summary>얼린 잔해가 바뀔 때마다 오른다(화면이 서리 그림을 맞출 때 쓴다).</summary>
        public int ChillVersion { get; private set; }

        /// <summary>그 칸의 잔해를 얼린다. 다음 공격 한 번이 bonus만큼 더 아프다(겹치지 않고 큰 값만 남는다). 저장하지 않는다.</summary>
        public void Chill(Vector2Int cell, double bonus)
        {
            if (!debris.TryGetValue(cell, out Debris target))
                return;
            target.Chill = System.Math.Max(target.Chill, target.IsBoss ? bonus * BossChillRatio : bonus);
            ChillVersion++;
        }

        public bool IsChilled(Vector2Int cell) => debris.TryGetValue(cell, out Debris value) && value.Chill > 0d;

        private void Remove(Debris target)
        {
            if (target.IsBoss && !target.IsSmall)
                foreach (Vector2Int cell in BossCells(target.Origin))
                    debris.Remove(cell);
            else
                debris.Remove(target.Origin);
            objects--;
        }

        /// <summary>
        /// 가장 가까운 공격 자리와 목표를 찾는다. 보스는 닿을 수 있는 다른 잔해가 없을 때만 목표로 삼는다
        /// (보스 주변 잔해와 파편을 먼저 치운다).
        /// </summary>
        public bool TryFindTarget(Vector2Int origin, Queue<Vector2Int> path, out Vector2Int target) =>
            TryFindTarget(origin, path, out target, includeBoss: false) ||
            (HasBoss && TryFindTarget(origin, path, out target, includeBoss: true));

        private bool TryFindTarget(Vector2Int origin, Queue<Vector2Int> path, out Vector2Int target, bool includeBoss)
        {
            path.Clear();
            target = default;
            frontier.Clear();
            parent.Clear();
            reversePath.Clear();
            parent[origin] = origin;
            frontier.Enqueue(origin);

            while (frontier.Count > 0)
            {
                int layerSize = frontier.Count;
                Vector2Int? attackCell = null;
                for (int i = 0; i < layerSize; i++)
                {
                    Vector2Int current = frontier.Dequeue();
                    foreach (Vector2Int direction in Directions)
                    {
                        Vector2Int next = current + direction;
                        if (debris.TryGetValue(next, out Debris found))
                        {
                            if (found.IsBoss && !includeBoss)
                                continue;
                            if (attackCell == null || ComesBefore(next, target))
                            {
                                attackCell = current;
                                target = next;
                            }
                        }
                        else if (InBounds(next) && !walls.Contains(next) && parent.TryAdd(next, current))
                        {
                            frontier.Enqueue(next);
                        }
                    }
                }

                if (attackCell is not Vector2Int destination)
                    continue;

                for (Vector2Int cell = destination; cell != origin; cell = parent[cell])
                    reversePath.Push(cell);
                while (reversePath.Count > 0)
                    path.Enqueue(reversePath.Pop());
                return true;
            }

            return false;
        }

        /// <summary>
        /// goal을 만족하는 가장 가까운 빈 칸으로 가는 길을 path에 담는다(지금 칸은 목표로 치지 않는다). 없으면 false이고 path는 그대로다.
        /// 보스전에서 설 자리를 고르는 규칙이 온라인과 오프라인에서 함께 쓴다(새벽, 12-29).
        /// </summary>
        public bool TryFindWay(Vector2Int origin, System.Func<Vector2Int, bool> goal, Queue<Vector2Int> path)
        {
            frontier.Clear();
            parent.Clear();
            reversePath.Clear();
            parent[origin] = origin;
            frontier.Enqueue(origin);
            while (frontier.Count > 0)
            {
                Vector2Int current = frontier.Dequeue();
                if (current != origin && goal(current))
                {
                    for (Vector2Int cell = current; cell != origin; cell = parent[cell])
                        reversePath.Push(cell);
                    path.Clear();
                    while (reversePath.Count > 0)
                        path.Enqueue(reversePath.Pop());
                    return true;
                }
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;
                    if (IsEmpty(next) && parent.TryAdd(next, current))
                        frontier.Enqueue(next);
                }
            }
            return false;
        }

        private bool InBounds(Vector2Int cell) =>
            cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height;

        private static bool ComesBefore(Vector2Int first, Vector2Int second) =>
            first.y < second.y || (first.y == second.y && first.x < second.x);

        internal sealed class Debris
        {
            public Debris(CleanupBalance.DebrisKind kind, double health, double reward, Vector2Int origin, bool boss, bool fragment,
                bool drone, DebrisSpecial special = DebrisSpecial.None, bool barrier = false, bool small = false)
            {
                IsSmall = small;
                IsBarrier = barrier;
                Kind = kind;
                MaxHealth = health;
                Health = health;
                Reward = reward;
                Origin = origin;
                IsBoss = boss;
                IsFragment = fragment;
                IsDrone = drone;
                Special = special;
            }

            public CleanupBalance.DebrisKind Kind { get; }
            public double MaxHealth { get; }
            public double Health { get; private set; }
            public double Reward { get; }
            /// <summary>잔해의 기준 칸. 보스는 가운데 칸이다.</summary>
            public Vector2Int Origin { get; }
            public bool IsBoss { get; }
            public bool IsFragment { get; }
            /// <summary>화물선 보스의 수리 드론. 파편처럼 치울 수 있고, 살아 있는 동안 보스가 회복한다.</summary>
            public bool IsDrone { get; }
            /// <summary>달 보스의 장벽 잔해. 파편처럼 보스전이 끝나면 사라지고, 파편 수에도 들어간다.</summary>
            public bool IsBarrier { get; }
            /// <summary>분열한 작은 보스(한 칸).</summary>
            public bool IsSmall { get; }
            public DebrisSpecial Special { get; }
            /// <summary>다음 공격 한 번이 더 아픈 비율(냉각 빔). 0이면 얼지 않았다.</summary>
            public double Chill { get; set; }
            public void ResetHealth()
            {
                Health = MaxHealth;
                Chill = 0d;
            }

            /// <summary>같은 잔해를 다른 칸에 둔 사본(남은 체력 유지).</summary>
            public Debris MovedTo(Vector2Int origin) =>
                new(Kind, MaxHealth, Reward, origin, IsBoss, IsFragment, IsDrone, Special, IsBarrier, IsSmall) { Health = Health, Chill = Chill };
            public Debris Revived(double ratio) =>
                new(Kind, MaxHealth, 0d, Origin, IsBoss, IsFragment, IsDrone, Special, IsBarrier, IsSmall) { Health = MaxHealth * ratio };
            public void Heal(double amount) => Health = System.Math.Min(MaxHealth, Health + amount);

            public bool TakeDamage(double damage)
            {
                Health -= damage;
                return Health <= 0;
            }
        }
    }
}
