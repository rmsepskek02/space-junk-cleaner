using System;
using System.Threading.Tasks;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class RewardedTestAd
    {
        public static bool Available => Application.platform == RuntimePlatform.Android && Debug.isDebugBuild;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int sequence;
#endif

        public static async Task<bool> Show()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Available || Application.internetReachability == NetworkReachability.NotReachable)
                return false;

            int request = ++sequence;
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var bridge = new AndroidJavaClass("com.spacejunkcleaner.rewardedads.RewardedAdsBridge");
                bridge.CallStatic("start", activity, request);
                try
                {
                    double timeout = Time.realtimeSinceStartupAsDouble + 30d;
                    bool showing = false;
                    while (Time.realtimeSinceStartupAsDouble < timeout)
                    {
                        int status = bridge.CallStatic<int>("status", request);
                        if (status == 2)
                            return true;
                        if (status < 0)
                            return false;
                        if (status == 1 && !showing)
                        {
                            showing = true;
                            timeout = Time.realtimeSinceStartupAsDouble + 180d;
                        }
                        await Task.Delay(200);
                    }

                    // The ad can close while Unity is paused, after the polling deadline.
                    return bridge.CallStatic<int>("status", request) == 2;
                }
                finally
                {
                    bridge.CallStatic("cancel", request);
                }
            }
            catch (Exception error) when (error is AndroidJavaException or NullReferenceException)
            {
                Debug.LogWarning($"Test reward ad unavailable ({error.GetType().Name}).");
                return false;
            }
#else
            return await Task.FromResult(false);
#endif
        }
    }
}
