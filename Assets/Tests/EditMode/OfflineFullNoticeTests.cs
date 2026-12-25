using System;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오프라인 보상 알림의 예약 시각과 하루 한 번 규칙(12-24).</summary>
    internal sealed class OfflineFullNoticeTests
    {
        private const double Cap = 8d * 3600d;

        private sealed class FakeDevice : INoticeDevice
        {
            public DateTime? Scheduled;
            public bool Test;
            public DateTime? LastShown { get; set; }
            public bool Allowed { get; set; } = true;
            public bool CanAsk => false;
            public bool NeverAsked => false;
            public void Ask(Action answered) { }
            public void OpenSettings() { }
            public void Schedule(DateTime localTime, string title, string text, bool test) => (Scheduled, Test) = (localTime, test);
            public void Cancel() => Scheduled = null;
        }

        private static DateTime At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Local);

        [TestCase(9, 0, 24, 17, 0, TestName = "낮에 차면 그 시각")]
        [TestCase(11, 59, 24, 19, 59, TestName = "저녁 8시 직전은 그대로")]
        [TestCase(12, 0, 25, 8, 0, TestName = "저녁 8시부터는 다음 날 아침 8시")]
        [TestCase(13, 0, 25, 8, 0, TestName = "밤 9시는 다음 날 아침 8시")]
        [TestCase(23, 0, 25, 8, 0, TestName = "새벽에 차면 그날 아침 8시")]
        public void FireTimeAvoidsNight(int leftHour, int leftMinute, int day, int hour, int minute) =>
            Assert.AreEqual(At(day, hour, minute), OfflineFullNotice.FireAt(At(24, leftHour, leftMinute), Cap, null));

        [Test]
        public void SecondNoticeOfTheDayMovesToNextMorning()
        {
            Assert.AreEqual(At(25, 8), OfflineFullNotice.FireAt(At(24, 9), Cap, At(24, 8)));
            Assert.AreEqual(At(24, 17), OfflineFullNotice.FireAt(At(24, 9), Cap, At(23, 17)));
        }

        [Test]
        public void ReturnCancelsAndOnlyShownNoticeCounts()
        {
            var device = new FakeDevice();
            var notice = new OfflineFullNotice(device);
            notice.Leave(At(24, 8), Cap, true);
            Assert.AreEqual(At(24, 16), device.Scheduled);
            Assert.IsFalse(device.Test);
            notice.Return();
            Assert.IsNull(device.Scheduled, "돌아오면 예약을 지운다.");

            notice.Leave(At(24, 9), Cap, true);
            Assert.AreEqual(At(24, 17), device.Scheduled, "띄우기 전에 돌아왔으면 그날 다시 보낼 수 있다.");

            device.LastShown = At(24, 8);
            notice.Leave(At(24, 9), Cap, true);
            Assert.AreEqual(At(25, 8), device.Scheduled, "띄운 날에는 다음 날 아침으로 미룬다.");
        }

        [Test]
        public void SwitchOffOrBlockedSchedulesNothing()
        {
            var device = new FakeDevice();
            var notice = new OfflineFullNotice(device);
            notice.Leave(At(24, 8), Cap, false);
            Assert.IsNull(device.Scheduled);
            device.Allowed = false;
            notice.Leave(At(24, 8), Cap, true);
            Assert.IsNull(device.Scheduled);
        }

        [Test]
        public void TestNoticeFiresOnce()
        {
            var device = new FakeDevice();
            var notice = new OfflineFullNotice(device) { TestSoon = true };
            notice.Leave(At(24, 23), Cap, true);
            Assert.AreEqual(At(24, 23, 1), device.Scheduled);
            Assert.IsTrue(device.Test);
            notice.Leave(At(24, 8), Cap, true);
            Assert.AreEqual(At(24, 16), device.Scheduled);
            Assert.IsFalse(device.Test);
        }
    }
}
