using System;

namespace SpaceJunkCleaner
{
    /// <summary>큰 수를 1.2K, 3.4M, 5.6B, 7.8T로 줄여 표시한다(F9).</summary>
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

            int tier = Math.Min(Suffixes.Length - 1, (int)(Math.Log10(absolute) / 3d));
            double scaled = value / Math.Pow(1000d, tier);
            // 소수 첫째 자리까지 내림으로 표시해 실제보다 크게 보이지 않게 한다.
            scaled = Math.Floor(scaled * 10d) / 10d;
            return scaled.ToString(scaled >= 100d ? "0" : "0.#") + Suffixes[tier];
        }
    }
}
