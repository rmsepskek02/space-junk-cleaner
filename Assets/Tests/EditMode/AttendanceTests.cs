using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>7일 출석부(12-26).</summary>
    public sealed class AttendanceTests
    {
        private const long Monday = 1_797_206_400_000L;
        private const long Day = 86_400_000L;

        private static CleanupRun RunAt(long now)
        {
            CleanupRun run = TestRuns.Run(3);
            run.Daily.Roll(now);
            return run;
        }

        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        [Test]
        public void ClaimsOnceADayAndContinuesAfterMissedDays()
        {
            CleanupRun run = RunAt(Monday);
            Assert.IsNotNull(run.Daily.ClaimAttendance(run));
            Assert.IsNull(run.Daily.ClaimAttendance(run), "하루 한 번");
            Assert.AreEqual(1, run.Daily.AttendanceClaimed);
            run.Daily.Roll(Monday + Day - 1);
            Assert.IsFalse(run.Daily.AttendanceReady, "오전 9시 전에는 같은 날이다.");

            run.Daily.Roll(Monday + 10 * Day);
            Assert.AreEqual(1, run.Daily.AttendanceClaimed, "빠져도 처음으로 돌아가지 않는다.");
            int parts = run.Parts;
            Assert.IsNotNull(run.Daily.ClaimAttendance(run));
            Assert.AreEqual(parts + 5, run.Parts, "2일 칸");

            run.Daily.Roll(Monday);
            Assert.IsFalse(run.Daily.AttendanceReady, "시각을 뒤로 돌려도 다시 받지 못한다.");
        }

        [Test]
        public void SevenDaysGiveTheTableThenRestart()
        {
            CleanupRun run = RunAt(Monday);
            int cells = run.Wallet.Cells, fragments = run.Wallet.Fragments, parts = run.Parts;
            for (int i = 0; i < 7; i++)
            {
                run.Daily.Roll(Monday + i * Day);
                Assert.AreEqual(i, run.Daily.AttendanceClaimed);
                Assert.AreSame(CleanupDaily.AttendanceRewards[i], run.Daily.ClaimAttendance(run));
            }
            Assert.AreEqual(cells + 10, run.Wallet.Cells);
            Assert.AreEqual(fragments + 30, run.Wallet.Fragments);
            Assert.AreEqual(parts + 15, run.Parts);
            Assert.AreEqual(7, run.Daily.AttendanceClaimed, "받은 날에는 다 받은 판을 보여 준다.");
            CleanupRun again = RoundTrip(run);
            Assert.AreEqual(7, again.Daily.AttendanceClaimed);
            again.Daily.Roll(Monday + 7 * Day);
            Assert.AreEqual(0, again.Daily.AttendanceClaimed);
            Assert.AreSame(CleanupDaily.AttendanceRewards[0], again.Daily.ClaimAttendance(again));
            Assert.AreEqual(1, again.Daily.AttendanceClaimed);
        }

        [Test]
        public void SurvivesSaveAndOldSaveStartsAtDayOne()
        {
            CleanupRun run = RunAt(Monday);
            run.Daily.ClaimAttendance(run);
            CleanupRun again = RoundTrip(run);
            Assert.AreEqual(1, again.Daily.AttendanceClaimed);
            Assert.IsFalse(again.Daily.AttendanceReady, "다시 켜도 같은 날에는 못 받는다.");

            CleanupSaveData old = TestRuns.Save(3);
            Assert.AreEqual(0, old.attendanceClaimed);
            var fresh = new CleanupRun(old, 10);
            Assert.IsFalse(fresh.Daily.AttendanceReady, "날을 정하기 전");
            fresh.Daily.Roll(Monday);
            Assert.IsTrue(fresh.Daily.AttendanceReady);
            Assert.AreEqual(0, fresh.Daily.AttendanceClaimed);
        }
    }
}
