using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>
    /// 카이퍼대 업데이트(12-26). 해왕성 뒤에 챕터가 늘어도 순찰은 출시 때와 같고, 순찰 중이던 저장은 순찰을 이어 가다
    /// 다음 귀환부터 새 챕터를 지난다. 명왕성 보스의 빙결 규칙도 여기서 본다.
    /// </summary>
    internal sealed class KuiperTests
    {
        private const int Launch = CleanupJourney.LaunchFinalStage;
        private const int Pluto = 70;
        private static int Final => CleanupJourney.FinalStage;

        // 출시 코드(여정이 13-5에서 끝나던 때)의 순찰 배치 지문. 순찰 도중 저장이 그대로 맞아야 한다.
        [TestCase(1, "8e6d1d936a8b0fae")]
        [TestCase(5, "b71fcd0904774733")]
        [TestCase(10, "00e20bba57e42130")]
        [TestCase(23, "2535a6eb479b3d70")]
        [TestCase(37, "f831438c9a18a0aa")]
        [TestCase(50, "add50a6bb84d2bac")]
        [TestCase(55, "486b4435bd4322ac")]
        [TestCase(100, "9eb2249607a240dc")]
        public void PatrolStaysAsLaunched(int step, string layout)
        {
            var info = new StageInfo(Final + step);
            Assert.AreEqual(layout, StageLayoutTests.Fingerprint(Final + step, 1));
            Assert.AreEqual(Math.Pow(CleanupStage.HealthGrowth, Launch + step - 1), info.HealthMultiplier, info.HealthMultiplier * 1e-12);
            Assert.AreEqual(Math.Pow(CleanupStage.RewardGrowth, Launch + step - 1), info.RewardMultiplier, info.RewardMultiplier * 1e-12);
            int chapter = (Launch + step - 1) / 5 + 1;
            Assert.AreEqual(info.IsBossStage ? chapter * 3 : chapter, CleanupResearch.ChipsFor(info));
        }

        [Test]
        public void KuiperContinuesTheCurveAfterNeptune()
        {
            var first = new StageInfo(Launch + 1);
            Assert.AreEqual("14-1", first.Name);
            Assert.AreEqual("명왕성", first.ChapterName);
            Assert.AreEqual(Math.Pow(CleanupStage.HealthGrowth, Launch), first.HealthMultiplier, first.HealthMultiplier * 1e-12);
            CleanupRun run = TestRuns.Run(Launch);
            run.AdvanceStage(10);
            Assert.AreEqual("14-1", run.Info.Name);
            Assert.IsFalse(CleanupJourney.Completed(Launch, run.JourneyBest), "여행 지도는 마지막 보스 뒤에 뜬다.");
        }

        /// <summary>출시 버전에서 순찰 stage단계(최고 best)까지 간 저장.</summary>
        private static CleanupSaveData LaunchPatrolSave(int patrol, int best)
        {
            CleanupRun source = TestRuns.Run(Final + patrol);
            CleanupGrid grid = CleanupStage.Build(Final + patrol);
            CleanupSaveData data = CleanupSave.Capture(source, grid, new List<Vector2Int>(), source.Info.StartCell, 1_700_000_000_000L);
            (data.stage, data.patrolStage) = (Launch, patrol);
            (data.bestStage, data.bestPatrolStage) = (Launch, best);
            (data.runCleared, data.runPatrolCleared) = patrol > 1 ? (Launch, patrol - 1) : (Launch, 0);
            return data;
        }

        private static CleanupSaveData Reload(CleanupRun run) => CleanupSave.Decode(JsonUtility.ToJson(
            CleanupSave.Capture(run, CleanupStage.Build(run.Stage), new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L)));

        [Test]
        public void LaunchPatrolSaveContinuesAndMeetsKuiperAfterReturn()
        {
            CleanupSaveData data = CleanupSave.Decode(JsonUtility.ToJson(LaunchPatrolSave(37, 40)));
            Assert.IsNotNull(data, "출시 버전 순찰 저장을 읽지 못했다.");
            var run = new CleanupRun(data, 10);
            Assert.AreEqual("순찰 37", run.Info.Name);
            Assert.AreEqual("순찰 40 (1바퀴)", CleanupJourney.RecordName(run.BestStage));
            Assert.AreEqual(Launch + 1, run.JourneyBest, "13-5를 깬 기록 = 14-1에 이름.");
            Assert.IsFalse(run.ResearchUnlocked(ResearchKind.Deicer), "명왕성 보스를 만나기 전이다.");

            run.AdvanceStage(10);
            Assert.AreEqual("순찰 38", run.Info.Name, "지금 회차 순찰은 이어진다.");
            Assert.AreEqual(Launch + 1, run.JourneyBest);

            // 귀환한 다음 회차. 해왕성을 깨면 명왕성, 명왕성을 깨면 순찰이다.
            CleanupSaveData next = Reload(run);
            (next.stage, next.patrolStage, next.runCleared, next.runPatrolCleared) = (Launch, 0, Launch - 1, 0);
            next.cell = new StageInfo(Launch).StartCell;
            var again = new CleanupRun(next, 10);
            again.AdvanceStage(10);
            Assert.AreEqual("14-1", again.Info.Name);
            Assert.Greater(again.AdvanceStage(10), 0, "처음 지나는 챕터의 칩을 받는다.");
            Assert.AreEqual(Launch + 2, again.JourneyBest);
            Assert.AreEqual("순찰 40 (1바퀴)", CleanupJourney.RecordName(again.BestStage), "순찰 기록은 그대로다.");
        }

        [Test]
        public void JourneyRecordSurvivesSavesWhenLastBossIsNotBeaten()
        {
            CleanupSaveData data = LaunchPatrolSave(3, 12);
            data.bestStage = Final;
            (data.stage, data.patrolStage, data.runCleared, data.runPatrolCleared) = (Final, 0, Final - 1, 0);
            data.cell = new StageInfo(Final).StartCell;
            CleanupSaveData first = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(first);
            CleanupRun run = new(Reload(new CleanupRun(first, 10)), 10);
            Assert.AreEqual(Final, run.JourneyBest, "마지막 보스 앞 기록이 깬 것으로 바뀌었다.");
            int before = run.JourneyBest;
            run.AdvanceStage(10);
            Assert.AreEqual("순찰 1", run.Info.Name);
            Assert.IsTrue(CleanupJourney.Completed(before, run.JourneyBest), "순찰 기록이 있어도 새 여정을 처음 마치면 지도가 뜬다.");
            CleanupRun saved = new(Reload(run), 10);
            Assert.AreEqual(Final + 1, saved.JourneyBest);
            Assert.AreEqual(Final + 12, saved.BestStage);
        }

        [Test]
        public void QaJumpToPlutoDoesNotFinishTheJourney()
        {
            CleanupSaveData data = LaunchPatrolSave(37, 40);
            CleanupQa.JumpTo(data, Launch + 1);
            Assert.AreEqual((Launch + 1, 40), (data.bestStage, data.bestPatrolStage));
            CleanupQa.JumpTo(data, Final + 60);
            Assert.AreEqual((Final + 1, 60), (data.bestStage, data.bestPatrolStage));
        }

        private static readonly HashSet<Vector2Int> None = new();

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) PlutoFight(int slots, int deicer = 0)
        {
            CleanupSaveData data = TestRuns.Save(Pluto);
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.weaponCopies[CleanupCombat.LevelCount * ((int)CleanupWeapon.Pulse - 1)] = 1;
            data.weaponCopies[CleanupCombat.LevelCount * ((int)CleanupWeapon.Focused - 1)] = 1;
            data.auxiliary = new[]
            {
                slots > 0 ? CleanupWeapon.Pulse : CleanupWeapon.Laser, slots > 1 ? CleanupWeapon.Focused : CleanupWeapon.Laser
            };
            data.research[(int)ResearchKind.Deicer] = deicer;
            CleanupGrid grid = CleanupStage.Build(Pluto);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), run);
        }

        private static Vector2Int Ice(CleanupGrid grid) =>
            grid.DebrisCells.Single(e => e.Value.Special == DebrisSpecial.Ice).Key;

        [Test]
        public void FreezeStopsOneAuxiliaryUntilTheIceBreaks()
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupRun run) = PlutoFight(2);
            Assert.AreEqual(CleanupBoss.FreezeFirst, fight.NextEvent, 1e-9);
            Assert.IsFalse(fight.Advance(grid, 4.9d, None, null, run).Any);
            CleanupBossFight.Changes changes = fight.Advance(grid, CleanupBoss.FreezeFirst, None, null, run);
            Assert.That(changes.FrozeSlot, Is.InRange(1, 2));
            Assert.AreEqual(changes.FrozeSlot, fight.FrozenSlot);
            Vector2Int ice = Ice(grid);
            CollectionAssert.AreEqual(new[] { ice }, changes.Added);
            CollectionAssert.Contains(CleanupBoss.AttackRing(grid).ToArray(), ice);

            var shots = new CleanupShots { FrozenSlot = fight.FrozenSlot };
            var fired = new HashSet<CleanupWeapon>();
            shots.Begin(0d, 0d);
            shots.FireDue(0d, grid, run, new List<Vector2Int>(), ice + Vector2Int.down * 2, grid.BossCenter, (weapon, _, _) => fired.Add(weapon));
            CollectionAssert.DoesNotContain(fired, run.WeaponAt(fight.FrozenSlot), "언 무기가 쏘았다.");
            Assert.Greater(shots.Next(run), 0d);

            Assert.IsFalse(fight.ThawHit(grid), "얼음이 남아 있는데 풀렸다.");
            grid.TryHit(ice, double.MaxValue, out _, out _, out _);
            Assert.IsTrue(fight.ThawHit(grid));
            Assert.AreEqual(0, fight.FrozenSlot);
            Assert.IsFalse(fight.ThawHit(grid));
            Assert.AreEqual(CleanupBoss.FreezeFirst + CleanupBoss.FreezePeriod, fight.NextEvent, 1e-9);
            shots.FrozenSlot = fight.FrozenSlot;
            Assert.AreEqual(0d, shots.Next(run), "풀린 무기는 바로 쏠 수 있다.");
        }

        [TestCase(0, 8d)]
        [TestCase(1, 6d)]
        [TestCase(2, 4d)]
        public void FreezeEndsByItselfAndDeicerShortensIt(int level, double seconds)
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupRun run) = PlutoFight(1, level);
            fight.Advance(grid, CleanupBoss.FreezeFirst, None, null, run);
            Assert.AreEqual(1, fight.FrozenSlot, "장착한 칸만 언다.");
            Assert.AreEqual(CleanupBoss.FreezeFirst + seconds, fight.NextEvent, 1e-9);
            Assert.IsTrue(fight.Advance(grid, fight.NextEvent, None, null, run).Thawed);
            Assert.AreEqual(0, fight.FrozenSlot);
        }

        [Test]
        public void NoAuxiliaryOrNoRoomSkipsTheFreeze()
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupRun run) = PlutoFight(0);
            Assert.IsFalse(fight.Advance(grid, CleanupBoss.FreezeFirst, None, null, run).Any);
            Assert.AreEqual(CleanupBoss.FreezeFirst + CleanupBoss.FreezePeriod, fight.NextEvent, 1e-9);

            (grid, fight, run) = PlutoFight(1);
            var all = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            Assert.IsFalse(fight.Advance(grid, CleanupBoss.FreezeFirst, all, null, run).Any, "풀 방법이 없는 빙결이 생겼다.");
            Assert.AreEqual(0, fight.FrozenSlot);
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflinePlutoFightEnds(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Pluto).HealthMultiplier * strength);
            CleanupSaveData data = TestRuns.Save(Pluto, upgrades: new[] { attack, 0, 0, 0 }, research: research);
            data.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            data.weaponCopies[CleanupCombat.LevelCount * ((int)CleanupWeapon.Focused - 1)] = 1;
            data.auxiliary = new[] { CleanupWeapon.Focused, CleanupWeapon.Laser };
            data.autoDraw = data.autoMerge = false;
            CleanupGrid grid = CleanupStage.Build(Pluto);
            var run = new CleanupRun(data, grid.Remaining);
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, new List<Vector2Int>(), ref cell, 300d);
            if (wins)
                Assert.AreEqual((true, 0), (result.BossKills >= 1, result.BossFails));
            else
                Assert.GreaterOrEqual(result.BossFails, 1);
        }

        [Test]
        public void DeicerOpensAtPlutoAndFirstMeetingExplains()
        {
            Assert.IsFalse(TestRuns.Run(Pluto - 1).ResearchUnlocked(ResearchKind.Deicer));
            CleanupRun run = TestRuns.Run(Pluto);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.Deicer));
            Assert.AreEqual(BossKind.Freeze, CleanupResearch.WeaknessPattern(ResearchKind.Deicer));
            Assert.AreEqual(42, new CleanupResearch().Cost(ResearchKind.Deicer));
            Assert.AreEqual("명왕성 무기 어는 시간 100% → 75%", new CleanupResearch().EffectText(ResearchKind.Deicer));
            StringAssert.StartsWith("빙결:", run.MeetBossPatterns());
        }

        private const int Arrokoth = 75;

        private static (CleanupGrid Grid, CleanupBossFight Fight, CleanupRun Run) TwinFight(int cut = 0)
        {
            CleanupSaveData data = TestRuns.Save(Arrokoth);
            data.research[(int)ResearchKind.TwinCut] = cut;
            CleanupGrid grid = CleanupStage.Build(Arrokoth);
            var run = new CleanupRun(data, grid.Remaining);
            return (grid, new CleanupBossFight(run.Info, run.Research, grid), run);
        }

        [Test]
        public void TwinsStartApartAndShareHealthAndReward()
        {
            (CleanupGrid grid, _, CleanupRun run) = TwinFight();
            Vector2Int[] parts = grid.BossParts.ToArray();
            CollectionAssert.AreEquivalent(new[] { run.Info.BossCenter + Vector2Int.left, run.Info.BossCenter + Vector2Int.right }, parts);
            Assert.AreEqual(grid.BossMaxHealth, grid.BossHealth, grid.BossMaxHealth * 1e-9);
            (_, double reward) = CleanupStage.BossStats(run.Info);
            double paid = 0d;
            foreach (Vector2Int part in parts)
            {
                Assert.IsTrue(grid.TryHit(part, double.MaxValue, out double got, out _, out _));
                paid += got;
            }
            Assert.AreEqual(reward, paid, reward * 1e-9);
            Assert.IsFalse(grid.HasBoss);
        }

        [TestCase(0, 0.3d)]
        [TestCase(1, 0.225d)]
        [TestCase(2, 0.15d)]
        public void LoneTwinRevivesTheOtherWithoutPayingAgain(int cut, double ratio)
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = TwinFight(cut);
            Assert.IsFalse(fight.TwinHit(grid, 1d), "둘 다 살아 있다.");
            Vector2Int first = grid.BossParts.First();
            grid.TryHit(first, double.MaxValue, out _, out _, out _);
            int left = grid.Remaining;
            Assert.IsTrue(fight.TwinHit(grid, 3d));
            Assert.IsFalse(fight.TwinHit(grid, 4d), "시간을 다시 재면 안 된다.");
            Assert.AreEqual(3d + CleanupBoss.TwinWindow, fight.NextEvent, 1e-9);
            Assert.IsFalse(fight.Advance(grid, fight.NextEvent - 0.01d, None).Any);
            Assert.AreEqual(first, fight.Advance(grid, fight.NextEvent, None).Revived);
            Assert.AreEqual(left + 1, grid.Remaining);
            Assert.AreEqual(ratio, grid.PartHealthRatio(first), 1e-9);
            Assert.IsTrue(double.IsPositiveInfinity(fight.NextEvent));

            Assert.IsTrue(grid.TryHit(first, double.MaxValue, out double again, out _, out _));
            Assert.AreEqual(0d, again, "되살아난 덩어리의 보상을 두 번 줬다.");
            Assert.IsTrue(fight.TwinHit(grid, 20d), "다시 부수면 시간을 새로 잰다.");
        }

        [Test]
        public void BreakingBothInTimeEndsTheFight()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = TwinFight();
            Vector2Int[] parts = grid.BossParts.ToArray();
            grid.TryHit(parts[1], double.MaxValue, out _, out _, out _);
            fight.TwinHit(grid, 1d);
            grid.TryHit(parts[0], double.MaxValue, out _, out _, out _);
            Assert.IsFalse(grid.HasBoss);
            Assert.IsNull(fight.Advance(grid, 60d, None).Revived, "다 부순 보스가 되살아났다.");
            Assert.IsFalse(grid.HasBoss);
        }

        [Test]
        public void TwinWaitsWhileItsCellIsBlocked()
        {
            (CleanupGrid grid, CleanupBossFight fight, _) = TwinFight();
            Vector2Int first = grid.BossParts.First();
            grid.TryHit(first, double.MaxValue, out _, out _, out _);
            fight.TwinHit(grid, 0d);
            Assert.IsNull(fight.Advance(grid, CleanupBoss.TwinWindow, new HashSet<Vector2Int> { first }).Revived);
            Assert.AreEqual(CleanupBoss.TwinWindow + CleanupBoss.TwinRetry, fight.NextEvent, 1e-6);
            Assert.AreEqual(first, fight.Advance(grid, fight.NextEvent, None).Revived);
        }

        [Test]
        public void BeatenTwinsStayBeatenAfterReload()
        {
            (CleanupGrid grid, CleanupBossFight fight, CleanupRun run) = TwinFight();
            Vector2Int[] parts = grid.BossParts.ToArray();
            var removed = new List<Vector2Int>();
            void Break(Vector2Int part)
            {
                grid.TryHit(part, double.MaxValue, out _, out _, out _);
                removed.Add(part);
            }
            Break(parts[0]);
            fight.TwinHit(grid, 0d);
            Assert.IsNotNull(fight.Advance(grid, CleanupBoss.TwinWindow, None).Revived);
            Break(parts[1]);
            Break(parts[0]);
            CleanupSaveData saved = CleanupSave.Decode(JsonUtility.ToJson(
                CleanupSave.Capture(run, grid, removed, run.Info.StartCell, 1_700_000_000_000L)));
            CollectionAssert.AreEquivalent(parts, saved.removed, "되살아났던 덩어리가 두 번 적히거나 빠졌다.");
        }

        [TestCase(0.5d, false)]
        [TestCase(6d, true)]
        public void OfflineTwinFightEndsTheSameEveryTime(double strength, bool wins)
        {
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(Arrokoth).HealthMultiplier * strength);
            (CleanupOffline.Result, int, double) Settle()
            {
                CleanupSaveData data = TestRuns.Save(Arrokoth, upgrades: new[] { attack, 0, 0, 0 }, research: (int[])research.Clone());
                data.autoDraw = data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Arrokoth);
                var run = new CleanupRun(data, grid.Remaining);
                Vector2Int cell = run.Info.StartCell;
                CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, new List<Vector2Int>(), ref cell, 300d);
                return (result, run.Stage, run.CreditedScrap);
            }
            (CleanupOffline.Result first, int stage, double scrap) = Settle();
            (CleanupOffline.Result second, int stageAgain, double scrapAgain) = Settle();
            Assert.AreEqual((stage, scrap, first.Debris), (stageAgain, scrapAgain, second.Debris));
            if (wins)
                Assert.AreEqual((true, 0, true), (first.BossKills >= 1, first.BossFails, stage > Arrokoth));
            else
                Assert.GreaterOrEqual(first.BossFails, 1);
        }

        [Test]
        public void TwinCutOpensAtArrokothAndFirstMeetingExplains()
        {
            Assert.IsFalse(TestRuns.Run(Arrokoth - 1).ResearchUnlocked(ResearchKind.TwinCut));
            CleanupRun run = TestRuns.Run(Arrokoth);
            Assert.IsTrue(run.ResearchUnlocked(ResearchKind.TwinCut));
            Assert.AreEqual(BossKind.Twin, CleanupResearch.WeaknessPattern(ResearchKind.TwinCut));
            Assert.AreEqual(45, new CleanupResearch().Cost(ResearchKind.TwinCut));
            StringAssert.StartsWith("쌍둥이:", run.MeetBossPatterns());
        }

        [Test]
        public void KuiperAchievementNeedsArrokothNotPatrol()
        {
            Achievement kuiper = CleanupAchievements.All.Single(a => a.Honor == "카이퍼대 개척자");
            var veteran = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(LaunchPatrolSave(37, 40))), 10);
            Assert.AreEqual((15L, 14L), (kuiper.Target, kuiper.Progress(veteran)), "순찰 기록으로 달성되면 안 된다.");
            Assert.AreEqual(15L, kuiper.Progress(TestRuns.Run(Arrokoth - 4)));
        }
    }
}
