namespace SpaceJunkCleaner
{
    /// <summary>
    /// 7일 출석부(12-26). 하루 한 번 직접 받고, 날은 일일 임무와 같은 시각(한국 오전 9시)에 바뀐다.
    /// 빠진 날이 있어도 다음 칸부터 이어지고, 7일을 다 받으면 다음 날 1일부터 다시 시작한다.
    /// 마지막으로 받은 날보다 뒤의 날에만 받으므로 기기 시각을 뒤로 돌려도 다시 받지 못한다.
    /// </summary>
    internal sealed partial class CleanupDaily
    {
        public static readonly DailyReward[][] AttendanceRewards =
        {
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 30) },
            new[] { new DailyReward(DailyRewardKind.Parts, 5) },
            new[] { new DailyReward(DailyRewardKind.RunChips, 3) },
            new[] { new DailyReward(DailyRewardKind.Fragments, 10) },
            new[] { new DailyReward(DailyRewardKind.ScrapMinutes, 60) },
            new[] { new DailyReward(DailyRewardKind.Parts, 10) },
            new[] { new DailyReward(DailyRewardKind.Cells, 10), new DailyReward(DailyRewardKind.Fragments, 20) },
        };

        /// <summary>저장하는 값. 이번 판에서 받은 칸 수(0~7)와 마지막으로 받은 날(없으면 0).</summary>
        private int attendanceClaimed;
        private int attendanceDay;

        public bool AttendanceReady => Day >= 0 && Day > attendanceDay;

        /// <summary>화면에 보일 받은 칸 수. 7일을 다 받은 다음 날에는 새 판이라 0이다.</summary>
        public int AttendanceClaimed => AttendanceReady && attendanceClaimed >= AttendanceRewards.Length ? 0 : attendanceClaimed;

        /// <summary>오늘 칸을 받는다. 받은 보상을 돌려주고, 이미 받았으면 null.</summary>
        public DailyReward[] ClaimAttendance(CleanupRun run)
        {
            if (!AttendanceReady)
                return null;
            int slot = AttendanceClaimed;
            attendanceClaimed = slot + 1;
            attendanceDay = Day;
            Grant(run, AttendanceRewards[slot]);
            Version++;
            return AttendanceRewards[slot];
        }
    }
}
