namespace SpaceJunkCleaner
{
    /// <summary>
    /// 잔해 기본값과 로봇 기본 시간. 스테이지별 배율과 맵은 CleanupStage, 업그레이드는 CleanupUpgrades에 있다.
    /// </summary>
    internal static class CleanupBalance
    {
        public const float StageClearPause = 1.3f;
        public const float FlightSpeed = 5f;
        public const float AimTime = 0.28f;
        public const float ShotInterval = 0.66f;
        public const float DepartureTime = 0.2f;
        // 오프라인 정산 상한(F4, 프로토타입 30분).
        public const double OfflineCapSeconds = 30d * 60d;

        public enum DebrisKind { Light, Metal, Heavy }

        /// <summary>1-1 기준 체력과 보상. 스테이지가 오를 때마다 체력 ×1.44, 보상 ×1.20.</summary>
        public static (int Health, int Reward) Stats(DebrisKind kind) => kind switch
        {
            DebrisKind.Light => (1, 3),
            DebrisKind.Metal => (2, 4),
            DebrisKind.Heavy => (5, 8),
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
