using System;

namespace SpaceJunkCleaner
{
    internal enum UpgradeKind { Attack = 0, AttackSpeed = 1, MoveSpeed = 2, ScrapGain = 3 }

    /// <summary>
    /// 상한 없는 회차 업그레이드(F5). 비용은 첫 비용 × 배율^레벨로 오르고, 귀환하면 모두 0으로 돌아간다.
    /// </summary>
    internal sealed class CleanupUpgrades
    {
        public const int Count = 4;
        private static readonly double[] BaseCosts = { 10d, 25d, 20d, 30d };
        private static readonly double[] Growths = { 1.15d, 1.20d, 1.25d, 1.22d };
        private readonly int[] levels = new int[Count];

        public static UpgradeKind[] All { get; } =
            { UpgradeKind.Attack, UpgradeKind.AttackSpeed, UpgradeKind.MoveSpeed, UpgradeKind.ScrapGain };

        public static string Name(UpgradeKind kind) => kind switch
        {
            UpgradeKind.Attack => "공격력",
            UpgradeKind.AttackSpeed => "공격 속도",
            UpgradeKind.MoveSpeed => "이동 속도",
            _ => "고철 획득량"
        };

        public int Level(UpgradeKind kind) => levels[(int)kind];
        public int TotalLevels => levels[0] + levels[1] + levels[2] + levels[3];
        public int[] Levels => (int[])levels.Clone();

        public void Restore(int[] saved)
        {
            for (int i = 0; i < Count; i++)
                levels[i] = saved != null && i < saved.Length ? Math.Max(0, saved[i]) : 0;
        }

        // 효과. 공격 속도·이동 속도는 레벨이 오를수록 효과가 줄어드는 나눗셈이라 0초가 되지 않는다.
        public double DamageMultiplier => CleanupTuning.AttackCompound == 1d
            ? 1d + levels[(int)UpgradeKind.Attack]
            : (1d + levels[(int)UpgradeKind.Attack]) * Math.Pow(CleanupTuning.AttackCompound, levels[(int)UpgradeKind.Attack]);
        public double SpeedDivisor => 1d + 0.05d * levels[(int)UpgradeKind.AttackSpeed];
        public double MoveMultiplier => 1d + 0.06d * levels[(int)UpgradeKind.MoveSpeed];
        public double ScrapMultiplier => 1d + 0.10d * levels[(int)UpgradeKind.ScrapGain];

        /// <summary>레벨 하나의 비용. 첫 비용 × 배율^레벨을 정수로 올림해 고철이 늘 정수로 남게 한다.</summary>
        public static double LevelCost(UpgradeKind kind, int level) =>
            Math.Ceiling(BaseCosts[(int)kind] * Math.Pow(Growths[(int)kind], level));

        /// <summary>현재 레벨에서 count 레벨을 더 사는 총비용.</summary>
        public double Cost(UpgradeKind kind, int count)
        {
            double total = 0d;
            int level = levels[(int)kind];
            for (int i = 0; i < count; i++)
                total += LevelCost(kind, level + i);
            return total;
        }

        /// <summary>scrap으로 살 수 있는 최대 레벨 수.</summary>
        public int Affordable(UpgradeKind kind, double scrap)
        {
            int level = levels[(int)kind];
            int count = 0;
            double total = 0d;
            // 비용이 매 레벨 커지므로 수천 번 안에 끝난다. 상한은 비정상 입력에 대비한 안전장치다.
            while (count < 100000)
            {
                double next = LevelCost(kind, level + count);
                if (total + next > scrap)
                    break;
                total += next;
                count++;
            }
            return count;
        }

        public void Add(UpgradeKind kind, int count) => levels[(int)kind] += count;

        /// <summary>그때마다 가장 싼 업그레이드를 하나씩 사는 것을 고철이 떨어질 때까지 반복한다(오프라인 자동 구매 규칙).</summary>
        public double BuyCheapestUntilBroke(double scrap)
        {
            while (true)
            {
                UpgradeKind cheapest = All[0];
                foreach (UpgradeKind kind in All)
                    if (Cost(kind, 1) < Cost(cheapest, 1))
                        cheapest = kind;
                double cost = Cost(cheapest, 1);
                if (cost > scrap)
                    return scrap;
                scrap -= cost;
                Add(cheapest, 1);
            }
        }
    }
}
