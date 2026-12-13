using System;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

namespace SpaceJunkCleaner
{
    internal static class TestPurchaseCloudCode
    {
        public static bool Enabled
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR && SPACE_JUNK_IAP_TEST
                return true;
#else
                return false;
#endif
            }
        }

        [Serializable] private sealed class Parameters { public string receipt; }
        [Serializable] private sealed class Request { public Parameters @params; }
        [Serializable] private sealed class Result { public string status; public int credits; }
        [Serializable] private sealed class Response { public Result output; }

        public static async Task<(PurchaseGrantResult status, int credits)> Verify(string player, string receipt)
        {
            var result = await Call("VerifyTestPurchase", player, receipt);
            return result.status switch
            {
                "Granted" => (PurchaseGrantResult.Granted, result.credits),
                "AlreadyGranted" => (PurchaseGrantResult.AlreadyGranted, result.credits),
                "Pending" => (PurchaseGrantResult.Pending, result.credits),
                "Rejected" => (PurchaseGrantResult.Rejected, result.credits),
                _ => throw new InvalidOperationException("Unexpected purchase verification result.")
            };
        }

        public static async Task<int> ReadCredits(string player) =>
            (await Call("GetTestCredits", player, null)).credits;

        private static async Task<Result> Call(string endpoint, string player, string receipt)
        {
            var auth = AuthenticationService.Instance;
            if (!Enabled || !auth.IsAuthorized || auth.PlayerId != player)
                throw new InvalidOperationException("Purchase account is unavailable.");

            string url = $"https://cloud-code.services.api.unity.com/v1/projects/{Uri.EscapeDataString(Application.cloudProjectId)}/modules/{TestPurchaseCatalog.ModuleName}/{endpoint}";
            string body = receipt == null ? "{\"params\":{}}" :
                JsonUtility.ToJson(new Request { @params = new Parameters { receipt = receipt } });
            using var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 30,
                redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + auth.AccessToken);
            await (AsyncOperation)request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success || !auth.IsAuthorized || auth.PlayerId != player)
                throw new InvalidOperationException($"Purchase verification is unavailable ({request.responseCode}).");

            return JsonUtility.FromJson<Response>(request.downloadHandler.text)?.output
                ?? throw new InvalidOperationException("Invalid purchase server response.");
        }
    }
}
