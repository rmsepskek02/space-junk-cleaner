using System;

namespace SpaceJunkCleaner
{
    internal enum ResearchKind
    {
        Pierce = 0, Power = 1, Analysis = 2, Launch = 3, AutoUpgrade = 4,
        // 11-29 추가. 저장 배열 순서를 지키려고 뒤에 붙인다.
        BossTime = 5, ShieldBreak = 6, DroneJam = 7, FragmentGuard = 8, LongSettle = 9,
        // 12-14 4단계. 보조 무기 특화(무기 번호 + 9), 자원·이동·치명타.
        PulseMastery = 10, FocusedMastery = 11, ChainMastery = 12, TwinMastery = 13, CutterMastery = 14,
        MissileMastery = 15, RailgunMastery = 16, DroneMastery = 17, PlasmaMastery = 18,
        PartsWorkshop = 19, ChipAmplifier = 20, SpecialDebris = 21, Thruster = 22, Critical = 23,
        // 12-15 무기 고유 특성 연구(무기 번호 + 23). Lv.9 무기의 특성 4·5단계.
        PulseTrait = 24, FocusedTrait = 25, ChainTrait = 26, TwinTrait = 27, CutterTrait = 28,
        MissileTrait = 29, RailgunTrait = 30, DroneTrait = 31, PlasmaTrait = 32,
        // 12-15 워프 좌표(귀환 뒤 출발 챕터)와 좌표 기록 장치(건너뛴 스테이지 칩·부품 회수).
        Warp = 33, WarpRecord = 34,
        // 12-15 목적지 보스 전용 패턴 약점(패턴 순서). 그 패턴 보스를 처음 만난 뒤 열린다.
        BarrierBreak = 35, ReflectAbsorb = 36, Coolant = 37, FuseDelay = 38, GravityAnchor = 39,
        TrackingAim = 40, SplitSuppress = 41, CoreJam = 42,
        // 12-26 카이퍼대 보스 약점.
        Deicer = 43, TwinCut = 44,
        // 12-26 보조 무기 3종의 특화(무기 번호 + 35)와 특성(무기 번호 + 38).
        CryoMastery = 45, BoomerangMastery = 46, StormMastery = 47,
        CryoTrait = 48, BoomerangTrait = 49, StormTrait = 50,
        // 12-27 카이퍼대 너머 보스 약점.
        Tuner = 51, IceBreaker = 52, NightScope = 53, HeatSink = 54, DawnCompass = 55, Teamwork = 56, MasterKey = 57, Pinwheel = 58, Sunglasses = 59, Duster = 60
    }

