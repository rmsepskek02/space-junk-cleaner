using System;

namespace SpaceJunkCleaner
{
    internal enum ResearchKind
    {
        Pierce = 0, Power = 1, Analysis = 2, Launch = 3, AutoUpgrade = 4,
        // 11-29 추가. 저장 배열 순서를 지키려고 뒤에 붙인다.
        BossTime = 5, ShieldBreak = 6, DroneJam = 7, FragmentGuard = 8, LongSettle = 9
    }

    /// <summary>
    /// 영구 연구(F3). 귀환으로 받은 연구 칩으로 사고, 귀환해도 남는다.
    /// 관통 레이저는 레벨 3까지, 자동 강화 장치는 한 번만 산다. 보스 대응(보스 분석, 보스별 약점 3종)과
    /// 장기 정산은 상한이 있고, 영구 공격력·고철 분석·출격 준비는 상한이 없다.
    /// </summary>
    internal sealed class CleanupResearch
    {
        public const int Count = 10;
        /// <summary>관통한 뒤 잔해가 받는 피해 비율.</summary>
        public const double PierceRatio = 0.5d;
        /// <summary>귀환 버튼이 켜지는 적립 칩 수.</summary>
        public const int ReturnThreshold = 3;
        private static readonly int[] PierceCosts = { 3, 10, 25 };
        private const int AutoUpgradeCost = 20;
        private static readonly int[] BossTimeCosts = { 5, 10, 20, 40 };
        private static readonly int[] WeaknessCosts = { 6, 15 };
        private static readonly int[] LongSettleCosts = { 4, 8, 16, 32 };
        /// <summary>보스 분석 한 레벨당 보스 제한시간 증가(초).</summary>
        public const float BossTimePerLevel = 5f;
        /// <summary>장기 정산 한 레벨당 오프라인 정산 상한 증가(초).</summary>
        public const double SettlePerLevel = 60d * 60d;
        private readonly int[] levels = new int[Count];

        /// <summary>연구 탭에 보여 줄 순서. 공격 확장 → 영구 성장 → 보스 대응 → 편의.</summary>
        public static ResearchKind[] All { get; } =
        {
            ResearchKind.Pierce, ResearchKind.Power, ResearchKind.Analysis, ResearchKind.Launch,
            ResearchKind.BossTime, ResearchKind.ShieldBreak, ResearchKind.DroneJam, ResearchKind.FragmentGuard,
            ResearchKind.AutoUpgrade, ResearchKind.LongSettle
        };

        public static string Name(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => "관통 레이저",
            ResearchKind.Power => "영구 공격력",
            ResearchKind.Analysis => "고철 분석",
            ResearchKind.Launch => "출격 준비",
            ResearchKind.BossTime => "보스 분석",
            ResearchKind.ShieldBreak => "보호막 파쇄",
            ResearchKind.DroneJam => "드론 교란",
            ResearchKind.FragmentGuard => "파편 방호",
            ResearchKind.LongSettle => "장기 정산",
            _ => "자동 강화 장치"
        };

        public static string Group(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => "공격 확장",
            ResearchKind.AutoUpgrade or ResearchKind.LongSettle => "편의",
            ResearchKind.BossTime or ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => "보스 대응",
            _ => "영구 성장"
        };

        public static int MaxLevel(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => PierceCosts.Length,
            ResearchKind.AutoUpgrade => 1,
            ResearchKind.BossTime => BossTimeCosts.Length,
            ResearchKind.LongSettle => LongSettleCosts.Length,
            ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => WeaknessCosts.Length,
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
                ResearchKind.BossTime => BossTimeCosts[next - 1],
                ResearchKind.LongSettle => LongSettleCosts[next - 1],
                ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => WeaknessCosts[next - 1],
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
        /// <summary>보스 제한시간(초). 기본 60초 + 보스 분석.</summary>
        public float BossTimeLimit => CleanupBoss.TimeLimit + BossTimePerLevel * levels[(int)ResearchKind.BossTime];
        /// <summary>정거장 보호막 동안 보스가 받는 피해 배율. 기본 0.2(80% 감소), 보호막 파쇄 한 레벨마다 +0.2.</summary>
        public double ShieldDamageScale => CleanupBoss.ShieldDamageScale + 0.2d * levels[(int)ResearchKind.ShieldBreak];
        /// <summary>화물선 드론 회복 배율. 드론 교란 한 레벨마다 −30%.</summary>
        public double DroneHealScale => 1d - 0.3d * levels[(int)ResearchKind.DroneJam];
        /// <summary>폐위성이 한 번에 떨어뜨리는 파편 감소 수.</summary>
        public int FragmentReduction => levels[(int)ResearchKind.FragmentGuard];
        /// <summary>오프라인 정산 상한(초). 기본 8시간 + 장기 정산 한 레벨당 1시간(최대 12시간).</summary>
        public double OfflineCapSeconds => CleanupBalance.OfflineCapSeconds + SettlePerLevel * levels[(int)ResearchKind.LongSettle];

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
                ResearchKind.BossTime => maxed ? $"보스 제한시간 {BossTimeLimit:0}초(최대)" :
                    $"보스 제한시간 {BossTimeLimit:0} → {BossTimeLimit + BossTimePerLevel:0}초",
                ResearchKind.ShieldBreak => maxed ? $"정거장 보호막 피해 감소 {Percent(1d - ShieldDamageScale)}(최대)" :
                    $"정거장 보호막 피해 감소 {Percent(1d - ShieldDamageScale)} → {Percent(0.8d - ShieldDamageScale)}",
                ResearchKind.DroneJam => maxed ? $"화물선 드론 회복 {Percent(DroneHealScale)}(최대)" :
                    $"화물선 드론 회복 {Percent(DroneHealScale)} → {Percent(DroneHealScale - 0.3d)}",
                ResearchKind.FragmentGuard => maxed ? $"폐위성 파편 {Fragments(level)}개(최대)" :
                    $"폐위성 파편 {Fragments(level)} → {Fragments(level + 1)}개",
                ResearchKind.LongSettle => maxed ? $"오프라인 정산 최대 {Duration(OfflineCapSeconds)}(최대)" :
                    $"오프라인 정산 최대 {Duration(OfflineCapSeconds)} → {Duration(OfflineCapSeconds + SettlePerLevel)}",
                _ => maxed ? "가장 싼 강화부터 자동 구매" : "가장 싼 강화부터 자동 구매(켜기/끄기)"
            };
        }

        /// <summary>정산 시간 표시. 시간 단위로 떨어지면 "8시간", 아니면 "8시간 30분" 또는 "30분".</summary>
        public static string Duration(double seconds)
        {
            int minutes = (int)Math.Round(Math.Max(0d, seconds) / 60d);
            int hours = minutes / 60;
            int rest = minutes % 60;
            if (hours == 0)
                return $"{rest}분";
            return rest == 0 ? $"{hours}시간" : $"{hours}시간 {rest}분";
        }

        private static string Percent(double value) => $"{Math.Round(value * 100d):0}%";

        private static string Fragments(int reduction) => $"{Math.Max(0, 2 - reduction)}~{Math.Max(0, 3 - reduction)}";
    }
}
