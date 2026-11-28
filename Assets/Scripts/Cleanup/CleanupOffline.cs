using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal static class CleanupOffline
    {
        public struct Result
        {
            public int Debris;
            public int StagesCleared;
            public int Chips;
            public int BossKills;
            public int BossFails;
            public string LastBoss;
            public int[] UpgradesBefore;
            public double DrawScrap;
            public double UpgradeScrap;
            public int AcquiredWeapons;
        }

        public static Result Advance(ref CleanupGrid grid, CleanupRun run, List<Vector2Int> removed,
            ref Vector2Int cell, double seconds)
        {
            var result = new Result { UpgradesBefore = run.Upgrades.Levels };
            int ownedAtStart = run.OwnedWeapons;
            var path = new Queue<Vector2Int>();
            var forbidden = new HashSet<Vector2Int>();
            var shots = new CleanupShots();
            CleanupGrid current = grid;
            Vector2Int position = cell;
            double elapsed = 0d;
            double bossStart = double.PositiveInfinity;
            int volley = 1;
            var random = new System.Random(run.Stage * 7349 + 101);

            AddSpending(run.SpendAutomatically(), ref result);
            while (elapsed < seconds)
            {
                if (current.Remaining == 0)
                {
                    elapsed += CleanupBalance.StageClearPause;
                    if (elapsed > seconds)
                        break;
                    ClearStage();
                    continue;
                }

                if (!current.TryFindTarget(position, path, out Vector2Int target))
                    break;

                bool aimingAtBoss = current.IsBoss(target);
                if (aimingAtBoss && double.IsPositiveInfinity(bossStart))
                    bossStart = elapsed;

                bool interrupted = false;
                while (path.Count > 0)
                {
                    if (!AdvanceTime(elapsed + 1d / run.FlightSpeed, aimingAtBoss))
                    {
                        interrupted = true;
                        break;
                    }
                    position = path.Dequeue();
                }
                if (interrupted)
                    continue;

                shots.Begin(elapsed, run.AimTime);
                while (current.ContainsDebris(target))
                {
                    if (!AdvanceTime(shots.Next(run), aimingAtBoss))
                    {
                        interrupted = true;
                        break;
                    }

                    int before = removed.Count;
                    bool hadBoss = current.HasBoss;
                    shots.FireDue(elapsed, current, run, removed, position, target);
                    if (hadBoss && !current.HasBoss)
                    {
                        result.BossKills++;
                        result.LastBoss = run.Info.Name;
                    }
                    if (removed.Count != before)
                    {
                        result.Debris += removed.Count - before;
                        AddSpending(run.SpendAutomatically(), ref result);
                    }
                }
                if (!interrupted)
                    AdvanceTime(elapsed + CleanupBalance.DepartureTime, aimingAtBoss: false);
            }

            result.AcquiredWeapons = run.OwnedWeapons & ~ownedAtStart;
            grid = current;
            cell = position;
            return result;

            bool AdvanceTime(double until, bool aimingAtBoss)
            {
                double horizon = Math.Min(until, seconds);
                while (current.HasBoss && !double.IsPositiveInfinity(bossStart))
                {
                    double failure = bossStart + CleanupBoss.TimeLimit;
                    double landing = bossStart + CleanupBoss.LandingTime(volley);
                    if (failure <= horizon && failure <= landing)
                    {
                        elapsed = failure + CleanupBalance.StageClearPause;
                        result.BossFails++;
                        current = CleanupStage.Build(run.Stage - 1);
                        run.FailBoss(current.Remaining);
                        AddSpending(run.SpendAutomatically(preparingBossRetry: true), ref result);
                        BeginStage();
                        return false;
                    }
                    if (landing > horizon)
                        break;

                    elapsed = landing;
                    volley++;
                    forbidden.Clear();
                    forbidden.Add(position);
                    foreach (Vector2Int coordinate in path)
                        forbidden.Add(coordinate);
                    var picks = CleanupBoss.PickVolley(current, forbidden, random);
                    int landed = CleanupBoss.Land(current, run.Info, picks, forbidden).Count;
                    run.AddDebris(landed);
                    if (aimingAtBoss && landed > 0)
                        return false;
                }

                elapsed = horizon;
                return until <= seconds;
            }

            void ClearStage()
            {
                if (run.Farming)
                {
                    AddSpending(run.SpendAutomatically(forceUpgrade: true), ref result);
                    if (!run.UpgradedSinceFail)
                    {
                        current = CleanupStage.Build(run.Stage);
                        run.RepeatFarm(current.Remaining);
                        BeginStage();
                        return;
                    }
                }

                bool wasFarming = run.Farming;
                current = CleanupStage.Build(run.Stage + 1);
                result.Chips += run.AdvanceStage(current.Remaining);
                if (!wasFarming)
                    result.StagesCleared++;
                BeginStage();
            }

            void BeginStage()
            {
                removed.Clear();
                path.Clear();
                position = run.Info.StartCell;
                bossStart = double.PositiveInfinity;
                volley = 1;
                random = new System.Random(run.Stage * 7349 + 101);
            }
        }

        private static void AddSpending((double DrawScrap, double UpgradeScrap) spending, ref Result result)
        {
            result.DrawScrap += spending.DrawScrap;
            result.UpgradeScrap += spending.UpgradeScrap;
        }
    }
}