    /// <summary>
    /// 영구 연구(F3). 귀환으로 받은 연구 칩으로 사고, 귀환해도 남는다.
    /// 관통 레이저는 레벨 3까지, 자동 강화 장치는 한 번만 산다. 보스 대응(보스 분석, 보스별 약점 3종)과
    /// 장기 정산은 상한이 있고, 영구 공격력·고철 분석·출격 준비는 상한이 없다.
    /// </summary>
    internal sealed class CleanupResearch
    {
        public const int Count = 61;
        /// <summary>무기 특화 연구가 시작하는 번호(보조 무기 번호를 더한다). 10번 무기부터는 저장 순서를 지키려고 뒤에 붙인 번호를 쓴다.</summary>
        public const int MasteryOffset = 9;
        /// <summary>무기 고유 특성 연구가 시작하는 번호(보조 무기 번호를 더한다).</summary>
        public const int TraitOffset = 23;
        private const int LateMasteryOffset = 35;
        private const int LateTraitOffset = 38;
        private const CleanupWeapon LateWeapons = CleanupWeapon.Cryo;
        /// <summary>특성 연구 단계별 가격(12-15 임시 값, 밸런싱에서 정한다). 단계 수 = 레벨 상한(4·5단계).</summary>
        private static readonly int[] TraitCosts = { 40, 120 };
        /// <summary>워프 좌표 단계별 가격(12-15 임시 값, 14챕터부터는 카이퍼대 임시 값). 단계 수 = 레벨 상한(마지막 여행 챕터 출발).</summary>
        private static readonly int[] WarpCosts = { 20, 40, 70, 110, 160, 230, 320, 440, 600, 800, 1050, 1350, 1700, 2100, 2600, 3200, 3900, 4700, 5700, 6900, 8300, 10000, 12000, 14400 };
        /// <summary>좌표 기록 장치 단계별 가격(12-15 임시 값). 뒤 단계일수록 비싸다.</summary>
        private static readonly int[] WarpRecordCosts = { 30, 60, 100, 150, 220, 300, 400, 550, 750, 1000 };
        /// <summary>좌표 기록 장치 한 단계마다 돌려받는 비율.</summary>
        public const double WarpRecordPerLevel = 0.1d;
        // 12-14 4단계 임시 값. 밸런싱에서 정한다.
        public const double MasteryPerLevel = 1.2d;
        public const double WorkshopPerLevel = 0.25d;
        public const double AmplifierPerLevel = 0.1d;
        public const double FuelBlastPerLevel = 0.25d;
        public const double ThrusterPerLevel = 0.05d;
        public const double CriticalChancePerLevel = 0.05d;
        public const double CriticalMultiplier = 2d;
        private static readonly int[] WorkshopCosts = { 5, 10, 20, 40 };
        private static readonly int[] AmplifierCosts = { 5, 10, 20, 40, 80 };
        private static readonly int[] SpecialDebrisCosts = { 6, 15 };
        private static readonly int[] CriticalCosts = { 10, 20, 40, 80, 160 };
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
            ResearchKind.Pierce, ResearchKind.Power, ResearchKind.Critical,
            ResearchKind.PulseMastery, ResearchKind.PulseTrait, ResearchKind.FocusedMastery, ResearchKind.FocusedTrait,
            ResearchKind.ChainMastery, ResearchKind.ChainTrait, ResearchKind.TwinMastery, ResearchKind.TwinTrait,
            ResearchKind.CutterMastery, ResearchKind.CutterTrait, ResearchKind.MissileMastery, ResearchKind.MissileTrait,
            ResearchKind.RailgunMastery, ResearchKind.RailgunTrait, ResearchKind.DroneMastery, ResearchKind.DroneTrait,
            ResearchKind.PlasmaMastery, ResearchKind.PlasmaTrait,
            ResearchKind.CryoMastery, ResearchKind.CryoTrait, ResearchKind.BoomerangMastery, ResearchKind.BoomerangTrait,
            ResearchKind.StormMastery, ResearchKind.StormTrait,
            ResearchKind.Analysis, ResearchKind.Launch, ResearchKind.Warp, ResearchKind.WarpRecord, ResearchKind.PartsWorkshop, ResearchKind.ChipAmplifier,
            ResearchKind.SpecialDebris,
            ResearchKind.BossTime, ResearchKind.ShieldBreak, ResearchKind.DroneJam, ResearchKind.FragmentGuard,
            ResearchKind.BarrierBreak, ResearchKind.ReflectAbsorb, ResearchKind.Coolant, ResearchKind.FuseDelay,
            ResearchKind.GravityAnchor, ResearchKind.TrackingAim, ResearchKind.SplitSuppress, ResearchKind.CoreJam,
            ResearchKind.Deicer, ResearchKind.TwinCut, ResearchKind.Tuner, ResearchKind.IceBreaker, ResearchKind.NightScope, ResearchKind.HeatSink, ResearchKind.DawnCompass, ResearchKind.Teamwork, ResearchKind.MasterKey, ResearchKind.Pinwheel, ResearchKind.Sunglasses, ResearchKind.Duster,
            ResearchKind.AutoUpgrade, ResearchKind.LongSettle, ResearchKind.Thruster
        };

        /// <summary>연구 탭 묶음 순서(접기 단위).</summary>
        public static readonly string[] Groups = { "공격", "무기 특화", "자원", "보스 대응", "편의" };

