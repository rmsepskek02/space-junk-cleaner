using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 진행 시뮬레이터(로드맵 7단계 준비). 새 저장부터 게임 규칙(CleanupOffline.Session) 그대로 자동 진행하며
    /// 챕터별 첫 도달 시간과 그때의 성장 상태를 표로 남긴다. 시간이 오래 걸려 평소 실행에서는 빠진다.
    /// 실행: Tools/run-tests.sh EditMode -buildTarget Android -testFilter ProgressionSimulationTests
    /// 결과 표는 테스트 출력(결과 XML)과 로그의 [SIM] 줄에 남는다.
    /// SimulateSolarPatrol은 해왕성 뒤 태양계 순찰 두 바퀴까지 이어 돌린다(순찰 챕터는 "순찰 바퀴·구역"으로 적는다).
    /// </summary>
    [Explicit("시뮬레이션")]
    internal sealed class ProgressionSimulationTests
    {
        private const double ChunkSeconds = 10d * 60d;
        private const double StallSeconds = 30d * 60d;
        private const double WallLimitSeconds = 25d * 60d;

        /// <summary>귀환 뒤 칩을 쓰는 연구(장기 정산은 진행 속도와 관계없어 뺀다). 자동 강화 장치를 먼저 산다.</summary>
        private static readonly ResearchKind[] Spendable =
        {
            ResearchKind.Power, ResearchKind.Analysis, ResearchKind.Pierce, ResearchKind.Launch, ResearchKind.BossTime,
            ResearchKind.ShieldBreak, ResearchKind.DroneJam, ResearchKind.FragmentGuard
        };

        internal sealed class Arrival
        {
            public int Chapter;
            public double Hours;
            public int Returns, Attack, Power, Analysis, Weapon, BossFails;
            public double DamageLog10, BossHealthLog10;
        }

        internal sealed class Report
        {
            public readonly List<Arrival> Arrivals = new();
            public int BestStage;
            public double Hours;
            public int Returns, MaxAttack, BossFails;
            public string StopReason;
        }

        internal static Report Simulate(double hoursLimit) => Simulate(hoursLimit, CleanupJourney.FinalStage, "해왕성 격파");

        /// <summary>최고 스테이지가 stopAfter를 넘거나 시간 상한에 닿을 때까지 돌린다.</summary>
        internal static Report Simulate(double hoursLimit, int stopAfter, string stopReason)
        {
            var report = new Report();
            var seed = new CleanupSaveData
            {
                version = CleanupSave.Version, stage = 1, drawSeed = TestRuns.DrawSeed, autoDraw = true, autoMerge = true,
                removed = new Vector2Int[0], auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser },
                research = new int[CleanupResearch.Count],
            };
            CleanupGrid grid = CleanupStage.Build(1);
            var run = new CleanupRun(seed, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            double elapsed = 0d, lastProgress = 0d;
            int best = run.BestStage, reachedChapter = 0;
            var clock = Stopwatch.StartNew();

            void Note()
            {
                int chapter = CleanupStage.ChapterOf(run.BestStage);
                for (int c = reachedChapter + 1; c <= chapter; c++)
                {
                    int bossStage = c * CleanupStage.StagesPerChapter;
                    report.Arrivals.Add(new Arrival
                    {
                        Chapter = c, Hours = elapsed / 3600d, Returns = run.Returns,
                        Attack = run.Upgrades.Levels[(int)UpgradeKind.Attack],
                        Power = run.Research.Level(ResearchKind.Power), Analysis = run.Research.Level(ResearchKind.Analysis),
                        Weapon = CleanupOffline.Levels(run).Max(), BossFails = report.BossFails,
                        DamageLog10 = System.Math.Log10(run.DamageFor(CleanupWeapon.Laser)),
                        BossHealthLog10 = System.Math.Log10(CleanupStage.BossStats(new StageInfo(bossStage)).Health),
                    });
                }
                reachedChapter = System.Math.Max(reachedChapter, chapter);
            }

            Note();
            while (true)
            {
                if (run.BestStage > stopAfter) { report.StopReason = stopReason; break; }
                if (elapsed >= hoursLimit * 3600d) { report.StopReason = $"플레이 시간 상한 {hoursLimit}시간"; break; }
                if (clock.Elapsed.TotalSeconds > WallLimitSeconds) { report.StopReason = "계산 시간 상한"; break; }

                run.AutoBuyUpgrades();
                var session = new CleanupOffline.Session(grid, run, removed, cell, ChunkSeconds);
                session.Step(double.PositiveInfinity);
                grid = session.Grid;
                cell = session.Cell;
                report.BossFails += session.Result.BossFails;
                elapsed += ChunkSeconds;
                // 앱과 같이 보스전 도중에 끊기면 그 스테이지를 처음부터 다시 한다.
                if (run.InBossFight && grid.HasBoss &&
                    (grid.Remaining != CleanupStage.Build(run.Stage, run.LayoutVersion).Remaining || removed.Count > 0))
                {
                    grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
                    run.RestartStage(grid.Remaining);
                    removed.Clear();
                    cell = run.Info.StartCell;
                }
                report.MaxAttack = System.Math.Max(report.MaxAttack, run.Upgrades.Levels[(int)UpgradeKind.Attack]);

                if (run.BestStage > best)
                {
                    best = run.BestStage;
                    lastProgress = elapsed;
                    Note();
                }
                else if (elapsed - lastProgress >= StallSeconds && run.CanReturn)
                {
                    grid = CleanupStage.Build(1);
                    run.Return(grid.Remaining);
                    removed.Clear();
                    cell = run.Info.StartCell;
                    if (!run.Research.HasAutoUpgrade)
                        run.TryBuyResearch(ResearchKind.AutoUpgrade);
                    if (run.Research.HasAutoUpgrade)
                        while (true)
                        {
                            ResearchKind? cheapest = null;
                            foreach (ResearchKind kind in Spendable)
                                if (run.CanBuyResearch(kind) && (cheapest == null || run.Research.Cost(kind) < run.Research.Cost(cheapest.Value)))
                                    cheapest = kind;
                            if (cheapest == null)
                                break;
                            run.TryBuyResearch(cheapest.Value);
                        }
                    lastProgress = elapsed;
                }
            }
            report.BestStage = run.BestStage;
            report.Hours = elapsed / 3600d;
            report.Returns = run.Returns;
            return report;
        }

        internal static string Format(Report report)
        {
            var text = new StringBuilder();
            text.AppendLine("| 챕터 | 첫 도달(시간) | 귀환 | 공격력 Lv | 영구 공격력 | 고철 분석 | 무기 최고 Lv | 누적 보스 실패 | 레이저 피해 log10 | 챕터 보스 체력 log10 |");
            text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (Arrival a in report.Arrivals)
                text.AppendLine($"| {ChapterLabel(a.Chapter)} | {a.Hours:0.0} | {a.Returns} | {a.Attack} | {a.Power} | {a.Analysis} | {a.Weapon} | {a.BossFails} | {a.DamageLog10:0.0} | {a.BossHealthLog10:0.0} |");
            text.AppendLine($"끝. 최고 {new StageInfo(System.Math.Min(report.BestStage, 9999)).Name} (스테이지 {report.BestStage}), " +
                $"{report.Hours:0.0}시간, 귀환 {report.Returns}, 보스 실패 {report.BossFails}, 공격력 최고 Lv {report.MaxAttack}, 멈춘 이유: {report.StopReason}");
            return text.ToString();
        }

        private static string ChapterLabel(int chapter)
        {
            int first = (chapter - 1) * CleanupStage.StagesPerChapter + 1;
            return CleanupJourney.IsPatrol(first)
                ? $"{chapter} (순찰 {CleanupJourney.PatrolLap(first)}바퀴 {new StageInfo(first).ChapterName})"
                : chapter.ToString();
        }

        [Test]
        public void SimulateSolarPatrol([Values(600d)] double hours)
        {
            var clock = Stopwatch.StartNew();
            int stop = CleanupJourney.FinalStage + 2 * CleanupJourney.PatrolLapStages;
            Report report = Simulate(hours, stop, "순찰 2바퀴 완료");
            string table = Format(report);
            TestContext.WriteLine(table);
            UnityEngine.Debug.Log($"[SIM-PATROL] 계산 {clock.Elapsed.TotalSeconds:0}초\n{table}");
        }

        [Test]
        public void SimulateFromNewSave([Values(300d)] double hours)
        {
            var clock = Stopwatch.StartNew();
            string table = Format(Simulate(hours));
            Assert.AreEqual(table, Format(Simulate(hours)), "같은 설정인데 결과가 다르다.");
            TestContext.WriteLine(table);
            UnityEngine.Debug.Log($"[SIM] 계산 {clock.Elapsed.TotalSeconds:0}초\n{table}");
        }
    }
}
