using System;

namespace SpaceJunkCleaner
{
    /// <summary>상자·보관함을 연 결과. 반복 청소에서 게이지만 찼으면 Parts·Chips가 0이고 Charge가 1~3.</summary>
    internal readonly struct SpecialPayout
    {
        public SpecialPayout(bool firstClear, int parts, int chips, int charge)
        {
            FirstClear = firstClear;
            Parts = parts;
            Chips = chips;
            Charge = charge;
        }

        public bool FirstClear { get; }
        public int Parts { get; }
        public int Chips { get; }
        public int Charge { get; }
    }

    /// <summary>
    /// 진행 상태. 회차 상태(스테이지와 청소 수, 고철, 회차 업그레이드, 적립 칩)와
    /// 귀환해도 남는 상태(연구 칩, 연구, 무기 해금·장착, 최고 스테이지, 귀환 횟수)를 가진다.
    /// 피해·발사 간격·조준·이동 속도·고철은 여기서 한 번에 계산한다(무기 기본값 × 업그레이드 × 연구).
    /// </summary>
    internal sealed class CleanupRun
    {
        /// <summary>저장(saved)에서 복원한다. 없으면 새 진행이다. stageDebris는 현재 스테이지의 잔해 수.</summary>
        /// <param name="challenge">보스 도전용 복사본이면 그 도전. 저장하는 진행에는 넣지 않는다.</param>
        public CleanupRun(CleanupSaveData saved, int stageDebris, ChallengeFight challenge = null)
        {
            Challenge = challenge;
            Stage = Math.Max(1, saved?.StageIndex ?? 1);
            LayoutVersion = saved?.layoutVersion ?? CleanupChapter.LatestLayout(CleanupStage.ChapterOf(Stage));
            TotalDebris = stageDebris;
            ClearedDebris = saved?.removed?.Length ?? 0;
            Scrap = Math.Max(0d, saved?.scrapValue ?? 0d);
            Upgrades.Restore(saved?.upgrades);
            OwnedWeapons = saved?.ownedWeapons ?? 0;
            if (saved?.auxiliary != null)
                Array.Copy(saved.auxiliary, auxiliary, auxiliary.Length);
            // 새 진행은 자동 뽑기·합성을 끈 채 시작해 직접 해 본 뒤 말풍선으로 자동 기능을 알린다(12-14 결정).
            AutoDraw = saved?.autoDraw ?? false;
            // 무기 부품과 레벨 보유 수(F7, 형식 7, 형식 9부터 무기 수 × 30레벨, 12-14부터 9종, 12-26부터 12종).
            Parts = Math.Max(0, saved?.parts ?? 0);
            AutoMerge = saved?.autoMerge ?? false;
            DrawCount = Math.Max(0, saved?.drawCount ?? 0);
            // 무기가 늘기 전 배열(무기 수 × 30)은 앞쪽에 그대로 옮기고 새 무기 칸은 0으로 둔다.
            if (saved?.weaponCopies != null && saved.weaponCopies.Length > 0 && saved.weaponCopies.Length <= copies.Length &&
                saved.weaponCopies.Length % CleanupCombat.LevelCount == 0)
                Array.Copy(saved.weaponCopies, copies, saved.weaponCopies.Length);
            else
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    if ((OwnedWeapons & (1 << weapon)) != 0)
                        copies[CopyIndex((CleanupWeapon)weapon, 0)] = 1;
            SyncOwned();
            DrawSeed = saved?.drawSeed ?? new Random().Next(1, int.MaxValue);
            Research.Restore(saved?.research);
            Missions.Restore(saved?.missionStats, saved?.missionClaimed ?? 0, saved?.missionTiers);
            Hints = new CleanupHints(saved?.hintsSeen ?? 0);
            Wardrobe = new CleanupWardrobe(saved?.cosmetics, saved?.devCosmetics, saved?.boughtCosmetics);
            Daily.Restore(saved);
            Daily.FullDayReached = () => Missions.Add(MissionStat.DailyFull);
            Achievements.Restore(saved);
            DebrisCounts.Restore(saved?.debrisCounts);
            Visitors = new CleanupVisitors(DebrisCounts, Wardrobe, saved?.visitorSeconds ?? 0d);
            CrateCharge = Math.Clamp(saved?.crateCharge ?? 0, 0, RepeatChargeSteps - 1);
            ChipCharge = Math.Clamp(saved?.chipCharge ?? 0, 0, RepeatChargeSteps - 1);
            Wallet = new CleanupWallet(saved?.energyCells ?? 0, saved?.cosmeticFragments ?? 0);
            BoostSeconds = Math.Clamp(saved?.boostSeconds ?? 0d, 0d, CleanupPrices.BoosterMaxSeconds);
            Chips = Math.Max(0, saved?.chips ?? 0);
            RunChips = Math.Max(0, saved?.runChips ?? 0);
            AutoUpgradeOn = saved?.autoUpgradeOn ?? false;
            BestStage = Math.Max(Stage, saved?.BestIndex ?? 1);
            JourneyBest = CleanupJourney.IsPatrol(BestStage)
                ? CleanupJourney.JourneyBest(saved.bestStage, saved.bestPatrolStage) : BestStage;
            Collection.Restore(saved?.collection, DebrisCounts, JourneyBest);
            if (!CleanupJourney.IsPatrol(Stage))
                JourneyBest = Math.Max(JourneyBest, Stage);
            Returns = Math.Max(0, saved?.returns ?? 0);
            Farming = saved?.farming ?? false;
            UpgradedSinceFail = saved?.upgradedSinceFail ?? false;
            FailedBossDamage = saved?.failedBossDamage ?? 0d;
            BossFailWaitSeconds = Math.Max(0d, saved?.bossFailWaitSeconds ?? 0d);
            // 형식 5 초기 저장에는 칸이 없다. 지금 스테이지 앞까지는 이미 깬 것으로 본다.
            RunCleared = Math.Max(saved?.RunClearedIndex ?? 0, Farming ? Stage : Stage - 1);
            WarpChapter = Math.Clamp(saved?.warpChapter ?? 0, 0, CleanupJourney.FinalChapter);
            ResetCount = Math.Max(0, saved?.resetCount ?? 0);
            BossPatternsSeen = saved?.bossPatternsSeen ?? 0;
            Presets = new CleanupPresets(saved);
            if (saved != null && saved.bossReturnActive && saved.bossReturn != null && saved.bossReturn.Length == auxiliary.Length)
            {
                bossReturn = new CleanupWeapon[auxiliary.Length];
                for (int i = 0; i < bossReturn.Length; i++)
                    bossReturn[i] = saved.bossReturn[i] >= 0 && saved.bossReturn[i] <= CleanupCombat.AuxiliaryCount
                        ? (CleanupWeapon)saved.bossReturn[i] : CleanupWeapon.Laser;
            }
            SyncBossLoadout();
        }

