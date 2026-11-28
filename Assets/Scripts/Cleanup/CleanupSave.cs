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
        public int sector;
        public int scrap;
        public int laserLevel;
        public long savedAtUtcMs;
        public Vector2Int cell;
        public Vector2Int[] removed;
        public CleanupWeapon weapon;
        public bool pulseUnlocked;
        public bool focusedUnlocked;
    }

    internal sealed class CleanupSave
    {
        private const int Version = 3;
        private readonly string path;
        private bool loadedBackup;

        public CleanupSave(string directory) => path = Path.Combine(directory, "cleanup-progress.json");

        public CleanupSaveData Load(CleanupGrid grid)
        {
            CleanupSaveData data = Read(path, grid);
            if (data != null)
                return data;

            data = Read(path + ".bak", grid);
            loadedBackup = data != null;
            return data;
        }

        public bool Write(CleanupRun run, List<Vector2Int> removed, Vector2Int cell, long savedAt)
        {
            var data = new CleanupSaveData
            {
                version = Version,
                sector = CleanupBalance.SectorId,
                scrap = run.Scrap,
                laserLevel = run.LaserLevel,
                savedAtUtcMs = savedAt,
                cell = cell,
                removed = removed.ToArray(),
                weapon = run.Weapon,
                pulseUnlocked = run.PulseUnlocked,
                focusedUnlocked = run.FocusedUnlocked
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

        private static CleanupSaveData Read(string file, CleanupGrid grid)
        {
            if (!File.Exists(file))
                return null;

            try
            {
                CleanupSaveData data = JsonUtility.FromJson<CleanupSaveData>(File.ReadAllText(file));
                if (data != null && data.version >= 1 && data.version <= Version && data.sector == CleanupBalance.SectorId &&
                    data.scrap >= 0 && data.laserLevel >= 1 && data.laserLevel <= CleanupBalance.MaxLaserLevel &&
                    data.savedAtUtcMs > 0 && data.removed != null &&
                    data.cell.x >= 0 && data.cell.x < CleanupBalance.Width &&
                    data.cell.y >= 0 && data.cell.y < CleanupBalance.Height)
                {
                    if (data.version == 1)
                    {
                        data.weapon = CleanupWeapon.Laser;
                        data.pulseUnlocked = false;
                    }
                    if (data.version < 3)
                        data.focusedUnlocked = false;

                    bool weaponValid = data.weapon switch
                    {
                        CleanupWeapon.Laser => true,
                        CleanupWeapon.Pulse => data.pulseUnlocked,
                        CleanupWeapon.Focused => data.focusedUnlocked,
                        _ => false
                    };
                    if (!weaponValid)
                        return null;

                    var removed = new HashSet<Vector2Int>();
                    foreach (Vector2Int cell in data.removed)
                        if (!grid.ContainsDebris(cell) || !removed.Add(cell))
                            return null;

                    if (!grid.ContainsDebris(data.cell) || removed.Contains(data.cell))
                        return data;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Could not read cleanup progress. {error.Message}");
            }

            return null;
        }
    }
}