        public static bool IsMastery(ResearchKind kind) => kind is >= ResearchKind.PulseMastery and <= ResearchKind.PlasmaMastery
            or >= ResearchKind.CryoMastery and <= ResearchKind.StormMastery;
        public static CleanupWeapon MasteryWeapon(ResearchKind kind) => (CleanupWeapon)((int)kind -
            (kind >= ResearchKind.CryoMastery ? LateMasteryOffset : MasteryOffset));
        public static ResearchKind MasteryOf(CleanupWeapon weapon) => (ResearchKind)((int)weapon +
            (weapon >= LateWeapons ? LateMasteryOffset : MasteryOffset));
        public static bool IsTrait(ResearchKind kind) => kind is >= ResearchKind.PulseTrait and <= ResearchKind.PlasmaTrait
            or >= ResearchKind.CryoTrait and <= ResearchKind.StormTrait;
        public static CleanupWeapon TraitWeapon(ResearchKind kind) => (CleanupWeapon)((int)kind -
            (kind >= ResearchKind.CryoTrait ? LateTraitOffset : TraitOffset));
        public static ResearchKind TraitOf(CleanupWeapon weapon) => (ResearchKind)((int)weapon +
            (weapon >= LateWeapons ? LateTraitOffset : TraitOffset));
        /// <summary>목적지 보스 전용 패턴의 약점 연구인가(12-15).</summary>
        public static bool IsPatternWeakness(ResearchKind kind) => kind is >= ResearchKind.BarrierBreak and <= ResearchKind.TwinCut
            or ResearchKind.Tuner or ResearchKind.IceBreaker or ResearchKind.NightScope or ResearchKind.HeatSink or ResearchKind.DawnCompass or ResearchKind.Teamwork or ResearchKind.MasterKey or ResearchKind.Pinwheel or ResearchKind.Sunglasses or ResearchKind.Duster;
        /// <summary>약점 연구가 대응하는 패턴(새 패턴 순서와 같다).</summary>
        public static BossKind WeaknessPattern(ResearchKind kind) => kind >= ResearchKind.Tuner
            ? (BossKind)((int)kind - (int)ResearchKind.Tuner + (int)BossKind.Resonance)
            : (BossKind)((int)kind - (int)ResearchKind.BarrierBreak + (int)BossKind.Barrier);
        /// <summary>목적지 약점 연구 단계 수(Lv.2까지).</summary>
        public const int PatternWeaknessLevels = 2;

        /// <summary>특성 연구 효과가 붙는 레벨 특성 단계(Lv.9 = 3단계). 이 단계에 이른 무기만 연구 단계를 더한다.</summary>
        public const int TraitResearchFromTier = 3;

        public static string Name(ResearchKind kind) => kind switch
        {
            _ when IsMastery(kind) => $"{CleanupCombat.Name(MasteryWeapon(kind))} 특화",
            _ when IsTrait(kind) => $"{CleanupCombat.Name(TraitWeapon(kind))} 특성",
            ResearchKind.PartsWorkshop => "부품 공방",
            ResearchKind.ChipAmplifier => "칩 증폭기",
            ResearchKind.SpecialDebris => "특수 잔해 연구",
            ResearchKind.Thruster => "추진기 개량",
            ResearchKind.Critical => "치명타",
            ResearchKind.Warp => "워프 좌표",
            ResearchKind.WarpRecord => "좌표 기록 장치",
            ResearchKind.Pierce => "관통 레이저",
            ResearchKind.Power => "영구 공격력",
            ResearchKind.Analysis => "고철 분석",
            ResearchKind.Launch => "출격 준비",
            ResearchKind.BossTime => "보스 분석",
            ResearchKind.ShieldBreak => "보호막 파쇄",
            ResearchKind.DroneJam => "드론 교란",
            ResearchKind.FragmentGuard => "파편 방호",
            ResearchKind.LongSettle => "장기 정산",
            ResearchKind.BarrierBreak => "장벽 분쇄",
            ResearchKind.ReflectAbsorb => "반사 흡수",
            ResearchKind.Coolant => "냉각제",
            ResearchKind.FuseDelay => "신관 지연",
            ResearchKind.GravityAnchor => "중력 안정기",
            ResearchKind.TrackingAim => "추적 조준",
            ResearchKind.SplitSuppress => "분열 억제",
            ResearchKind.CoreJam => "핵 교란",
            ResearchKind.Deicer => "해빙 장치",
            ResearchKind.TwinCut => "재생 차단",
            ResearchKind.Tuner => "공명 조율기",
            ResearchKind.IceBreaker => "쇄빙 탄두",
            ResearchKind.NightScope => "야간 투시경",
            ResearchKind.HeatSink => "방열판",
            ResearchKind.DawnCompass => "여명 나침반",
            ResearchKind.Teamwork => "손발 맞추기",
            ResearchKind.MasterKey => "만능 열쇠",
            ResearchKind.Pinwheel => "바람개비",
            ResearchKind.Sunglasses => "색안경",
            ResearchKind.Duster => "먼지떨이",
            _ => "자동 강화 장치"
        };