        /// <summary>첫 만남 설명을 본 보스 패턴(BossKind 비트, 12-15).</summary>
        public int BossPatternsSeen { get; private set; }

        /// <summary>
        /// 지금 보스의 패턴 가운데 처음 만나는 것의 설명을 돌려주고 본 것으로 적는다(설명이 없거나 다 봤으면 null).
        /// 화면으로 보스를 맞을 때만 부른다(오프라인 정산에서는 부르지 않는다).
        /// </summary>
        public string MeetBossPatterns()
        {
            string text = null;
            foreach (BossKind kind in CleanupBoss.Patterns(Info))
            {
                string explain = CleanupBoss.Explain(kind);
                int bit = 1 << (int)kind;
                if (explain == null || (BossPatternsSeen & bit) != 0)
                    continue;
                BossPatternsSeen |= bit;
                text = text == null ? explain : $"{text}\n{explain}";
            }
            return text;
        }

        // ---------- 무기·외형 프리셋(12-15) ----------

        public CleanupPresets Presets { get; }

        // 보스용 프리셋으로 바꾸기 직전 장착. 보스전이 아니면 null.
        private CleanupWeapon[] bossReturn;

        /// <summary>보스용 프리셋으로 바꿔 둔 상태인가(끝나면 직전 장착으로 돌린다).</summary>
        public bool BossLoadoutActive => bossReturn != null;

        /// <summary>저장용 직전 장착(보스용 상태가 아니면 빈 배열).</summary>
        public int[] BossReturnLoadout
        {
            get
            {
                if (bossReturn == null)
                    return Array.Empty<int>();
                var values = new int[bossReturn.Length];
                for (int i = 0; i < values.Length; i++)
                    values[i] = (int)bossReturn[i];
                return values;
            }
        }

        /// <summary>지금 보조 슬롯 장착(복사본).</summary>
        public CleanupWeapon[] Loadout => (CleanupWeapon[])auxiliary.Clone();

        /// <summary>
        /// 보조 슬롯을 한꺼번에 바꾼다. 아직 없는 무기와 앞 칸과 겹치는 무기는 빈 슬롯(레이저 값)으로 둔다.
        /// 바뀐 칸이 있으면 true.
        /// </summary>
        private bool SetLoadout(CleanupWeapon[] loadout)
        {
            bool changed = false;
            for (int i = 0; i < auxiliary.Length; i++)
            {
                CleanupWeapon weapon = loadout != null && i < loadout.Length ? loadout[i] : CleanupWeapon.Laser;
                if (weapon != CleanupWeapon.Laser && (!IsUnlocked(weapon) || Array.IndexOf(loadout, weapon) < i))
                    weapon = CleanupWeapon.Laser;
                changed |= auxiliary[i] != weapon;
                auxiliary[i] = weapon;
            }
            return changed;
        }

        /// <summary>무기 프리셋을 장착한다. 빈 칸이면 false. 보스전 중이면 그 보스전에만 적용된다(끝나면 직전 장착으로).</summary>
        public bool ApplyWeaponPreset(int slot)
        {
            CleanupWeapon[] loadout = Presets.WeaponPreset(slot);
            if (loadout == null)
                return false;
            SetLoadout(loadout);
            return true;
        }

        /// <summary>다른 진행의 장착을 그대로 따른다(보스 도전 중에 무기를 바꿨을 때).</summary>
        public void CopyLoadout(CleanupRun other) => SetLoadout(other.Loadout);

        /// <summary>지금 장착을 무기 프리셋 칸에 덮어쓴다.</summary>
        public bool SaveWeaponPreset(int slot) => Presets.SaveWeapons(slot, auxiliary);

        /// <summary>
        /// 외형 프리셋을 입는다. 가진 외형만 입고 없는 외형·칭호는 그대로 둔다.
        /// 돌려주는 값: 적용했는가, 건너뛴 것이 있는가.
        /// </summary>
        public (bool Applied, bool Skipped) ApplyCosmeticPreset(int slot)
        {
            string[] look = Presets.CosmeticPreset(slot);
            if (look == null)
                return (false, false);
            bool skipped = false;
            for (int kind = 0; kind < CleanupCosmetics.KindCount; kind++)
            {
                CosmeticItem item = CleanupCosmetics.Find(look[kind]);
                if (item == null || (int)item.Kind != kind || !Wardrobe.Owns(item, BestStage))
                {
                    skipped = true;
                    continue;
                }
                Wardrobe.Equip(item, BestStage);
            }
            string title = look[CleanupCosmetics.KindCount];
            if (string.IsNullOrEmpty(title))
                Achievements.SetTitle(null);
            else if (Achievements.HonorOwned(title))
                Achievements.SetTitle(title);
            else
                skipped = true;
            return (true, skipped);
        }

