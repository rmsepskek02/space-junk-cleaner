using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>테스트용 진행 상태를 만든다. 저장 파일은 쓰지 않는다.</summary>
    internal static class TestRuns
    {
        public const int DrawSeed = 20261214;

        public static CleanupSaveData Save(int stage, int[] upgrades = null, int[] research = null, int runCleared = -1,
            int? layoutVersion = null)
        {
            var research10 = new int[CleanupResearch.Count];
            if (research != null)
                System.Array.Copy(research, research10, research.Length);
            return new CleanupSaveData
            {
                version = CleanupSave.Version,
                layoutVersion = layoutVersion ?? CleanupChapter.LatestLayout(CleanupStage.ChapterOf(stage)),
                StageIndex = stage,
                BestIndex = stage,
                RunClearedIndex = runCleared < 0 ? stage - 1 : runCleared,
                drawSeed = DrawSeed,
                autoDraw = true,
                autoMerge = true,
                removed = new Vector2Int[0],
                upgrades = upgrades ?? new int[CleanupUpgrades.Count],
                research = research10,
            };
        }

        public static CleanupRun Run(int stage, int[] upgrades = null, int[] research = null, int runCleared = -1, int debris = 10) =>
            new(Save(stage, upgrades, research, runCleared), debris);

        /// <summary>
        /// 피해 배율 damage를 내는 공격력 레벨과 연구. 공격력 레벨(피해 = 1 + 레벨)은 int라 12챕터부터 넘치므로
        /// 넘는 만큼은 영구 공격력 연구(1.25배씩)로 채운다.
        /// </summary>
        public static (int Attack, int[] Research) Damage(double damage)
        {
            int power = 0;
            while (damage / System.Math.Pow(1.25d, power) > 1e9d)
                power++;
            var research = new int[CleanupResearch.Count];
            research[(int)ResearchKind.Power] = power;
            return ((int)System.Math.Round(damage / System.Math.Pow(1.25d, power)), research);
        }

        /// <summary>레이저 한 발을 쏘고 지급 내역(기준 칸, 받은 고철)을 돌려준다.</summary>
        public static List<(Vector2Int Origin, double Credited)> Fire(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            Vector2Int from, Vector2Int target, CleanupWeapon weapon = CleanupWeapon.Laser)
        {
            var credits = new List<(Vector2Int, double)>();
            CleanupCombat.Fire(grid, run, removed, weapon, from, target, null,
                (origin, kind, credited) => credits.Add((origin, credited)), null);
            return credits;
        }
    }
}
