namespace SpaceJunkCleaner
{
    internal sealed class CleanupRun
    {
        public CleanupRun(int debrisCount, int cleared = 0, int scrap = 0, int laserLevel = 1)
        {
            TotalDebris = debrisCount;
            ClearedDebris = cleared;
            Scrap = scrap;
            LaserLevel = laserLevel;
        }

        public int TotalDebris { get; }
        public int ClearedDebris { get; private set; }
        public int Scrap { get; private set; }
        public int LaserLevel { get; private set; } = 1;
        public int LaserDamage => LaserLevel;
        public int? NextUpgradeCost => CleanupBalance.NextUpgradeCost(LaserLevel);
        public bool IsComplete => ClearedDebris == TotalDebris;
        public bool CanUpgrade => !IsComplete && NextUpgradeCost is int cost && Scrap >= cost;

        public void CreditCleanup(int reward)
        {
            ClearedDebris++;
            Scrap += reward;
        }

        public bool TryUpgradeLaser()
        {
            if (IsComplete || NextUpgradeCost is not int cost || Scrap < cost)
                return false;

            Scrap -= cost;
            LaserLevel++;
            return true;
        }
    }
}
