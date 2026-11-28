using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 회차 상태. 현재 스테이지와 그 스테이지의 청소 수, 고철, 회차 업그레이드, 무기 해금·장착을 가진다.
    /// 피해·발사 간격·조준·이동 속도는 여기서 한 번에 계산한다(무기 기본값 × 업그레이드).
    /// </summary>
    internal sealed class CleanupRun
    {
        public CleanupRun(int stage, int stageDebris, int cleared = 0, double scrap = 0d, int[] upgradeLevels = null,
            bool pulseUnlocked = false, CleanupWeapon weapon = CleanupWeapon.Laser, bool focusedUnlocked = false)
        {
            Stage = Math.Max(1, stage);
            TotalDebris = stageDebris;
            ClearedDebris = cleared;
            Scrap = Math.Max(0d, scrap);
            Upgrades.Restore(upgradeLevels);
            PulseUnlocked = pulseUnlocked;
            FocusedUnlocked = focusedUnlocked;
            Weapon = weapon;
        }

        public int Stage { get; private set; }
        public StageInfo Info => new(Stage);
        public int TotalDebris { get; private set; }
        public int ClearedDebris { get; private set; }
        public double Scrap { get; private set; }
        public CleanupUpgrades Upgrades { get; } = new();
        public bool PulseUnlocked { get; private set; }
        public bool FocusedUnlocked { get; private set; }
        public CleanupWeapon Weapon { get; private set; }
        public bool IsStageComplete => ClearedDebris >= TotalDebris;

        public double WeaponDamage => CleanupCombat.BaseDamage(Weapon) * Upgrades.DamageMultiplier;
        public float ShotInterval(CleanupWeapon weapon) => (float)(CleanupCombat.ShotInterval(weapon) / Upgrades.SpeedDivisor);
        public float AimTime => (float)(CleanupBalance.AimTime / Upgrades.SpeedDivisor);
        public float FlightSpeed => (float)(CleanupBalance.FlightSpeed * Upgrades.MoveMultiplier);

        /// <summary>기본 레이저 색 단계(1~4). 공격력 레벨 10·25·50에서 오른다.</summary>
        public int LaserTier
        {
            get
            {
                int level = Upgrades.Level(UpgradeKind.Attack);
                return level >= 50 ? 4 : level >= 25 ? 3 : level >= 10 ? 2 : 1;
            }
        }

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

        /// <summary>잔해 하나의 보상을 고철 획득 배율과 함께 지급하고, 실제로 받은 고철을 돌려준다.</summary>
        public double CreditCleanup(double reward)
        {
            double gained = Math.Floor(reward * Upgrades.ScrapMultiplier);
            ClearedDebris++;
            Scrap += gained;
            return gained;
        }

        public void AdvanceStage(int stageDebris)
        {
            Stage++;
            TotalDebris = stageDebris;
            ClearedDebris = 0;
        }

        /// <summary>count 레벨을 산다. count가 0 이하이면 살 수 있는 만큼(최대) 산다. 산 레벨 수를 돌려준다.</summary>
        public int TryBuyUpgrade(UpgradeKind kind, int count)
        {
            if (count <= 0)
                count = Upgrades.Affordable(kind, Scrap);
            if (count <= 0)
                return 0;
            double cost = Upgrades.Cost(kind, count);
            if (cost > Scrap)
                return 0;
            Scrap -= cost;
            Upgrades.Add(kind, count);
            return count;
        }

        /// <summary>오프라인 자동 구매. 가장 싼 업그레이드부터 고철이 떨어질 때까지 산다.</summary>
        public void AutoBuyUpgrades() => Scrap = Upgrades.BuyCheapestUntilBroke(Scrap);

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
