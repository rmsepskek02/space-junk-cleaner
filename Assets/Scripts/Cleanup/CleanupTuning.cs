using System;
using System.Collections.Generic;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 밸런스 조정값(12-18, 해왕성 7일 곡선 설계). 게임은 기본값(연구 비용 지수 1.35 확정)을 쓴다.
    /// 진행 시뮬레이터만 잠시 바꾸고 끝나면 <see cref="Reset"/>으로 되돌린다.
    /// </summary>
    internal static class CleanupTuning
    {
        public const double DefaultHealthGrowth = 1.44d;
        public const double DefaultAttackCompound = 1d;
        public const double DefaultResearchCostExponent = 1.35d;

        /// <summary>스테이지마다 잔해·보스 체력 배율.</summary>
        public static double HealthGrowth = DefaultHealthGrowth;
        /// <summary>공격력 강화 레벨마다 곱해지는 추가 배율(1이면 지금처럼 1+L 선형).</summary>
        public static double AttackCompound = DefaultAttackCompound;
        /// <summary>영구 공격력·고철 분석 연구 비용의 레벨 지수(기본 1.35, 12-18 확정).</summary>
        public static double ResearchCostExponent = DefaultResearchCostExponent;

        /// <summary>챕터 번호 → 그 챕터 보스 체력 배율(비어 있으면 챕터 데이터의 healthScale 그대로).</summary>
        public static readonly Dictionary<int, double> BossScaleOverrides = new();

        public static bool IsDefault =>
            HealthGrowth == DefaultHealthGrowth && AttackCompound == DefaultAttackCompound &&
            ResearchCostExponent == DefaultResearchCostExponent && BossScaleOverrides.Count == 0;

        public static void Reset()
        {
            HealthGrowth = DefaultHealthGrowth;
            AttackCompound = DefaultAttackCompound;
            ResearchCostExponent = DefaultResearchCostExponent;
            BossScaleOverrides.Clear();
        }

        /// <summary>비용 레벨 next에 지수를 적용한다(지수 1이면 선형 그대로).</summary>
        public static int ScaledLevel(int next) =>
            ResearchCostExponent == 1d ? next : (int)Math.Min(int.MaxValue, Math.Ceiling(Math.Pow(next, ResearchCostExponent) - 1e-9));
    }
}