        /// <summary>지금 입은 외형(가진 것만, 없으면 기본)과 칭호를 외형 프리셋 칸에 덮어쓴다.</summary>
        public bool SaveCosmeticPreset(int slot)
        {
            var ids = new string[CleanupCosmetics.KindCount];
            for (int kind = 0; kind < ids.Length; kind++)
                ids[kind] = Wardrobe.Worn((CosmeticKind)kind, BestStage).Id;
            return Presets.SaveCosmetics(slot, ids, Achievements.Title);
        }

        /// <summary>
        /// 보스전(보스 스테이지, 반복 청소 아님)에 들어서면 보스용 프리셋으로 바꾸고, 벗어나면 직전 장착으로 돌린다.
        /// 스테이지가 바뀌는 모든 길(격파·실패·반복 청소·귀환·저장 읽기)에서 부른다. 오프라인 정산도 같은 길을 지난다.
        /// </summary>
        private void SyncBossLoadout()
        {
            if (InBossFight)
            {
                CleanupWeapon[] boss = bossReturn == null ? Presets.BossWeapons : null;
                if (boss == null)
                    return;
                bossReturn = (CleanupWeapon[])auxiliary.Clone();
                SetLoadout(boss);
            }
            else if (bossReturn != null)
            {
                SetLoadout(bossReturn);
                bossReturn = null;
            }
        }

        /// <summary>설정 창 저장 초기화 횟수(12-15). 초기화한 새 진행이 다른 기기의 옛 진행에 덮이지 않게 클라우드 비교에 쓴다.</summary>
        public int ResetCount { get; private set; }

        /// <summary>마지막으로 고른 워프 출발 챕터. 0이면 아직 고르지 않았다(12-15).</summary>
        public int WarpChapter { get; private set; }

        /// <summary>귀환 뒤 고를 수 있는 가장 먼 출발 챕터(워프 연구가 없으면 1).</summary>
        public int MaxWarpChapter => CleanupWarp.MaxChapter(Research, JourneyBest);

        /// <summary>귀환 확인 창의 기본 출발 챕터. 마지막에 고른 값, 처음이거나 넘으면 가장 먼 곳.</summary>
        public int DefaultWarpChapter => WarpChapter <= 0 ? MaxWarpChapter : Math.Min(WarpChapter, MaxWarpChapter);

        /// <summary>chapter에서 출발할 때 건너뛰는 칩과 돌려받는 칩.</summary>
        public (int Missed, int Recovered) WarpChips(int chapter)
        {
            int missed = CleanupWarp.MissedChips(chapter);
            return (missed, CleanupWarp.Recovered(missed, Research.WarpRecovery));
        }

        /// <summary>chapter에서 출발할 때 받는 시작 고철(출격 준비 포함). 고철 분석 연구 배율을 적용한다.</summary>
        public double WarpStartScrap(int chapter) =>
            Research.StartScrap + CleanupWarp.StartScrap(chapter, Research.ScrapMultiplier);

        public int Stage { get; private set; }
        public int LayoutVersion { get; private set; }
        public StageInfo Info => Challenge?.Stage ?? new StageInfo(Stage, LayoutVersion);
        /// <summary>보스 도전(12-26). 원래 진행이면 null.</summary>
        public ChallengeFight Challenge { get; }
        /// <summary>기본 레이저를 쏘지 못하는가(보스 도전의 레이저 고장 조건).</summary>
        public bool LaserOff => Challenge is { Rule: ChallengeRule.LaserOff };
        public int TotalDebris { get; private set; }
        public int ClearedDebris { get; private set; }
        public double Scrap { get; private set; }
        public CleanupUpgrades Upgrades { get; } = new();
        /// <summary>임무 누적 기록과 받은 상태(회차와 관계없이 유지).</summary>
        public CleanupMissions Missions { get; } = new();
        /// <summary>일일·주간 임무(12-14). 기록은 <see cref="Online"/>일 때만 쌓인다.</summary>
        public CleanupDaily Daily { get; } = new();
        /// <summary>업적·무기 숙련과 칭호(12-15).</summary>
        public CleanupAchievements Achievements { get; } = new();

        /// <summary>잔해 도감(12-26).</summary>
        public CleanupCollection Collection { get; } = new();

        /// <summary>치운 잔해의 종류별 개수(12-26, 화면에는 보이지 않음).</summary>
        public CleanupDebrisCounts DebrisCounts { get; } = new();

        /// <summary>떠돌이 손님(12-26).</summary>
        public CleanupVisitors Visitors { get; }

        /// <summary>보조 무기가 잔해를 치웠다(무기 숙련 기록, 오프라인도 센다).</summary>
        public void NoteWeaponClear(CleanupWeapon weapon)
        {
            if (weapon != CleanupWeapon.Laser)
                Missions.Add(CleanupAchievements.WeaponStat(weapon));
        }
        /// <summary>앱을 켜 두고 플레이 중인가. 오프라인 정산 중에는 false라 일일·주간 임무를 세지 않는다.</summary>
        public bool Online { get; set; }
        /// <summary>튜토리얼 말풍선에서 본 안내(저장 형식 11).</summary>
        public CleanupHints Hints { get; }
        /// <summary>외형 장착과 개발용 해금(12-14). 능력치에는 영향이 없다.</summary>
        public CleanupWardrobe Wardrobe { get; }
        /// <summary>에너지 셀과 외형 조각(12-14).</summary>
        public CleanupWallet Wallet { get; }

        /// <summary>
        /// 출격 부스터 남은 시간(초). 남아 있으면 고철 ×CleanupPrices.BoosterScrap.
        /// 온라인은 프레임마다, 오프라인 정산은 계산한 시간만큼 줄인다(같은 실제 시간 기준).
        /// </summary>
        public double BoostSeconds { get; private set; }
        public bool Boosted => BoostSeconds > 0d;

