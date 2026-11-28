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
            int ownedWeapons = 0, CleanupWeapon[] auxiliary = null, bool autoDraw = true, int drawSeed = 0)
        {
            Stage = Math.Max(1, stage);
            TotalDebris = stageDebris;
            ClearedDebris = cleared;
            Scrap = Math.Max(0d, scrap);
            Upgrades.Restore(upgradeLevels);
            OwnedWeapons = ownedWeapons;
            if (auxiliary != null)
                Array.Copy(auxiliary, this.auxiliary, this.auxiliary.Length);
            AutoDraw = autoDraw;
            DrawSeed = drawSeed == 0 ? new Random().Next(1, int.MaxValue) : drawSeed;
        }

        public int Stage { get; private set; }
        public StageInfo Info => new(Stage);
        public int TotalDebris { get; private set; }
        public int ClearedDebris { get; private set; }
        public double Scrap { get; private set; }
        public CleanupUpgrades Upgrades { get; } = new();
        private readonly CleanupWeapon[] auxiliary = new CleanupWeapon[CleanupCombat.SlotCount - 1];
        public int OwnedWeapons { get; private set; }
        public bool AutoDraw { get; private set; }
        public int DrawSeed { get; }
        public int DrawCost => CleanupCombat.DrawCost(UnlockedCount);
        public bool CanDraw => DrawCost > 0 && Scrap >= DrawCost;
        public CleanupWeapon WeaponAt(int slot) => slot == 0 ? CleanupWeapon.Laser : auxiliary[slot - 1];
        public int UnlockedCount
        {
            get
            {
                int count = 0;
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    if (IsUnlocked((CleanupWeapon)weapon))
                        count++;
                return count;
            }
        }
        public bool IsStageComplete => ClearedDebris >= TotalDebris;

        public double DamageFor(CleanupWeapon weapon) => CleanupCombat.BaseDamage(weapon) * Upgrades.DamageMultiplier;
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

        public bool IsUnlocked(CleanupWeapon weapon) =>
            weapon == CleanupWeapon.Laser || (OwnedWeapons & (1 << (int)weapon)) != 0;

        public bool IsEquipped(CleanupWeapon weapon) => weapon == CleanupWeapon.Laser ||
            auxiliary[0] == weapon || auxiliary[1] == weapon;

        public bool TryEquip(int slot, CleanupWeapon weapon)
        {
            if (slot < 1 || slot >= CleanupCombat.SlotCount || !IsUnlocked(weapon) || IsEquipped(weapon))
                return false;
            auxiliary[slot - 1] = weapon;
            return true;
        }

        public void ToggleAutoDraw() => AutoDraw = !AutoDraw;

        public CleanupWeapon TryDraw()
        {
            int cost = DrawCost;
            if (cost == 0 || Scrap < cost)
                return CleanupWeapon.Laser;

            int count = UnlockedCount;
            int pick = new Random(DrawSeed ^ (count * 7919)).Next(CleanupCombat.AuxiliaryCount - count);
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
            {
                var weapon = (CleanupWeapon)value;
                if (IsUnlocked(weapon) || pick-- != 0)
                    continue;
                Scrap -= cost;
                OwnedWeapons |= 1 << value;
                for (int slot = 0; slot < auxiliary.Length; slot++)
                {
                    if (auxiliary[slot] != CleanupWeapon.Laser)
                        continue;
                    auxiliary[slot] = weapon;
                    break;
                }
                return weapon;
            }
            return CleanupWeapon.Laser;
        }

        public double AutoDrawAvailable()
        {
            if (!AutoDraw)
                return 0d;
            double oldScrap = Scrap;
            while (CanDraw)
                TryDraw();
            return oldScrap - Scrap;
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
    }
}
