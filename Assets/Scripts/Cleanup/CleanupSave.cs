using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpaceJunkCleaner
{
    [Serializable]
    internal sealed class CleanupSaveData
    {
        public int version;
        public long savedAtUtcMs;
        public Vector2Int cell;
        public Vector2Int[] removed;
        public CleanupWeapon weapon;
        public bool pulseUnlocked;
        public bool focusedUnlocked;
        public int ownedWeapons;
        public CleanupWeapon[] auxiliary;
        public bool autoDraw;
        public int drawSeed;
        // 형식 4. 스테이지 진행과 상한 없는 업그레이드, 큰 수 고철.
        public int stage;
        public double scrapValue;
        public int[] upgrades;
        // 형식 5. 귀환과 영구 연구.
        public int runChips;
        public int chips;
        public int[] research;
        public bool autoUpgradeOn;
        public int bestStage;
        public int returns;
        // 보스 전환과 반복 청소 상태.
        public bool farming;
        public bool upgradedSinceFail;
        public int runCleared;
        // 형식 1~3. 단일 480개 구역 시절 값이며 이행할 때만 읽는다.
        public int sector;
        public int scrap;
        public int laserLevel;
    }

    internal sealed class CleanupSave
    {
        public const int Version = 7;
        private readonly string path;
        private bool loadedBackup;

        public CleanupSave(string directory) => path = Path.Combine(directory, "cleanup-progress.json");

        /// <summary>저장을 읽어 형식 7로 맞춘다. 본 파일이 없거나 깨졌으면 백업을 읽는다.</summary>
        public CleanupSaveData Load()
        {
            CleanupSaveData data = Read(path);
            if (data != null)
                return data;

            data = Read(path + ".bak");
            loadedBackup = data != null;
            return data;
        }

        public bool Write(CleanupRun run, CleanupGrid grid, List<Vector2Int> removed, Vector2Int cell, long savedAt)
        {
            bool restartBoss = run.InBossFight && grid.HasBoss;
            var data = new CleanupSaveData
            {
                version = Version,
                savedAtUtcMs = savedAt,
                cell = restartBoss ? run.Info.StartCell : cell,
                removed = restartBoss ? Array.Empty<Vector2Int>() : SavedRemovals(run, removed),
                ownedWeapons = run.OwnedWeapons,
                auxiliary = new[] { run.WeaponAt(1), run.WeaponAt(2) },
                autoDraw = run.AutoDraw,
                drawSeed = run.DrawSeed,
                stage = run.Stage,
                scrapValue = run.Scrap,
                upgrades = run.Upgrades.Levels,
                runChips = run.RunChips,
                chips = run.Chips,
                research = run.Research.Levels,
                autoUpgradeOn = run.AutoUpgradeOn,
                bestStage = run.BestStage,
                returns = run.Returns,
                farming = run.Farming,
                upgradedSinceFail = run.UpgradedSinceFail,
                runCleared = run.RunCleared
            };

            string pending = path + ".tmp";
            try
            {
                File.WriteAllText(pending, JsonUtility.ToJson(data));
                if (File.Exists(path))
                    File.Replace(pending, path, loadedBackup ? null : path + ".bak");
                else
                    File.Move(pending, path);
                loadedBackup = false;
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                Debug.LogWarning($"Could not save cleanup progress. {error.Message}");
                return false;
            }
        }

        private static Vector2Int[] SavedRemovals(CleanupRun run, List<Vector2Int> removed)
        {
            if (!run.InBossFight)
                return removed.ToArray();

            // 격파한 보스와 원래 잔해는 유지한다. 일시적으로 떨어진 파편은 새 배치에 존재하지 않는다.
            CleanupGrid initial = CleanupStage.Build(run.Stage);
            var seen = new HashSet<Vector2Int>();
            var result = new List<Vector2Int>();
            foreach (Vector2Int coordinate in removed)
                if (initial.ContainsDebris(coordinate) && initial.OriginAt(coordinate) == coordinate &&
                    seen.Add(coordinate))
                    result.Add(coordinate);
            return result.ToArray();
        }

        private static CleanupSaveData Read(string file)
        {
            if (!File.Exists(file))
                return null;

            try
            {
                CleanupSaveData data = JsonUtility.FromJson<CleanupSaveData>(File.ReadAllText(file));
                if (data == null || data.version < 1 || data.version > Version || data.savedAtUtcMs <= 0)
                    return null;

                if (data.version < Version)
                    Migrate(data);
                return IsValid(data) ? data : null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Could not read cleanup progress. {error.Message}");
            }

            return null;
        }

        /// <summary>
        /// 이전 형식 이행. 형식 1~3은 무기 해금·장착과 고철을 옮기고 레이저 레벨 L은 공격력 레벨 L-1로 바꾼다.
        /// 480개 구역 진행은 새 스테이지 구조와 맞지 않아 1-1부터 시작한다. 형식 4는 귀환·연구 칸을 0으로 채운다.
        /// </summary>
        private static void Migrate(CleanupSaveData data)
        {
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

            // 기존 형식은 보스 칸을 일반 스테이지 배치로 저장했을 수 있다.
            var info = new StageInfo(data.stage);
            if (info.IsBossStage && !data.farming)
            {
                data.removed = Array.Empty<Vector2Int>();
                data.cell = info.StartCell;
            }

            data.version = Version;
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


        private static bool IsValid(CleanupSaveData data)
        {
            if (data.stage < 1 || data.scrapValue < 0d || double.IsNaN(data.scrapValue) || double.IsInfinity(data.scrapValue) ||
                data.removed == null || data.upgrades == null || data.upgrades.Length != CleanupUpgrades.Count ||
                data.research == null || data.research.Length != CleanupResearch.Count ||
                data.chips < 0 || data.runChips < 0 || data.returns < 0 || data.bestStage < 1 || data.runCleared < 0 ||
                (data.farming && new StageInfo(data.stage + 1).IsBossStage == false))
                return false;
            foreach (int level in data.upgrades)
                if (level < 0)
                    return false;
            for (int i = 0; i < CleanupResearch.Count; i++)
                if (data.research[i] < 0 || data.research[i] > CleanupResearch.MaxLevel((ResearchKind)i))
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
            CleanupGrid grid = CleanupStage.Build(data.stage);
            var info = new StageInfo(data.stage);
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