        public void ConsumeBoost(double seconds)
        {
            if (seconds > 0d && BoostSeconds > 0d)
                BoostSeconds = Math.Max(0d, BoostSeconds - seconds);
        }

        /// <summary>부스터 시간을 더한다. 상한을 넘으면 false(아무것도 바꾸지 않음).</summary>
        public bool AddBoost(double seconds)
        {
            if (seconds <= 0d || BoostSeconds + seconds > CleanupPrices.BoosterMaxSeconds + 1e-6)
                return false;
            BoostSeconds += seconds;
            return true;
        }

        /// <summary>
        /// "고철 N분치". 지금 스테이지 잔해를 모두 치운 고철(일반 잔해 기준, 고철 배율 포함)을
        /// 한 스테이지 예상 시간(CleanupPrices.StageSecondsEstimate)으로 나눠 분 단위로 환산한다. 일일 상자·편의 상품이 쓴다.
        /// </summary>
        public double ScrapForMinutes(double minutes)
        {
            if (minutes <= 0d)
                return 0d;
            double stageScrap = Math.Max(1, TotalDebris) * CleanupStage.Stats(CleanupBalance.DebrisKind.Metal, Info).Reward *
                Upgrades.ScrapMultiplier * Research.ScrapMultiplier;
            return Math.Floor(stageScrap * minutes * 60d / CleanupPrices.StageSecondsEstimate);
        }

        /// <summary>보상으로 고철을 더한다(청소 수·임무 기록에는 넣지 않는다).</summary>
        public void GrantScrap(double amount)
        {
            if (amount > 0d && !double.IsInfinity(amount))
                Scrap += amount;
        }

        /// <summary>이번 회차 적립 칩을 더한다(일일·주간 상자, 추가 보상). 귀환할 때 연구 칩으로 받는다.</summary>
        public void GrantRunChips(int amount)
        {
            if (amount > 0)
                RunChips = (int)Math.Min(int.MaxValue, (long)RunChips + amount);
        }

        /// <summary>온라인일 때만 일일·주간 기록을 더한다.</summary>
        private void NoteDaily(DailyStat stat, int amount = 1)
        {
            if (Online)
                Daily.Add(stat, amount);
        }

        /// <summary>임무 보상을 더한다(임무 창에서 받을 때만).</summary>
        public void GrantMissionReward(MissionReward reward, int amount)
        {
            if (amount <= 0)
                return;
            if (reward == MissionReward.Chips)
                Chips += amount;
            else
                Parts += amount;
        }

        /// <summary>연료통이 터졌다(임무 기록).</summary>
        public void NoteExplosion()
        {
            Missions.Add(MissionStat.Explosions);
            NoteDaily(DailyStat.Explosions);
        }
        private readonly CleanupWeapon[] auxiliary = new CleanupWeapon[CleanupCombat.SlotCount - 1];
        public int OwnedWeapons { get; private set; }
        public bool AutoDraw { get; private set; }
        public int DrawSeed { get; }
        public int DrawCost => CleanupCombat.DrawCost(UnlockedCount);
        public bool CanDraw => Parts >= DrawCost;

        // 무기 부품(F7). 그 회차에서 처음 깬 스테이지에서 챕터 비례로 얻고 귀환해도 남는다. 무기 뽑기에만 쓴다.
        public int Parts { get; private set; }
        public bool AutoMerge { get; private set; }
        /// <summary>지금까지 뽑은 횟수. 복제 뽑기 결과를 저장마다 같게 정하는 데 쓴다.</summary>
        public int DrawCount { get; private set; }
        // 보조 무기 종류(1~9) × 레벨(Lv.1~30, 코드에서는 0부터) 보유 수.
        private readonly int[] copies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
        public int[] WeaponCopies => (int[])copies.Clone();

        private static int CopyIndex(CleanupWeapon weapon, int level) =>
            ((int)weapon - 1) * CleanupCombat.LevelCount + level;

        public int Copies(CleanupWeapon weapon, int level) =>
            weapon == CleanupWeapon.Laser ? 0 : copies[CopyIndex(weapon, level)];

        /// <summary>그 무기의 가장 높은 레벨(0 = Lv.1). 기본 레이저와 미보유 무기는 0.</summary>
        public int LevelOf(CleanupWeapon weapon)
        {
            if (weapon == CleanupWeapon.Laser)
                return 0;
            for (int level = CleanupCombat.LevelCount - 1; level > 0; level--)
                if (copies[CopyIndex(weapon, level)] > 0)
                    return level;
            return 0;
        }

        /// <summary>그 무기의 특성 단계(Lv.3·6·9에서 하나씩).</summary>
        public int TraitTier(CleanupWeapon weapon)
        {
            if (weapon == CleanupWeapon.Laser)
                return 0;
            // 레벨 특성(0~3)에, Lv.9(3단계) 이상이면 특성 연구 단계(0~2)를 더해 4·5단계가 된다(12-15).
            int tier = CleanupCombat.TraitTier(LevelOf(weapon));
            return tier >= CleanupResearch.TraitResearchFromTier ? tier + Research.TraitResearch(weapon) : tier;
        }

        /// <summary>특성 연구를 살 수 있을 만큼 무기가 자랐는가(Lv.9 이상).</summary>
        public bool TraitResearchReady(CleanupWeapon weapon) =>
            weapon != CleanupWeapon.Laser && CleanupCombat.TraitTier(LevelOf(weapon)) >= CleanupResearch.TraitResearchFromTier;

