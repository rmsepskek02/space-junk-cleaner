using System;
using System.Threading.Tasks;
#if UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed class PlayGamesAuthentication : MonoBehaviour
    {
        private const float RetryInterval = 15f;
        private float nextAttempt;
        private bool localSessionEnabled;
        private bool busy;
        private bool googleConnected;
        private bool needsIdentity;

        public static PlayGamesAuthentication Instance { get; private set; }
        public bool GoogleConnected => googleConnected;

        public async Task DeleteGameAccount(string player, string profile)
        {
            if (busy)
                throw new InvalidOperationException("Authentication is busy.");
            busy = true;
            localSessionEnabled = false;
            try
            {
                await Initialize();
                var auth = AuthenticationService.Instance;
                if (auth.Profile != profile)
                {
                    if (auth.IsSignedIn)
                        throw new InvalidOperationException("The authentication profile changed.");
                    auth.SwitchProfile(profile);
                }
                if (!auth.IsAuthorized)
                    await auth.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
                if (!auth.IsAuthorized || auth.PlayerId != player ||
                    string.IsNullOrEmpty((await auth.GetPlayerInfoAsync()).GetGooglePlayGamesId()))
                    throw new InvalidOperationException("The signed-in account cannot be verified.");
                await CleanupCloudSave.DeleteProgress(player);
                if (!auth.IsAuthorized || auth.PlayerId != player)
                    throw new InvalidOperationException("The signed-in account changed.");
                await auth.DeleteAccountAsync();
                googleConnected = false;
                needsIdentity = false;
                PlayProfileName = null;
            }
            finally
            {
                busy = false;
            }
        }
        public bool Busy => busy;
        public string PlayProfileName { get; private set; }
        public bool PlayGamesReady
        {
            get
            {
#if UNITY_ANDROID
                var settings = PlayGamesSettings.LoadInstance();
                return settings && !string.IsNullOrWhiteSpace(settings.AppId) &&
                    !string.IsNullOrWhiteSpace(settings.WebClientId);
#else
                return false;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartAuthentication()
        {
            Instance = null;
            if (Application.platform != RuntimePlatform.Android || string.IsNullOrEmpty(Application.cloudProjectId))
                return;

            var host = new GameObject("Player authentication");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<PlayGamesAuthentication>();
        }

        public void EnableLocalSession()
        {
            localSessionEnabled = true;
        }

        private void Update()
        {
            if (!localSessionEnabled || busy || Time.unscaledTime < nextAttempt)
                return;
            nextAttempt = Time.unscaledTime + RetryInterval;
            if (Application.internetReachability != NetworkReachability.NotReachable)
                RestoreSession();
        }

        private async void RestoreSession()
        {
            busy = true;
            try
            {
                await Initialize();
                var auth = AuthenticationService.Instance;
                if (!auth.IsAuthorized && auth.SessionTokenExists)
                {
                    await auth.SignInAnonymouslyAsync();
                    needsIdentity = true;
                }
                if (needsIdentity)
                {
                    googleConnected = !string.IsNullOrEmpty((await auth.GetPlayerInfoAsync()).GetGooglePlayGamesId());
                    needsIdentity = false;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"UGS authentication unavailable ({error.GetType().Name}). Local play continues.");
            }
            finally
            {
                nextAttempt = Time.unscaledTime + RetryInterval;
                busy = false;
            }
        }

#if UNITY_ANDROID
        public async Task<bool> WithPlayGamesAccount(bool interactive, bool checkLegacyOwner, Func<string, string, Task<bool>> activate)
        {
            if (busy || !PlayGamesReady || Application.internetReachability == NetworkReachability.NotReachable)
                return Fail($"not ready (busy {busy}, configured {PlayGamesReady})");

            busy = true;
            string previousProfile = null;
            bool previousGoogle = googleConnected;
            bool switched = false;
            bool committed = false;
            try
            {
                await Initialize();
                var auth = AuthenticationService.Instance;
                var platform = PlayGamesPlatform.Instance;
                if (!platform.IsAuthenticated())
                {
                    var result = new TaskCompletionSource<SignInStatus>();
                    if (interactive)
                        platform.ManuallyAuthenticate(value => result.TrySetResult(value));
                    else
                        platform.Authenticate(value => result.TrySetResult(value));

                    if (await Task.WhenAny(result.Task, Task.Delay(30000)) != result.Task)
                        return Fail("Play Games sign-in timed out");
                    if (await result.Task != SignInStatus.Success)
                        return Fail($"Play Games sign-in {await result.Task}");
                }

                var authorization = new TaskCompletionSource<string>();
                platform.RequestServerSideAccess(false, code => authorization.TrySetResult(code));
                if (await Task.WhenAny(authorization.Task, Task.Delay(30000)) != authorization.Task)
                    return Fail("server access timed out");
                string authCode = await authorization.Task;
                if (string.IsNullOrEmpty(authCode))
                    return Fail("server access returned no code");

                previousProfile = auth.Profile;
                string previousPlayer = null;
                if (checkLegacyOwner && auth.SessionTokenExists)
                {
                    if (!auth.IsAuthorized)
                        await auth.SignInAnonymouslyAsync();
                    if (!string.IsNullOrEmpty((await auth.GetPlayerInfoAsync()).GetGooglePlayGamesId()))
                        previousPlayer = auth.PlayerId;
                }
                string playId = platform.GetUserId();
                string displayName = platform.GetUserDisplayName();
                if (string.IsNullOrWhiteSpace(playId))
                    return Fail("no Play Games user");
                string profile = CleanupSaveSlots.GoogleDirectoryName(playId).Substring(0, 25);
                auth.SignOut();
                switched = true;
                if (auth.Profile != profile)
                    auth.SwitchProfile(profile);
                await auth.SignInWithGooglePlayGamesAsync(authCode);

                committed = await activate(auth.PlayerId, previousPlayer);
                if (!committed)
                    Fail("save activation declined");
                if (committed)
                {
                    googleConnected = true;
                    PlayProfileName = displayName;
                    localSessionEnabled = true;
                    needsIdentity = false;
                }
                return committed;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Play Games account could not be activated ({error.GetType().Name}).");
                // 개발 빌드에서만 원인 문구를 남긴다(12-21 삭제 뒤 재로그인 실패 조사).
                if (Debug.isDebugBuild)
                    Debug.LogWarning($"Play Games activation error: {error.Message}");
                return false;
            }
            finally
            {
                try
                {
                    if (switched && !committed)
                    {
                        var auth = AuthenticationService.Instance;
                        auth.SignOut();
                        if (auth.Profile != previousProfile)
                            auth.SwitchProfile(previousProfile);
                        googleConnected = previousGoogle;
                        needsIdentity = previousGoogle;
                        nextAttempt = 0f;
                    }
                }
                finally
                {
                    busy = false;
                }
            }
        }
        /// <summary>로그인 실패 단계를 개발 빌드 로그에 남긴다(logcat의 "Play Games login stopped").</summary>
        private static bool Fail(string step)
        {
            if (Debug.isDebugBuild)
                Debug.LogWarning($"Play Games login stopped: {step}.");
            return false;
        }
#else
        public Task<bool> WithPlayGamesAccount(bool interactive, bool checkLegacyOwner, Func<string, string, Task<bool>> activate) => Task.FromResult(false);
#endif

        private static Task Initialize() => UnityServices.State == ServicesInitializationState.Initialized
            ? Task.CompletedTask
            : UnityServices.InitializeAsync(TestPurchaseCloudCode.Enabled ? new InitializationOptions().SetEnvironmentName(TestPurchaseCatalog.EnvironmentName) : new InitializationOptions());
    }
}
