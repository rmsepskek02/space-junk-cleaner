using System;
using System.Collections;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class PlayUpdateCheck
    {
        public static IEnumerator Check(Action onUpdateAvailable)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Application.internetReachability == NetworkReachability.NotReachable)
                yield break;

            using var task = RequestUpdateInfo();
            if (task == null)
                yield break;

            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (TryReadAvailability(task, out bool available))
                {
                    if (available)
                        onUpdateAvailable();
                    yield break;
                }

                yield return null;
            }
#else
            yield break;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject RequestUpdateInfo()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var factory = new AndroidJavaClass("com.google.android.play.core.appupdate.AppUpdateManagerFactory");
                using var manager = factory.CallStatic<AndroidJavaObject>("create", activity);
                return manager.Call<AndroidJavaObject>("getAppUpdateInfo");
            }
            catch (AndroidJavaException)
            {
                return null;
            }
        }

        private static bool TryReadAvailability(AndroidJavaObject task, out bool available)
        {
            available = false;
            try
            {
                if (!task.Call<bool>("isComplete"))
                    return false;

                if (task.Call<bool>("isSuccessful"))
                {
                    using var info = task.Call<AndroidJavaObject>("getResult");
                    using var status = new AndroidJavaClass("com.google.android.play.core.install.model.UpdateAvailability");
                    available = info.Call<int>("updateAvailability") == status.GetStatic<int>("UPDATE_AVAILABLE");
                }
            }
            catch (AndroidJavaException)
            {
                // Play services are optional for startup.
            }

            return true;
        }
#endif
    }
}
