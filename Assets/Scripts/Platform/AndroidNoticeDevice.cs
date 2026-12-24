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
        public void Schedule(DateTime localTime, string title, string text) { }
        public void Cancel() { }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// 안드로이드 기기 알림(com.unity.mobile.notifications). 알림이 실패해도 게임은 이어진다.
    /// 정확한 알람 권한을 쓰지 않으므로 절전 중에는 예약보다 늦게 뜰 수 있다.
    /// </summary>
    internal sealed class AndroidNoticeDevice : INoticeDevice
    {
        private const string Channel = "offline_reward";
        private const string SmallIcon = "notice_small";
        private const int NoticeId = 1;
        private bool channelReady;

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

        public void Schedule(DateTime localTime, string title, string text)
        {
            try
            {
                if (!channelReady)
                {
                    AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(
                        Channel, "오프라인 보상", "오프라인 보상이 가득 차면 알려 줘요.", Importance.Default));
                    channelReady = true;
                }
                AndroidNotificationCenter.SendNotificationWithExplicitID(
                    new AndroidNotification(title, text, localTime) { SmallIcon = SmallIcon, ShouldAutoCancel = true },
                    Channel, NoticeId);
            }
            catch (Exception error) { Warn(error); }
        }

        public void Cancel()
        {
            try { AndroidNotificationCenter.CancelNotification(NoticeId); }
            catch (Exception error) { Warn(error); }
        }

        private static void Warn(Exception error) => Debug.LogWarning($"Notification is unavailable ({error.GetType().Name}).");
    }
#endif
}
