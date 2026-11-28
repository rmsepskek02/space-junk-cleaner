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
            Farming = saved?.farming ?? false;
            UpgradedSinceFail = saved?.upgradedSinceFail ?? false;
            // 형식 5 초기 저장에는 칸이 없다. 지금 스테이지 앞까지는 이미 깬 것으로 본다.
            RunCleared = Math.Max(saved?.runCleared ?? 0, Farming ? Stage : Stage - 1);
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
        /// <summary>보스에 실패해 직전 스테이지를 반복 청소하는 중.</summary>
        public bool Farming { get; private set; }
        /// <summary>마지막 보스 실패 뒤 업그레이드를 하나라도 샀으면 true. 반복 스테이지를 깨면 재도전한다.</summary>
        public bool UpgradedSinceFail { get; private set; }
        /// <summary>이번 회차에 처음 깬 가장 높은 스테이지. 이 번호 이하를 다시 깨도 칩을 주지 않는다.</summary>
        public int RunCleared { get; private set; }
        /// <summary>보스와 싸우는 중(보스 스테이지이고 반복 청소가 아님).</summary>
        public bool InBossFight => Info.IsBossStage && !Farming;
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

        public (double DrawScrap, double UpgradeScrap) SpendAutomatically(bool preparingBossRetry = false,
            bool forceUpgrade = false)
        {
            if (preparingBossRetry)
            {
                double before = Scrap;
                AutoBuyUpgrades();
                double upgradeScrap = before - Scrap;
                return (AutoDrawAvailable(), upgradeScrap);
            }

            double drawScrap = AutoDrawAvailable();
            double afterDraw = Scrap;
            if (AutoUpgrades || forceUpgrade)
                AutoBuyUpgrades();
            return (drawScrap, afterDraw - Scrap);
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

        /// <summary>현재 스테이지를 깼다. 처음 깬 스테이지면 칩을 적립하고 다음 스테이지로 넘어간다. 적립한 칩 수를 돌려준다.</summary>
        public int AdvanceStage(int stageDebris)
        {
            int chips = 0;
            if (Stage > RunCleared)
            {
                chips = CleanupResearch.ChipsFor(Info);
                RunChips += chips;
                RunCleared = Stage;
            }
            Farming = false;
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
            Farming = false;
            UpgradedSinceFail = false;
            RunCleared = 0;
            return gained;
        }

        /// <summary>같은 스테이지를 처음부터 다시 시작한다(보스전 도중 저장·복귀).</summary>
        public void RestartStage(int stageDebris)
        {
            TotalDebris = stageDebris;
            ClearedDebris = 0;
        }

        /// <summary>보스 파편이 떨어져 이 스테이지에서 치울 잔해가 늘었다.</summary>
        public void AddDebris(int count) => TotalDebris += count;

        /// <summary>보스 도전 실패. 직전 스테이지(farmDebris개)를 반복 청소한다.</summary>
        public void FailBoss(int farmDebris)
        {
            Stage = Math.Max(1, Stage - 1);
            Farming = true;
            UpgradedSinceFail = false;
            TotalDebris = farmDebris;
            ClearedDebris = 0;
        }

        /// <summary>반복 스테이지를 깼지만 실패 뒤 업그레이드가 없어 같은 스테이지를 다시 청소한다.</summary>
        public void RepeatFarm(int farmDebris)
        {
            TotalDebris = farmDebris;
            ClearedDebris = 0;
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
            if (Farming)
                UpgradedSinceFail = true;
            return count;
        }

        /// <summary>자동 구매. 가장 싼 업그레이드부터 보유 고철로 산다.</summary>
        public bool AutoBuyUpgrades()
        {
            double before = Scrap;
            Scrap = Upgrades.BuyCheapestUntilBroke(Scrap);
            bool bought = Scrap < before;
            if (bought && Farming)
                UpgradedSinceFail = true;
            return bought;
        }
    }
}
