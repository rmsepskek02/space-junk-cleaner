using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>오프라인 보상 알림의 예약 시각과 하루 한 번 규칙(12-24).</summary>
    internal sealed class OfflineFullNoticeTests
    {
        private const double Cap = 8d * 3600d;

        private sealed class MemoryStore : ISettingsStore
        {
            private readonly Dictionary<string, int> values = new();
            public bool Has(string key) => values.ContainsKey(key);
            public int GetInt(string key, int fallback) => values.TryGetValue(key, out int v) ? v : fallback;
            public float GetFloat(string key, float fallback) => fallback;
            public void SetInt(string key, int value) => values[key] = value;
            public void SetFloat(string key, float value) { }
            public void Save() { }
        }

        private sealed class FakeDevice : INoticeDevice
        {
            public DateTime? Scheduled;
            public bool Allowed { get; set; } = true;
            public bool CanAsk => false;
            public bool NeverAsked => false;
            public void Ask(Action answered) { }
            public void OpenSettings() { }
            public void Schedule(DateTime localTime, string title, string text) => Scheduled = localTime;
            public void Cancel() => Scheduled = null;
        }

        private static DateTime At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Local);

        [TestCase(9, 0, 24, 17, 0, TestName = "낮에 차면 그 시각")]
        [TestCase(12, 59, 24, 20, 59, TestName = "밤 9시 직전은 그대로")]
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
        public void ReturnBeforeDueDoesNotCountAsShown()
        {
            var device = new FakeDevice();
            var store = new MemoryStore();
            var notice = new OfflineFullNotice(store, device);
            notice.Leave(At(24, 8), Cap, true);
            Assert.AreEqual(At(24, 16), device.Scheduled);
            notice.Return(At(24, 9));
            Assert.IsNull(device.Scheduled, "돌아오면 예약을 지운다.");

            notice.Leave(At(24, 9), Cap, true);
            Assert.AreEqual(At(24, 17), device.Scheduled, "보내기 전에 돌아왔으면 그날 다시 보낼 수 있다.");

            // 게임이 꺼졌다가 새로 켜져도 보낸 날을 기억한다.
            notice = new OfflineFullNotice(store, device);
            notice.Return(At(24, 17, 30));
            notice.Leave(At(24, 11), Cap, true);
            Assert.AreEqual(At(25, 8), device.Scheduled, "보낸 날에는 다음 날 아침으로 미룬다.");
        }

        [Test]
        public void SwitchOffOrBlockedSchedulesNothing()
        {
            var device = new FakeDevice();
            var notice = new OfflineFullNotice(new MemoryStore(), device);
            notice.Leave(At(24, 8), Cap, false);
            Assert.IsNull(device.Scheduled);
            device.Allowed = false;
            notice.Leave(At(24, 8), Cap, true);
            Assert.IsNull(device.Scheduled);
        }

        [Test]
        public void TestNoticeFiresOnceAndIsNotCounted()
        {
            var device = new FakeDevice();
            var notice = new OfflineFullNotice(new MemoryStore(), device) { TestSoon = true };
            notice.Leave(At(24, 23), Cap, true);
            Assert.AreEqual(At(24, 23, 1), device.Scheduled);
            notice.Return(At(24, 23, 5));
            notice.Leave(At(24, 8), Cap, true);
            Assert.AreEqual(At(24, 16), device.Scheduled, "QA 알림은 하루 한 번에 세지 않는다.");
        }
    }
}
