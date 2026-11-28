namespace SpaceJunkCleaner
{
    internal sealed class CleanupRun
    {
        public CleanupRun(int debrisCount, int cleared = 0, int scrap = 0, int laserLevel = 1,
            bool pulseUnlocked = false, CleanupWeapon weapon = CleanupWeapon.Laser, bool focusedUnlocked = false)
        {
            TotalDebris = debrisCount;
            ClearedDebris = cleared;
            Scrap = scrap;
            LaserLevel = laserLevel;
            PulseUnlocked = pulseUnlocked;
            FocusedUnlocked = focusedUnlocked;
            Weapon = weapon;
        }

        public int TotalDebris { get; }
        public int ClearedDebris { get; private set; }
        public int Scrap { get; private set; }
        public int LaserLevel { get; private set; } = 1;
        public int LaserDamage => LaserLevel;
        public int WeaponDamage => CleanupCombat.Damage(Weapon, LaserLevel);
        public bool PulseUnlocked { get; private set; }
        public bool FocusedUnlocked { get; private set; }
        public CleanupWeapon Weapon { get; private set; }
        public int? NextUpgradeCost => CleanupBalance.NextUpgradeCost(LaserLevel);
        public bool IsComplete => ClearedDebris == TotalDebris;
        public bool CanUpgrade => !IsComplete && NextUpgradeCost is int cost && Scrap >= cost;

        public bool IsUnlocked(CleanupWeapon weapon) => weapon switch
        {
            CleanupWeapon.Laser => true,
            CleanupWeapon.Pulse => PulseUnlocked,
            CleanupWeapon.Focused => FocusedUnlocked,
            _ => false
        };

        public bool CanSelectWeapon(CleanupWeapon weapon)
        {
            int cost = CleanupCombat.UnlockCost(weapon);
            return weapon != Weapon && (IsUnlocked(weapon) || (cost > 0 && Scrap >= cost));
        }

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

        public bool TrySelectWeapon(CleanupWeapon weapon)
        {
            if (!CanSelectWeapon(weapon))
                return false;

            if (!IsUnlocked(weapon))
            {
                Scrap -= CleanupCombat.UnlockCost(weapon);
                if (weapon == CleanupWeapon.Pulse)
                    PulseUnlocked = true;
                else
                    FocusedUnlocked = true;
            }

            Weapon = weapon;
            return true;
        }
    }
}
