using System;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 개발 빌드 QA 패널의 저장 데이터 고치기(12-14). 지금 진행을 저장 데이터로 받아 고친 뒤 다시 읽는다.
    /// 출시 빌드에는 패널을 여는 길이 없다(<see cref="Enabled"/>).
    /// </summary>
    internal static class CleanupQa
    {
        /// <summary>QA 패널을 쓸 수 있는 빌드인가(에디터·개발 빌드). 테스트가 바꿔 볼 수 있다.</summary>
        public static bool? EnabledOverride;
        public static bool Enabled => EnabledOverride ?? UnityEngine.Debug.isDebugBuild;

        /// <summary>스테이지 이동 버튼. 지구 주변 1-1, 달부터 마지막 여행 챕터까지 첫 스테이지, 순찰 1·2바퀴 첫 스테이지.</summary>
        public static int[] Destinations()
        {
            int count = CleanupJourney.FinalChapter - CleanupJourney.FirstDestinationChapter + 1;
            var stages = new int[count + 3];
            stages[0] = 1;
            for (int i = 0; i < count; i++)
                stages[i + 1] = (CleanupJourney.FirstDestinationChapter + i - 1) * CleanupStage.StagesPerChapter + 1;
            stages[count + 1] = CleanupJourney.FinalStage + 1;
            stages[count + 2] = CleanupJourney.FinalStage + CleanupJourney.PatrolLapStages + 1;
            return stages;
        }

        public static string DestinationName(int stage)
        {
            if (stage == 1)
                return CleanupJourney.HomeName;
            if (CleanupJourney.IsPatrol(stage))
                return $"순찰 {CleanupJourney.PatrolLap(stage)}바퀴";
            return new StageInfo(stage).ChapterName ?? $"챕터 {CleanupStage.ChapterOf(stage)}";
        }

        /// <summary>지금 챕터 보스 스테이지(N-5).</summary>
        public static int BossOf(int stage) => CleanupStage.ChapterOf(stage) * CleanupStage.StagesPerChapter;

        /// <summary>그 스테이지 처음부터 시작한다. 최고 기록은 줄지 않고, 반복 청소는 끈다.</summary>
        public static void JumpTo(CleanupSaveData data, int stage)
        {
            stage = Math.Max(1, stage);
            data.StageIndex = stage;
            // 순찰 기록이 있는 저장에서 새 여행 챕터로 가도 그 챕터까지만 간 것으로 적는다.
            int patrol = Math.Max(data.bestPatrolStage, CleanupJourney.PatrolStep(stage));
            data.bestStage = Math.Max(CleanupJourney.JourneyBest(data.bestStage, data.bestPatrolStage), Math.Min(stage, CleanupJourney.FinalStage + 1));
            data.bestPatrolStage = patrol;
            data.layoutVersion = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(stage));
            data.RunClearedIndex = stage - 1;
            data.farming = false;
            data.upgradedSinceFail = false;
            data.failedBossDamage = 0d;
            data.bossFailWaitSeconds = 0d;
            data.removed = Array.Empty<UnityEngine.Vector2Int>();
            data.cell = new StageInfo(stage, data.layoutVersion).StartCell;
        }

        /// <summary>
        /// 지금 챕터 보스를 레이저만으로 약 20발에 부술 피해 배율로 공격력 강화·영구 공격력 연구를 올린다.
        /// 공격 속도·이동 속도는 30레벨보다 낮으면 30으로 맞춘다. 이미 더 강하면 낮추지 않는다.
        /// </summary>
        public static void Strengthen(CleanupSaveData data)
        {
            double health = CleanupStage.BossStats(new StageInfo(BossOf(data.StageIndex))).Health;
            double needed = health / 20d / CleanupCombat.BaseDamage(CleanupWeapon.Laser);
            data.upgrades = Copy(data.upgrades, CleanupUpgrades.Count);
            data.research = Copy(data.research, CleanupResearch.Count);
            int power = data.research[(int)ResearchKind.Power];
            while (needed / Math.Pow(1.25d, power) > 1e9d)
                power++;
            int attack = (int)Math.Ceiling(needed / Math.Pow(1.25d, power)) - 1;
            data.research[(int)ResearchKind.Power] = power;
            data.upgrades[(int)UpgradeKind.Attack] = Math.Max(data.upgrades[(int)UpgradeKind.Attack], attack);
            data.upgrades[(int)UpgradeKind.AttackSpeed] = Math.Max(data.upgrades[(int)UpgradeKind.AttackSpeed], 30);
            data.upgrades[(int)UpgradeKind.MoveSpeed] = Math.Max(data.upgrades[(int)UpgradeKind.MoveSpeed], 30);
        }

        /// <summary>
        /// 보조 무기 9종을 모두 갖게 하고 Lv.8 두 개씩 넣는다. 합성하면 Lv.9가 되어 특성 연구 알림과 연구 줄을 볼 수 있다(12-15).
        /// </summary>
        public static void WeaponsBeforeLevelNine(CleanupSaveData data)
        {
            data.weaponCopies = Copy(data.weaponCopies, CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount);
            const int lv8 = 7; // 레벨은 0부터라 Lv.8이 7, Lv.9(특성 3단계)가 8.
            for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
            {
                int index = (weapon - 1) * CleanupCombat.LevelCount + lv8;
                data.weaponCopies[index] = Math.Max(data.weaponCopies[index], 2);
                data.ownedWeapons |= 1 << weapon;
            }
        }

        public static void AddResources(CleanupSaveData data, double scrapFactor, int parts, int chips)
        {
            data.scrapValue = Math.Max(data.scrapValue, 1000d) * scrapFactor;
            data.parts += parts;
            data.chips += chips;
        }

        /// <summary>저장 시각을 hours시간 전으로 돌린다. 다시 읽으면 그만큼 오프라인 정산을 한다.</summary>
        public static void Rewind(CleanupSaveData data, long now, double hours) =>
            data.savedAtUtcMs = now - (long)(hours * 3_600_000d);

        public static void ResetHints(CleanupSaveData data) => data.hintsSeen = 0;

        private static int[] Copy(int[] source, int length)
        {
            var copy = new int[Math.Max(length, source?.Length ?? 0)];
            if (source != null)
                Array.Copy(source, copy, source.Length);
            return copy;
        }
    }
}
