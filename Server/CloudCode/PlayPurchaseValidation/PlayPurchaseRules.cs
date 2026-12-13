using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SpaceJunkCleaner.Purchases;

internal static class PlayPurchaseRules
{
    internal static string Digest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    internal static string? PurchaseToken(string receipt)
    {
        if (string.IsNullOrWhiteSpace(receipt) || receipt.Length > 24000)
            return null;
        try
        {
            using var unity = JsonDocument.Parse(receipt);
            if (Text(unity.RootElement, "Store") != "GooglePlay")
                return null;
            using var payload = JsonDocument.Parse(Text(unity.RootElement, "Payload") ?? "{}");
            using var order = JsonDocument.Parse(Text(payload.RootElement, "json") ?? "{}");
            string? token = Text(order.RootElement, "purchaseToken");
            return Text(order.RootElement, "packageName") == TestPurchaseCatalog.PackageName &&
                token is { Length: > 0 and <= 2048 } ? token : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string Verify(JsonElement order, string player)
    {
        if (!TestPurchaseCatalog.MatchesAccount(player, Text(order, "obfuscatedExternalAccountId") ?? "") ||
            Text(order, "regionCode") != "KR" ||
            Text(Field(order, "testPurchaseContext"), "fopType") != "TEST")
            return "Rejected";

        var items = Field(order, "productLineItem");
        if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1)
            return "Rejected";

        var item = items[0];
        var offer = Field(item, "productOfferDetails");
        var quantity = Field(offer, "quantity");
        if (Text(item, "productId") != TestPurchaseCatalog.ProductId ||
            quantity.ValueKind != JsonValueKind.Number || !quantity.TryGetInt32(out int count) || count != 1)
            return "Rejected";

        return Text(Field(order, "purchaseStateContext"), "purchaseState") switch
        {
            "PENDING" => "Pending",
            "PURCHASED" when Text(offer, "consumptionState") == "CONSUMPTION_STATE_YET_TO_BE_CONSUMED" => "Granted",
            _ => "Rejected"
        };
    }

    internal static JsonElement Field(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var field) ? field : default;

    internal static string? Text(JsonElement value, string key)
    {
        var field = Field(value, key);
        return field.ValueKind == JsonValueKind.String ? field.GetString() : null;
    }
}

internal sealed class TestPurchaseLedger
{
    // Each hash can appear once globally. Its presence is the credit award.
    public Dictionary<string, string> Owners { get; set; } = new(StringComparer.Ordinal);

    internal int Credits(string player) => Owners.Values.Count(owner => owner == player) * TestPurchaseCatalog.CreditsPerPurchase;

    internal string? Existing(string hash, string player) =>
        !Owners.TryGetValue(hash, out string? owner) ? null : owner == player ? "AlreadyGranted" : "Rejected";
}
