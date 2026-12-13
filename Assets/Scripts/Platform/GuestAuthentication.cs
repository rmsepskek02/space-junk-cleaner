using System;
using System.Threading.Tasks;
#if UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed class GuestAuthentication : MonoBehaviour
    {
        private const float RetryInterval = 15f;
        private float nextAttempt;
        private bool localSessionEnabled;
        private bool busy;
        private bool googleConnected;
        private bool needsIdentity;
        private bool useGuestProfile;
        private string feedback;

        public static GuestAuthentication Instance { get; private set; }
        public bool GoogleConnected => googleConnected;
        public bool Busy => busy;
        public string Feedback => feedback;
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
        private static void StartGuestSession()
        {
            Instance = null;
            if (Application.platform != RuntimePlatform.Android || string.IsNullOrEmpty(Application.cloudProjectId))
                return;

            var host = new GameObject("Player authentication");
            DontDestroyOnLoad(host);
            Instance = host.AddComponent<GuestAuthentication>();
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
                if (useGuestProfile && auth.Profile != "guest")
                {
                    auth.SignOut();
                    auth.SwitchProfile("guest");
                }
                if (!auth.IsAuthorized)
                {
                    bool cached = auth.SessionTokenExists;
                    await auth.SignInAnonymouslyAsync();
                    Debug.Log(cached ? "UGS guest session restored." : "UGS guest session created.");
                    needsIdentity = cached;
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

        public void ActivateGuest()
        {
            useGuestProfile = true;
            localSessionEnabled = true;
            if (UnityServices.State == ServicesInitializationState.Initialized)
            {
                var auth = AuthenticationService.Instance;
                auth.SignOut();
                if (auth.Profile != "guest")
                    auth.SwitchProfile("guest");
            }
            googleConnected = false;
            needsIdentity = false;
            nextAttempt = 0f;
        }

#if UNITY_ANDROID
        public async Task<bool> WithPlayGamesAccount(bool interactive, Func<string, string, Task<bool>> activate)
        {
            if (busy || !PlayGamesReady || Application.internetReachability == NetworkReachability.NotReachable)
                return false;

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

                    if (await Task.WhenAny(result.Task, Task.Delay(30000)) != result.Task ||
                        await result.Task != SignInStatus.Success)
                        return false;
                }

                var authorization = new TaskCompletionSource<string>();
                platform.RequestServerSideAccess(false, code => authorization.TrySetResult(code));
                if (await Task.WhenAny(authorization.Task, Task.Delay(30000)) != authorization.Task)
                    return false;
                string authCode = await authorization.Task;
                if (string.IsNullOrEmpty(authCode))
                    return false;

                previousProfile = auth.Profile;
                string previousPlayer = previousGoogle && auth.IsAuthorized ? auth.PlayerId : null;
                string playId = platform.GetUserId();
                if (string.IsNullOrWhiteSpace(playId))
                    return false;
                string profile = CleanupSaveSlots.GoogleDirectoryName(playId).Substring(0, 25);
                auth.SignOut();
                switched = true;
                if (auth.Profile != profile)
                    auth.SwitchProfile(profile);
                await auth.SignInWithGooglePlayGamesAsync(authCode);

                committed = await activate(auth.PlayerId, previousPlayer);
                if (committed)
                {
                    googleConnected = true;
                    useGuestProfile = false;
                    localSessionEnabled = true;
                    needsIdentity = false;
                }
                return committed;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Play Games account could not be activated ({error.GetType().Name}).");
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
#else
        public Task<bool> WithPlayGamesAccount(bool interactive, Func<string, Task<bool>> activate) => Task.FromResult(false);
#endif

        private static Task Initialize() => UnityServices.State == ServicesInitializationState.Initialized
            ? Task.CompletedTask
            : UnityServices.InitializeAsync();
    }
}
