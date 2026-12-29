using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 오프라인 정산(F4). 온라인과 같은 목표 선택, 칸 단위 이동, 슬롯별 발사 시각(CleanupShots)으로 시간을 진행하고,
    /// 스테이지를 깨면 칩을 적립하고 다음 스테이지 배치를 만들어 이어 간다.
    /// 보스전은 로봇이 처음 보스를 조준할 때부터 60초와 6초마다 떨어지는 파편을 같은 규칙으로 판정한다.
    /// 지면 강화를 먼저 한 뒤(뽑기는 그다음) 직전 스테이지를 반복 청소하고, 산 것이 있으면 반복 스테이지를 깬 뒤 재도전한다.
    /// 연구 효과(관통, 영구 공격력, 고철 분석, 자동 강화 장치)와 자동 뽑기도 온라인과 같이 반영한다.
    /// </summary>
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            /// <summary>무기 부품으로 뽑은 수와 합친 수(F7). 적립한 부품은 연구 칩과 같은 수(Chips)다.</summary>
            public int Draws;
            public int Merges;
            /// <summary>정산 전 보조 무기 레벨(무기 1~5, 0 = Lv.1, 미보유 −1). 복귀 요약에서 오른 레벨을 찾는다.</summary>
            public int[] LevelsBefore;
            public int AcquiredWeapons;
            public int Chips;
            /// <summary>보급 상자로 얻은 부품(적립 칩과 같은 수인 스테이지 부품과 따로 센다).</summary>
            public int CrateParts;
            /// <summary>데이터 칩 보관함으로 얻은 적립 칩(스테이지 칩 Chips와 따로 센다).</summary>
            public int CrateChips;
            public double UpgradeScrap;
            public int BossKills;
            public int BossFails;
            /// <summary>마지막으로 격파한 보스 스테이지 이름(F8). 없으면 null.</summary>
            public string LastBoss;
            public int[] UpgradesBefore;
        }

        /// <summary>한 프레임에 정산할 시간(밀리초). 목표 프레임 간격의 60%, 최소 8ms. 목표가 없으면(0 이하) 60fps로 본다.</summary>
        public static double FrameBudgetMs(int targetFrameRate) =>
            System.Math.Max(8d, 0.6d * 1000d / (targetFrameRate > 0 ? targetFrameRate : 60));

        /// <summary>한 번에 끝까지 정산한다. 검증과 시뮬레이션에서 쓴다.</summary>
        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var session = new Session(grid, run, removed, cell, seconds);
            session.Step(double.PositiveInfinity);
            grid = session.Grid;
            cell = session.Cell;
            return session.Result;
        }

        /// <summary>
        /// 나눠서 진행하는 정산. 출시 상한(8~12시간) 정산은 휴대폰에서 한 프레임에 끝나지 않으므로(Editor 시간당 약 150ms),
        /// Step에 준 시간(밀리초)만큼 잔해 단위로 계산하고 멈춘다. 끝까지 나눠 계산한 결과는 한 번에 계산한 것과 같다.
        /// </summary>
        public sealed class Session
        {
            private readonly CleanupRun run;
            private readonly List<Vector2Int> removed;
            private readonly double seconds;
            private readonly int ownedAtStart;
            private readonly Queue<Vector2Int> path = new();
            private readonly CleanupShots shots = new();
            private readonly System.Random random;
            private readonly HashSet<Vector2Int> forbidden = new();
            private readonly System.Diagnostics.Stopwatch watch = new();
            private Result result;
            private int crateStart;
            private int crateChipStart;
            private double elapsed;
            // 정산 구간이 나뉘어도 지난 게임 시간의 합이 같으므로 재도전 대기 누적도 분할과 무관하다.
            private double Elapsed
            {
                get => elapsed;
                set
                {
                    double counted = System.Math.Min(value, seconds) - System.Math.Min(elapsed, seconds);
                    if (counted > 0d)
                        run.AdvanceBossRetryWait(counted);
                    elapsed = value;
                }
            }
            // 보스 도전을 시작한 시각(처음 보스를 조준한 때). 도전 전이면 음수.
            private double bossStart = -1d;
            private int volley = 1;
            // 회복(드론·폭주)을 마지막으로 반영한 시각.
            private double healClock;
            // 지금 보스전의 규칙 상태(도전을 시작하면 만든다).
            private CleanupBossFight fight;
            // 출격 부스터를 마지막으로 줄인 시각. 정산한 시간만큼 부스터도 함께 줄어든다.
            private double boostClock;
            // 예산 검사(C): Step 예산을 사격 반복 안에서도 확인해, 넘으면 같은 목표를 다음 Step에서 이어 쏜다.
            private double stepBudgetMs = double.PositiveInfinity;
            private Vector2Int? resumeTarget;
            private CleanupGrid resumeGrid;
            private bool lastBudgetOut;
            // 자동 소비 캐시(A): 소비 결과가 정해지는 입력이 지난 호출 뒤 그대로면 다시 부르지 않는다.
            private bool spendCacheValid;
            private double spendScrap;
            private int spendParts, spendDrawCount, spendOwned, spendMergeable;
            private bool spendPreparing, spendFarming, spendAutoDraw, spendAutoMerge, spendAutoUpgrades;

            /// <summary>healClock부터 to까지 보스를 회복시킨다(남은 드론, 폭주).</summary>
            private void Heal(CleanupGrid grid, double to)
            {
                if (to > healClock)
                    grid.HealBoss(fight.HealBetween(grid, healClock - bossStart, to - bossStart));
                healClock = System.Math.Max(healClock, to);
            }

            public Session(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, Vector2Int cell, double seconds)
            {
                Grid = grid;
                Cell = cell;
                this.run = run;
                this.removed = removed;
                this.seconds = seconds;
                result = new Result { UpgradesBefore = run.Upgrades.Levels, LevelsBefore = Levels(run) };
                crateStart = run.CrateParts;
                crateChipStart = run.CrateChips;
                ownedAtStart = run.OwnedWeapons;
                random = new System.Random(run.Stage * 7349 + 101);
                // 보스 실패 뒤 반복 청소 중에 앱을 껐으면 재도전 준비이므로 강화를 먼저 한다(F1·F4 합의).
                ApplyAutomaticSpending(run, ref result, preparingBossRetry: run.Farming);
            }

            public CleanupGrid Grid { get; private set; }
            public Vector2Int Cell { get; private set; }
            public bool Done { get; private set; }
            /// <summary>지금까지 계산에 쓴 시간(밀리초)과 Step 호출 수. 실기기 성능 확인용.</summary>
            public double TotalMs { get; private set; }
            public int Steps { get; private set; }

            public Result Result
            {
                get
                {
                    Result value = result;
                    value.AcquiredWeapons = run.OwnedWeapons & ~ownedAtStart;
                    value.CrateParts = run.CrateParts - crateStart;
                    value.CrateChips = run.CrateChips - crateChipStart;
                    return value;
                }
            }

            /// <summary>최대 budgetMs 동안 계산한다. 정산이 끝났으면 true.</summary>
            public bool Step(double budgetMs)
            {
                stepBudgetMs = budgetMs;
                watch.Restart();
                while (!Done && watch.Elapsed.TotalMilliseconds < budgetMs)
                    Done = !Advance();
                TotalMs += watch.Elapsed.TotalMilliseconds;
                Steps++;
                return Done;
            }

            // 잔해 하나(또는 스테이지 전환 하나)만큼 진행한다. 더 진행할 수 없으면 false.
            private bool Advance()
            {
                if (Elapsed >= seconds)
                {
                    ConsumeBoost(seconds);
                    return false;
                }
                CleanupGrid grid = Grid;
                Vector2Int cell = Cell;
                try
                {
                    return AdvanceOne(ref grid, ref cell);
                }
                finally
                {
                    Grid = grid;
                    Cell = cell;
                    // 예산으로 중간에 멈춘 구간에서는 부스터를 줄이지 않는다. 한 번에 계산할 때와 같은 시점에 줄여야 결과가 같다.
                    if (!lastBudgetOut)
                        ConsumeBoost(System.Math.Min(Elapsed, seconds));
                }
            }

            private void ConsumeBoost(double to)
            {
                if (to > boostClock)
                    run.ConsumeBoost(to - boostClock);
                boostClock = System.Math.Max(boostClock, to);
            }

            private bool AdvanceOne(ref CleanupGrid grid, ref Vector2Int cell)
            {
                lastBudgetOut = false;
                if (grid.Remaining == 0)
                {
                    Elapsed += CleanupBalance.StageClearPause;
                    if (Elapsed > seconds)
                        return false;
                    ClearStage(ref grid, run, removed, ref cell, ref result);
                    bossStart = -1d;
                    volley = 1;
                    return true;
                }

                bool resuming = resumeTarget.HasValue && ReferenceEquals(resumeGrid, grid) && grid.ContainsDebris(resumeTarget.Value);
                Vector2Int target = resuming ? resumeTarget.Value : default;
                resumeTarget = null;
                resumeGrid = null;
                if (!resuming && !grid.TryFindTarget(cell, path, out target))
                    return false;
                if (run.InBossFight && grid.HasBoss && bossStart < 0d && grid.IsBoss(target))
                {
                    bossStart = Elapsed;
                    healClock = Elapsed;
                    fight = new CleanupBossFight(run.Info, run.Research, grid, run.Challenge);
                }
                if (!resuming && bossStart >= 0d && grid.IsBoss(target))
                    fight.Guide(grid, cell, path, Elapsed - bossStart);
                BossKind bossKind = CleanupBoss.Kind(run.Info);

                if (!resuming)
                {
                    double stepTime = 1d / run.FlightSpeed;
                    while (path.Count > 0 && Elapsed + stepTime <= seconds)
                    {
                        cell = path.Dequeue();
                        Elapsed += stepTime;
                    }
                    if (path.Count > 0)
                        return false;

                    shots.Begin(Elapsed, run.AimTime);
                }
                int before = removed.Count;
                bool failed = false;
                bool retarget = false;
                bool outOfTime = false;
                bool budgetOut = false;
                int shotsSinceCheck = 0;
                while (grid.ContainsDebris(target))
                {
                    // 사격이 많은 구간(보스전 등)에서도 프레임 예산을 넘기지 않는다. 같은 목표·같은 사격 일정으로 이어진다.
                    if (++shotsSinceCheck >= 16)
                    {
                        shotsSinceCheck = 0;
                        if (watch.Elapsed.TotalMilliseconds >= stepBudgetMs)
                        {
                            budgetOut = true;
                            break;
                        }
                    }
                    // 낮인 쪽이 넘어갔으면 쏘지 않고 자리를 옮긴다(온라인은 프레임마다 같은 함수).
                    if (bossStart >= 0d && fight != null && grid.IsBoss(target) && fight.WantsMove(grid, cell, Elapsed - bossStart))
                    {
                        retarget = true;
                        break;
                    }
                    shots.FrozenSlot = bossStart >= 0d && fight != null && grid.HasBoss ? fight.FrozenSlot : 0;
                    shots.TunedSlot = shots.CloudedSlot = -1;
                    shots.FarOnly = bossStart >= 0d && fight != null && grid.HasBoss && fight.Glaring(Elapsed - bossStart);
                    double next = shots.Next(run);
                    if (bossStart >= 0d && run.InBossFight && grid.HasBoss)
                    {
                        double deadline = bossStart + fight.TimeLimit;
                        double landing = bossStart + CleanupBoss.LandingTime(bossKind, volley);
                        // 물러난 동안 쏠 무기가 하나도 없으면 다음 사격이 끝없이 뒤다. 빛이 꺼지는 사건을 먼저 처리한다.
                        bool waiting = shots.FarOnly && fight.NextEvent < fight.TimeLimit;
                        if (next >= deadline && !waiting)
                        {
                            outOfTime = deadline > seconds;
                            Elapsed = System.Math.Min(deadline, seconds);
                            failed = !outOfTime;
                            break;
                        }
                        // 시간 사건(폭탄 시간 끝, 좌우 이동, 충전, 빙결). 낙하보다 먼저 오면 먼저 처리한다(온라인은 프레임마다 같은 함수).
                        // 사건 시각은 상대 시각 그대로 넘긴다. bossStart를 더했다 빼면 부동소수 오차로 사건 시각보다 작아져
                        // Advance가 아무것도 처리하지 못하고 같은 사건을 끝없이 다시 만난다(해왕성 정산 멈춤, 12-15).
                        double eventTime = fight.NextEvent;
                        double eventAt = bossStart + eventTime;
                        if (next >= eventAt && eventAt <= landing)
                        {
                            if (eventAt > seconds)
                            {
                                outOfTime = true;
                                break;
                            }
                            Heal(grid, eventAt);
                            // 자리를 옮기는 동안 지나간 사건은 시간을 되돌리지 않는다.
                            Elapsed = fight.KeepsClock ? System.Math.Max(Elapsed, eventAt) : eventAt;
                            forbidden.Clear();
                            forbidden.Add(cell);
                            bool aimingBoss = grid.IsBoss(target);
                            CleanupBossFight.Changes changes = fight.Advance(grid, eventTime, forbidden, cell, run);
                            cell = changes.RobotMovedTo ?? cell;
                            run.AddDebris(changes.Added.Count - changes.Removed.Count + (changes.Revived.HasValue ? 1 : 0));
                            if (!grid.ContainsDebris(target) || changes.RobotMovedTo.HasValue || (changes.BossMoved && aimingBoss) || (changes.Added.Count > 0 && aimingBoss))
                            {
                                retarget = true;
                                break;
                            }
                            continue;
                        }
                        if (next >= landing)
                        {
                            if (landing > seconds)
                            {
                                outOfTime = true;
                                break;
                            }
                            Heal(grid, landing);
                            Elapsed = landing;
                            forbidden.Clear();
                            forbidden.Add(cell);
                            var picks = CleanupBoss.PickVolley(run.Info, grid, forbidden, random, CleanupBoss.VolleyReduction(bossKind, run.Research));
                            int landed;
                            if (bossKind == BossKind.Gravity)
                            {
                                var pulled = CleanupBoss.Pull(grid, run.Info, picks, forbidden);
                                landed = pulled.Moves.Count + pulled.Added.Count;
                                run.AddDebris(pulled.Added.Count);
                            }
                            else
                            {
                                List<Vector2Int> cells = CleanupBoss.Land(bossKind, grid, run.Info, picks, forbidden, run.Research.BarrierHealthScale);
                                fight.ArmBombs(grid, cells, landing - bossStart);
                                landed = cells.Count;
                                run.AddDebris(landed);
                            }
                            volley++;
                            // 보스를 쏘던 중 파편이 떨어지면 주변 잔해부터 다시 조준한다(온라인과 같다).
                            if (landed > 0 && (grid.IsBoss(target) || !grid.ContainsDebris(target)))
                            {
                                retarget = true;
                                break;
                            }
                            continue;
                        }
                    }
                    if (next > seconds)
                    {
                        outOfTime = true;
                        break;
                    }
                    if (bossStart >= 0d && run.InBossFight && grid.HasBoss)
                    {
                        // 보스전: 회복을 지금까지 반영하고, 이 사격 시각의 보호막 배율을 쓴다(온라인과 같다).
                        Heal(grid, next);
                        fight.Prepare(grid, cell);
                        grid.BossDamageScale = fight.DamageScale(next - bossStart);
                        fight.Tune(shots, next - bossStart);
                    }
                    Elapsed = next;
                    shots.FireDue(Elapsed, grid, run, removed, cell, target);
                    grid.BossDamageScale = 1d;
                    if (bossStart >= 0d)
                        fight.NoteShots(shots);
                    ApplyAutomaticSpending(run, ref result);
                    if (bossStart >= 0d && run.InBossFight && grid.HasBoss)
                    {
                        // 충전 공격 끊기, 빙결 풀기, 쌍둥이 시간 재기, 껍질 벗기기, 등불 밝히기, 열 식히기, 분열(온라인은 사격 뒤 같은 함수).
                        fight.ChargeHit(grid, Elapsed - bossStart);
                        fight.ThawHit(grid);
                        fight.TwinHit(grid, Elapsed - bossStart);
                        fight.ShellHit(grid, Elapsed - bossStart);
                        fight.LightHit(grid, Elapsed - bossStart);
                        fight.CoolHit(grid);
                        fight.DustHit(grid);
                        forbidden.Clear();
                        if (fight.DotHit(grid, Elapsed - bossStart, forbidden))
                        {
                            run.AddDebris(-forbidden.Count);
                            retarget = true;
                            break;
                        }
                        if (fight.TrySplit(grid))
                        {
                            run.AddDebris(1);
                            retarget = true;
                            break;
                        }
                        // 반사막: 이 사격으로 맞힌 횟수만큼 반사 파편(온라인은 프레임마다 같은 함수).
                        forbidden.Clear();
                        forbidden.Add(cell);
                        int reflected = fight.Reflect(grid, Elapsed - bossStart, forbidden, random).Count;
                        if (reflected > 0)
                        {
                            run.AddDebris(reflected);
                            if (grid.IsBoss(target))
                            {
                                retarget = true;
                                break;
                            }
                        }
                    }
                }

                result.Debris += removed.Count - before;
                if (failed)
                {
                    FailBoss(ref grid, run, removed, ref cell, ref result);
                    bossStart = -1d;
                    volley = 1;
                    return true;
                }
                if (outOfTime)
                    return false;
                lastBudgetOut = budgetOut;
                if (budgetOut)
                {
                    resumeTarget = target;
                    resumeGrid = grid;
                    return true;
                }
                if (retarget)
                    return true;
                Elapsed += CleanupBalance.DepartureTime;
                return true;
            }

            private void ClearStage(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
                ref Vector2Int cell, ref Result result)
            {
                if (run.Farming)
                {
                    // 반복 청소 중. 보스 앞(N-4)이 아니면 다음 스테이지로 간다. 보스 앞이면 재도전 준비로 강화를 먼저 하고,
                    // 예상 피해가 기준을 넘으면 재도전, 부족하면 챕터 첫 스테이지로 돌아간다.
                    ApplyAutomaticSpending(run, ref result, preparingBossRetry: true);
                    if (!run.AtBossGate)
                    {
                        grid = CleanupStage.Build(run.Stage + 1);
                        run.ContinueFarm(grid.Remaining);
                    }
                    else if (run.CanRetryBoss)
                    {
                        grid = CleanupStage.Build(run.Stage + 1);
                        run.AdvanceStage(grid.Remaining);
                    }
                    else
                    {
                        grid = CleanupStage.Build(run.ChapterStart);
                        run.RepeatFarm(grid.Remaining);
                    }
                }
                else
                {
                    if (run.Info.IsBossStage)
                    {
                        result.BossKills++;
                        result.LastBoss = run.Info.Name;
                    }
                    grid = CleanupStage.Build(run.Stage + 1);
                    result.Chips += run.AdvanceStage(grid.Remaining);
                    result.StagesCleared++;
                }
                removed.Clear();
                cell = run.Info.StartCell;
            }

            private void FailBoss(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
                ref Vector2Int cell, ref Result result)
            {
                result.BossFails++;
                grid = CleanupStage.Build(run.ChapterStart);
                run.FailBoss(grid.Remaining);
                // 보스 실패 직후에는 강화를 먼저 하고 남은 고철로 뽑기를 한다(F1·F4 합의).
                ApplyAutomaticSpending(run, ref result, preparingBossRetry: true);
                removed.Clear();
                cell = run.Info.StartCell;
            }

            // 자동 소비는 고철·부품·무기 보유/복제·뽑은 횟수와 자동 설정, 재도전 준비 여부로만 정해진다.
            // 지난 호출 뒤 이 입력이 그대로면 살 수 있는 것이 남아 있지 않으므로(호출이 끝까지 소비한다) 건너뛴다. 결과는 같다.
            private void ApplyAutomaticSpending(CleanupRun run, ref Result result, bool preparingBossRetry = false)
            {
                if (spendCacheValid
                    && spendScrap == run.Scrap && spendParts == run.Parts
                    && spendDrawCount == run.DrawCount && spendOwned == run.OwnedWeapons
                    && spendMergeable == run.MergeableCount
                    && spendPreparing == preparingBossRetry && spendFarming == run.Farming
                    && spendAutoDraw == run.AutoDraw && spendAutoMerge == run.AutoMerge
                    && spendAutoUpgrades == run.AutoUpgrades)
                    return;
                var spending = run.SpendAutomatically(preparingBossRetry);
                result.Draws += spending.Draws;
                result.Merges += spending.Merges;
                result.UpgradeScrap += spending.UpgradeScrap;
                spendCacheValid = true;
                spendScrap = run.Scrap;
                spendParts = run.Parts;
                spendDrawCount = run.DrawCount;
                spendOwned = run.OwnedWeapons;
                spendMergeable = run.MergeableCount;
                spendPreparing = preparingBossRetry;
                spendFarming = run.Farming;
                spendAutoDraw = run.AutoDraw;
                spendAutoMerge = run.AutoMerge;
                spendAutoUpgrades = run.AutoUpgrades;
            }
        }

        public static int[] Levels(CleanupRun run)
        {
            var levels = new int[CleanupCombat.AuxiliaryCount];
            for (int i = 0; i < levels.Length; i++)
                levels[i] = run.IsUnlocked((CleanupWeapon)(i + 1)) ? run.LevelOf((CleanupWeapon)(i + 1)) : -1;
            return levels;
        }

    }
}
