using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 오프라인 정산 계산 시간 측정(기술서 10.3). 시간이 오래 걸리고 기기마다 값이 달라 평소 실행에서는 빠진다.
    /// 실행: Tools/run-tests.sh EditMode -testFilter OfflineSettlementTimingTests. 결과는 테스트 출력(결과 XML)에 남는다.
    /// 경우는 12-05 측정(새 회차 1-1, 중반 2-1, 후반 5-1)과 같은 구성이다.
    /// </summary>
    [Explicit("측정용")]
    internal sealed class OfflineSettlementTimingTests
    {
        private const double FrameBudgetMs = 8d;

        private static CleanupSaveData Save(string name)
        {
            int[] research = new int[CleanupResearch.Count];
            var data = new CleanupSaveData
            {
                version = CleanupSave.Version,
                drawSeed = 20261205,
                autoDraw = true,
                autoMerge = true,
                removed = new Vector2Int[0],
                auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser },
                research = research,
            };
            switch (name)
            {
                case "새 회차 1-1":
                    data.stage = 1;
                    break;
                case "중반 2-1":
                    data.stage = 6;
                    data.upgrades = new[] { 12, 8, 6, 6 };
                    data.ownedWeapons = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused);
                    data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
                    research[(int)ResearchKind.Pierce] = 1;
                    research[(int)ResearchKind.Power] = 2;
                    research[(int)ResearchKind.Analysis] = 1;
                    research[(int)ResearchKind.AutoUpgrade] = 1;
                    data.autoUpgradeOn = true;
                    break;
                case "순찰 Lv.9 미사일·드론":
                    // AND-T22 재현 구성. 해왕성 뒤 순찰, 무기 9종 Lv.9, 미사일·드론·플라즈마 장착, 출격 부스터.
                    CleanupQa.JumpTo(data, 240);
                    CleanupQa.Strengthen(data);
                    data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
                    for (int weapon = 1; weapon <= CleanupCombat.AuxiliaryCount; weapon++)
                    {
                        data.weaponCopies[(weapon - 1) * CleanupCombat.LevelCount + 8] = 1;
                        data.ownedWeapons |= 1 << weapon;
                    }
                    data.auxiliary = new[] { CleanupWeapon.Missile, CleanupWeapon.Drone, CleanupWeapon.Plasma };
                    data.research[(int)ResearchKind.Pierce] = 3;
                    data.research[(int)ResearchKind.Critical] = 5;
                    data.research[(int)ResearchKind.AutoUpgrade] = 1;
                    data.autoUpgradeOn = true;
                    data.boostSeconds = 12 * 3600d;
                    return data;
                default:
                    data.stage = 21;
                    data.upgrades = new[] { 60, 40, 25, 30 };
                    data.ownedWeapons = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Focused);
                    data.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Focused };
                    research[(int)ResearchKind.Pierce] = 3;
                    research[(int)ResearchKind.Power] = 5;
                    research[(int)ResearchKind.Analysis] = 4;
                    research[(int)ResearchKind.Launch] = 2;
                    research[(int)ResearchKind.AutoUpgrade] = 1;
                    research[(int)ResearchKind.BossTime] = 2;
                    data.autoUpgradeOn = true;
                    break;
            }
            data.bestStage = data.stage;
            data.layoutVersion = CleanupChapter.LatestLayout(CleanupStage.ChapterOf(data.stage));
            return data;
        }

        private static CleanupOffline.Session NewSession(string name, double seconds)
        {
            CleanupSaveData data = Save(name);
            CleanupGrid grid = CleanupStage.Build(data.stage, data.layoutVersion);
            var run = new CleanupRun(data, grid.Remaining);
            return new CleanupOffline.Session(grid, run, new List<Vector2Int>(), run.Info.StartCell, seconds);
        }

        [Test]
        public void Measure([Values("새 회차 1-1", "중반 2-1", "후반 5-1", "순찰 Lv.9 미사일·드론")] string name, [Values(8, 12)] int hours)
        {
            double seconds = hours * 3600d;
            NewSession(name, 600d).Step(double.PositiveInfinity); // JIT 예열

            CleanupOffline.Session single = NewSession(name, seconds);
            var watch = Stopwatch.StartNew();
            single.Step(double.PositiveInfinity);
            double singleMs = watch.Elapsed.TotalMilliseconds;

            CleanupOffline.Session chunked = NewSession(name, seconds);
            double maxFrame = 0d, total = 0d;
            int frames = 0;
            bool done = false;
            while (!done)
            {
                watch.Restart();
                done = chunked.Step(FrameBudgetMs);
                double frame = watch.Elapsed.TotalMilliseconds;
                maxFrame = System.Math.Max(maxFrame, frame);
                total += frame;
                frames++;
            }

            CleanupOffline.Result r = single.Result;
            TestContext.Out.WriteLine(
                $"[TIMING] {name} {hours}h single={singleMs:0}ms frames={frames} maxFrame={maxFrame:0.0}ms chunkTotal={total:0}ms " +
                $"debris={r.Debris} stages={r.StagesCleared} bossKills={r.BossKills} bossFails={r.BossFails} " +
                $"chunkDebris={chunked.Result.Debris}");
            Assert.AreEqual(r.Debris, chunked.Result.Debris);
        }
    }
}
