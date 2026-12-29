using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 챕터-스테이지 정의와 맵 생성(F6). 스테이지 번호는 1-1을 1로 이어서 센다(2-1은 6).
    /// 같은 번호는 항상 같은 배치가 나오도록 번호로 시드를 정한다.
    /// </summary>
    internal readonly struct StageInfo
    {
        /// <param name="level">난이도 번호를 바꿀 때만 준다(보스 도전). 없으면 스테이지 번호로 정한다.</param>
        public StageInfo(int index, int? layoutVersion = null, int? level = null)
        {
            Index = Mathf.Max(1, index);
            Chapter = CleanupStage.ChapterOf(Index);
            Sub = (Index - 1) % CleanupStage.StagesPerChapter + 1;
            LayoutVersion = layoutVersion ?? CleanupChapter.LatestLayout(Chapter);
            CleanupChapter chapter = CleanupChapter.Find(Chapter, LayoutVersion);
            ChapterName = chapter ? chapter.DisplayName : null;
            ShortName = chapter ? chapter.ShortName : null;
            ChapterStage definition = chapter ? chapter.StageAt(Sub) : null;
            Definition = definition;
            // 태양계 순찰 2바퀴부터는 보스만 정해진 회전으로 다른 목적지 보스가 나온다(배경·배치는 구역 그대로).
            ChapterBoss bossData = definition?.boss;
            if (definition != null && CleanupJourney.RotatesBoss(Index))
            {
                int source = CleanupJourney.BossChapter(Index);
                CleanupChapter other = CleanupChapter.Find(source, CleanupChapter.LatestLayout(source));
                bossData = other ? other.StageAt(CleanupStage.StagesPerChapter)?.boss ?? bossData : bossData;
            }
            bossDefinition = bossData;
            int firstRow = Mathf.Max(2, definition?.debris?.firstRow ?? CleanupStage.FirstRowY);
            int rowSpacing = Mathf.Max(4, definition?.debris?.rowSpacing ?? CleanupStage.RowSpacing);
            bool boss = Sub == CleanupStage.StagesPerChapter;
            // 보스 스테이지는 잔해 무리 5개(약 50개)와 맵 위쪽 가운데의 3×3칸 보스.
            Clusters = boss ? CleanupStage.BossClusters :
                Mathf.RoundToInt((CleanupStage.BaseDebris + CleanupStage.DebrisStep * (Sub - 1)) / 10f);
            Rows = (Clusters + CleanupStage.Columns - 1) / CleanupStage.Columns;
            Width = CleanupStage.MapWidth;
            BossCenter = new Vector2Int(Width / 2, firstRow + Rows * rowSpacing + 2);
            Height = boss ? BossCenter.y + 4 : firstRow + Rows * rowSpacing + 1;
            Level = level ?? CleanupJourney.Level(Index);
            HealthMultiplier = System.Math.Pow(CleanupStage.HealthGrowth, Level - 1);
            RewardMultiplier = System.Math.Pow(CleanupStage.RewardGrowth, Level - 1);
        }

        public int Index { get; }
        /// <summary>난이도 번호(여행은 Index와 같고 순찰은 13-5 다음부터 센다).</summary>
        public int Level { get; }
        /// <summary>칩 보상에 쓰는 챕터 번호. 순찰은 난이도 번호로 센다.</summary>
        public int RewardChapter => CleanupStage.ChapterOf(Level);
        public int LayoutVersion { get; }
        public string ChapterName { get; }
        /// <summary>화면 위 줄에 쓰는 이름. 긴 이름만 줄여 쓴다.</summary>
        public string ShortName { get; }
        public ChapterStage Definition { get; }
        private DebrisLayout Layout => Definition?.debris;
        public int FirstRow => Layout == null ? CleanupStage.FirstRowY : Mathf.Max(2, Layout.firstRow);
        public int RowSpacing => Layout == null ? CleanupStage.RowSpacing : Mathf.Max(4, Layout.rowSpacing);
        private readonly ChapterBoss bossDefinition;
        public ChapterBoss Boss =>
            IsBossStage && !string.IsNullOrEmpty(bossDefinition?.displayName) ? bossDefinition : null;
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
        /// <summary>HUD 스테이지 이름. 태양계 순찰은 해왕성 이후 누적 단계로 센다(예. 순찰 37).</summary>
        public string Name => CleanupJourney.IsPatrol(Index) ? $"순찰 {CleanupJourney.PatrolStep(Index)}" : $"{Chapter}-{Sub}";
        /// <summary>이 챕터 첫 스테이지의 이름(보스 실패 뒤 되돌아가는 곳).</summary>
        public string ChapterStartName => CleanupJourney.IsPatrol(Index)
            ? $"순찰 {CleanupJourney.PatrolStep(Index) - Sub + 1}"
            : $"{Chapter}-1";
        public Vector2Int StartCell => new(Width / 2, 1);
    }

    internal static class CleanupStage
    {
        public const int StagesPerChapter = 5;
        public const int BaseDebris = 40;
        public const int DebrisStep = 8;
        public static double HealthGrowth => CleanupTuning.HealthGrowth;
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
            return (System.Math.Ceiling(health * BossHealthMultiplier * CleanupBoss.HealthScale(stage)),
                reward * BossRewardMultiplier);
        }

        /// <summary>보스 파편. 그 스테이지 Light·Metal 체력에 보상은 절반(최소 1).</summary>
        public static (double Health, double Reward) FragmentStats(CleanupBalance.DebrisKind kind, StageInfo stage)
        {
            (double health, double reward) = Stats(kind, stage);
            return (health, System.Math.Max(1d, System.Math.Floor(reward * FragmentRewardRatio)));
        }

        public static int ChapterOf(int index) => (Mathf.Max(1, index) - 1) / StagesPerChapter + 1;

        public static CleanupGrid Build(int index, int? layoutVersion = null)
        {
            var stage = new StageInfo(index, layoutVersion);
            var grid = new CleanupGrid(stage.Width, stage.Height);
            var random = new System.Random(stage.Level * 7919 + 13);
            for (int i = 0; i < stage.Clusters; i++)
            {
                int row = i / Columns;
                int column = i % Columns;
                int inRow = Mathf.Min(Columns, stage.Clusters - row * Columns);
                // 덜 찬 마지막 줄은 가운데로 모은다.
                float shift = (Columns - inRow) * 2.5f;
                var origin = new Vector2Int(
                    1 + column * 5 + Mathf.RoundToInt(shift) + random.Next(0, 2) * (inRow == Columns ? 0 : 1),
                    stage.FirstRow + row * stage.RowSpacing + random.Next(0, 2));
                bool mirror = (column + row + stage.Level) % 2 == 1;
                AddCluster(grid, stage, origin, mirror, random);
            }
            AddSpecials(grid, stage, stage.Level);
            if (stage.IsBossStage)
            {
                (double health, double reward) = BossStats(stage);
                grid.AddBoss(stage.BossCenter, health, reward);
                // 쌍둥이 보스(아로코트)는 처음부터 두 덩어리다. 체력과 보상은 반씩.
                if (stage.Boss is { pattern: BossKind.Twin })
                    grid.Split(health / 2d, out _, out _);
            }
            return grid;
        }

        /// <summary>연료통이 나오기 시작하는 스테이지(1-2)와 보급 상자가 나오기 시작하는 스테이지(1-3).</summary>
        public const int FuelFromStage = 2;
        public const int CrateFromStage = 3;
        /// <summary>연료통 폭발 피해(그 스테이지 대형 잔해 체력 대비).</summary>
        public const double FuelBlastRatio = 0.6d;

        /// <summary>
        /// 특수 잔해. 스테이지 번호로 정한 난수로 잔해의 약 5%(2~4개)를 고른다. 온라인·오프라인·다시 불러오기에서 같은 칸이다.
        /// 1-2부터 연료통, 1-3부터 보급 상자가 섞인다(둘 다 나오는 스테이지는 번갈아). 상자가 둘이면 하나는 데이터 칩 보관함이다.
        /// </summary>
        private static void AddSpecials(CleanupGrid grid, StageInfo stage, int index)
        {
            if (index < FuelFromStage)
                return;
            var cells = new List<Vector2Int>();
            foreach (var entry in grid.DebrisCells)
                cells.Add(entry.Key);
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var random = new System.Random(index * 31337 + 7);
            int count = Mathf.Min(cells.Count, 2 + random.Next(0, 3));
            DebrisLayout layout = stage.Definition?.debris;
            int pairSize = layout != null && layout.adjacentFuel ? PlaceFuelPair(grid, stage, cells, random) : 0;
            int crates = 0;
            Vector2Int lastCrate = default;
            for (int i = pairSize; i < count; i++)
            {
                int pick = random.Next(i, cells.Count);
                (cells[i], cells[pick]) = (cells[pick], cells[i]);
                bool crateFirst = pairSize > 0 || layout?.startWithCrate == true;
                int offset = i - pairSize + (crateFirst ? 1 : 0);
                bool crate = index >= CrateFromStage && offset % 2 == 1;
                PlaceSpecial(grid, stage, cells[i], crate);
                if (crate)
                {
                    crates++;
                    lastCrate = cells[i];
                }
            }
            // 보급 상자가 둘이면 마지막 하나는 데이터 칩 보관함(적립 칩, 12-14). 칸·체력·고철은 상자와 같다.
            if (crates >= 2)
            {
                (double metalHealth, double metalReward) = Stats(CleanupBalance.DebrisKind.Metal, stage);
                grid.MakeSpecial(lastCrate, DebrisSpecial.DataChip, System.Math.Ceiling(metalHealth * 1.5d), metalReward);
            }
        }

        private static int PlaceFuelPair(CleanupGrid grid, StageInfo stage, List<Vector2Int> cells, System.Random random)
        {
            var candidates = new List<(Vector2Int First, Vector2Int Second)>();
            foreach (Vector2Int cell in cells)
            {
                Vector2Int right = cell + Vector2Int.right;
                Vector2Int above = cell + Vector2Int.up;
                if (grid.ContainsDebris(right))
                    candidates.Add((cell, right));
                if (grid.ContainsDebris(above))
                    candidates.Add((cell, above));
            }
            if (candidates.Count == 0)
                return 0;

            (Vector2Int first, Vector2Int second) = candidates[random.Next(candidates.Count)];
            PlaceSpecial(grid, stage, first, false);
            PlaceSpecial(grid, stage, second, false);
            cells.Remove(first);
            cells.Remove(second);
            cells.Insert(0, second);
            cells.Insert(0, first);
            return 2;
        }

        private static void PlaceSpecial(CleanupGrid grid, StageInfo stage, Vector2Int cell, bool crate)
        {
            (double metalHealth, double metalReward) = Stats(CleanupBalance.DebrisKind.Metal, stage);
            if (crate)
                grid.MakeSpecial(cell, DebrisSpecial.Crate, System.Math.Ceiling(metalHealth * 1.5d), metalReward);
            else
                grid.MakeSpecial(cell, DebrisSpecial.Fuel, metalHealth, metalReward);
        }

        private static void AddCluster(CleanupGrid grid, StageInfo stage, Vector2Int origin, bool mirror, System.Random random)
        {
            Vector3Int weights = stage.Definition?.debris?.weights ?? default;
            int weight = weights.x + weights.y + weights.z;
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
                    if (weight > 0)
                    {
                        int roll = random.Next(weight);
                        value = roll < weights.x ? CleanupBalance.DebrisKind.Light
                            : roll < weights.x + weights.y ? CleanupBalance.DebrisKind.Metal : CleanupBalance.DebrisKind.Heavy;
                    }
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