        /// <summary>지금 합칠 수 있는 쌍의 수.</summary>
        public int MergeableCount
        {
            get
            {
                int count = 0;
                for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    for (int level = 0; level < CleanupCombat.LevelCount - 1; level++)
                        count += copies[CopyIndex((CleanupWeapon)weapon, level)] / 2;
                return count;
            }
        }

        private void SyncOwned()
        {
            for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
            {
                bool owned = false;
                for (int level = 0; level < CleanupCombat.LevelCount; level++)
                    owned |= copies[CopyIndex((CleanupWeapon)weapon, level)] > 0;
                if (owned)
                    OwnedWeapons |= 1 << weapon;
            }
        }

        public void ToggleAutoMerge() => AutoMerge = !AutoMerge;

        /// <summary>같은 무기·같은 레벨 두 개를 다음 레벨 하나로 합친다. 낮은 레벨부터 되는 만큼. 합친 횟수를 돌려준다.</summary>
        public int MergeAll()
        {
            int merged = 0;
            for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
            {
                for (int level = 0; level < CleanupCombat.LevelCount - 1; level++)
                {
                    int index = CopyIndex((CleanupWeapon)weapon, level);
                    while (copies[index] >= 2)
                    {
                        copies[index] -= 2;
                        copies[index + 1]++;
                        merged++;
                        Missions.Add(MissionStat.Merges);
                    }
                }
            }
            return merged;
        }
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
        /// <summary>
        /// 여행(순찰 제외) 최고 스테이지. 여정을 마치면 FinalStage + 1. 순찰 기록이 있어도 뒤에 늘어난 챕터는 직접 깨야 오른다.
        /// </summary>
        public int JourneyBest { get; private set; }
        public int Returns { get; private set; }
        public bool CanReturn => RunChips >= CleanupResearch.ReturnThreshold;
        /// <summary>보스에 실패해 그 챕터의 N-1~N-4를 반복 청소하는 중.</summary>
        public bool Farming { get; private set; }
        /// <summary>마지막 보스 실패 뒤 업그레이드를 하나라도 샀으면 true. 반복 스테이지를 깨면 재도전한다.</summary>
        public bool UpgradedSinceFail { get; private set; }
        public double FailedBossDamage { get; private set; }
        /// <summary>마지막 보스 실패 뒤 반복 청소로 지난 게임 시간(초). 온라인·오프라인 모두 같은 값에 누적한다.</summary>
        public double BossFailWaitSeconds { get; private set; }
        public const double BossRetryWaitFallbackSeconds = 30d * 60d;

        // 피해가 10% 이상 올랐거나 실패 뒤 30분이 지나면 재도전한다. 이전 저장에는 기준 피해가 없어
        // 다음 실패까지 기존 강화 여부와 같은 시간 폴백으로 판정한다.
        public bool CanRetryBoss => BossFailWaitSeconds >= BossRetryWaitFallbackSeconds - 1e-9d
            || (FailedBossDamage > 0d
                ? BossDamagePerSecond(Presets.BossWeapons ?? auxiliary) / FailedBossDamage >= 1.10d - 1e-12d
                : UpgradedSinceFail);

        /// <summary>반복 청소 중 지난 게임 시간을 재도전 대기에 누적한다. 분할 정산에서도 구간 합이 같아 결과가 같다.</summary>
        public void AdvanceBossRetryWait(double seconds)
        {
            if (Farming && seconds > 0d)
                BossFailWaitSeconds += seconds;
        }

        private double BossDamagePerSecond(CleanupWeapon[] loadout)
        {
            double damage = DamageFor(CleanupWeapon.Laser) / ShotInterval(CleanupWeapon.Laser);
            for (int slot = 0; slot < loadout.Length; slot++)
            {
                CleanupWeapon weapon = loadout[slot];
                if (weapon != CleanupWeapon.Laser && IsUnlocked(weapon) && Array.IndexOf(loadout, weapon) == slot)
                    damage += DamageFor(weapon) / ShotInterval(weapon);
            }
            return damage;
        }
        /// <summary>이번 회차에 처음 깬 가장 높은 스테이지. 이 번호 이하를 다시 깨도 칩을 주지 않는다.</summary>
        public int RunCleared { get; private set; }
        /// <summary>이번 회차에 도달한 가장 높은 스테이지. 보스 실패 뒤 반복 청소로 내려가도 줄지 않는다(AND-T06).</summary>
        public int RunReached => Math.Max(Stage, RunCleared + 1);
        /// <summary>보스와 싸우는 중(보스 스테이지이고 반복 청소가 아님).</summary>
        public bool InBossFight => Info.IsBossStage && !Farming;
        /// <summary>현재 챕터의 첫 스테이지 번호(N-1). 보스 실패 뒤 반복 청소를 여기서 시작한다.</summary>
        public int ChapterStart => (Info.Chapter - 1) * CleanupStage.StagesPerChapter + 1;
        /// <summary>반복 청소 중 보스 바로 앞 스테이지(N-4)에 있다. 여기를 깨면 재도전하거나 N-1로 돌아간다.</summary>
        public bool AtBossGate => Farming && Info.Sub == CleanupStage.StagesPerChapter - 1;
        public bool AutoUpgrades => AutoUpgradeOn && Research.HasAutoUpgrade;

        /// <summary>최종 피해 = 기본 피해 × 1.2^(레벨 − 1) × (1 + 공격력 레벨) × 영구 공격력.</summary>
        public double DamageFor(CleanupWeapon weapon) => CleanupCombat.BaseDamage(weapon) *
            CleanupCombat.LevelMultiplier(LevelOf(weapon)) * Upgrades.DamageMultiplier * Research.DamageMultiplier *
            Research.WeaponMultiplier(weapon);
        public float ShotInterval(CleanupWeapon weapon) => (float)(CleanupCombat.ShotInterval(weapon) / Upgrades.SpeedDivisor);
        public float AimTime => (float)(CleanupBalance.AimTime / Upgrades.SpeedDivisor);
        public float FlightSpeed => (float)(CleanupBalance.FlightSpeed * Upgrades.MoveMultiplier * Research.MoveMultiplier);

