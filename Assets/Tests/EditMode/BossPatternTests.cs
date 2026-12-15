using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 전용 패턴 1단계(12-15): 달 암석 장벽, 금성 반사막, 수성 폭주와 약점 연구·첫 만남 설명.</summary>
    internal sealed class BossPatternTests
    {
        private const int Moon = 20;
        private const int Venus = 25;
        private const int Mercury = 30;

        private static CleanupResearch Research(ResearchKind kind, int level)
        {
            var research = new CleanupResearch();
            for (int i = 0; i < level; i++)
                research.Add(kind);
            return research;
        }

        [Test]
        public void DestinationBossesUseAgreedPatterns()
        {
            Assert.AreEqual(BossKind.Barrier, CleanupBoss.Kind(new StageInfo(Moon)));
            Assert.AreEqual(BossKind.Reflect, CleanupBoss.Kind(new StageInfo(Venus)));
            Assert.AreEqual(BossKind.Rampage, CleanupBoss.Kind(new StageInfo(Mercury)));
            // 순찰은 같은 챕터 데이터를 다시 쓰므로 같은 패턴이 따라간다.
            int patrolMoon = CleanupJourney.FinalStage + CleanupStage.StagesPerChapter;
            Assert.AreEqual(BossKind.Barrier, CleanupBoss.Kind(new StageInfo(patrolMoon)));
            // 기초 3종은 1~3챕터에 그대로.
            Assert.AreEqual(BossKind.Satellite, CleanupBoss.Kind(new StageInfo(5)));
            Assert.AreEqual(BossKind.Station, CleanupBoss.Kind(new StageInfo(10)));
            Assert.AreEqual(BossKind.Cargo, CleanupBoss.Kind(new StageInfo(15)));
            Assert.AreEqual(4, CleanupBoss.FirstChapter(BossKind.Barrier));
            Assert.AreEqual(5, CleanupBoss.FirstChapter(BossKind.Reflect));
            Assert.AreEqual(6, CleanupBoss.FirstChapter(BossKind.Rampage));
        }

        [Test]
        public void BarrierBreakResearchWeakensBarriers()
        {
            var info = new StageInfo(Moon);
            double heavy = CleanupStage.FragmentStats(CleanupBalance.DebrisKind.Heavy, info).Health;
            foreach ((int level, double scale) in new[] { (0, 1d), (1, 0.75d), (2, 0.5d) })
            {
                CleanupResearch research = Research(ResearchKind.BarrierBreak, level);
                Assert.AreEqual(scale, research.BarrierHealthScale, 1e-9);
                CleanupGrid grid = CleanupStage.Build(Moon);
                var picks = CleanupBoss.PickVolley(info, grid, new HashSet<Vector2Int>(), new System.Random(3));
                List<Vector2Int> landed = CleanupBoss.Land(BossKind.Barrier, grid, info, picks, new HashSet<Vector2Int>(), research.BarrierHealthScale);
                Assert.IsNotEmpty(landed);
                foreach (Vector2Int cell in landed)
                    Assert.AreEqual(heavy * CleanupBoss.BarrierHealth * scale, grid.HealthAt(cell), 1e-6);
            }
        }

        [Test]
        public void ReflectScattersOneFragmentPerThreeHitsWhileUp()
        {
            var info = new StageInfo(Venus);
            CleanupGrid grid = CleanupStage.Build(Venus);
            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            var random = new System.Random(5);
            Vector2Int boss = grid.BossCenter;

            // 반사막 밖에서 맞힌 횟수는 버린다.
            for (int i = 0; i < 6; i++)
                grid.TryHit(boss, 1d, out _, out _, out _);
            Assert.IsEmpty(fight.Reflect(grid, 2d, none, random));
            // 반사막 안: 2번 → 없음, 1번 더 → 1개.
            for (int i = 0; i < 2; i++)
                grid.TryHit(boss, 1d, out _, out _, out _);
            Assert.IsEmpty(fight.Reflect(grid, 6.5d, none, random));
            grid.TryHit(boss, 1d, out _, out _, out _);
            IReadOnlyList<Vector2Int> landed = fight.Reflect(grid, 6.6d, none, random);
            Assert.AreEqual(1, landed.Count);
            Assert.IsTrue(grid.ContainsDebris(landed[0]));
            CollectionAssert.Contains(CleanupBoss.AttackRing(grid).ToList(), landed[0]);
            Assert.AreEqual(1, grid.FragmentCount);

            // 많이 맞혀도 남은 파편 8개, 빈 공격 자리 하나를 넘지 않는다.
            for (int i = 0; i < 300; i++)
                grid.TryHit(boss, 1d, out _, out _, out _);
            fight.Reflect(grid, 7d, none, random);
            Assert.LessOrEqual(grid.FragmentCount, CleanupBoss.MaxFragments);
            Assert.GreaterOrEqual(CleanupBoss.AttackRing(grid).Count(grid.IsEmpty), 1);
        }

        [Test]
        public void ReflectAbsorbResearchCutsFragments()
        {
            var info = new StageInfo(Venus);
            int Fragments(int level)
            {
                CleanupGrid grid = CleanupStage.Build(Venus);
                var fight = new CleanupBossFight(info, Research(ResearchKind.ReflectAbsorb, level), grid);
                int total = 0;
                for (int i = 0; i < 30; i++)
                {
                    grid.TryHit(grid.BossCenter, 1d, out _, out _, out _);
                    total += fight.Reflect(grid, 6.5d, new HashSet<Vector2Int>(), new System.Random(i)).Count;
                    // 파편을 바로 치워 자리 제한에 걸리지 않게 한다.
                    foreach (var cell in grid.DebrisCells.Where(e => e.Value.IsFragment).Select(e => e.Key).ToList())
                        grid.RemoveRestoredDebris(cell);
                }
                return total;
            }
            Assert.AreEqual(10, Fragments(0));
            Assert.AreEqual(7, Fragments(1));
            Assert.AreEqual(4, Fragments(2));
        }

        [Test]
        public void RampageHealsInLastTwentySeconds()
        {
            var info = new StageInfo(Mercury);
            CleanupGrid grid = CleanupStage.Build(Mercury);
            double max = grid.BossMaxHealth;
            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            Assert.AreEqual(40d, fight.RampageStart, 1e-9);
            Assert.IsFalse(fight.Rampaging(39.9d));
            Assert.IsTrue(fight.Rampaging(40d));
            Assert.AreEqual(0d, fight.HealBetween(grid, 0d, 40d));
            Assert.AreEqual(max * 0.02d, fight.HealBetween(grid, 40d, 41d), 1e-6);
            Assert.AreEqual(max * 0.02d * 0.5d, fight.HealBetween(grid, 39.5d, 40.5d), 1e-6, "경계에 걸친 구간은 폭주한 만큼만.");
            Assert.AreEqual(max * 0.02d * 20d, fight.HealBetween(grid, 0d, 100d), 1e-6, "제한 시간 뒤는 회복하지 않는다.");

            // 냉각제 Lv.2: 회복 40%. 보스 분석으로 시간이 늘면 폭주 시작도 늦어진다(남은 20초 기준).
            var research = Research(ResearchKind.Coolant, 2);
            research.Add(ResearchKind.BossTime);
            var cooled = new CleanupBossFight(info, research, grid);
            Assert.AreEqual(45d, cooled.RampageStart, 1e-9);
            Assert.AreEqual(max * 0.02d * 0.4d, cooled.HealBetween(grid, 50d, 51d), 1e-6);
        }

        [Test]
        public void OtherBossesDoNotReflectOrRampage()
        {
            CleanupGrid grid = CleanupStage.Build(10);
            var station = new CleanupBossFight(new StageInfo(10), new CleanupResearch(), grid);
            Assert.IsTrue(station.ShieldUp(6d));
            Assert.AreEqual(0.2d, station.DamageScale(6d), 1e-9);
            Assert.IsFalse(station.ReflectUp(6d));
            Assert.IsFalse(station.Rampaging(50d));
            Assert.AreEqual(0d, station.HealBetween(grid, 40d, 60d));
        }

        [Test]
        public void WeaknessResearchOpensAfterMeetingTheBossAndCostsByChapter()
        {
            CleanupRun before = TestRuns.Run(Moon - 1);
            Assert.IsFalse(before.ResearchUnlocked(ResearchKind.BarrierBreak), "달 보스를 만나기 전에는 보이지 않는다.");
            CleanupRun met = TestRuns.Run(Moon);
            Assert.IsTrue(met.ResearchUnlocked(ResearchKind.BarrierBreak));
            Assert.IsFalse(met.ResearchUnlocked(ResearchKind.ReflectAbsorb));
            CleanupRun far = TestRuns.Run(Mercury);
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.ReflectAbsorb));
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.Coolant));
            // 여정 끝에서는 새 약점 연구 8종이 모두 열려 있다.
            CleanupRun end = TestRuns.Run(CleanupJourney.FinalStage);
            foreach (ResearchKind kind in CleanupResearch.All)
                if (CleanupResearch.IsPatternWeakness(kind))
                    Assert.IsTrue(end.ResearchUnlocked(kind), kind.ToString());

            var research = new CleanupResearch();
            Assert.AreEqual(12, research.Cost(ResearchKind.BarrierBreak));
            Assert.AreEqual(15, research.Cost(ResearchKind.ReflectAbsorb));
            Assert.AreEqual(18, research.Cost(ResearchKind.Coolant));
            research.Add(ResearchKind.BarrierBreak);
            Assert.AreEqual(32, research.Cost(ResearchKind.BarrierBreak));
            research.Add(ResearchKind.BarrierBreak);
            Assert.IsTrue(research.IsMaxed(ResearchKind.BarrierBreak));
            Assert.AreEqual("달 장벽 체력 50%(최대)", research.EffectText(ResearchKind.BarrierBreak));
            Assert.AreEqual("수성 폭주 회복 100% → 70%", research.EffectText(ResearchKind.Coolant));
            Assert.AreEqual("보스 대응", CleanupResearch.Group(ResearchKind.Coolant));
            CollectionAssert.Contains(CleanupResearch.All, ResearchKind.CoreJam);
        }

        [Test]
        public void FirstMeetingExplainsPatternOnceAndSurvivesSave()
        {
            CleanupRun run = TestRuns.Run(Venus);
            string text = run.MeetBossPatterns();
            StringAssert.StartsWith("반사막:", text);
            Assert.IsNull(run.MeetBossPatterns(), "두 번째부터는 설명하지 않는다.");

            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            var again = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
            Assert.IsNull(again.MeetBossPatterns());

            Assert.IsNull(TestRuns.Run(10).MeetBossPatterns(), "기초 패턴은 설명이 없다.");
            Assert.IsNull(TestRuns.Run(9).MeetBossPatterns(), "보스 스테이지가 아니면 없다.");
        }

        [Test]
        public void OfflineVenusFightCreatesReflectFragments()
        {
            // 약한 공격력으로 금성 보스와 싸우면(실패) 반사 파편을 치운 만큼 잔해 수가 늘고, 반사 흡수 연구로 줄어든다.
            int Debris(int absorb)
            {
                CleanupSaveData data = TestRuns.Save(Venus, upgrades: new[] { (int)(new StageInfo(Venus).HealthMultiplier * 0.5d), 0, 0, 0 },
                    research: Enumerable.Range(0, CleanupResearch.Count).Select(i => i == (int)ResearchKind.ReflectAbsorb ? absorb : 0).ToArray());
                CleanupGrid grid = CleanupStage.Build(Venus, data.layoutVersion);
                var run = new CleanupRun(data, grid.Remaining);
                var removed = new List<Vector2Int>();
                Vector2Int cell = run.Info.StartCell;
                CleanupOffline.Result first = CleanupOffline.Advance(ref grid, run, removed, ref cell, 300d);
                Assert.GreaterOrEqual(first.BossFails, 1, $"약한 공격력이라 보스를 잡지 못한다(잡음 {first.BossKills}).");
                return first.Debris;
            }
            int plain = Debris(0);
            int absorbed = Debris(2);
            Assert.Greater(plain, absorbed, $"반사 파편: 연구 없음 {plain}, 반사 흡수 Lv.2 {absorbed}");
        }
    }
}
