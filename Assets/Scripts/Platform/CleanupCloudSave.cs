using System;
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

        internal static async Task<CleanupSaveData> Synchronize(CleanupSaveData local)
        {
            var auth = AuthenticationService.Instance;
            string player = auth.PlayerId;
            string url = $"https://cloud-save.services.api.unity.com/v1/data/projects/{Uri.EscapeDataString(Application.cloudProjectId)}/players/{Uri.EscapeDataString(player)}/items";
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
                    if (PreferRemote(local, remote))
                        return local != null && JsonUtility.ToJson(local) == JsonUtility.ToJson(remote) ? null : remote;
                    if (string.IsNullOrEmpty(serverItem.writeLock))
                        throw new InvalidOperationException("Cloud Save did not return a write lock.");
                }
                if (local == null)
                    return null;

                string value = JsonUtility.ToJson(local);
                // Omit writeLock when creating the record. An existing record must use its current lock.
                string body = serverItem == null
                    ? JsonUtility.ToJson(new NewItem { value = value })
                    : JsonUtility.ToJson(new Item { value = value, writeLock = serverItem.writeLock });
                using var write = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                    downloadHandler = new DownloadHandlerBuffer()
                };
                write.SetRequestHeader("Content-Type", "application/json");
                await Send(write, auth, player);
                if (write.result == UnityWebRequest.Result.Success)
                    return null;
                if (write.responseCode != 409)
                    throw new InvalidOperationException($"Cloud Save write failed ({write.responseCode}).");
            }

            throw new InvalidOperationException("Cloud Save changed while synchronizing.");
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
