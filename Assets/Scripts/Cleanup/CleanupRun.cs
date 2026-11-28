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
            PulseUnlocked = saved?.pulseUnlocked ?? false;
            FocusedUnlocked = saved?.focusedUnlocked ?? false;
            Weapon = saved?.weapon ?? CleanupWeapon.Laser;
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
        public bool PulseUnlocked { get; private set; }
        public bool FocusedUnlocked { get; private set; }
        public CleanupWeapon Weapon { get; private set; }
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

        public double WeaponDamage => CleanupCombat.BaseDamage(Weapon) * Upgrades.DamageMultiplier * Research.DamageMultiplier;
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

        /// <summary>자동 구매. 가장 싼 업그레이드부터 고철이 떨어질 때까지 산다. 하나라도 샀으면 true.</summary>
        public bool AutoBuyUpgrades()
        {
            double before = Scrap;
            Scrap = Upgrades.BuyCheapestUntilBroke(Scrap);
            return Scrap < before;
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