        /// <summary>
        /// 이번 발사가 치명타인가(12-14). 발사마다 오르는 번호와 뽑기 시드로 정한 난수라 온라인·오프라인이 같은 규칙이다.
        /// 번호는 저장하지 않아 다시 켜면 처음부터 센다.
        /// </summary>
        public bool RollCritical()
        {
            double chance = Research.CriticalChance;
            if (chance <= 0d)
                return false;
            return Roll(++shotCount) < chance;
        }

        /// <summary>
        /// 낙뢰 폭풍이 고를 후보 번호(0부터 count 미만). 치명타와 같은 방식의 난수라 온라인·오프라인이 같은 규칙이다.
        /// 치명타 순서를 바꾸지 않도록 번호를 따로 센다.
        /// </summary>
        public int RollStorm(int count) => Math.Min(count - 1, (int)(Roll(StormRollOffset + ++stormCount) * count));

        private const long StormRollOffset = 1L << 28;
        private long stormCount;

        /// <summary>뽑기 시드·스테이지·번호로 정한 0 이상 1 미만의 난수.</summary>
        private double Roll(long number)
        {
            unchecked
            {
                uint x = (uint)(DrawSeed * 2654435761u) ^ (uint)(number * 40503u + Stage * 2246822519u);
                x ^= x >> 15;
                x *= 2246822519u;
                x ^= x >> 13;
                x *= 3266489917u;
                x ^= x >> 16;
                return x / 4294967296d;
            }
        }

        private long shotCount;

        /// <summary>그 연구가 지금 보이는가(진행에 따라 단계적으로 열림, 12-14).</summary>
        public bool ResearchUnlocked(ResearchKind kind) => kind switch
        {
            _ when CleanupResearch.IsMastery(kind) => IsUnlocked(CleanupResearch.MasteryWeapon(kind)),
            _ when CleanupResearch.IsTrait(kind) => TraitResearchReady(CleanupResearch.TraitWeapon(kind)),
            ResearchKind.PartsWorkshop => DrawCount > 0,
            ResearchKind.ChipAmplifier => Returns > 0,
            ResearchKind.SpecialDebris => BestStage >= CleanupStage.CrateFromStage,
            ResearchKind.Thruster => BestStage > CleanupStage.StagesPerChapter,
            ResearchKind.Critical or ResearchKind.Warp => CleanupStage.ChapterOf(BestStage) >= CleanupJourney.FirstDestinationChapter,
            ResearchKind.WarpRecord => Research.Level(ResearchKind.Warp) > 0,
            // 목적지 약점(12-15): 그 패턴 보스를 처음 만난 뒤(보스 스테이지에 이른 뒤).
            _ when CleanupResearch.IsPatternWeakness(kind) => CleanupBoss.FirstChapter(CleanupResearch.WeaknessPattern(kind)) is int chapter
                && chapter > 0 && JourneyBest >= chapter * CleanupStage.StagesPerChapter,
            _ => true
        };

        /// <summary>연구 탭에 줄을 보여 주는가. 특성 연구는 무기를 가졌으면 Lv.9 전에도 잠긴 줄로 보인다(12-15).</summary>
        public bool ResearchVisible(ResearchKind kind) => CleanupResearch.IsTrait(kind)
            ? IsUnlocked(CleanupResearch.TraitWeapon(kind))
            : ResearchUnlocked(kind);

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

        /// <summary>
        /// 무기 부품으로 뽑는다(12-14 개정). 가진 무기가 3종이 될 때까지는 부품 1개로 반드시 새 무기를,
        /// 그 뒤로는 부품 5개로 25% 확률로 아직 없는 무기, 75% 확률로 가진 무기의 Lv.1 복제를 얻는다(각각 같은 확률).
        /// 새 무기는 빈 보조 슬롯이 있으면 바로 장착한다. 결과는 뽑기 시드와 뽑은 횟수로 정해져 저장을 다시 읽어도 같다.
        /// 합성은 SpendAutomatically나 MergeAll이 한다. 뽑은 무기를 돌려주며, 뽑지 못했으면 기본 레이저.
        /// </summary>
        public CleanupWeapon TryDraw()
        {
            int cost = DrawCost;
            if (Parts < cost)
                return CleanupWeapon.Laser;

            int count = UnlockedCount;
            var random = new Random(DrawSeed ^ (DrawCount * 104729 + 31));
            bool fresh = random.NextDouble() < CleanupCombat.NewWeaponOdds(count);
            int pick = random.Next(fresh ? CleanupCombat.AuxiliaryCount - count : count);
            CleanupWeapon drawn = CleanupWeapon.Laser;
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
            {
                var weapon = (CleanupWeapon)value;
                if (IsUnlocked(weapon) == fresh || pick-- != 0)
                    continue;
                drawn = weapon;
                break;
            }
            if (drawn == CleanupWeapon.Laser)
                return drawn;

            if (fresh)
            {
                OwnedWeapons |= 1 << (int)drawn;
                for (int slot = 0; slot < auxiliary.Length; slot++)
                {
                    if (auxiliary[slot] != CleanupWeapon.Laser)
                        continue;
                    auxiliary[slot] = drawn;
                    break;
                }
            }
            Parts -= cost;
            DrawCount++;
            copies[CopyIndex(drawn, 0)]++;
            return drawn;
        }

        /// <summary>지금 뽑기에서 그 무기가 나올 확률(0~1). 무기 탭 확률 표시에 쓴다.</summary>
        public double DrawOdds(CleanupWeapon weapon) =>
            weapon == CleanupWeapon.Laser ? 0d : CleanupCombat.DrawOdds(UnlockedCount, IsUnlocked(weapon));

