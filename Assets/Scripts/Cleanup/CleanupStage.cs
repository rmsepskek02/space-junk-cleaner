using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 챕터-스테이지 정의와 맵 생성(F6). 스테이지 번호는 1-1을 1로 이어서 센다(2-1은 6).
    /// 같은 번호는 항상 같은 배치가 나오도록 번호로 시드를 정한다.
    /// </summary>
    internal readonly struct StageInfo
    {
        public StageInfo(int index)
        {
            Index = Mathf.Max(1, index);
            Chapter = (Index - 1) / CleanupStage.StagesPerChapter + 1;
            Sub = (Index - 1) % CleanupStage.StagesPerChapter + 1;
            bool boss = Sub == CleanupStage.StagesPerChapter;
            // 보스 스테이지는 잔해 무리 5개(약 50개)와 맵 위쪽 가운데의 3×3칸 보스.
            Clusters = boss ? CleanupStage.BossClusters :
                Mathf.RoundToInt((CleanupStage.BaseDebris + CleanupStage.DebrisStep * (Sub - 1)) / 10f);
            Rows = (Clusters + CleanupStage.Columns - 1) / CleanupStage.Columns;
            Width = CleanupStage.MapWidth;
            BossCenter = new Vector2Int(Width / 2, CleanupStage.FirstRowY + Rows * CleanupStage.RowSpacing + 2);
            Height = boss ? BossCenter.y + 4 : CleanupStage.FirstRowY + Rows * CleanupStage.RowSpacing + 1;
            HealthMultiplier = System.Math.Pow(CleanupStage.HealthGrowth, Index - 1);
            RewardMultiplier = System.Math.Pow(CleanupStage.RewardGrowth, Index - 1);
        }

        public int Index { get; }
        public int Chapter { get; }
        public int Sub { get; }
        public int Clusters { get; }
        public int Rows { get; }
        public int Width { get; }
        public int Height { get; }
        public double HealthMultiplier { get; }
        public double RewardMultiplier { get; }
        /// <summary>보스 가운데 칸. 보스 스테이지에서만 쓴다.</summary>
        public Vector2Int BossCenter { get; }
        public bool IsBossStage => Sub == CleanupStage.StagesPerChapter;
        public string Name => $"{Chapter}-{Sub}";
        public Vector2Int StartCell => new(Width / 2, 1);
    }

    internal static class CleanupStage
    {
        public const int StagesPerChapter = 5;
        public const int BaseDebris = 40;
        public const int DebrisStep = 8;
        public const double HealthGrowth = 1.44;
        public const double RewardGrowth = 1.20;
        public const int Columns = 3;
        public const int BossClusters = 5;
        public const int MapWidth = 17;
        public const int FirstRowY = 4;
        public const int RowSpacing = 6;
        // 배경을 만들 때 쓰는 가장 큰 맵 크기(일반 스테이지 최대 7무리 = 3행, 보스 스테이지 2행 + 보스).
        public const int MaxHeight = FirstRowY + 3 * RowSpacing + 1;
        public const double BossHealthMultiplier = 20d;
        public const double BossRewardMultiplier = 15d;
        public const double FragmentRewardRatio = 0.5d;

        // 한 무리 10개(Light 2, Metal 6, Heavy 2 = 20/60/20%). 아래 행부터 위로 적는다.
        private static readonly string[] ClusterRows = { "..LLM", ".MMHM", "MM.H." };

        public static (double Health, double Reward) Stats(CleanupBalance.DebrisKind kind, StageInfo stage)
        {
            (int health, int reward) = CleanupBalance.Stats(kind);
            return (System.Math.Ceiling(health * stage.HealthMultiplier),
                System.Math.Max(1d, System.Math.Floor(reward * stage.RewardMultiplier)));
        }

        /// <summary>보스 체력·보상. 그 스테이지 Heavy의 20배·15배.</summary>
        public static (double Health, double Reward) BossStats(StageInfo stage)
        {
            (double health, double reward) = Stats(CleanupBalance.DebrisKind.Heavy, stage);
            // 보스 종류마다 같은 강화에서 잡는 시간이 비슷하도록 체력을 맞춘다(보상은 같다).
            return (System.Math.Ceiling(health * BossHealthMultiplier * CleanupBoss.HealthScale(CleanupBoss.Kind(stage))),
                reward * BossRewardMultiplier);
        }

        /// <summary>보스 파편. 그 스테이지 Light·Metal 체력에 보상은 절반(최소 1).</summary>
        public static (double Health, double Reward) FragmentStats(CleanupBalance.DebrisKind kind, StageInfo stage)
        {
            (double health, double reward) = Stats(kind, stage);
            return (health, System.Math.Max(1d, System.Math.Floor(reward * FragmentRewardRatio)));
        }

        public static CleanupGrid Build(int index)
        {
            var stage = new StageInfo(index);
            var grid = new CleanupGrid(stage.Width, stage.Height);
            var random = new System.Random(index * 7919 + 13);
            for (int i = 0; i < stage.Clusters; i++)
            {
                int row = i / Columns;
                int column = i % Columns;
                int inRow = Mathf.Min(Columns, stage.Clusters - row * Columns);
                // 덜 찬 마지막 줄은 가운데로 모은다.
                float shift = (Columns - inRow) * 2.5f;
                var origin = new Vector2Int(
                    1 + column * 5 + Mathf.RoundToInt(shift) + random.Next(0, 2) * (inRow == Columns ? 0 : 1),
                    FirstRowY + row * RowSpacing + random.Next(0, 2));
                bool mirror = (column + row + index) % 2 == 1;
                AddCluster(grid, stage, origin, mirror);
            }
            if (stage.IsBossStage)
            {
                (double health, double reward) = BossStats(stage);
                grid.AddBoss(stage.BossCenter, health, reward);
            }
            return grid;
        }

        private static void AddCluster(CleanupGrid grid, StageInfo stage, Vector2Int origin, bool mirror)
        {
            for (int y = 0; y < ClusterRows.Length; y++)
            {
                string row = ClusterRows[y];
                for (int x = 0; x < row.Length; x++)
                {
                    char symbol = row[mirror ? row.Length - 1 - x : x];
                    CleanupBalance.DebrisKind? kind = symbol switch
                    {
                        'L' => CleanupBalance.DebrisKind.Light,
                        'M' => CleanupBalance.DebrisKind.Metal,
                        'H' => CleanupBalance.DebrisKind.Heavy,
                        _ => null
                    };
                    if (kind is not CleanupBalance.DebrisKind value)
                        continue;
                    var cell = origin + new Vector2Int(x, y);
                    if (cell.x < 0 || cell.x >= stage.Width || grid.ContainsDebris(cell))
                        continue;
                    (double health, double reward) = Stats(value, stage);
                    grid.Add(cell, value, health, reward);
                }
            }
        }
    }
}
