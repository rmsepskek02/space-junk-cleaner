using System;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
using UnityEngine;
#endif

namespace SpaceJunkCleaner
{
    /// <summary>지금 쓰는 기기 알림. 에디터에서는 아무것도 보내지 않는다.</summary>
    internal static class NoticeDevice
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        public static INoticeDevice Current { get; set; } = new AndroidNoticeDevice();
#else
        public static INoticeDevice Current { get; set; } = new SilentNoticeDevice();
#endif
    }

    internal sealed class SilentNoticeDevice : INoticeDevice
    {
        public bool Allowed => true;
        public bool CanAsk => false;
        public bool NeverAsked => false;
        public void Ask(Action answered) => answered?.Invoke();
        public void OpenSettings() { }
        public DateTime? LastShown => null;
        public void Schedule(DateTime localTime, string title, string text, bool test) { }
        public void Cancel() { }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// 안드로이드 기기 알림. 권한과 아이콘은 com.unity.mobile.notifications를 쓰고, 예약과 표시는 OfflineNotice.java가 한다.
    /// 패키지의 알람은 삼성 기기가 백그라운드 앱을 얼리면 전달되지 않는다(AND-T37). 알림이 실패해도 게임은 이어진다.
    /// </summary>
    internal sealed class AndroidNoticeDevice : INoticeDevice
    {
        public bool Allowed => Status == PermissionStatus.Allowed;
        public bool NeverAsked => Status == PermissionStatus.NotRequested;

        public bool CanAsk
        {
            get
            {
                try { return NeverAsked || (Status == PermissionStatus.Denied && AndroidNotificationCenter.ShouldShowPermissionToPostRationale); }
                catch (Exception error) { Warn(error); return false; }
            }
        }

        private static PermissionStatus Status
        {
            get
            {
                try { return AndroidNotificationCenter.UserPermissionToPost; }
                catch (Exception error) { Warn(error); return PermissionStatus.Denied; }
            }
        }

        public async void Ask(Action answered)
        {
            try
            {
                var request = new PermissionRequest();
                while (request.Status == PermissionStatus.RequestPending)
                    await Awaitable.NextFrameAsync();
            }
            catch (Exception error) { Warn(error); }
            answered?.Invoke();
        }

        public void OpenSettings()
        {
            try { AndroidNotificationCenter.OpenNotificationSettings(); }
            catch (Exception error) { Warn(error); }
        }

        public DateTime? LastShown
        {
            get
            {
                long ms = Call((java, context) => java.CallStatic<long>("lastShown", context));
                return ms > 0L ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime : null;
            }
        }

        public void Schedule(DateTime localTime, string title, string text, bool test) => Call((java, context) =>
        {
            java.CallStatic("schedule", context, new DateTimeOffset(localTime).ToUnixTimeMilliseconds(), title, text,
                OfflineFullNotice.QuietFromHour, OfflineFullNotice.QuietToHour, test);
            return 0L;
        });

        public void Cancel() => Call((java, context) =>
        {
            java.CallStatic("cancel", context);
            return 0L;
        });

        private static long Call(Func<AndroidJavaClass, AndroidJavaObject, long> action)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var context = activity.Call<AndroidJavaObject>("getApplicationContext");
                using var java = new AndroidJavaClass("com.spacejunkcleaner.notice.OfflineNotice");
                return action(java, context);
            }
            catch (Exception error) { Warn(error); return 0L; }
        }

        private static void Warn(Exception error) => Debug.LogWarning($"Notification is unavailable ({error.GetType().Name}).");
    }
#endif
}
