namespace SpaceJunkCleaner
{
    /// <summary>계정 자동 백업의 재확인 예약과 확인된 로컬 저장 시각을 함께 관리한다.</summary>
    internal sealed class CleanupAccountBackup
    {
        private const float CheckInterval = 60f;
        private long confirmedLocalAt;
        private float nextCheckAt;
        private bool checkRequested;
        private bool wasOnline;

        public bool InProgress { get; private set; }
        public bool NeedsSync { get; private set; }

        public void RequestCheck()
        {
            checkRequested = true;
            nextCheckAt = 0f;
        }

        public void ObserveNetwork(bool online)
        {
            if (online && !wasOnline)
                RequestCheck();
            wasOnline = online;
        }

        public bool IsDue(long localSavedAt, float now) =>
            (checkRequested || NeedsSync || localSavedAt != confirmedLocalAt) && now >= nextCheckAt;

        public void DelayNextCheck(float now) => nextCheckAt = now + CheckInterval;

        public void Begin()
        {
            InProgress = true;
            checkRequested = false;
        }

        public void End() => InProgress = false;

        public void RemoteProgressFound()
        {
            NeedsSync = true;
            nextCheckAt = 0f;
        }

        public void ClearPendingSync() => NeedsSync = false;

        public void CheckAgainAfterDelay() => checkRequested = true;

        public void ConfirmBackup(long savedAt) => confirmedLocalAt = savedAt;

        public void ConfirmSync(long savedAt)
        {
            ConfirmBackup(savedAt);
            checkRequested = false;
        }

        public void ResetAfterLoadingProgress()
        {
            ClearPendingSync();
            confirmedLocalAt = 0;
            nextCheckAt = 0f;
        }

        public void ResetAfterDeletingAccount()
        {
            ClearPendingSync();
            confirmedLocalAt = 0;
            checkRequested = false;
        }
    }
}
