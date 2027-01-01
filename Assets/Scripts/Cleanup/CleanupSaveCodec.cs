using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>로컬·클라우드에서 공유하는 JSON 저장 형식, 이전 형식 이행과 유효성 검사.</summary>
    internal static class CleanupSaveCodec
    {
        internal const int Version = 13;

        internal static string Encode(CleanupSaveData data) => JsonUtility.ToJson(data);

        internal static CleanupSaveData Decode(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            CleanupSaveData data = JsonUtility.FromJson<CleanupSaveData>(json);
            if (data == null || data.version < 1 || data.version > Version || data.savedAtUtcMs <= 0)
                return null;
            if (data.version < Version)
                Migrate(data);
            PadResearch(data);
            PadWeapons(data);
            return IsValid(data) ? data : null;
        }

        /// <summary>
        /// 이전 형식 이행. 형식 1~3은 무기 해금·장착과 고철을 옮기고 레이저 레벨 L은 공격력 레벨 L-1로 바꾼다.
        /// 480개 구역 진행은 새 스테이지 구조와 맞지 않아 1-1부터 시작한다. 형식 4는 귀환·연구 칸을 0으로 채운다.
        /// </summary>
        private static void Migrate(CleanupSaveData data)
        {
            if (data.version <= 9)
                MigrateToTen(data);
            // 형식 10 → 11. 튜토리얼 말풍선 도입. 진행 상태로 이미 지난 안내는 본 것으로 채운다.
            if (data.version == 10)
            {
                data.hintsSeen = CleanupHints.FromProgress(data);
                data.version = 11;
            }
            if (data.version == 11)
            {
                data.failedBossDamage = 0d;
                data.bossFailWaitSeconds = 0d;
                data.version = 12;
            }
            // 형식 12 → 13. 이어진 번호 하나로 적던 여행과 순찰을 나눈다.
            if (data.version == 12)
            {
                (data.stage, data.patrolStage) = SplitLaunch(data.stage);
                (data.bestStage, data.bestPatrolStage) = SplitLaunch(data.bestStage);
                (data.runCleared, data.runPatrolCleared) = SplitLaunch(data.runCleared);
                data.version = 13;
            }
        }

        // 형식 12까지는 13-5 다음(66)부터 순찰이었다. 지금 여정 길이와 상관없이 그 기준으로 나눈다.
        private static (int Journey, int Patrol) SplitLaunch(int stage) => stage > CleanupJourney.LaunchFinalStage
            ? (CleanupJourney.LaunchFinalStage, stage - CleanupJourney.LaunchFinalStage) : (stage, 0);

        private static void MigrateToTen(CleanupSaveData data)
        {
            if (data.version == 9)
            {
                data.layoutVersion = 0;
                data.version = 10;
                return;
            }
            if (data.version < 4)
                MigrateSector(data);

            // F1의 시험용 v5와 연구의 v5는 서로 다른 필드로 구분한다.
            if (data.research == null || data.research.Length == 0)
            {
                data.research = new int[CleanupResearch.Count];
                data.bestStage = Math.Max(1, data.stage);
            }

            if (data.auxiliary == null || data.auxiliary.Length == 0)
            {
                data.ownedWeapons = (data.pulseUnlocked ? 1 << (int)CleanupWeapon.Pulse : 0) |
                    (data.focusedUnlocked ? 1 << (int)CleanupWeapon.Focused : 0);
                data.auxiliary = new[] { data.weapon, CleanupWeapon.Laser };
                data.autoDraw = true;
                data.drawSeed = new System.Random().Next(1, int.MaxValue);
            }

            bool hasWeaponInventory = data.weaponCopies != null && data.weaponCopies.Length > 0;
            // 작업 브랜치의 형식 7만 보스 배치 기준으로 저장했다.
            if (data.version < 7 || hasWeaponInventory)
            {
                var info = new StageInfo(data.stage);
                if (info.IsBossStage && !data.farming)
                {
                    data.removed = Array.Empty<Vector2Int>();
                    data.cell = info.StartCell;
                }
            }

            // 부품 도입 전의 해금 무기는 D 등급 하나씩으로 옮긴다.
            if (!hasWeaponInventory)
            {
                data.weaponCopies = new int[LegacyAuxiliaryCount * LegacyGrades];
                for (int weapon = 1; weapon <= LegacyAuxiliaryCount; weapon++)
                    if ((data.ownedWeapons & (1 << weapon)) != 0)
                        data.weaponCopies[(weapon - 1) * LegacyGrades] = 1;
                data.autoMerge = true;
                data.parts = 0;
                data.drawCount = 0;
            }

            // 형식 9(영구 레벨제): 무기마다 D/C/B/A/S 보유 수 다섯 칸을 Lv.1~5 보유 수로 그대로 옮기고 나머지 레벨은 0.
            if (data.weaponCopies.Length == LegacyAuxiliaryCount * LegacyGrades)
            {
                int[] levels = new int[LegacyAuxiliaryCount * CleanupCombat.LevelCount];
                for (int weapon = 0; weapon < LegacyAuxiliaryCount; weapon++)
                    for (int grade = 0; grade < LegacyGrades; grade++)
                        levels[weapon * CleanupCombat.LevelCount + grade] = data.weaponCopies[weapon * LegacyGrades + grade];
                data.weaponCopies = levels;
            }

            data.layoutVersion = 0;
            data.version = 10;
        }

        /// <summary>형식 8까지의 등급 수(D~S).</summary>
        private const int LegacyGrades = 5;

        /// <summary>12-14 전 보조 무기 수(펄스~커터). 형식 8 이하 등급 배열은 이 수로 읽는다.</summary>
        private const int LegacyAuxiliaryCount = 5;

        /// <summary>
        /// 보조 무기가 늘어(12-14, 5 → 9종) 이전 저장의 레벨 보유 수 배열이 짧으면 새 무기 칸을 0으로 채운다.
        /// 배열은 무기 순서 × 30레벨이라 뒤에 붙이면 된다. 형식 11은 출시 전이라 형식 번호는 올리지 않는다.
        /// </summary>
        private static void PadWeapons(CleanupSaveData data)
        {
            int full = CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount;
            if (data.weaponCopies == null || data.weaponCopies.Length >= full ||
                data.weaponCopies.Length % CleanupCombat.LevelCount != 0)
                return;
            int[] padded = new int[full];
            Array.Copy(data.weaponCopies, padded, data.weaponCopies.Length);
            data.weaponCopies = padded;
        }

        /// <summary>
        /// 연구가 늘어(11-29, 5 → 10종) 이전 저장의 연구 배열이 짧으면 새 연구를 0으로 채운다.
        /// 저장 형식 번호는 올리지 않는다(형식 9는 보조 무기 영구 레벨제에 쓸 예정). 배열 순서는 ResearchKind 값 순서다.
        /// </summary>
        private static void PadResearch(CleanupSaveData data)
        {
            if (data.research == null || data.research.Length >= CleanupResearch.Count)
                return;
            int[] padded = new int[CleanupResearch.Count];
            Array.Copy(data.research, padded, data.research.Length);
            data.research = padded;
        }

        private static void MigrateSector(CleanupSaveData data)
        {
            if (data.version == 1)
            {
                data.weapon = CleanupWeapon.Laser;
                data.pulseUnlocked = false;
            }
            if (data.version < 3)
                data.focusedUnlocked = false;

            data.stage = 1;
            data.scrapValue = Math.Max(0, data.scrap);
            data.upgrades = new int[CleanupUpgrades.Count];
            data.upgrades[(int)UpgradeKind.Attack] = Mathf.Clamp(data.laserLevel - 1, 0, 3);
            data.removed = Array.Empty<Vector2Int>();
            data.cell = new StageInfo(1).StartCell;
        }


        /// <summary>
        /// 여행 스테이지는 마지막 보스까지이고, 순찰 단계는 여행을 마친 뒤에만 있다. 여정이 짧던 버전에서 순찰에 들어간 저장은
        /// 그 버전의 마지막 스테이지(13-5 이상)로 적혀 있다. last는 적을 수 있는 가장 큰 여행 값.
        /// </summary>
        private static bool ValidPatrol(int journey, int patrol, int last) => patrol == 0
            ? journey <= CleanupJourney.FinalStage
            : patrol > 0 && journey >= CleanupJourney.LaunchFinalStage && journey <= last;

        private static bool IsValid(CleanupSaveData data)
        {
            if (data.stage < 1 || data.scrapValue < 0d || double.IsNaN(data.scrapValue) || double.IsInfinity(data.scrapValue) ||
                data.removed == null || data.upgrades == null || data.upgrades.Length != CleanupUpgrades.Count ||
                data.research == null || data.research.Length != CleanupResearch.Count ||
                data.chips < 0 || data.runChips < 0 || data.returns < 0 || data.bestStage < 1 || data.runCleared < 0 ||
                !ValidPatrol(data.stage, data.patrolStage, CleanupJourney.FinalStage) ||
                !ValidPatrol(data.bestStage, data.bestPatrolStage, CleanupJourney.FinalStage + 1) ||
                !ValidPatrol(data.runCleared, data.runPatrolCleared, CleanupJourney.FinalStage) ||
                (data.farming && new StageInfo(data.StageIndex).IsBossStage))
                return false;
            foreach (int level in data.upgrades)
                if (level < 0)
                    return false;
            for (int i = 0; i < CleanupResearch.Count; i++)
                if (data.research[i] < 0 || data.research[i] > CleanupResearch.MaxLevel((ResearchKind)i))
                    return false;

            if (data.weaponCopies == null || data.weaponCopies.Length != CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount ||
                data.parts < 0 || data.drawCount < 0 || data.energyCells < 0 || data.cosmeticFragments < 0 ||
                double.IsNaN(data.boostSeconds) || data.boostSeconds < 0d)
                return false;
            foreach (int count in data.weaponCopies)
                if (count < 0)
                    return false;
            if ((data.ownedWeapons & ~CleanupCombat.AllAuxiliary) != 0 || data.drawSeed <= 0 ||
                data.auxiliary == null || data.auxiliary.Length != CleanupCombat.SlotCount - 1)
                return false;
            if (data.auxiliary[0] != CleanupWeapon.Laser && data.auxiliary[0] == data.auxiliary[1])
                return false;
            foreach (CleanupWeapon weapon in data.auxiliary)
                if (weapon < CleanupWeapon.Laser || (int)weapon > CleanupCombat.AuxiliaryCount ||
                    (weapon != CleanupWeapon.Laser && (data.ownedWeapons & (1 << (int)weapon)) == 0))
                    return false;

            // 저장한 스테이지 배치를 다시 만들어 제거 좌표와 로봇 칸이 맞는지 확인한다.
            var info = new StageInfo(data.StageIndex, data.layoutVersion);
            if (data.layoutVersion < 0 ||
                (data.layoutVersion > 0 && !CleanupChapter.Find(info.Chapter, data.layoutVersion)))
                return false;
            CleanupGrid grid = CleanupStage.Build(data.StageIndex, data.layoutVersion);
            if (data.cell.x < 0 || data.cell.x >= info.Width || data.cell.y < 0 || data.cell.y >= info.Height)
                return false;
            var removed = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in data.removed)
                if (!grid.ContainsDebris(cell) || grid.OriginAt(cell) != cell || !removed.Add(cell))
                    return false;
            return !grid.ContainsDebris(data.cell) || removed.Contains(grid.OriginAt(data.cell));
        }
    }
}
