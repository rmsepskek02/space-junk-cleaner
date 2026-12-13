using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Networking;

namespace SpaceJunkCleaner
{
    internal static class CleanupCloudSave
    {
        private const string Key = "cleanup_progress";

        [Serializable]
        private sealed class Item
        {
            public string key = Key;
            public string value;
            public string writeLock;
        }

        [Serializable]
        private sealed class Items
        {
            public Item[] results;
        }

        internal static bool PreferRemote(CleanupSaveData local, CleanupSaveData remote)
        {
            if (local == null)
                return true;
            int stageOrder = remote.bestStage.CompareTo(local.bestStage);
            return stageOrder > 0 || (stageOrder == 0 && remote.savedAtUtcMs >= local.savedAtUtcMs);
        }

        internal static bool CanAutoWrite(string confirmed, string remoteFingerprint) =>
            string.Equals(confirmed, remoteFingerprint ?? "", StringComparison.Ordinal);

        internal static async Task<(CleanupSaveData remote, string fingerprint)> Synchronize(CleanupSaveData local, bool automatic = false)
        {
            var auth = AuthenticationService.Instance;
            string player = auth.PlayerId;
            string url = PlayerItemsUrl(player);
            string localValue = local == null ? null : JsonUtility.ToJson(local);
            string localFingerprint = localValue == null ? null : Fingerprint(localValue);
            string confirmed = PlayerPrefs.GetString(BaselineKey(player), "");
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Item serverItem;
                using (var read = UnityWebRequest.Get(url + "?keys=" + Key))
                {
                    await Send(read, auth, player);
                    if (read.result != UnityWebRequest.Result.Success)
                        throw new InvalidOperationException($"Cloud Save read failed ({read.responseCode}).");
                    var items = JsonUtility.FromJson<Items>(read.downloadHandler.text)?.results
                        ?? throw new InvalidOperationException("Cloud Save returned an invalid list.");
                    serverItem = Array.Find(items, item => item != null && item.key == Key);
                }

                if (serverItem != null)
                {
                    var remote = CleanupSave.Decode(serverItem.value)
                        ?? throw new InvalidOperationException("The cloud save cannot be read by this version.");
                    string remoteFingerprint = Fingerprint(serverItem.value);
                    if (localFingerprint == remoteFingerprint)
                    {
                        Acknowledge(player, remoteFingerprint);
                        return (null, remoteFingerprint);
                    }
                    if (PreferRemote(local, remote) || (automatic && !CanAutoWrite(confirmed, remoteFingerprint)))
                        return (remote, remoteFingerprint);
                    if (string.IsNullOrEmpty(serverItem.writeLock))
                        throw new InvalidOperationException("Cloud Save did not return a write lock.");
                }
                if (local == null)
                    return (null, null);
                if (automatic && serverItem == null && !CanAutoWrite(confirmed, null))
                    return (null, null);

                // Omit writeLock when creating the record. An existing record must use its current lock.
                string body = serverItem == null
                    ? JsonUtility.ToJson(new NewItem { value = localValue })
                    : JsonUtility.ToJson(new Item { value = localValue, writeLock = serverItem.writeLock });
                using var write = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                    downloadHandler = new DownloadHandlerBuffer()
                };
                write.SetRequestHeader("Content-Type", "application/json");
                await Send(write, auth, player);
                if (write.result == UnityWebRequest.Result.Success)
                {
                    Acknowledge(player, localFingerprint);
                    return (null, localFingerprint);
                }
                if (write.responseCode != 409)
                    throw new InvalidOperationException($"Cloud Save write failed ({write.responseCode}).");
            }

            throw new InvalidOperationException("Cloud Save changed while synchronizing.");
        }

        internal static async Task<(CleanupSaveData progress, string writeLock)> ReadForTransfer(string player)
        {
            var auth = AuthenticationService.Instance;
            using var read = UnityWebRequest.Get(PlayerItemsUrl(player) + "?keys=" + Key);
            await Send(read, auth, player);
            if (read.result != UnityWebRequest.Result.Success)
                throw new InvalidOperationException($"Cloud Save read failed ({read.responseCode}).");

            var items = JsonUtility.FromJson<Items>(read.downloadHandler.text)?.results
                ?? throw new InvalidOperationException("Cloud Save returned an invalid list.");
            var item = Array.Find(items, candidate => candidate != null && candidate.key == Key);
            if (item == null)
                return (null, null);

            var progress = CleanupSave.Decode(item.value)
                ?? throw new InvalidOperationException("The cloud save cannot be read by this version.");
            if (string.IsNullOrEmpty(item.writeLock))
                throw new InvalidOperationException("Cloud Save did not return a write lock.");
            return (progress, item.writeLock);
        }

        internal static async Task<string> CommitTransfer(string player, string writeLock, CleanupSaveData selected)
        {
            string value = JsonUtility.ToJson(selected);
            string body = writeLock == null ? JsonUtility.ToJson(new NewItem { value = value }) :
                JsonUtility.ToJson(new Item { value = value, writeLock = writeLock });
            using var request = new UnityWebRequest(PlayerItemsUrl(player), UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer()
            };
            request.SetRequestHeader("Content-Type", "application/json");
            await Send(request, AuthenticationService.Instance, player);
            if (request.result != UnityWebRequest.Result.Success)
                throw new InvalidOperationException($"Cloud Save transfer failed ({request.responseCode}).");
            return Fingerprint(value);
        }

        private static string PlayerItemsUrl(string player) =>
            $"https://cloud-save.services.api.unity.com/v1/data/projects/{Uri.EscapeDataString(Application.cloudProjectId)}/players/{Uri.EscapeDataString(player)}/items";

        internal static void Acknowledge(string player, string fingerprint)
        {
            string key = BaselineKey(player);
            if (PlayerPrefs.GetString(key, "") == fingerprint)
                return;
            PlayerPrefs.SetString(key, fingerprint);
            PlayerPrefs.Save();
        }

        private static string BaselineKey(string player) => $"cleanup.cloud.baseline.{Application.cloudProjectId}.{player}";

        private static string Fingerprint(string value)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }

        [Serializable]
        private sealed class NewItem
        {
            public string key = Key;
            public string value;
        }

        private static async Task Send(UnityWebRequest request, IAuthenticationService auth, string player)
        {
            if (!auth.IsAuthorized || auth.PlayerId != player)
                throw new InvalidOperationException("The signed-in account changed.");
            request.timeout = 5;
            request.redirectLimit = 0;
            request.SetRequestHeader("Authorization", "Bearer " + auth.AccessToken);
            request.SetRequestHeader("Accept", "application/json");
            await (AsyncOperation)request.SendWebRequest();

            if (!auth.IsAuthorized || auth.PlayerId != player)
                throw new InvalidOperationException("The signed-in account changed.");
        }
    }
}