        public static string Group(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce or ResearchKind.Power or ResearchKind.Critical => "공격",
            _ when IsMastery(kind) || IsTrait(kind) => "무기 특화",
            ResearchKind.AutoUpgrade or ResearchKind.LongSettle or ResearchKind.Thruster => "편의",
            ResearchKind.BossTime or ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => "보스 대응",
            _ when IsPatternWeakness(kind) => "보스 대응",
            _ => "자원"
        };

        public static int MaxLevel(ResearchKind kind) => kind switch
        {
            ResearchKind.Pierce => PierceCosts.Length,
            ResearchKind.AutoUpgrade => 1,
            ResearchKind.BossTime => BossTimeCosts.Length,
            ResearchKind.LongSettle => LongSettleCosts.Length,
            ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => WeaknessCosts.Length,
            _ when IsPatternWeakness(kind) => PatternWeaknessLevels,
            ResearchKind.PartsWorkshop => WorkshopCosts.Length,
            ResearchKind.ChipAmplifier => AmplifierCosts.Length,
            ResearchKind.SpecialDebris => SpecialDebrisCosts.Length,
            ResearchKind.Critical => CriticalCosts.Length,
            _ when IsTrait(kind) => TraitCosts.Length,
            ResearchKind.Warp => WarpCosts.Length,
            ResearchKind.WarpRecord => WarpRecordCosts.Length,
            _ => int.MaxValue
        };

