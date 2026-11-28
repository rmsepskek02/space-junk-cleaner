using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class CleanupBalance
    {
        public const int Width = 35;
        public const int Height = 47;
        public const int SectorId = 1;
        public const float FlightSpeed = 5f;
        public const float AimTime = 0.28f;
        public const float ShotInterval = 0.66f;
        public const float DepartureTime = 0.2f;
        public static readonly Vector2Int StartCell = new(3, 1);

        // Rows are listed bottom to top. Adjacent clusters mirror this shape.
        private static readonly string[] ClusterRows = { "..LLM", ".MMHM", "MM.H." };
        private static readonly int[] UpgradeCosts = { 15, 30, 60 };

        public enum DebrisKind { Light, Metal, Heavy }

        public static (int Health, int Reward) Stats(DebrisKind kind) => kind switch
        {
            DebrisKind.Light => (1, 3),
            DebrisKind.Metal => (2, 4),
            DebrisKind.Heavy => (5, 8),
            _ => throw new System.ArgumentOutOfRangeException(nameof(kind))
        };

        public static int MaxLaserLevel => UpgradeCosts.Length + 1;

        public static int? NextUpgradeCost(int level) =>
            level < MaxLaserLevel ? UpgradeCosts[level - 1] : null;

        public static void Populate(CleanupGrid grid)
        {
            for (int clusterY = 0; clusterY < 8; clusterY++)
            for (int clusterX = 0; clusterX < 6; clusterX++)
            {
                var origin = new Vector2Int(2 + clusterX * 5, 3 + clusterY * 5);
                for (int y = 0; y < ClusterRows.Length; y++)
                {
                    string row = ClusterRows[y];
                    for (int x = 0; x < row.Length; x++)
                    {
                        int sourceX = (clusterX + clusterY) % 2 == 0 ? x : row.Length - 1 - x;
                        var cell = origin + new Vector2Int(x, y);
                        switch (row[sourceX])
                        {
                            case 'L': grid.Add(cell, DebrisKind.Light); break;
                            case 'M': grid.Add(cell, DebrisKind.Metal); break;
                            case 'H': grid.Add(cell, DebrisKind.Heavy); break;
                        }
                    }
                }
            }
        }
    }
}
