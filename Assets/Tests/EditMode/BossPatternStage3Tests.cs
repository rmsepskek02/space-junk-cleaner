using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 전용 패턴 3단계(12-15): 토성 고리 분열, 충전 공격, 조합 보스(토성 관측 구역·해왕성).</summary>
    internal sealed class BossPatternStage3Tests
    {
        private const int Ring = 50;
        private const int Observatory = 55;
        private const int Uranus = 60;
        private const int Neptune = 65;

        private static CleanupResearch Research(ResearchKind kind, int level)
        {
            var research = new CleanupResearch();
            for (int i = 0; i < level; i++)
                research.Add(kind);
            return research;
        }

        private static void Damage(CleanupGrid grid, Vector2Int cell, double amount) =>
            grid.TryHit(cell, amount, out _, out _, out _);

        [Test]
        public void DestinationBossesUseStage3PatternsAndCombos()
        {
            CollectionAssert.AreEqual(new[] { BossKind.Split }, CleanupBoss.Patterns(new StageInfo(Ring)));
            CollectionAssert.AreEqual(new[] { BossKind.Charge, BossKind.Reflect }, CleanupBoss.Patterns(new StageInfo(Observatory)));
            CollectionAssert.AreEqual(new[] { BossKind.Station }, CleanupBoss.Patterns(new StageInfo(Uranus)));
            CollectionAssert.AreEqual(new[] { BossKind.Charge, BossKind.Split }, CleanupBoss.Patterns(new StageInfo(Neptune)));
            Assert.AreEqual(10, CleanupBoss.FirstChapter(BossKind.Split));
            Assert.AreEqual(11, CleanupBoss.FirstChapter(BossKind.Charge));
            Assert.AreEqual(5, CleanupBoss.FirstChapter(BossKind.Reflect), "조합에 들어 있어도 처음 쓰는 곳은 금성이다.");
            // 순찰 1바퀴 해왕성 구역도 같은 조합.
            int patrolNeptune = CleanupJourney.FinalStage + 10 * CleanupStage.StagesPerChapter;
            CollectionAssert.AreEqual(new[] { BossKind.Charge, BossKind.Split }, CleanupBoss.Patterns(new StageInfo(patrolNeptune)));
        }

        [Test]
        public void BossSplitsAtHalfIntoTwoSmallBossesWithoutHealing()
        {
            var info = new StageInfo(Ring);
            CleanupGrid grid = CleanupStage.Build(Ring);
            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            Vector2Int center = grid.BossCenter;
            double max = grid.BossMaxHealth;
            int before = grid.Remaining;

            Damage(grid, center, max * 0.45d);
            Assert.IsFalse(fight.TrySplit(grid), "절반 위에서는 나뉘지 않는다.");
            Damage(grid, center, max * 0.15d);
            Assert.IsTrue(fight.TrySplit(grid));
            Assert.IsTrue(grid.IsSplit);
            Assert.IsFalse(fight.TrySplit(grid), "한 번만 나뉜다.");
            Assert.AreEqual(before + 1, grid.Remaining);
            CollectionAssert.AreEqual(new[] { center + Vector2Int.left, center + Vector2Int.right }, grid.BossParts.ToArray());
            Assert.IsFalse(grid.ContainsDebris(center), "가운데 칸은 비어 공격 자리가 된다.");
            Assert.AreEqual(max, grid.BossMaxHealth);
            Assert.AreEqual(max * 0.4d, grid.BossHealth, max * 1e-9, "둘의 체력 합은 나뉠 때 남은 체력.");
            Assert.AreEqual(1d, grid.PartHealthRatio(center + Vector2Int.left), 1e-9);

            // 공격 자리는 작은 보스마다 상하좌우.
            var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            Assert.IsTrue(ring.Contains(center));
            Assert.IsTrue(ring.Contains(center + new Vector2Int(-1, 1)));
            Assert.IsFalse(ring.Contains(center + new Vector2Int(-1, 2)));

            Damage(grid, center + Vector2Int.left, max);
            Assert.IsTrue(grid.HasBoss, "하나만 부수면 아직 이기지 않았다.");
            Assert.AreEqual(center + Vector2Int.right, grid.BossCenter);
            Assert.AreEqual(max * 0.2d, grid.BossHealth, max * 1e-9);
            Damage(grid, center + Vector2Int.right, max);
            Assert.IsFalse(grid.HasBoss);
            Assert.AreEqual(before - 1, grid.Remaining);
        }

        [TestCase(Ring)]
        [TestCase(Neptune)]
        public void BeatenSplitBossStaysBeatenAfterReload(int stage)
        {
            // 분열한 보스를 다 부수고 파편만 남은 채 저장한다. 다시 열 때 보스가 되살아나면 보상을 두 번 받는다.
            CleanupSaveData data = TestRuns.Save(stage);
            CleanupGrid grid = CleanupStage.Build(stage);
            var run = new CleanupRun(data, grid.Remaining);
            var fight = new CleanupBossFight(run.Info, run.Research, grid);
            var removed = new List<Vector2Int>();
            Damage(grid, grid.BossCenter, grid.BossMaxHealth * 0.5d);
            Assert.IsTrue(fight.TrySplit(grid));
            foreach (Vector2Int part in grid.BossParts.ToArray())
            {
                Damage(grid, part, grid.BossMaxHealth);
                removed.Add(part);
            }
            Assert.IsFalse(grid.HasBoss);
            CleanupSaveData saved = CleanupSave.Decode(JsonUtility.ToJson(
                CleanupSave.Capture(run, grid, removed, run.Info.StartCell, 1_700_000_000_000L)));
            Assert.IsNotNull(saved);
            CollectionAssert.AreEqual(new[] { run.Info.BossCenter }, saved.removed);
        }

        [Test]
        public void SplitSuppressShrinksTheSmallBossesAndHealIsShared()
        {
            CleanupGrid grid = CleanupStage.Build(Ring);
            var fight = new CleanupBossFight(new StageInfo(Ring), Research(ResearchKind.SplitSuppress, 2), grid);
            double max = grid.BossMaxHealth;
            Damage(grid, grid.BossCenter, max * 0.5d);
            Assert.IsTrue(fight.TrySplit(grid));
            Assert.AreEqual(max * 0.5d * 0.7d, grid.BossHealth, max * 1e-9);
            foreach (Vector2Int part in grid.BossParts.ToArray())
                Damage(grid, part, max * 0.1d);
            grid.HealBoss(max * 0.04d);
            Assert.AreEqual(max * 0.19d, grid.BossHealth, max * 1e-9, "회복은 작은 보스 둘에 반씩.");
            Assert.AreEqual(0.095d / 0.175d, grid.PartHealthRatio(grid.BossParts.First()), 1e-9);
        }

        [Test]
        public void ChargeStartsOnScheduleAndBreakingItDoublesDamage()
        {
            CleanupGrid grid = CleanupStage.Build(Observatory);
            var fight = new CleanupBossFight(new StageInfo(Observatory), new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            Assert.AreEqual(CleanupBoss.ChargeFirst, fight.NextEvent, 1e-9);
            Damage(grid, grid.BossCenter, grid.BossMaxHealth * 0.2d);
            Assert.IsFalse(fight.ChargeHit(grid, 5d), "충전 전 피해는 세지 않는다.");
            CleanupBossFight.Changes started = fight.Advance(grid, CleanupBoss.ChargeFirst, none);
            Assert.IsTrue(started.ChargeStarted);
            Assert.IsTrue(fight.Charging);
            Assert.AreEqual(0d, fight.ChargeProgress(grid), 1e-9);

            Damage(grid, grid.BossCenter, grid.BossMaxHealth * 0.05d);
            Assert.AreEqual(0.625d, fight.ChargeProgress(grid), 1e-6);
            Assert.IsFalse(fight.ChargeHit(grid, 9d));
            Damage(grid, grid.BossCenter, grid.BossMaxHealth * 0.03d);
            Assert.IsTrue(fight.ChargeHit(grid, 9d));
            Assert.IsFalse(fight.Charging);
            Assert.AreEqual(CleanupBoss.ChargeBrokenDamage, fight.DamageScale(11.9d), 1e-9);
            Assert.AreEqual(1d, fight.DamageScale(12d), 1e-9);
            Assert.AreEqual(CleanupBoss.ChargeFirst + CleanupBoss.ChargePeriod, fight.NextEvent, 1e-9);
            Assert.IsFalse(fight.Advance(grid, 19.9d, none).Any, "끊은 충전은 실패하지 않는다.");
        }

        [Test]
        public void UnbrokenChargeHealsAndScattersFragments()
        {
            CleanupGrid grid = CleanupStage.Build(Observatory);
            var fight = new CleanupBossFight(new StageInfo(Observatory), new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            double max = grid.BossMaxHealth;
            Damage(grid, grid.BossCenter, max * 0.5d);
            int before = grid.Remaining;
            fight.Advance(grid, CleanupBoss.ChargeFirst, none);
            CleanupBossFight.Changes failed = fight.Advance(grid, CleanupBoss.ChargeFirst + CleanupBoss.ChargeDuration, none);
            Assert.IsTrue(failed.ChargeFailed);
            Assert.IsTrue(failed.Healed);
            Assert.AreEqual(max * 0.6d, grid.BossHealth, max * 1e-9);
            Assert.Greater(failed.Added.Count, 0);
            Assert.LessOrEqual(failed.Added.Count, CleanupBoss.ChargeFragments);
            Assert.AreEqual(before + failed.Added.Count, grid.Remaining);
            Assert.IsTrue(CleanupBoss.AttackRing(grid).Any(grid.IsEmpty), "빈 공격 자리를 남긴다.");
            Assert.AreEqual(CleanupBoss.ChargeFirst + CleanupBoss.ChargePeriod, fight.NextEvent, 1e-9);
        }

        [Test]
        public void CoreJamResearchLowersTheBreakThreshold()
        {
            foreach ((int level, double ratio) in new[] { (0, 0.08d), (1, 0.06d), (2, 0.04d) })
            {
                CleanupGrid grid = CleanupStage.Build(Observatory);
                var fight = new CleanupBossFight(new StageInfo(Observatory), Research(ResearchKind.CoreJam, level), grid);
                Assert.AreEqual(grid.BossMaxHealth * ratio, fight.ChargeThreshold(grid), grid.BossMaxHealth * 1e-9, $"핵 교란 Lv.{level}");
            }
        }

        [Test]
        public void NeptuneChargesAfterSplittingToo()
        {
            CleanupGrid grid = CleanupStage.Build(Neptune);
            var fight = new CleanupBossFight(new StageInfo(Neptune), new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            Damage(grid, grid.BossCenter, grid.BossMaxHealth * 0.6d);
            Assert.IsTrue(fight.TrySplit(grid));
            Assert.IsTrue(fight.Advance(grid, CleanupBoss.ChargeFirst, none).ChargeStarted);
            Damage(grid, grid.BossParts.Last(), grid.BossMaxHealth * 0.08d);
            Assert.IsTrue(fight.ChargeHit(grid, 9d), "작은 보스에 준 피해로도 끊는다.");
        }

        [Test]
        public void FirstMeetingExplainsBothComboPatterns()
        {
            CleanupRun run = TestRuns.Run(Observatory);
            string[] lines = run.MeetBossPatterns().Split('\n');
            Assert.AreEqual(2, lines.Length);
            StringAssert.StartsWith("충전 공격:", lines[0]);
            StringAssert.StartsWith("반사막:", lines[1]);

            // 금성에서 반사막을 이미 봤으면 충전 공격만.
            CleanupSaveData data = TestRuns.Save(Observatory);
            data.bossPatternsSeen = 1 << (int)BossKind.Reflect;
            var seen = new CleanupRun(data, 10);
            StringAssert.StartsWith("충전 공격:", seen.MeetBossPatterns());
            Assert.IsFalse(TestRuns.Run(Observatory).MeetBossPatterns().Contains("분열"));
        }

        [TestCase(Ring)]
        [TestCase(Observatory)]
        [TestCase(Neptune)]
        public void OfflineWeakFightFailsWithoutStalling(int stage)
        {
            // 공격력 레벨은 int라 13챕터에서 넘치므로 TestRuns.Damage로 연구와 나눠 맞춘다.
            (int attack, int[] research) = TestRuns.Damage(new StageInfo(stage).HealthMultiplier * 0.5d);
            CleanupSaveData data = TestRuns.Save(stage, upgrades: new[] { attack, 0, 0, 0 }, research: research);
            CleanupGrid grid = CleanupStage.Build(stage, data.layoutVersion);
            var run = new CleanupRun(data, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 300d);
            Assert.GreaterOrEqual(result.BossFails, 1,
                $"잡음 {result.BossKills}, 스테이지 {run.Stage}, 잔해 {result.Debris}, 남은 {grid.Remaining}, 보스 {grid.HasBoss} {grid.BossHealth / System.Math.Max(1d, grid.BossMaxHealth):0.00}, 칸 {cell}");
        }

        [Test]
        public void OfflineNeptuneSettlementAlwaysFinishes()
        {
            // 시간 사건 시각을 bossStart에 더했다 빼던 때는 부동소수 오차로 사건이 처리되지 않아 k=1.0에서 정산이 끝나지 않았다(12-15).
            foreach (double k in new[] { 0.8d, 1d, 1.2d, 1.4d })
            {
                (int attack, int[] research) = TestRuns.Damage(new StageInfo(Neptune).HealthMultiplier * k);
                CleanupSaveData data = TestRuns.Save(Neptune, upgrades: new[] { attack, 0, 0, 0 }, research: research);
                data.autoDraw = false;
                data.autoMerge = false;
                CleanupGrid grid = CleanupStage.Build(Neptune, data.layoutVersion);
                var run = new CleanupRun(data, grid.Remaining);
                var removed = new List<Vector2Int>();
                Vector2Int cell = run.Info.StartCell;
                CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 400d);
                Assert.GreaterOrEqual(result.BossKills + result.BossFails, 1, $"k={k}");
            }
        }

        [Test]
        public void OfflineRingFightSplitsAndKillsBothParts()
        {
            // 충분한 공격력이면 분열한 뒤 둘 다 부수고 다음 스테이지로 간다. 잔해 수에 작은 보스 하나가 더해진다.
            CleanupSaveData data = TestRuns.Save(Ring, upgrades: new[] { (int)(new StageInfo(Ring).HealthMultiplier * 3d), 0, 0, 0 });
            CleanupGrid grid = CleanupStage.Build(Ring, data.layoutVersion);
            int layout = grid.Remaining;
            var run = new CleanupRun(data, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 120d);
            Assert.AreEqual(1, result.BossKills, $"실패 {result.BossFails}");
            Assert.Greater(run.Stage, Ring);
            Assert.GreaterOrEqual(result.Debris, layout + 1);
        }

        [Test]
        public void Stage3WeaknessResearchOpensByChapter()
        {
            Assert.IsFalse(TestRuns.Run(Ring - 1).ResearchUnlocked(ResearchKind.SplitSuppress));
            Assert.IsTrue(TestRuns.Run(Ring).ResearchUnlocked(ResearchKind.SplitSuppress));
            Assert.IsFalse(TestRuns.Run(Ring).ResearchUnlocked(ResearchKind.CoreJam));
            Assert.IsTrue(TestRuns.Run(Observatory).ResearchUnlocked(ResearchKind.CoreJam));
            var research = new CleanupResearch();
            Assert.AreEqual(30, research.Cost(ResearchKind.SplitSuppress));
            Assert.AreEqual(33, research.Cost(ResearchKind.CoreJam));
            research.Add(ResearchKind.CoreJam);
            Assert.AreEqual(88, research.Cost(ResearchKind.CoreJam));
        }
    }
}
