using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 목적지 보스 패턴 밸런스 비교(12-15, 수동 실행). 보스마다 첫 도전에 잡는 데 필요한 최소 공격력을
    /// 이분 탐색으로 찾아 (1) 이전 패턴(기초 3종), (2) 새 패턴, (3) 새 패턴 + 약점 연구 Lv.2를 비교한다.
    /// 공격력은 그 스테이지 체력 배율의 몇 배(k)로 나타내고, 다른 강화·연구는 0, 무기는 기본 레이저다.
    /// </summary>
    [Explicit("시뮬레이션")]
    internal sealed class BossPatternBalanceTests
    {
        // 이번 작업 전 목적지 보스의 패턴(Plan "현재 상태").
        private static readonly (int Chapter, BossKind Old)[] Destinations =
        {
            (4, BossKind.Satellite), (5, BossKind.Station), (6, BossKind.Satellite), (7, BossKind.Cargo), (8, BossKind.Station),
            (9, BossKind.Satellite), (10, BossKind.Satellite), (11, BossKind.Station), (12, BossKind.Station), (13, BossKind.Cargo)
        };

        private static bool KillsFirstTry(int stage, double k, int[] extraResearch)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(stage).HealthMultiplier * k);
            for (int i = 0; i < research.Length; i++)
                research[i] += extraResearch[i];
            CleanupSaveData data = TestRuns.Save(stage, upgrades: new[] { attack, 0, 0, 0 }, research: research);
            data.autoDraw = false;
            data.autoMerge = false;
            CleanupGrid grid = CleanupStage.Build(stage, data.layoutVersion);
            var run = new CleanupRun(data, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 400d);
            return result.BossKills > 0 && result.BossFails == 0;
        }

        private static double Required(int stage, int[] research)
        {
            double low = 0.1d, high = 0.1d;
            while (!KillsFirstTry(stage, high, research))
            {
                low = high;
                high *= 2d;
                if (high > 1e4d)
                    return double.PositiveInfinity;
            }
            if (high == 0.1d)
                low = 0.05d;
            for (int i = 0; i < 7; i++)
            {
                double mid = System.Math.Sqrt(low * high);
                if (KillsFirstTry(stage, mid, research))
                    high = mid;
                else
                    low = mid;
            }
            return high;
        }

        /// <summary>챕터 하나씩 잰다. 결과 줄은 임시 폴더 boss-pattern-balance.md에 덧붙는다(머리줄은 처음 한 번).</summary>
        [Test]
        public void CompareRequiredAttackPerDestinationBoss([Values(4, 5, 6, 7, 8, 9, 10, 11, 12, 13)] int only)
        {
            var table = new StringBuilder();
            var none = new int[CleanupResearch.Count];
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boss-pattern-balance.md");
            if (!System.IO.File.Exists(path))
                System.IO.File.WriteAllText(path,
                    "| 챕터 | 보스 | 새 패턴 | 이전(기초) k | 새 패턴 k | 이전 대비 | 약점 Lv.2 k | 이전 대비 |\n| --- | --- | --- | --- | --- | --- | --- | --- |\n");
            foreach ((int chapter, BossKind old) in Destinations)
            {
                if (chapter != only)
                    continue;
                int stage = chapter * CleanupStage.StagesPerChapter;
                var info = new StageInfo(stage);
                ChapterBoss boss = info.Boss;
                BossKind pattern = boss.pattern;
                bool hasSecond = boss.hasSecondPattern;
                float scale = boss.healthScale;
                double before;
                try
                {
                    boss.pattern = old;
                    boss.hasSecondPattern = false;
                    boss.healthScale = 0f;
                    before = Required(stage, none);
                }
                finally
                {
                    boss.pattern = pattern;
                    boss.hasSecondPattern = hasSecond;
                    boss.healthScale = scale;
                }
                double now = Required(stage, none);
                var weakness = new int[CleanupResearch.Count];
                foreach (BossKind kind in CleanupBoss.Patterns(info))
                    foreach (ResearchKind research in CleanupResearch.All)
                        if (CleanupResearch.IsPatternWeakness(research) && CleanupResearch.WeaknessPattern(research) == kind)
                            weakness[(int)research] = CleanupResearch.PatternWeaknessLevels;
                double researched = Required(stage, weakness);
                string patterns = string.Join("+", CleanupBoss.Patterns(info));
                string row = $"| {chapter} | {boss.displayName} | {patterns} | {before:0.000} | {now:0.000} | {now / before:0.00}배 | {researched:0.000} | {researched / before:0.00}배 |";
                table.AppendLine(row);
                System.IO.File.AppendAllText(path, row + "\n");
            }
            TestContext.WriteLine(table.ToString());
            Debug.Log(table.ToString());
        }
    }
}
