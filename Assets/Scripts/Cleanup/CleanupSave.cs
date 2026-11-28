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
        // 형식 4. 스테이지 진행과 상한 없는 업그레이드, 큰 수 고철.
        public int stage;
        public double scrapValue;
        public int[] upgrades;
        // 형식 1~3. 단일 480개 구역 시절 값이며 이행할 때만 읽는다.
        public int sector;
        public int scrap;
        public int laserLevel;
    }

    internal sealed class CleanupSave
    {
        public const int Version = 4;
        private readonly string path;
        private bool loadedBackup;

        public CleanupSave(string directory) => path = Path.Combine(directory, "cleanup-progress.json");

        /// <summary>저장을 읽어 형식 4로 맞춘다. 본 파일이 없거나 깨졌으면 백업을 읽는다.</summary>
        public CleanupSaveData Load()
        {
            CleanupSaveData data = Read(path);
            if (data != null)
                return data;

            data = Read(path + ".bak");
            loadedBackup = data != null;
            return data;
        }

        public bool Write(CleanupRun run, List<Vector2Int> removed, Vector2Int cell, long savedAt)
        {
            var data = new CleanupSaveData
            {
                version = Version,
                savedAtUtcMs = savedAt,
                cell = cell,
                removed = removed.ToArray(),
                weapon = run.Weapon,
                pulseUnlocked = run.PulseUnlocked,
                focusedUnlocked = run.FocusedUnlocked,
                stage = run.Stage,
                scrapValue = run.Scrap,
                upgrades = run.Upgrades.Levels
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
        /// 형식 1~3 이행. 무기 해금·장착과 고철을 옮기고 레이저 레벨 L은 공격력 레벨 L-1로 바꾼다.
        /// 480개 구역 진행은 새 스테이지 구조와 맞지 않아 1-1부터 시작한다.
        /// </summary>
        private static void Migrate(CleanupSaveData data)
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
            data.version = Version;
        }

        private static bool IsValid(CleanupSaveData data)
        {
            if (data.stage < 1 || data.scrapValue < 0d || double.IsNaN(data.scrapValue) || double.IsInfinity(data.scrapValue) ||
                data.removed == null || data.upgrades == null || data.upgrades.Length != CleanupUpgrades.Count)
                return false;
            foreach (int level in data.upgrades)
                if (level < 0)
                    return false;

            bool weaponValid = data.weapon switch
            {
                CleanupWeapon.Laser => true,
                CleanupWeapon.Pulse => data.pulseUnlocked,
                CleanupWeapon.Focused => data.focusedUnlocked,
                _ => false
            };
            if (!weaponValid)
                return false;

            // 저장한 스테이지 배치를 다시 만들어 제거 좌표와 로봇 칸이 맞는지 확인한다.
            CleanupGrid grid = CleanupStage.Build(data.stage);
            var info = new StageInfo(data.stage);
            if (data.cell.x < 0 || data.cell.x >= info.Width || data.cell.y < 0 || data.cell.y >= info.Height)
                return false;
            var removed = new HashSet<Vector2Int>();
            foreach (Vector2Int cell in data.removed)
                if (!grid.ContainsDebris(cell) || !removed.Add(cell))
                    return false;
            return !grid.ContainsDebris(data.cell) || removed.Contains(data.cell);
        }
    }
}
