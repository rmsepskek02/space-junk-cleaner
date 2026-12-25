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
            // 다른 기기에서 저장을 초기화했다면(초기화 횟수가 더 크다) 최고 스테이지와 상관없이 그 진행을 받는다(12-15).
            if (remote.resetCount != local.resetCount)
                return remote.resetCount > local.resetCount;
            int stageOrder = remote.bestStage.CompareTo(local.bestStage);
            if (stageOrder == 0)
                stageOrder = remote.bestPatrolStage.CompareTo(local.bestPatrolStage);
            return stageOrder > 0 || (stageOrder == 0 && remote.savedAtUtcMs >= local.savedAtUtcMs);
        }

        internal static bool CanAutoWrite(string confirmed, string remoteFingerprint) =>
            string.Equals(confirmed, remoteFingerprint ?? "", StringComparison.Ordinal);

        /// <param name="overwrite">설정 창 저장 초기화(12-15): 원격이 더 앞선 진행이어도 local로 덮어쓴다.</param>
        internal static async Task<(CleanupSaveData remote, string fingerprint)> Synchronize(CleanupSaveData local, bool automatic = false, bool compareChangedRecord = false,
            bool overwrite = false)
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
                        throw new InvalidOperationException($"Cloud Save read failed ({Describe(read)}).");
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
                    if (!overwrite && (PreferRemote(local, remote) || (automatic && !compareChangedRecord && !CanAutoWrite(confirmed, remoteFingerprint))))
                        return (remote, remoteFingerprint);
                    if (string.IsNullOrEmpty(serverItem.writeLock))
                        throw new InvalidOperationException("Cloud Save did not return a write lock.");
                }
                if (local == null)
                    return (null, null);
                if (!overwrite && automatic && serverItem == null && !CanAutoWrite(confirmed, null))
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
                    throw new InvalidOperationException($"Cloud Save write failed ({Describe(write)}).");
            }

            throw new InvalidOperationException("Cloud Save changed while synchronizing.");
        }

        internal static async Task DeleteProgress(string player)
        {
            var auth = AuthenticationService.Instance;
            using var request = UnityWebRequest.Delete(PlayerItemsUrl(player) + "/" + Key);
            await Send(request, auth, player);
            if (request.result == UnityWebRequest.Result.Success)
                return;
            if (request.responseCode != 404)
                throw new InvalidOperationException($"Cloud Save deletion failed ({request.responseCode}).");

            // 다시 시도할 때 이미 없으면 성공이다. 조회도 실패하면 계정을 계속 삭제하지 않는다.
            using var read = UnityWebRequest.Get(PlayerItemsUrl(player) + "?keys=" + Key);
            await Send(read, auth, player);
            if (read.result != UnityWebRequest.Result.Success)
                throw new InvalidOperationException($"Cloud Save deletion could not be verified ({read.responseCode}).");
            var items = JsonUtility.FromJson<Items>(read.downloadHandler.text)?.results;
            if (items == null || Array.Exists(items, item => item != null && item.key == Key))
                throw new InvalidOperationException("The account still has a cloud save.");
        }

        internal static void ForgetBaseline(string player) => PlayerPrefs.DeleteKey(BaselineKey(player));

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

        /// <summary>
        /// 실패한 요청의 결과 종류, 응답 코드, 오류 문구를 적는다(12-23 동기화 실패 조사).
        /// URL·토큰·Player ID는 넣지 않는다.
        /// </summary>
        internal static string Describe(UnityWebRequest request) =>
            $"{request.responseCode}, {request.result}, {request.error ?? "no error"}";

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
