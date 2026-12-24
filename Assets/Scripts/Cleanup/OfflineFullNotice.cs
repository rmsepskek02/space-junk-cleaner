using System;

namespace SpaceJunkCleaner
{
    /// <summary>기기 알림. 실기기는 AndroidNoticeDevice, 테스트는 가짜로 바꾼다.</summary>
    internal interface INoticeDevice
    {
        /// <summary>지금 알림을 띄울 수 있는가(권한과 기기 설정).</summary>
        bool Allowed { get; }
        /// <summary>권한 창을 띄울 수 있는가. 아니면 기기의 앱 알림 설정에서만 켤 수 있다.</summary>
        bool CanAsk { get; }
        /// <summary>권한을 물은 적이 없는가.</summary>
        bool NeverAsked { get; }
        void Ask(Action answered);
        void OpenSettings();
        /// <summary>알림 하나를 예약한다. 앞선 예약은 바뀐다.</summary>
        void Schedule(DateTime localTime, string title, string text);
        /// <summary>예약과 떠 있는 알림을 지운다.</summary>
        void Cancel();
    }

    /// <summary>
    /// "오프라인 보상이 가득 참" 알림(12-24). 게임을 나갈 때 예약하고 돌아오면 지운다.
    /// 하루 한 번까지, 밤 9시~아침 8시는 아침 8시로 미룬다. 시각은 모두 기기 시각이다.
    /// </summary>
    internal sealed class OfflineFullNotice
    {
        public const int QuietFromHour = 21;
        public const int QuietToHour = 8;
        public const string Title = "오프라인 보상이 가득 찼어요";
        public const string Text = "청소 로봇이 모은 보상을 받고 다시 출발시켜 주세요.";

        // 1970년부터 센 분(UTC). 0이면 없음.
        private const string DueKey = "notice.offline-due";
        private const string ShownKey = "notice.offline-shown";

        private readonly ISettingsStore store;
        private readonly INoticeDevice device;

        public OfflineFullNotice(ISettingsStore store, INoticeDevice device)
        {
            this.store = store;
            this.device = device;
        }

        /// <summary>개발 빌드 QA. 다음에 나갈 때 한 번만 1분 뒤로 예약한다(밤·하루 한 번 규칙 무시).</summary>
        public bool TestSoon { get; set; }

        /// <summary>알림을 보낼 기기 시각. lastShown은 마지막으로 보낸 시각(없으면 null).</summary>
        public static DateTime FireAt(DateTime left, double capSeconds, DateTime? lastShown)
        {
            DateTime at = AvoidNight(left.AddSeconds(capSeconds));
            return lastShown?.Date == at.Date ? at.Date.AddDays(1).AddHours(QuietToHour) : at;
        }

        private static DateTime AvoidNight(DateTime at) =>
            at.Hour >= QuietFromHour ? at.Date.AddDays(1).AddHours(QuietToHour) :
            at.Hour < QuietToHour ? at.Date.AddHours(QuietToHour) : at;

        /// <summary>게임을 나갔다. 스위치가 꺼졌거나 권한이 없으면 예약하지 않는다.</summary>
        public void Leave(DateTime now, double capSeconds, bool enabled)
        {
            Return(now);
            if (!enabled || !device.Allowed)
                return;

            if (TestSoon)
            {
                TestSoon = false;
                device.Schedule(now.AddMinutes(1d), Title, Text);
                return;
            }
            DateTime at = FireAt(now, capSeconds, Read(ShownKey));
            device.Schedule(at, Title, Text);
            Write(DueKey, at);
        }

        /// <summary>게임으로 돌아왔다. 예약 시각이 지났으면 보낸 것으로 적고, 남은 예약과 알림을 지운다.</summary>
        public void Return(DateTime now)
        {
            if (Read(DueKey) is DateTime due)
            {
                if (due <= now)
                    Write(ShownKey, due);
                Write(DueKey, null);
            }
            device.Cancel();
        }

        private DateTime? Read(string key)
        {
            int minutes = store.GetInt(key, 0);
            return minutes > 0 ? DateTimeOffset.FromUnixTimeSeconds(minutes * 60L).LocalDateTime : null;
        }

        private void Write(string key, DateTime? local)
        {
            store.SetInt(key, local is DateTime at ? (int)(new DateTimeOffset(at).ToUnixTimeSeconds() / 60L) : 0);
            store.Save();
        }
    }
}
