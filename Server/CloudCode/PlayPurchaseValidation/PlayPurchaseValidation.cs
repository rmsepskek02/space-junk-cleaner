using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using Unity.Services.CloudCode.Apis.Extensions;
using Unity.Services.CloudSave.Model;

namespace SpaceJunkCleaner.Purchases;

public sealed class PurchaseModuleSetup : ICloudCodeSetup
{
    public void Setup(ICloudCodeConfig config) => config.AddGameApiClient();
}

public sealed class PlayPurchaseValidation
{
    private const string LedgerId = "iap-development";
    private const string LedgerKey = "test-purchase-ledger";
    private const int LedgerCapacity = 2000;

    [CloudCodeFunction("GetTestCredits")]
    public async Task<object> GetTestCredits(IExecutionContext context, IGameApiClient api)
    {
        string player = RequireDevelopmentPlayer(context);
        await GetCredential(context, api);
        var (ledger, _) = await ReadLedger(context, api);
        return Reply("Ready", ledger.Credits(player));
    }

    [CloudCodeFunction("VerifyTestPurchase")]
    public async Task<object> VerifyTestPurchase(IExecutionContext context, IGameApiClient api, string receipt)
    {
        string player = RequireDevelopmentPlayer(context);
        string? token = PlayPurchaseRules.PurchaseToken(receipt);
        if (token == null)
        {
            var (current, _) = await ReadLedger(context, api);
            return Reply("Rejected", current.Credits(player));
        }

        string hash = PlayPurchaseRules.Digest(token);
        var (ledger, writeLock) = await ReadLedger(context, api);
        string? existing = ledger.Existing(hash, player);
        if (existing != null)
            return Reply(existing, ledger.Credits(player));

        string result;
        try
        {
            result = await GooglePlayOrders.Verify(await GetCredential(context, api), token, player);
        }
        catch
        {
            // Do not attach the underlying exception. HTTP errors can include the token URL.
            return Reply("Pending", ledger.Credits(player));
        }
        if (result != "Granted")
            return Reply(result, ledger.Credits(player));

        for (int attempt = 0; attempt < 3; attempt++)
        {
            existing = ledger.Existing(hash, player);
            if (existing != null)
                return Reply(existing, ledger.Credits(player));
            if (ledger.Owners.Count >= LedgerCapacity)
                return Reply("Pending", ledger.Credits(player));

            ledger.Owners.Add(hash, player);
            try
            {
                await api.CloudSaveData.SetPrivateCustomItemAsync(context, context.ServiceToken, context.ProjectId,
                    LedgerId, new SetItemBody(LedgerKey, JsonConvert.SerializeObject(ledger), writeLock));
                return Reply("Granted", ledger.Credits(player));
            }
            catch
            {
                // Re-read after a write collision or an uncertain write response before trying again.
                (ledger, writeLock) = await ReadLedger(context, api);
            }
        }

        return Reply(ledger.Existing(hash, player) ?? "Pending", ledger.Credits(player));
    }

    private static async Task<(TestPurchaseLedger ledger, string writeLock)> ReadLedger(IExecutionContext context, IGameApiClient api)
    {
        var response = await api.CloudSaveData.GetPrivateCustomItemsAsync(context, context.ServiceToken,
            context.ProjectId, LedgerId, new List<string> { LedgerKey });
        var item = response.Data.Results.SingleOrDefault(entry => entry.Key == LedgerKey);
        if (item == null || string.IsNullOrWhiteSpace(item.WriteLock) || item.Value == null)
            throw new InvalidOperationException("The development purchase ledger must be provisioned before use.");

        var ledger = JsonConvert.DeserializeObject<TestPurchaseLedger>(item.Value.ToString() ?? "");
        return ledger?.Owners != null ? (ledger, item.WriteLock) :
            throw new InvalidOperationException("Invalid development purchase ledger.");
    }

    private static async Task<string> GetCredential(IExecutionContext context, IGameApiClient api)
    {
        var secret = await api.SecretManager.GetSecret(context, GooglePlayOrders.SecretName);
        if (string.IsNullOrWhiteSpace(secret.Value) || !GooglePlayOrders.CredentialPresent(secret.Value))
            throw new InvalidOperationException("Purchase verification credentials are unavailable.");
        return secret.Value;
    }

    private static string RequireDevelopmentPlayer(IExecutionContext context)
    {
        if (context.EnvironmentName != TestPurchaseCatalog.EnvironmentName || string.IsNullOrWhiteSpace(context.PlayerId))
            throw new InvalidOperationException("The test purchase service is unavailable.");
        return context.PlayerId;
    }

    private static object Reply(string status, int credits) => new { status, credits };
}
