using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SpaceJunkCleaner.Purchases;

internal static class GooglePlayOrders
{
    internal const string SecretName = "PLAY_PURCHASE_SERVICE_ACCOUNT";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    internal static bool CredentialPresent(string json)
    {
        using var key = JsonDocument.Parse(json);
        return !string.IsNullOrWhiteSpace(PlayPurchaseRules.Text(key.RootElement, "client_email")) &&
            !string.IsNullOrWhiteSpace(PlayPurchaseRules.Text(key.RootElement, "private_key"));
    }

    internal static async Task<string> Verify(string credential, string token, string player)
    {
        string access = await AccessToken(credential);
        string url = $"https://androidpublisher.googleapis.com/androidpublisher/v3/applications/{TestPurchaseCatalog.PackageName}/purchases/productsv2/tokens/{Uri.EscapeDataString(token)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        using var response = await Http.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            return "Rejected";
        if (!response.IsSuccessStatusCode)
            return "Pending";
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return PlayPurchaseRules.Verify(json.RootElement, player);
    }

    private static async Task<string> AccessToken(string credential)
    {
        using var key = JsonDocument.Parse(credential);
        string email = PlayPurchaseRules.Text(key.RootElement, "client_email") ?? throw new InvalidOperationException("Missing Google identity.");
        string pem = PlayPurchaseRules.Text(key.RootElement, "private_key") ?? throw new InvalidOperationException("Missing signing credential.");
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string header = Encode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        string claims = Encode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = email, aud = TokenUrl, scope = "https://www.googleapis.com/auth/androidpublisher", iat = now, exp = now + 600
        }));
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        string unsigned = $"{header}.{claims}";
        string signature = Encode(rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = $"{unsigned}.{signature}"
        });
        using var response = await Http.PostAsync(TokenUrl, form);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Google purchase verification authorization failed.");
        using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return PlayPurchaseRules.Text(result.RootElement, "access_token") ?? throw new InvalidOperationException("Missing Google access response.");
    }

    private static string Encode(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
