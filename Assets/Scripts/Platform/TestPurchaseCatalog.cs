using System;
using System.Security.Cryptography;
using System.Text;

namespace SpaceJunkCleaner
{
    internal static class TestPurchaseCatalog
    {
        public const string ProductId = "test_purchase_credit";
        public const string PackageName = "com.rmsepskek02.spacejunkcleaner";
        public const string EnvironmentName = "development";
        public const string ModuleName = "PlayPurchaseValidation";
        public const int CreditsPerPurchase = 1;
        public const bool IsConsumable = true;

        public static bool MatchesAccount(string player, string tag) =>
            !string.IsNullOrWhiteSpace(player) && string.Equals(AccountTag(player), tag, StringComparison.Ordinal);

        public static string AccountTag(string player)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(player))).Replace("-", "").ToLowerInvariant();
        }
    }
}
