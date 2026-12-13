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
        private bool clearSessionForNewGuest;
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

        public void UseNewGuestSession()
        {
            clearSessionForNewGuest = true;
            googleConnected = false;
            needsIdentity = false;
            feedback = null;
            nextAttempt = 0f;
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
                if (clearSessionForNewGuest)
                {
                    auth.SignOut(clearCredentials: true);
                    clearSessionForNewGuest = false;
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

#if UNITY_ANDROID
        public async Task<bool> ConnectPlayGames(bool linkExistingProgress)
        {
            if (busy)
                return false;
            if (!PlayGamesReady)
            {
                feedback = "Google Play Games 설정이 준비되지 않았어요.";
                return false;
            }
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                feedback = "인터넷 연결을 확인하고 다시 시도해 주세요.";
                return false;
            }

            busy = true;
            feedback = "Google Play Games에 연결 중…";
            try
            {
                await Initialize();
                var auth = AuthenticationService.Instance;
                if (linkExistingProgress)
                {
                    if (!auth.IsAuthorized)
                        await auth.SignInAnonymouslyAsync();
                    if (!string.IsNullOrEmpty((await auth.GetPlayerInfoAsync()).GetGooglePlayGamesId()))
                    {
                        googleConnected = true;
                        feedback = null;
                        return true;
                    }
                }
                else if (auth.IsSignedIn)
                {
                    // An authorized session must never be replaced by the first-run flow.
                    feedback = "현재 계정으로 계속하거나 게임 안에서 계정을 연결해 주세요.";
                    return false;
                }

                var platform = PlayGamesPlatform.Instance;
                if (!platform.IsAuthenticated())
                {
                    var result = new TaskCompletionSource<SignInStatus>();
                    platform.ManuallyAuthenticate(value => result.TrySetResult(value));
                    SignInStatus status = await result.Task;
                    if (status != SignInStatus.Success)
                    {
                        feedback = status == SignInStatus.Canceled
                            ? "로그인을 취소했어요."
                            : "Play Games에 로그인하지 못했어요. 다시 시도해 주세요.";
                        return false;
                    }
                }

                var authorization = new TaskCompletionSource<string>();
                platform.RequestServerSideAccess(false, code => authorization.TrySetResult(code));
                string authCode = await authorization.Task;
                if (string.IsNullOrEmpty(authCode))
                {
                    feedback = "Play Games 인증을 확인하지 못했어요. 다시 시도해 주세요.";
                    return false;
                }
                if (linkExistingProgress)
                    await auth.LinkWithGooglePlayGamesAsync(authCode);
                else
                    await auth.SignInWithGooglePlayGamesAsync(authCode);

                googleConnected = true;
                localSessionEnabled = true;
                feedback = null;
                return true;
            }
            catch (AuthenticationException error) when (error.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                feedback = "이 Google 계정은 이미 다른 게임 계정에 연결되어 있어요.";
                return false;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Play Games authentication failed ({error.GetType().Name}).");
                feedback = "Google 연결에 실패했어요. 잠시 후 다시 시도해 주세요.";
                return false;
            }
            finally
            {
                nextAttempt = Time.unscaledTime + RetryInterval;
                busy = false;
            }
        }

#else
        public Task<bool> ConnectPlayGames(bool linkExistingProgress) => Task.FromResult(false);
#endif

        private static Task Initialize() => UnityServices.State == ServicesInitializationState.Initialized
            ? Task.CompletedTask
            : UnityServices.InitializeAsync();
    }
}
