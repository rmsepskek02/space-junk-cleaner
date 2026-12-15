using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 큰 수를 1.2K, 3.4M, 5.6B, 7.8T로 줄여 표시한다(F9).
    /// T 다음은 방치형 게임에서 흔한 두 글자 단위 aa, ab, …, az, ba, …로 이어 어떤 값이든 짧게 보인다(AND-T14·T15).
    /// </summary>
    internal static class CleanupNumber
    {
        private static readonly string[] Suffixes = { "", "K", "M", "B", "T" };

        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return "∞";
            double absolute = Math.Abs(value);
            if (absolute < 1000d)
                return Math.Floor(value).ToString("0");

            int tier = (int)(Math.Log10(absolute) / 3d);
            double scaled = value / Math.Pow(1000d, tier);
            // 부동소수점 오차로 1000.0이 999.99…가 되거나 반대가 되면 단위를 맞춘다.
            if (Math.Abs(scaled) >= 1000d)
            {
                tier++;
                scaled /= 1000d;
            }
            else if (Math.Abs(scaled) < 1d)
            {
                tier--;
                scaled *= 1000d;
            }
            // 소수 첫째 자리까지 내림으로 표시해 실제보다 크게 보이지 않게 한다.
            scaled = Math.Floor(scaled * 10d) / 10d;
            // 100 이상은 정수만 보인다. "0" 서식은 반올림하므로(999.9 → 1000) 먼저 내린다.
            return (scaled >= 100d ? Math.Floor(scaled).ToString("0") : scaled.ToString("0.#")) + Suffix(tier);
        }

        /// <summary>배율 표시(×1.25, ×12.5K). 1000 미만은 소수 둘째 자리까지, 넘으면 Format으로 줄인다.</summary>
        public static string Multiplier(double value) =>
            Math.Abs(value) < 1000d ? value.ToString("0.##") : Format(value);

        /// <summary>단위 글자. 0~4는 "", K, M, B, T이고 5부터 aa, ab, …(26진 두 글자).</summary>
        public static string Suffix(int tier)
        {
            if (tier < Suffixes.Length)
                return Suffixes[Math.Max(0, tier)];
            int index = tier - Suffixes.Length;
            return $"{(char)('a' + index / 26 % 26)}{(char)('a' + index % 26)}";
        }
    }
}