        /// <summary>
        /// 자동 소비. 고철은 업그레이드(자동 강화 장치가 켜져 있거나 보스 재도전 준비일 때), 무기 부품은 자동 뽑기에 쓴다.
        /// 두 재화가 나뉘어 있어 서로 순서를 다투지 않는다. 뽑은 수, 강화에 쓴 고철, 합친 수를 돌려준다.
        /// </summary>
        public (int Draws, double UpgradeScrap, int Merges) SpendAutomatically(bool preparingBossRetry = false)
        {
            double startScrap = Scrap;
            if (preparingBossRetry || AutoUpgrades)
                AutoBuyUpgrades();
            int draws = 0;
            int merges = 0;
            if (AutoDraw)
            {
                while (CanDraw && TryDraw() != CleanupWeapon.Laser)
                    draws++;
            }
            if (AutoMerge)
                merges += MergeAll();
            return (draws, startScrap - Scrap, merges);
        }

        /// <summary>잔해 하나의 보상을 고철 획득 배율과 함께 지급하고, 실제로 받은 고철을 돌려준다.</summary>
        /// <summary>이번 실행에서 보급 상자로 얻은 부품 수(저장하지 않는다). 오프라인 복귀 요약에 더한다.</summary>
        public int CrateParts { get; private set; }
        /// <summary>이번 실행에서 데이터 칩 보관함으로 얻은 적립 칩(저장하지 않는다). 오프라인 복귀 요약에 더한다.</summary>
        public int CrateChips { get; private set; }
        /// <summary>반복 청소에서 연 상자·보관함 게이지(0~3). 4번이면 부품 1개·칩을 준다. 저장한다.</summary>
        public int CrateCharge { get; private set; }
        public int ChipCharge { get; private set; }
        /// <summary>반복 청소 게이지가 차는 횟수(임시 값 4, 특수 잔해 연구로 줄어든다).</summary>
        public const int RepeatChargeSteps = 4;

        /// <summary>보급 상자를 열었다. 그 회차에서 처음 깨는 스테이지면 부품 +1(true), 다시 깨는 스테이지면 false.</summary>
        public bool OpenCrate() => OpenSpecial(DebrisSpecial.Crate).FirstClear;

        /// <summary>
        /// 보급 상자(부품)나 데이터 칩 보관함(적립 칩, 지금 챕터 칩 수)을 열었다. 처음 깨는 스테이지면 바로 준다.
        /// 반복 청소면 게이지가 1/4씩 차고 다 차면 같은 양을 준다(12-14). 운이 없어 온라인·오프라인 결과가 같다.
        /// </summary>
        public SpecialPayout OpenSpecial(DebrisSpecial special)
        {
            Missions.Add(MissionStat.Crates);
            NoteDaily(DailyStat.Crates);
            bool chip = special == DebrisSpecial.DataChip;
            bool first = !Farming && Stage > RunCleared;
            int charge = 0;
            if (!first)
            {
                int steps = Research.RepeatChargeSteps;
                if (chip)
                    charge = ChipCharge = (ChipCharge + 1) % steps;
                else
                    charge = CrateCharge = (CrateCharge + 1) % steps;
                if (charge != 0)
                    return new SpecialPayout(false, 0, 0, charge);
            }
            if (chip)
            {
                int chips = Math.Max(1, Info.RewardChapter);
                GrantRunChips(chips);
                CrateChips += chips;
                return new SpecialPayout(first, 0, chips, 0);
            }
            Parts++;
            CrateParts++;
            return new SpecialPayout(first, 1, 0, 0);
        }

        /// <summary>오프라인 2배로 부품을 더 준다.</summary>
        public void GrantParts(int amount)
        {
            if (amount > 0)
                Parts = (int)Math.Min(int.MaxValue, (long)Parts + amount);
        }

        public void SetScrapAfterOfflineBonus(double savedScrap) => Scrap = savedScrap;

        /// <summary>
        /// 이 실행에서 잔해 청소로 번 고철의 누적(저장하지 않음). 오프라인 정산 전후 차이로 번 고철을 센다.
        /// 보유 고철이 매우 크면 보유량 차이로는 작은 증가분이 double 정밀도에 묻혀 0이 된다(AND-T20).
        /// </summary>
        public double CreditedScrap { get; private set; }

        public double CreditCleanup(double reward)
        {
            double gained = Math.Floor(reward * Upgrades.ScrapMultiplier * Research.ScrapMultiplier *
                (Boosted ? CleanupPrices.BoosterScrap : 1d));
            ClearedDebris++;
            Missions.Add(MissionStat.Debris);
            NoteDaily(DailyStat.Debris);
            Scrap += gained;
            CreditedScrap += gained;
            return gained;
        }

