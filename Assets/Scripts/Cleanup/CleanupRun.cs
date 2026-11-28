using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 진행 상태. 회차 상태(스테이지와 청소 수, 고철, 회차 업그레이드, 적립 칩)와
    /// 귀환해도 남는 상태(연구 칩, 연구, 무기 해금·장착, 최고 스테이지, 귀환 횟수)를 가진다.
    /// 피해·발사 간격·조준·이동 속도·고철은 여기서 한 번에 계산한다(무기 기본값 × 업그레이드 × 연구).
    /// </summary>
    internal sealed class CleanupRun
    {
        /// <summary>저장(saved)에서 복원한다. 없으면 새 진행이다. stageDebris는 현재 스테이지의 잔해 수.</summary>
        public CleanupRun(CleanupSaveData saved, int stageDebris)
        {
            Stage = Math.Max(1, saved?.stage ?? 1);
            TotalDebris = stageDebris;
            ClearedDebris = saved?.removed?.Length ?? 0;
            Scrap = Math.Max(0d, saved?.scrapValue ?? 0d);
            Upgrades.Restore(saved?.upgrades);
            OwnedWeapons = saved?.ownedWeapons ?? 0;
            if (saved?.auxiliary != null)
                Array.Copy(saved.auxiliary, auxiliary, auxiliary.Length);
            AutoDraw = saved?.autoDraw ?? true;
            DrawSeed = saved?.drawSeed ?? new Random().Next(1, int.MaxValue);
            Research.Restore(saved?.research);
            Chips = Math.Max(0, saved?.chips ?? 0);
            RunChips = Math.Max(0, saved?.runChips ?? 0);
            AutoUpgradeOn = saved?.autoUpgradeOn ?? false;
            BestStage = Math.Max(Stage, saved?.bestStage ?? 1);
            Returns = Math.Max(0, saved?.returns ?? 0);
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

        public CleanupResearch Research { get; } = new();
        /// <summary>쓸 수 있는 연구 칩.</summary>
        public int Chips { get; private set; }
        /// <summary>이번 회차에 적립해 귀환할 때 받는 칩.</summary>
        public int RunChips { get; private set; }
        public bool AutoUpgradeOn { get; private set; }
        public int BestStage { get; private set; }
        public int Returns { get; private set; }
        public bool CanReturn => RunChips >= CleanupResearch.ReturnThreshold;
        public bool AutoUpgrades => AutoUpgradeOn && Research.HasAutoUpgrade;

        public double DamageFor(CleanupWeapon weapon) => CleanupCombat.BaseDamage(weapon) * Upgrades.DamageMultiplier * Research.DamageMultiplier;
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

        public (double DrawScrap, double UpgradeScrap) SpendAutomatically(bool preparingBossRetry = false)
        {
            double startScrap = Scrap;
            if (preparingBossRetry)
                AutoBuyUpgrades();
            double drawScrap = AutoDrawAvailable();
            if (!preparingBossRetry && AutoUpgrades)
                AutoBuyUpgrades();
            return (drawScrap, startScrap - Scrap - drawScrap);
        }

        private double AutoDrawAvailable()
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
            double gained = Math.Floor(reward * Upgrades.ScrapMultiplier * Research.ScrapMultiplier);
            ClearedDebris++;
            Scrap += gained;
            return gained;
        }

        /// <summary>현재 스테이지를 깼다. 칩을 적립하고 다음 스테이지로 넘어간다. 적립한 칩 수를 돌려준다.</summary>
        public int AdvanceStage(int stageDebris)
        {
            // 한 회차 안에서 스테이지는 앞으로만 나아가므로 넘어갈 때마다 처음 깬 스테이지다.
            // 보스 실패 뒤 반복 청소(3단계)는 이 함수를 거치지 않게 해서 다시 적립하지 않는다.
            int chips = CleanupResearch.ChipsFor(Info);
            RunChips += chips;
            Stage++;
            BestStage = Math.Max(BestStage, Stage);
            TotalDebris = stageDebris;
            ClearedDebris = 0;
            return chips;
        }

        /// <summary>
        /// 기지 귀환. 적립 칩을 지급하고 스테이지·고철·회차 업그레이드를 초기화한다.
        /// 연구 칩, 연구, 무기, 최고 스테이지는 남는다. 받은 칩 수를 돌려준다.
        /// </summary>
        public int Return(int firstStageDebris)
        {
            if (!CanReturn)
                return 0;
            int gained = RunChips;
            Chips += gained;
            RunChips = 0;
            Returns++;
            Stage = 1;
            TotalDebris = firstStageDebris;
            ClearedDebris = 0;
            Scrap = Research.StartScrap;
            Upgrades.Restore(null);
            return gained;
        }

        public bool CanBuyResearch(ResearchKind kind) => !Research.IsMaxed(kind) && Chips >= Research.Cost(kind);

        public bool TryBuyResearch(ResearchKind kind)
        {
            if (!CanBuyResearch(kind))
                return false;
            Chips -= Research.Cost(kind);
            Research.Add(kind);
            if (kind == ResearchKind.AutoUpgrade)
                AutoUpgradeOn = true;
            return true;
        }

        public void ToggleAutoUpgrade()
        {
            if (Research.HasAutoUpgrade)
                AutoUpgradeOn = !AutoUpgradeOn;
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

        /// <summary>자동 구매. 가장 싼 업그레이드부터 보유 고철로 산다.</summary>
        public bool AutoBuyUpgrades()
        {
            double before = Scrap;
            Scrap = Upgrades.BuyCheapestUntilBroke(Scrap);
            return Scrap < before;
        }
    }
}