        /// <summary>스테이지를 처음 깰 때 적립하는 칩. 일반 = 챕터 번호, 5번째(보스) = 챕터 번호 × 3.</summary>
        public static int ChipsFor(StageInfo stage) => stage.IsBossStage ? stage.RewardChapter * 3 : stage.RewardChapter;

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
                ResearchKind.Power => CleanupTuning.ScaledLevel(next),
                ResearchKind.Analysis => 2 * CleanupTuning.ScaledLevel(next),
                ResearchKind.Launch => 3 * next,
                ResearchKind.BossTime => BossTimeCosts[next - 1],
                ResearchKind.LongSettle => LongSettleCosts[next - 1],
                ResearchKind.ShieldBreak or ResearchKind.DroneJam or ResearchKind.FragmentGuard => WeaknessCosts[next - 1],
                // 목적지 약점(12-15 임시): Lv.1 = 그 패턴 첫 보스 챕터 × 3(첫 격파 칩), Lv.2 = 챕터 × 8.
                _ when IsPatternWeakness(kind) => CleanupBoss.FirstChapter(WeaknessPattern(kind)) * (next == 1 ? 3 : 8),
                _ when IsMastery(kind) => 2 * next,
                ResearchKind.Thruster => 2 * next,
                ResearchKind.PartsWorkshop => WorkshopCosts[next - 1],
                ResearchKind.ChipAmplifier => AmplifierCosts[next - 1],
                ResearchKind.SpecialDebris => SpecialDebrisCosts[next - 1],
                ResearchKind.Critical => CriticalCosts[next - 1],
                _ when IsTrait(kind) => TraitCosts[next - 1],
                ResearchKind.Warp => WarpCosts[next - 1],
                ResearchKind.WarpRecord => WarpRecordCosts[next - 1],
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
        // 목적지 보스 약점(12-15 임시 값).
        /// <summary>장벽 잔해 체력 배율. 장벽 분쇄 한 레벨마다 −25%.</summary>
        public double BarrierHealthScale => 1d - 0.25d * levels[(int)ResearchKind.BarrierBreak];
        /// <summary>반사 파편 배율. 반사 흡수 한 레벨마다 −30%.</summary>
        public double ReflectScale => 1d - 0.3d * levels[(int)ResearchKind.ReflectAbsorb];
        /// <summary>폭주 회복 배율. 냉각제 한 레벨마다 −30%.</summary>
        public double RampageHealScale => 1d - 0.3d * levels[(int)ResearchKind.Coolant];
        /// <summary>시한 폭탄 시간(초). 신관 지연 한 레벨마다 +2초.</summary>
        public float BombSeconds => 8f + 2f * levels[(int)ResearchKind.FuseDelay];
        /// <summary>중력으로 끌려오는 잔해 감소 수.</summary>
        public int GravityReduction => levels[(int)ResearchKind.GravityAnchor];
        /// <summary>좌우 이동 속도 배율. 추적 조준 한 레벨마다 −25%.</summary>
        public double SwaySpeedScale => 1d - 0.25d * levels[(int)ResearchKind.TrackingAim];
        /// <summary>분열한 작은 보스 체력 배율. 분열 억제 한 레벨마다 −15%.</summary>
        public double SplitHealthScale => 1d - 0.15d * levels[(int)ResearchKind.SplitSuppress];
        /// <summary>충전을 끊는 데 필요한 피해 배율. 핵 교란 한 레벨마다 −25%.</summary>
        public double CoreBreakScale => 1d - 0.25d * levels[(int)ResearchKind.CoreJam];
        /// <summary>보조 무기가 어는 시간 배율. 해빙 장치 한 레벨마다 −25%.</summary>
        public double FreezeScale => 1d - 0.25d * levels[(int)ResearchKind.Deicer];
        /// <summary>되살아난 쌍둥이 덩어리 체력 배율. 재생 차단 한 레벨마다 −25%.</summary>
        public double TwinReviveScale => 1d - 0.25d * levels[(int)ResearchKind.TwinCut];
        /// <summary>공명 보스전에서 차례가 아닌 무기의 피해 배율. 공명 조율기 한 레벨마다 +15%p.</summary>
        public double DetunedScale => CleanupBoss.DetunedDamage + 0.15d * levels[(int)ResearchKind.Tuner];
        /// <summary>얼음 껍질 감소 겹 수. 쇄빙 탄두 한 레벨마다 4겹.</summary>
        public int ShellReduction => 4 * levels[(int)ResearchKind.IceBreaker];
        /// <summary>어두운 동안 보스가 받는 피해 배율. 야간 투시경 한 레벨마다 +15%p.</summary>
        public double DarkDamageScale => CleanupBoss.DarkDamage + 0.15d * levels[(int)ResearchKind.NightScope];
        /// <summary>새벽이 이어지는 시간. 여명 나침반 한 레벨마다 +0.25초(12-29).</summary>
        public double DawnSeconds => CleanupBoss.DawnSeconds + 0.25d * levels[(int)ResearchKind.DawnCompass];
        /// <summary>점이 꺼졌을 때 친구가 돕는 시간. 손발 맞추기 한 레벨마다 +1초(12-29).</summary>
        public double HelpSeconds => CleanupBoss.HelpSeconds + levels[(int)ResearchKind.Teamwork];
        /// <summary>친구가 돕는 동안의 피해 배율. 시간만 늘리면 효과가 0~5%라 함께 올린다(12-29 측정).</summary>
        public double HelpDamage => CleanupBoss.HelpDamage + 0.5d * levels[(int)ResearchKind.Teamwork];
        /// <summary>문이 공격마다 덜어 내는 피해(보스 최대 체력의 비율). 만능 열쇠 한 레벨마다 처음 값의 30%씩 준다(12-29).</summary>
        public double DoorCut => CleanupBoss.DoorCut * (1d - 0.3d * levels[(int)ResearchKind.MasterKey]);
        /// <summary>구름에 막힌 무기가 보스에게 주는 피해. 바람개비 한 레벨마다 +15%포인트(12-29).</summary>
        public double CloudedScale => CleanupBoss.CloudDamage + 0.15d * levels[(int)ResearchKind.Pinwheel];
        /// <summary>눈부심에서 물러나는 거리(칸). 색안경 한 레벨마다 한 칸 덜 물러난다(12-29).</summary>
        public int GlareRetreat => CleanupBoss.GlareRetreat - levels[(int)ResearchKind.Sunglasses];
        /// <summary>먼지 덩이 하나를 치울 때 느는 시간(초). 먼지떨이 한 레벨마다 +0.3초(12-29).</summary>
        public double DustTime => CleanupBoss.DustTime + 0.3d * levels[(int)ResearchKind.Duster];
        /// <summary>먼지를 치워 늘릴 수 있는 가장 긴 제한시간(초). 한 레벨마다 +8초(12-29 임시 값).</summary>
        public double DustLongest => CleanupBoss.DustLongest + 8d * levels[(int)ResearchKind.Duster];
        /// <summary>열 한 단계마다 줄어드는 보스 피해. 방열판 한 레벨마다 -3%p.</summary>
        public double HeatDamageCut => CleanupBoss.HeatDamageCut - 0.03d * levels[(int)ResearchKind.HeatSink];
        /// <summary>폭발 직후 힘이 빠지는 시간에 더하는 초. 방열판 한 레벨마다 +0.5초(12-28).</summary>
        public double FlareRestBonus => 0.5d * levels[(int)ResearchKind.HeatSink];
        /// <summary>어둠 보스의 등불 체력 배율. 야간 투시경 한 레벨마다 -25%p.</summary>
        public double LampHealthScale => 1d - 0.25d * levels[(int)ResearchKind.NightScope];