        /// <summary>현재 스테이지를 깼다. 처음 깬 스테이지면 칩을 적립하고 다음 스테이지로 넘어간다. 적립한 칩 수를 돌려준다.</summary>
        public int AdvanceStage(int stageDebris)
        {
            if (Info.IsBossStage)
            {
                // 보스 스테이지를 깼다 = 보스 격파(임무 기록, 보스 종류별).
                Missions.Add(MissionStat.BossKills);
                DebrisCounts.NoteBoss(Info.Chapter);
                NoteDaily(DailyStat.BossKills);
                if (CleanupJourney.IsPatrol(Stage))
                    Missions.Add(MissionStat.PatrolBossKills);
                if (Info.Boss == null)
                    Missions.Add(CleanupBoss.Kind(Info) switch
                    {
                        BossKind.Station => MissionStat.StationKills,
                        BossKind.Cargo => MissionStat.CargoKills,
                        _ => MissionStat.SatelliteKills
                    });
            }
            int chips = 0;
            if (Stage > RunCleared)
            {
                // 연구 칩과 무기 부품은 그 회차에서 처음 깬 스테이지에서만 같은 챕터 비례로 받는다(F2·F7).
                chips = CleanupResearch.ChipsFor(Info);
                RunChips += chips;
                Parts += (int)Math.Floor(chips * Research.PartsMultiplier);
                RunCleared = Stage;
            }
            NoteDaily(DailyStat.Stages);
            Farming = false;
            EnterStage(Stage + 1);
            int bestBefore = BestStage;
            BestStage = Math.Max(BestStage, Stage);
            // 순찰을 이어 가는 동안에는 여행 기록이 오르지 않는다(늘어난 챕터는 다음 귀환 뒤에 지난다).
            if (Stage <= CleanupJourney.FinalStage + 1)
                JourneyBest = Math.Max(JourneyBest, Stage);
            // 순찰 바퀴를 처음 완주하면 2바퀴 완주부터 칩(이번 회차)·부품을 더 준다. 1바퀴 완주 보상은 오라 외형이다.
            foreach (int lap in CleanupJourney.LapsCompleted(bestBefore, BestStage))
                if (lap >= 2)
                {
                    RunChips += CleanupJourney.LapBonusChips;
                    Parts += CleanupJourney.LapBonusParts;
                    chips += CleanupJourney.LapBonusChips;
                }
            TotalDebris = stageDebris;
            ClearedDebris = 0;
            SyncBossLoadout();
            return chips;
        }

        /// <summary>
        /// 기지 귀환. 적립 칩을 지급하고 스테이지·고철·회차 업그레이드를 초기화한다.
        /// 연구 칩, 연구, 무기, 최고 스테이지는 남는다. 받은 칩 수를 돌려준다.
        /// </summary>
        public int Return(int firstStageDebris, int chapter = 1)
        {
            if (!CanReturn)
                return 0;
            // 워프(12-15): 고른 챕터 1스테이지에서 출발한다. 건너뛴 스테이지는 임무·업적·기록에 세지 않고,
            // 칩·부품은 좌표 기록 장치 비율만큼만 이번 회차에 넣는다. 출발 고철은 건너뛴 스테이지 고철의 80%.
            chapter = Math.Clamp(chapter, 1, MaxWarpChapter);
            double startScrap = WarpStartScrap(chapter);
            int gained = (int)Math.Min(int.MaxValue, Math.Floor(RunChips * Research.ReturnMultiplier));
            Chips = (int)Math.Min(int.MaxValue, (long)Chips + gained);
            RunChips = 0;
            Returns++;
            int start = CleanupWarp.StartStage(chapter);
            EnterStage(start);
            TotalDebris = firstStageDebris;
            ClearedDebris = 0;
            Scrap = startScrap;
            Upgrades.Restore(null);
            Farming = false;
            UpgradedSinceFail = false;
            FailedBossDamage = 0d;
            BossFailWaitSeconds = 0d;
            RunCleared = start - 1;
            if (chapter > 1)
            {
                GrantRunChips(WarpChips(chapter).Recovered);
                GrantParts(CleanupWarp.Recovered(CleanupWarp.MissedParts(chapter, Research.PartsMultiplier), Research.WarpRecovery));
            }
            if (Research.Level(ResearchKind.Warp) > 0)
                WarpChapter = chapter;
            SyncBossLoadout();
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

        /// <summary>보스 도전 실패. 챕터 첫 스테이지(farmDebris개)부터 보스 앞까지 반복 청소한다.</summary>
        public void FailBoss(int farmDebris)
        {
            FailedBossDamage = BossDamagePerSecond(auxiliary);
            BossFailWaitSeconds = 0d;
            EnterStage(ChapterStart);
            Farming = true;
            UpgradedSinceFail = false;
            TotalDebris = farmDebris;
            ClearedDebris = 0;
            SyncBossLoadout();
        }

        /// <summary>반복 청소 중 보스 앞이 아닌 스테이지를 깼다. 다음 스테이지로 가되 반복 청소는 이어진다(칩·부품 없음).</summary>
        public void ContinueFarm(int nextDebris)
        {
            EnterStage(Stage + 1);
            TotalDebris = nextDebris;
            ClearedDebris = 0;
            SyncBossLoadout();
        }

        /// <summary>보스 앞 스테이지를 깼지만 실패 때보다 보스 피해 증가가 부족해 챕터 첫 스테이지부터 다시 청소한다.</summary>
        public void RepeatFarm(int farmDebris)
        {
            EnterStage(ChapterStart);
            TotalDebris = farmDebris;
            ClearedDebris = 0;
            SyncBossLoadout();
        }

        private void EnterStage(int index)
        {
            Stage = index;
            LayoutVersion = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(Stage));
        }

        public bool CanBuyResearch(ResearchKind kind) => ResearchUnlocked(kind) && !Research.IsMaxed(kind) && Chips >= Research.Cost(kind);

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
            Missions.Add(MissionStat.Upgrades, count);
            NoteDaily(DailyStat.Upgrades, count);
            if (Farming)
                UpgradedSinceFail = true;
            return count;
        }

        /// <summary>자동 구매. 가장 싼 업그레이드부터 보유 고철로 산다.</summary>
        public bool AutoBuyUpgrades()
        {
            double before = Scrap;
            int levelsBefore = Upgrades.TotalLevels;
            Scrap = Upgrades.BuyCheapestUntilBroke(Scrap);
            bool bought = Scrap < before;
            int levelsAfter = Upgrades.TotalLevels;
            Missions.Add(MissionStat.Upgrades, levelsAfter - levelsBefore);
            NoteDaily(DailyStat.Upgrades, levelsAfter - levelsBefore);
            if (bought && Farming)
                UpgradedSinceFail = true;
            return bought;
        }
    }
}
