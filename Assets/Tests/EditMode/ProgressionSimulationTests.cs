using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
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

        internal static Report Simulate(double hoursLimit) => Simulate(hoursLimit, CleanupJourney.LaunchFinalStage, "해왕성 격파");

        /// <summary>최고 스테이지가 stopAfter를 넘거나 시간 상한에 닿을 때까지 돌린다.</summary>
        internal static Report Simulate(double hoursLimit, int stopAfter, string stopReason, System.Action<CleanupRun, CleanupGrid, int> arrived = null)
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
                    arrived?.Invoke(run, grid, c);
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

        // 타겟 유저 모델(7일 곡선 설계 3절 + 12-18 보완 S1~S6).
        // - 날짜는 설치(첫 접속 시작) 기준이다. 도달·보스 실패는 정산 안의 실제 경과 시각으로 적는다(Session의 elapsed를 읽는다).
        // - 귀환은 접속 중에만 한다. 기본은 "지난 접속 뒤 진행 없음"일 때, 공격적 변형은 접속마다 귀환한다.
        // - 접속 중에는 임무·일일·주간 상자를 모두 받고(광고·셀 제외), 연구 칩이 있으면 바로 연구를 산다.
        //   연구는 자동 강화 장치 → 장기 정산 → 기존 8종(워프 변형은 워프·좌표 기록 포함) 중 가장 싼 것부터.
        // - 벽 대기: 최고 스테이지 보스에 처음 실패한 시각부터 그 보스를 깰 때까지. 접속당 실패는 복귀 요약에 보이는 수다.
        // 기준 측정용이며 게임 수치는 바꾸지 않는다.
        internal enum ReturnPolicy { Stalled, EverySession }

        internal sealed class TargetUser
        {
            public string Label;
            public double[] SessionHours;
            public double SessionMinutes = 15d;
            public ReturnPolicy Policy = ReturnPolicy.Stalled;
            public bool Warp;
            public bool FreeRewards = true;
        }

        // 정산을 잔해 하나씩(Session.Advance) 진행해 사건 시각을 읽는다. 시간 예산(Step)으로 끊으면 끊는 지점이
        // 기기 속도에 따라 달라져 기록 시각이 흔들린다(12-18 뮤즈 T4 결정성 실패). 결과 자체는 Step(∞)과 같다.
        private static readonly MethodInfo SessionAdvance =
            typeof(CleanupOffline.Session).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo SessionElapsed =
            typeof(CleanupOffline.Session).GetField("elapsed", BindingFlags.NonPublic | BindingFlags.Instance);

        internal static string SimulateTargetUser(TargetUser user, double daysLimit, int stopAfter)
        {
            Assert.IsNotNull(SessionElapsed, "Session.elapsed 필드를 찾지 못했다(시뮬레이터 갱신 필요).");
            Assert.IsNotNull(SessionAdvance, "Session.Advance 메서드를 찾지 못했다(시뮬레이터 갱신 필요).");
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
            var arrivals = new List<string>();
            double install = user.SessionHours[0] * 3600d;
            double now = install, waitStart = -1d, wallWait = 0d, maxWallWait = 0d, settleLoss = 0d, finalDays = -1d;
            int reachedChapter = 0, bossFails = 0, best = run.BestStage, bestAtLastSession = best, sessions = 0, maxSessionFails = 0;
            int settleCount = 0, settleFails = 0;
            long missionChips = 0, chestChips = 0;
            var clock = Stopwatch.StartNew();
            string stopReason = $"설치 뒤 {daysLimit}일 상한";

            double Days(double t) => (t - install) / 86400d;

            void Progress(double t)
            {
                best = run.BestStage;
                if (waitStart >= 0d)
                {
                    wallWait += t - waitStart;
                    maxWallWait = System.Math.Max(maxWallWait, t - waitStart);
                    waitStart = -1d;
                }
                if (finalDays < 0d && best > CleanupJourney.LaunchFinalStage)
                    finalDays = Days(t);
                int chapter = CleanupStage.ChapterOf(best);
                for (int c = reachedChapter + 1; c <= chapter; c++)
                    arrivals.Add($"챕터 {c}: {Days(t):0.00}일 (귀환 {run.Returns}, 누적 보스 실패 {bossFails}, 누적 벽 대기 {wallWait / 3600d:0.0}시간)");
                reachedChapter = System.Math.Max(reachedChapter, chapter);
            }

            void Play(double seconds, bool online)
            {
                run.Online = online;
                double start = now;
                run.AutoBuyUpgrades();
                var session = new CleanupOffline.Session(grid, run, removed, cell, seconds);
                int seen = 0;
                var advance = (System.Func<bool>)System.Delegate.CreateDelegate(typeof(System.Func<bool>), session, SessionAdvance);
                while (true)
                {
                    bool done = !advance();
                    int fails = session.Result.BossFails;
                    if (fails > seen || run.BestStage > best)
                    {
                        double t = start + (double)SessionElapsed.GetValue(session);
                        if (fails > seen)
                        {
                            if (waitStart < 0d)
                                waitStart = t;
                            bossFails += fails - seen;
                            seen = fails;
                        }
                        if (run.BestStage > best)
                            Progress(t);
                    }
                    if (done)
                        break;
                }
                grid = session.Grid;
                cell = session.Cell;
                if (!online)
                {
                    settleCount++;
                    settleFails += seen;
                    maxSessionFails = System.Math.Max(maxSessionFails, seen);
                }
                // 앱과 같이 보스전 도중에 끊기면 그 스테이지를 처음부터 다시 한다.
                if (run.InBossFight && grid.HasBoss &&
                    (grid.Remaining != CleanupStage.Build(run.Stage, run.LayoutVersion).Remaining || removed.Count > 0))
                {
                    grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
                    run.RestartStage(grid.Remaining);
                    removed.Clear();
                    cell = run.Info.StartCell;
                }
                if (online)
                    for (double s = 0d; s < seconds; s += 60d)
                        run.Daily.AddOnline(System.Math.Min(60d, seconds - s));
                now = start + seconds;
                run.Online = false;
            }

            void Claim()
            {
                if (!user.FreeRewards)
                    return;
                missionChips += run.Missions.ClaimAll(run).Chips;
                foreach (DailyReward reward in run.Daily.ClaimAttendance(run) ?? System.Array.Empty<DailyReward>())
                    if (reward.Kind == DailyRewardKind.RunChips)
                        chestChips += reward.Amount;
                foreach (bool weekly in new[] { false, true })
                    foreach (DailyReward reward in run.Daily.ClaimAllChests(run, weekly))
                        if (reward.Kind == DailyRewardKind.RunChips)
                            chestChips += reward.Amount;
            }

            void BuyResearch()
            {
                if (!run.Research.HasAutoUpgrade)
                    run.TryBuyResearch(ResearchKind.AutoUpgrade);
                if (!run.Research.HasAutoUpgrade)
                    return;
                while (run.CanBuyResearch(ResearchKind.LongSettle) && run.TryBuyResearch(ResearchKind.LongSettle))
                {
                }
                while (true)
                {
                    ResearchKind? cheapest = null;
                    foreach (ResearchKind kind in user.Warp ? Spendable.Concat(new[] { ResearchKind.Warp, ResearchKind.WarpRecord }) : Spendable)
                        if (run.CanBuyResearch(kind) && (cheapest == null || run.Research.Cost(kind) < run.Research.Cost(cheapest.Value)))
                            cheapest = kind;
                    if (cheapest == null)
                        break;
                    run.TryBuyResearch(cheapest.Value);
                }
            }

            double previousEnd = -1d;
            for (int day = 0; day < daysLimit && run.BestStage <= stopAfter; day++)
            {
                foreach (double hour in user.SessionHours)
                {
                    if (run.BestStage > stopAfter || clock.Elapsed.TotalSeconds > WallLimitSeconds)
                        break;
                    double sessionStart = day * 86400d + hour * 3600d;
                    if (previousEnd >= 0d)
                    {
                        double gap = sessionStart - previousEnd;
                        double settled = System.Math.Min(gap, run.Research.OfflineCapSeconds);
                        settleLoss += gap - settled;
                        now = previousEnd;
                        Play(settled, false);
                    }
                    now = sessionStart;
                    sessions++;
                    run.Daily.Roll((long)(now * 1000d));
                    Claim();
                    bool stalled = run.BestStage <= bestAtLastSession;
                    if (run.CanReturn && (user.Policy == ReturnPolicy.EverySession || stalled))
                    {
                        int chapter = user.Warp ? run.MaxWarpChapter : 1;
                        grid = CleanupStage.Build(CleanupWarp.StartStage(chapter));
                        run.Return(grid.Remaining, chapter);
                        removed.Clear();
                        cell = run.Info.StartCell;
                    }
                    BuyResearch();
                    Play(user.SessionMinutes * 60d, true);
                    Claim();
                    BuyResearch();
                    bestAtLastSession = run.BestStage;
                    previousEnd = now;
                }
            }
            if (run.BestStage > stopAfter)
                stopReason = "목표 도달";
            else if (clock.Elapsed.TotalSeconds > WallLimitSeconds)
                stopReason = "계산 시간 상한";
            if (waitStart >= 0d)
            {
                wallWait += now - waitStart;
                maxWallWait = System.Math.Max(maxWallWait, now - waitStart);
            }
            double hours = (now - install) / 3600d;
            var text = new StringBuilder();
            text.AppendLine($"[{user.Label}] {stopReason}: 해왕성 격파 {(finalDays < 0d ? "미도달" : $"{finalDays:0.00}일")}, 마지막 기록 {Days(now):0.00}일, " +
                $"최고 스테이지 {run.BestStage}, 접속 {sessions}, 귀환 {run.Returns}, 보스 실패 {bossFails}, " +
                $"벽 대기 합계 {wallWait / 3600d:0.0}시간({(hours > 0d ? wallWait / 36d / hours : 0d):0}%), 최장 벽 대기 {maxWallWait / 3600d:0.0}시간, " +
                $"벽 대기 중 재도전 주기 {(bossFails > 0 ? wallWait / 60d / bossFails : 0d):0.0}분, " +
                $"정산당 보스 실패 평균 {(settleCount > 0 ? settleFails / (double)settleCount : 0d):0.0}·최대 {maxSessionFails}, " +
                $"정산 손해 {settleLoss / 3600d:0.0}시간, 임무 칩 {missionChips}, 상자 적립 칩 {chestChips}(단위 수), " +
                $"장기 정산 Lv {run.Research.Level(ResearchKind.LongSettle)}, 워프 Lv {run.Research.Level(ResearchKind.Warp)}, 영구 공격력 Lv {run.Research.Level(ResearchKind.Power)}");
            foreach (string line in arrivals)
                text.AppendLine(line);
            return text.ToString();
        }

        private static readonly double[] Diligent = { 8d, 12.5d, 18.5d, 22.5d };
        private static readonly double[] TwiceDaily = { 8d, 22.5d };
        private static readonly double[] OnceDaily = { 21d };

        [Test, Timeout(int.MaxValue)]
        public void SimulateTargetUsers()
        {
            var clock = Stopwatch.StartNew();
            var users = new[]
            {
                new TargetUser { Label = "성실 4접속 · 기본", SessionHours = Diligent },
                new TargetUser { Label = "성실 4접속 · 무료 보상 없음", SessionHours = Diligent, FreeRewards = false },
                new TargetUser { Label = "성실 4접속 · 워프", SessionHours = Diligent, Warp = true },
                new TargetUser { Label = "성실 4접속 · 접속마다 귀환", SessionHours = Diligent, Policy = ReturnPolicy.EverySession },
                new TargetUser { Label = "일반 2접속 · 기본", SessionHours = TwiceDaily },
                new TargetUser { Label = "일반 2접속 · 워프", SessionHours = TwiceDaily, Warp = true },
                new TargetUser { Label = "일반 2접속 · 접속마다 귀환", SessionHours = TwiceDaily, Policy = ReturnPolicy.EverySession },
                new TargetUser { Label = "일반 1접속 · 기본", SessionHours = OnceDaily },
                new TargetUser { Label = "일반 1접속 · 워프", SessionHours = OnceDaily, Warp = true },
                new TargetUser { Label = "일반 1접속 · 접속마다 귀환", SessionHours = OnceDaily, Policy = ReturnPolicy.EverySession },
            };
            var text = new StringBuilder();
            string first = null;
            foreach (TargetUser user in users)
            {
                string result = SimulateTargetUser(user, 40, CleanupJourney.LaunchFinalStage);
                first ??= result;
                text.Append(result);
            }
            // 결정성: 같은 설정은 같은 결과여야 한다(S6).
            Assert.AreEqual(first, SimulateTargetUser(users[0], 40, CleanupJourney.LaunchFinalStage), "같은 설정인데 결과가 다르다.");
            TestContext.WriteLine(text.ToString());
            UnityEngine.Debug.Log($"[SIM-TARGET] 계산 {clock.Elapsed.TotalSeconds:0}초\n{text}");
        }

        // 조정값 스윕(12-18): 성실 4접속 · 기본 유저로 한 가지씩 바꿔 본다. 게임 기본값은 바뀌지 않는다(끝나면 Reset).
        // (가) 체력 성장, (나) 공격력 강화 곱연산, (다) 영구 공격력·고철 분석 연구 비용 지수.
        private static readonly (string Label, double Health, double Compound, double Exponent)[] SweepConfigs =
        {
            ("기준", 1.44d, 1d, 1d),
            ("(가) 체력 1.40", 1.40d, 1d, 1d),
            ("(가) 체력 1.36", 1.36d, 1d, 1d),
            ("(가) 체력 1.30", 1.30d, 1d, 1d),
            ("(나) 곱연산 1.05", 1.44d, 1.05d, 1d),
            ("(나) 곱연산 1.10", 1.44d, 1.10d, 1d),
            ("(나) 곱연산 1.20", 1.44d, 1.20d, 1d),
            ("(다) 비용 지수 1.3", 1.44d, 1d, 1.3d),
            ("(다) 비용 지수 1.5", 1.44d, 1d, 1.5d),
            ("(다) 비용 지수 2.0", 1.44d, 1d, 2.0d),
        };

        internal static string SweepOne(string label, double health, double compound, double exponent, TargetUser user, double daysLimit, double moonScale = 0d)
        {
            try
            {
                CleanupTuning.HealthGrowth = health;
                CleanupTuning.AttackCompound = compound;
                CleanupTuning.ResearchCostExponent = exponent;
                if (moonScale > 0d)
                    CleanupTuning.BossScaleOverrides[CleanupJourney.FirstDestinationChapter] = moonScale;
                string result = SimulateTargetUser(user, daysLimit, CleanupJourney.LaunchFinalStage);
                string[] lines = result.Split('\n');
                var keep = new StringBuilder();
                keep.AppendLine($"### {label} (체력 {health}, 곱연산 {compound}, 비용 지수 {exponent}, 달 보스 배율 {(moonScale > 0d ? moonScale.ToString() : "데이터 값")})");
                keep.AppendLine(lines[0]);
                foreach (string line in lines)
                    if (line.StartsWith("챕터 5:") || line.StartsWith("챕터 10:") || line.StartsWith("챕터 12:") || line.StartsWith("챕터 14:"))
                        keep.AppendLine(line);
                return keep.ToString();
            }
            finally
            {
                CleanupTuning.Reset();
            }
        }

        // 2차(조합): (나) 곱연산으로 방치 중 성장을 만들고, (가) 체력 성장을 올려 상쇄하고, (다)로 기간을 맞춘다.
        private static readonly (string Label, double Health, double Compound, double Exponent)[] ComboConfigs =
        {
            ("곱연산 1.05 · 체력 1.50", 1.50d, 1.05d, 1d),
            ("곱연산 1.05 · 체력 1.56", 1.56d, 1.05d, 1d),
            ("곱연산 1.05 · 체력 1.62", 1.62d, 1.05d, 1d),
            ("곱연산 1.05 · 체력 1.56 · 지수 1.3", 1.56d, 1.05d, 1.3d),
            ("곱연산 1.10 · 체력 1.56", 1.56d, 1.10d, 1d),
            ("곱연산 1.10 · 체력 1.62", 1.62d, 1.10d, 1d),
            ("곱연산 1.10 · 체력 1.70", 1.70d, 1.10d, 1d),
            ("곱연산 1.10 · 체력 1.62 · 지수 1.3", 1.62d, 1.10d, 1.3d),
        };

        [Test, Timeout(int.MaxValue)]
        public void SweepTuningCombos() => RunSweep(ComboConfigs, "[SIM-COMBO]");

        [Test, Timeout(int.MaxValue)]
        public void SweepTuning() => RunSweep(SweepConfigs, "[SIM-SWEEP]");

        // 3차: 연구 비용 지수만 바꿨을 때 세 유저(성실·2접속·1접속 기본)의 해왕성 도달.
        [Test, Timeout(int.MaxValue)]
        public void SweepExponentUsers([Values(1.3d, 1.35d)] double exponent)
        {
            var clock = Stopwatch.StartNew();
            var text = new StringBuilder();
            foreach (var user in new[]
            {
                new TargetUser { Label = "성실 4접속 · 기본", SessionHours = Diligent },
                new TargetUser { Label = "일반 2접속 · 기본", SessionHours = TwiceDaily },
                new TargetUser { Label = "일반 1접속 · 기본", SessionHours = OnceDaily },
            })
                text.Append(SweepOne($"비용 지수 {exponent}", CleanupTuning.DefaultHealthGrowth, 1d, exponent, user, 40));
            Assert.IsTrue(CleanupTuning.IsDefault);
            TestContext.WriteLine(text.ToString());
            UnityEngine.Debug.Log($"[SIM-EXP] 계산 {clock.Elapsed.TotalSeconds:0}초\n{text}");
        }

        // 4차(12-18 테스트 지시): 연구 비용 지수 1.33 + 달 보스 체력 배율 후보, 세 유저. 달 격파(챕터 5 도착) ≈ 1일을 찾는다.
        [Test, Timeout(int.MaxValue)]
        public void SweepMoonWithExponent([Values(0d, 1.2d, 1.6d, 2.0d)] double moonScale)
        {
            var clock = Stopwatch.StartNew();
            var text = new StringBuilder();
            foreach (var user in new[]
            {
                new TargetUser { Label = "성실 4접속 · 기본", SessionHours = Diligent },
                new TargetUser { Label = "일반 2접속 · 기본", SessionHours = TwiceDaily },
                new TargetUser { Label = "일반 1접속 · 기본", SessionHours = OnceDaily },
            })
                text.Append(SweepOne("지수 1.33 · 달 배율 후보", CleanupTuning.DefaultHealthGrowth, 1d, 1.33d, user, 40, moonScale));
            Assert.IsTrue(CleanupTuning.IsDefault);
            TestContext.WriteLine(text.ToString());
            UnityEngine.Debug.Log($"[SIM-MOON] 달 배율 {moonScale} 계산 {clock.Elapsed.TotalSeconds:0}초\n{text}");
        }

        // 5차(12-18 뮤즈 보고 뒤): 달 배율 1.2~2.0으로는 성실 유저 달 격파가 0.44일까지만 늦어져 더 높은 후보를 본다.
        [Test, Timeout(int.MaxValue)]
        public void SweepMoonHighWithExponent([Values(3d, 4.5d, 6d)] double moonScale) => SweepMoonWithExponent(moonScale);

        [Test, Timeout(int.MaxValue)]
        public void SweepDamageRetryWithMoon([Values(1.33d, 1.34d, 1.35d)] double exponent)
        {
            var text = new StringBuilder();
            foreach (var user in new[]
            {
                new TargetUser { Label = "성실 4접속", SessionHours = Diligent },
                new TargetUser { Label = "일반 2접속", SessionHours = TwiceDaily },
                new TargetUser { Label = "일반 1접속", SessionHours = OnceDaily },
            })
                text.Append(SweepOne($"피해량 재도전 · 지수 {exponent}", CleanupTuning.DefaultHealthGrowth, 1d, exponent, user, 40, 2d));

            Assert.IsTrue(CleanupTuning.IsDefault);
            TestContext.WriteLine(text.ToString());
            UnityEngine.Debug.Log($"[SIM-RETRY] {text}");
        }

        private static void RunSweep((string Label, double Health, double Compound, double Exponent)[] configs, string tag)
        {
            var clock = Stopwatch.StartNew();
            var user = new TargetUser { Label = "성실 4접속 · 기본", SessionHours = Diligent };
            var text = new StringBuilder();
            foreach (var config in configs)
                text.Append(SweepOne(config.Label, config.Health, config.Compound, config.Exponent, user, 30));
            Assert.IsTrue(CleanupTuning.IsDefault, "스윕 뒤 조정값이 기본으로 돌아오지 않았다.");
            TestContext.WriteLine(text.ToString());
            UnityEngine.Debug.Log($"{tag} 계산 {clock.Elapsed.TotalSeconds:0}초\n{text}");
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