        /// <summary>보조 무기 특화 피해 배율(기본 레이저는 1).</summary>
        public double WeaponMultiplier(CleanupWeapon weapon) =>
            weapon == CleanupWeapon.Laser ? 1d : Math.Pow(MasteryPerLevel, levels[(int)MasteryOf(weapon)]);
        /// <summary>무기 고유 특성 연구 단계(0~2). Lv.9 이상인 무기의 특성 4·5단계가 된다.</summary>
        public int TraitResearch(CleanupWeapon weapon) => weapon == CleanupWeapon.Laser ? 0 : levels[(int)TraitOf(weapon)];
        /// <summary>처음 깬 스테이지 부품 배율(부품 공방).</summary>
        public double PartsMultiplier => 1d + WorkshopPerLevel * levels[(int)ResearchKind.PartsWorkshop];
        /// <summary>귀환 칩 배율(칩 증폭기).</summary>
        public double ReturnMultiplier => 1d + AmplifierPerLevel * levels[(int)ResearchKind.ChipAmplifier];
        /// <summary>연료통 폭발 피해 배율과 반복 청소 게이지 칸 수(특수 잔해 연구).</summary>
        public double FuelBlastMultiplier => 1d + FuelBlastPerLevel * levels[(int)ResearchKind.SpecialDebris];
        public int RepeatChargeSteps => Math.Max(2, 4 - levels[(int)ResearchKind.SpecialDebris]);
        /// <summary>이동 속도 배율(추진기 개량).</summary>
        public double MoveMultiplier => 1d + ThrusterPerLevel * levels[(int)ResearchKind.Thruster];
        /// <summary>치명타 확률(0~1). 피해는 CriticalMultiplier배.</summary>
        /// <summary>귀환 뒤 고를 수 있는 가장 먼 출발 챕터(최고 기록 제한 전). 1레벨마다 한 챕터.</summary>
        public int WarpChapters => 1 + levels[(int)ResearchKind.Warp];
        /// <summary>워프로 건너뛴 스테이지의 칩·부품을 돌려받는 비율.</summary>
        public double WarpRecovery => WarpRecordPerLevel * levels[(int)ResearchKind.WarpRecord];
        public double CriticalChance => CriticalChancePerLevel * levels[(int)ResearchKind.Critical];

        /// <summary>오프라인 정산 상한(초). 기본 8시간 + 장기 정산 한 레벨당 1시간(최대 12시간).</summary>
        public double OfflineCapSeconds => CleanupBalance.OfflineCapSeconds + SettlePerLevel * levels[(int)ResearchKind.LongSettle];

