using System;

namespace SpaceJunkCleaner
{
    internal enum ResearchKind { Pierce = 0, Power = 1, Analysis = 2, Launch = 3, AutoUpgrade = 4 }

    /// <summary>
    /// 영구 연구(F3). 귀환으로 받은 연구 칩으로 사고, 귀환해도 남는다.
    /// 관통 레이저는 레벨 3까지, 자동 강화 장치는 한 번만 사며 나머지는 상한이 없다.
    /// </summary>
    internal sealed class CleanupResearch
    {
        public const int Count = 5;
        /// <summary>관통한 뒤 잔해가 받는 피해 비율.</summary>
        public const double PierceRatio = 0.5d;
        /// <summary>귀환 버튼이 켜지는 적립 칩 수.</summary>
        public const int ReturnThreshold = 3;
        private static readonly int[] PierceCosts = { 3, 10, 25 };
        private const int AutoUpgradeCost = 20;
        private readonly int[] levels = new int[Count];

        public static ResearchKind[] All { get; } =
            { ResearchKind.Pierce, ResearchKind.Power, ResearchKind.Analysis, ResearchKind.Launch, ResearchKind.AutoUpgrade };

        public static string Name(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => "관통 레이저",
            ResearchKind.Power => "영구 공격력",
            ResearchKind.Analysis => "고철 분석",
            ResearchKind.Launch => "출격 준비",
            _ => "자동 강화 장치"
        };

        public static string Group(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => "공격 확장",
            ResearchKind.AutoUpgrade => "편의",
            _ => "영구 성장"
        };

        public static int MaxLevel(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => PierceCosts.Length,
            ResearchKind.AutoUpgrade => 1,
            _ => int.MaxValue
        };

        /// <summary>스테이지를 처음 깰 때 적립하는 칩. 일반 = 챕터 번호, 5번째(보스) = 챕터 번호 × 3.</summary>
        public static int ChipsFor(StageInfo stage) => stage.IsBossStage ? stage.Chapter * 3 : stage.Chapter;

        public int Level(ResearchKind kind) => levels[(int)kind];
        public int[] Levels => (int[])levels.Clone();
        public bool IsMaxed(ResearchKind kind) => Level(kind) >= MaxLevel(kind);

        public void Restore(int[] saved)
        {
            for (int i = 0; i < Count; i++)
                levels[i] = saved != null && i < saved.Length ? Math.Clamp(saved[i], 0, MaxLevel((ResearchKind)i)) : 0;
        }

        /// <summary>다음 레벨 비용(연구 칩). 이미 최대면 0.</summary>
        public int Cost(ResearchKind kind)
        {
            if (IsMaxed(kind))
                return 0;
            int next = Level(kind) + 1;
            return kind switch
            {
                ResearchKind.Pierce => PierceCosts[next - 1],
                ResearchKind.Power => next,
                ResearchKind.Analysis => 2 * next,
                ResearchKind.Launch => 3 * next,
                _ => AutoUpgradeCost
            };
        }

        public void Add(ResearchKind kind) => levels[(int)kind]++;

        // 효과.
        public int PierceCells => levels[(int)ResearchKind.Pierce];
        public double DamageMultiplier => Math.Pow(1.25d, levels[(int)ResearchKind.Power]);
        public double ScrapMultiplier => Math.Pow(1.2d, levels[(int)ResearchKind.Analysis]);
        public double StartScrap => 100d * levels[(int)ResearchKind.Launch];
        public bool HasAutoUpgrade => levels[(int)ResearchKind.AutoUpgrade] > 0;

        /// <summary>연구 탭에 보여 줄 현재 → 다음 효과.</summary>
        public string EffectText(ResearchKind kind)
        {
            int level = Level(kind);
            bool maxed = IsMaxed(kind);
            return kind switch
            {
                ResearchKind.Pierce => maxed ? $"뒤 {level}칸까지 50% 피해" :
                    level == 0 ? "뒤 잔해 없음 → 뒤 1칸 50% 피해" : $"뒤 {level}칸 → {level + 1}칸 50% 피해",
                ResearchKind.Power => $"피해 ×{Math.Pow(1.25d, level):0.##} → ×{Math.Pow(1.25d, level + 1):0.##}",
                ResearchKind.Analysis => $"고철 ×{Math.Pow(1.2d, level):0.##} → ×{Math.Pow(1.2d, level + 1):0.##}",
                ResearchKind.Launch => $"시작 고철 {100 * level} → {100 * (level + 1)}",
                _ => maxed ? "가장 싼 강화부터 자동 구매" : "가장 싼 강화부터 자동 구매(켜기/끄기)"
            };
        }
    }
}
