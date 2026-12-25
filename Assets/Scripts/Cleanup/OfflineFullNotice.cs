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
        /// <summary>마지막으로 알림을 띄운 시각(없으면 null). QA 알림은 세지 않는다.</summary>
        DateTime? LastShown { get; }
        /// <summary>알림 하나를 예약한다. 앞선 예약은 바뀐다. test면 밤에도 띄우고 띄운 기록을 남기지 않는다.</summary>
        void Schedule(DateTime localTime, string title, string text, bool test);
        /// <summary>예약과 떠 있는 알림을 지운다.</summary>
        void Cancel();
    }

    /// <summary>
    /// "오프라인 보상이 가득 참" 알림(12-24). 게임을 나갈 때 예약하고 돌아오면 지운다.
    /// 하루 한 번까지, 밤 9시~아침 8시에는 띄우지 않는다. 시각은 모두 기기 시각이다.
    /// 시스템이 알림을 늦출 수 있어 저녁 8시부터는 아침으로 미루고, 띄우기 직전에 기기 쪽에서 밤인지 한 번 더 본다(12-25).
    /// </summary>
    internal sealed class OfflineFullNotice
    {
        public const int QuietFromHour = 21;
        public const int QuietToHour = 8;
        public const int LastBookingHour = QuietFromHour - 1;
        public const string Title = "오프라인 보상이 가득 찼어요";
        public const string Text = "청소 로봇이 모은 보상을 받고 다시 출발시켜 주세요.";

        private readonly INoticeDevice device;

        public OfflineFullNotice(INoticeDevice device) => this.device = device;

        /// <summary>개발 빌드 QA. 다음에 나갈 때 한 번만 1분 뒤로 예약한다(밤·하루 한 번 규칙 무시).</summary>
        public bool TestSoon { get; set; }

        /// <summary>알림을 예약할 기기 시각. lastShown은 마지막으로 띄운 시각(없으면 null).</summary>
        public static DateTime FireAt(DateTime left, double capSeconds, DateTime? lastShown)
        {
            DateTime at = AvoidNight(left.AddSeconds(capSeconds));
            return lastShown?.Date == at.Date ? at.Date.AddDays(1).AddHours(QuietToHour) : at;
        }

        private static DateTime AvoidNight(DateTime at) =>
            at.Hour >= LastBookingHour ? at.Date.AddDays(1).AddHours(QuietToHour) :
            at.Hour < QuietToHour ? at.Date.AddHours(QuietToHour) : at;

        /// <summary>게임을 나갔다. 스위치가 꺼졌거나 권한이 없으면 예약하지 않는다.</summary>
        public void Leave(DateTime now, double capSeconds, bool enabled)
        {
            Return();
            if (!enabled || !device.Allowed)
                return;

            bool test = TestSoon;
            TestSoon = false;
            device.Schedule(test ? now.AddMinutes(1d) : FireAt(now, capSeconds, device.LastShown), Title, Text, test);
        }

        /// <summary>게임으로 돌아왔다. 남은 예약과 떠 있는 알림을 지운다.</summary>
        public void Return() => device.Cancel();
    }
}