        /// <summary>연구 탭에 보여 줄 현재 → 다음 효과.</summary>
        public string EffectText(ResearchKind kind)
        {
            int level = Level(kind);
            bool maxed = IsMaxed(kind);
            if (IsMastery(kind))
                return $"{CleanupCombat.Name(MasteryWeapon(kind))} 피해 ×{CleanupNumber.Multiplier(Math.Pow(MasteryPerLevel, level))} → ×{CleanupNumber.Multiplier(Math.Pow(MasteryPerLevel, level + 1))}";
            if (IsTrait(kind))
            {
                CleanupWeapon weapon = TraitWeapon(kind);
                return maxed ? $"5단계 {CleanupCombat.TraitText(weapon, 5)}(최대)"
                    : $"{level + 4}단계 {CleanupCombat.TraitText(weapon, level + 4)}";
            }
            return kind switch
            {
                ResearchKind.PartsWorkshop => maxed ? $"스테이지 부품 ×{PartsMultiplier:0.##}(최대)" :
                    $"스테이지 부품 ×{PartsMultiplier:0.##} → ×{PartsMultiplier + WorkshopPerLevel:0.##}",
                ResearchKind.ChipAmplifier => maxed ? $"귀환 칩 ×{ReturnMultiplier:0.#}(최대)" :
                    $"귀환 칩 ×{ReturnMultiplier:0.#} → ×{ReturnMultiplier + AmplifierPerLevel:0.#}",
                ResearchKind.SpecialDebris => maxed ? $"연료통 폭발 ×{FuelBlastMultiplier:0.##}, 반복 상자 {RepeatChargeSteps}번에 1개(최대)" :
                    $"연료통 폭발 ×{FuelBlastMultiplier:0.##} → ×{FuelBlastMultiplier + FuelBlastPerLevel:0.##}, 반복 상자 {RepeatChargeSteps} → {RepeatChargeSteps - 1}번에 1개",
                ResearchKind.Warp => maxed ? $"귀환 뒤 {WarpChapters}챕터까지 골라 출발(최대)" :
                    $"귀환 뒤 출발 {WarpChapters}챕터 → {WarpChapters + 1}챕터까지",
                ResearchKind.WarpRecord => maxed ? $"건너뛴 스테이지 칩·부품 {Percent(WarpRecovery)} 회수(최대)" :
                    $"건너뛴 스테이지 칩·부품 회수 {Percent(WarpRecovery)} → {Percent(WarpRecovery + WarpRecordPerLevel)}",
                ResearchKind.Thruster => $"이동 속도 ×{MoveMultiplier:0.##} → ×{MoveMultiplier + ThrusterPerLevel:0.##}",
                ResearchKind.Critical => maxed ? $"치명타 {Percent(CriticalChance)}(피해 ×{CriticalMultiplier:0})(최대)" :
                    $"치명타 {Percent(CriticalChance)} → {Percent(CriticalChance + CriticalChancePerLevel)}(피해 ×{CriticalMultiplier:0})",
                ResearchKind.Pierce => maxed ? $"뒤 {level}칸까지 50% 피해" :
                    level == 0 ? "뒤 잔해 없음 → 뒤 1칸 50% 피해" : $"뒤 {level}칸 → {level + 1}칸 50% 피해",
                ResearchKind.Power => $"피해 ×{CleanupNumber.Multiplier(Math.Pow(1.25d, level))} → ×{CleanupNumber.Multiplier(Math.Pow(1.25d, level + 1))}",
                ResearchKind.Analysis => $"고철 ×{CleanupNumber.Multiplier(Math.Pow(1.2d, level))} → ×{CleanupNumber.Multiplier(Math.Pow(1.2d, level + 1))}",
                ResearchKind.Launch => $"시작 고철 {CleanupNumber.Format(100d * level)} → {CleanupNumber.Format(100d * (level + 1))}",
                ResearchKind.BossTime => maxed ? $"보스 제한시간 {BossTimeLimit:0}초(최대)" :
                    $"보스 제한시간 {BossTimeLimit:0} → {BossTimeLimit + BossTimePerLevel:0}초",
                ResearchKind.ShieldBreak => maxed ? $"정거장 보호막 피해 감소 {Percent(1d - ShieldDamageScale)}(최대)" :
                    $"정거장 보호막 피해 감소 {Percent(1d - ShieldDamageScale)} → {Percent(0.8d - ShieldDamageScale)}",
                ResearchKind.DroneJam => maxed ? $"화물선 드론 회복 {Percent(DroneHealScale)}(최대)" :
                    $"화물선 드론 회복 {Percent(DroneHealScale)} → {Percent(DroneHealScale - 0.3d)}",
                ResearchKind.FragmentGuard => maxed ? $"폐위성 파편 {Fragments(level)}개(최대)" :
                    $"폐위성 파편 {Fragments(level)} → {Fragments(level + 1)}개",
                ResearchKind.BarrierBreak => Step("달 장벽 체력", BarrierHealthScale, -0.25d, maxed),
                ResearchKind.ReflectAbsorb => Step("금성 반사 파편", ReflectScale, -0.3d, maxed),
                ResearchKind.Coolant => Step("수성 폭주 회복", RampageHealScale, -0.3d, maxed),
                ResearchKind.FuseDelay => maxed ? $"화성 폭탄 {BombSeconds:0}초(최대)" : $"화성 폭탄 {BombSeconds:0} → {BombSeconds + 2f:0}초",
                ResearchKind.GravityAnchor => maxed ? $"끌려오는 잔해 -{GravityReduction}개(최대)" :
                    $"끌려오는 잔해 -{GravityReduction} → -{GravityReduction + 1}개",
                ResearchKind.TrackingAim => Step("목성 보스 이동 속도", SwaySpeedScale, -0.25d, maxed),
                ResearchKind.SplitSuppress => Step("작은 보스 체력", SplitHealthScale, -0.15d, maxed),
                ResearchKind.CoreJam => Step("충전 끊기 필요 피해", CoreBreakScale, -0.25d, maxed),
                ResearchKind.Deicer => Step("명왕성 무기 어는 시간", FreezeScale, -0.25d, maxed),
                ResearchKind.TwinCut => Step("아로코트 되살아난 체력", TwinReviveScale, -0.25d, maxed),
                ResearchKind.Tuner => Step("신호탑 차례 아닌 무기 피해", DetunedScale, 0.15d, maxed),
                ResearchKind.IceBreaker => maxed ? $"혜성 핵 껍질 {CleanupBoss.ShellLayers - ShellReduction}겹(최대)" :
                    $"혜성 핵 껍질 {CleanupBoss.ShellLayers - ShellReduction} → {CleanupBoss.ShellLayers - ShellReduction - 4}겹",
                ResearchKind.NightScope => maxed
                    ? $"어두울 때 피해 {DarkDamageScale * 100d:0}%, 등불 체력 {LampHealthScale * 100d:0}%(최대)"
                    : $"어두울 때 피해 {DarkDamageScale * 100d:0} → {DarkDamageScale * 100d + 15d:0}%, 등불 체력 {LampHealthScale * 100d:0} → {LampHealthScale * 100d - 25d:0}%",
                ResearchKind.HeatSink => maxed ? $"열마다 피해 감소 {HeatDamageCut * 100d:0}%, 폭발 뒤 기회 {CleanupBoss.FlareRest + FlareRestBonus:0.#}초(최대)"
                    : $"열마다 피해 감소 {HeatDamageCut * 100d:0} → {HeatDamageCut * 100d - 3d:0}%, 폭발 뒤 기회 {CleanupBoss.FlareRest + FlareRestBonus:0.#} → {CleanupBoss.FlareRest + FlareRestBonus + 0.5d:0.#}초",
                ResearchKind.DawnCompass => maxed ? $"새벽(피해 2배) {DawnSeconds:0.##}초(최대)"
                    : $"새벽(피해 2배) {DawnSeconds:0.##} → {DawnSeconds + 0.25d:0.##}초",
                ResearchKind.Teamwork => maxed ? $"친구 도움 {HelpSeconds:0}초, 피해 {HelpDamage:0.##}배(최대)"
                    : $"친구 도움 {HelpSeconds:0} → {HelpSeconds + 1d:0}초, 피해 {HelpDamage:0.##} → {HelpDamage + 0.5d:0.##}배",
                ResearchKind.MasterKey => maxed ? $"문이 막는 피해 {DoorCut * 100d:0.##}%(최대)"
                    : $"문이 막는 피해 {DoorCut * 100d:0.##} → {(DoorCut - CleanupBoss.DoorCut * 0.3d) * 100d:0.##}%",
                ResearchKind.Pinwheel => Step("구름에 막힌 무기 피해", CloudedScale, 0.15d, maxed),
                ResearchKind.Sunglasses => maxed ? $"눈부실 때 물러나는 거리 {GlareRetreat}칸(최대)"
                    : $"눈부실 때 물러나는 거리 {GlareRetreat} → {GlareRetreat - 1}칸",
                ResearchKind.Duster => maxed ? $"먼지마다 +{DustTime:0.0}초, 최대 {DustLongest:0}초(최대)"
                    : $"먼지마다 +{DustTime:0.0} → {DustTime + 0.3d:0.0}초, 최대 {DustLongest:0} → {DustLongest + 8d:0}초",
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

        /// <summary>"이름 100% → 75%" 꼴의 약점 연구 효과 글.</summary>
        private static string Step(string name, double now, double step, bool maxed) =>
            maxed ? $"{name} {Percent(now)}(최대)" : $"{name} {Percent(now)} → {Percent(now + step)}";

        private static string Fragments(int reduction) => $"{Math.Max(0, 2 - reduction)}~{Math.Max(0, 3 - reduction)}";
    }
}
