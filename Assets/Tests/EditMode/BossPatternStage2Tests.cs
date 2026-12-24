using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>목적지 보스 전용 패턴 2단계(12-15): 화성 시한 폭탄, 소행성대 중력장, 목성 좌우 이동과 약점 연구.</summary>
    internal sealed class BossPatternStage2Tests
    {
        private const int Mars = 35;
        private const int Belt = 40;
        private const int Jupiter = 45;

        private static CleanupResearch Research(ResearchKind kind, int level)
        {
            var research = new CleanupResearch();
            for (int i = 0; i < level; i++)
                research.Add(kind);
            return research;
        }

        private static void Damage(CleanupGrid grid, double amount) =>
            grid.TryHit(grid.BossCenter, amount, out _, out _, out _);

        [Test]
        public void DestinationBossesUseStage2Patterns()
        {
            Assert.AreEqual(BossKind.TimeBomb, CleanupBoss.Kind(new StageInfo(Mars)));
            Assert.AreEqual(BossKind.Gravity, CleanupBoss.Kind(new StageInfo(Belt)));
            Assert.AreEqual(BossKind.Sway, CleanupBoss.Kind(new StageInfo(Jupiter)));
            Assert.AreEqual(7, CleanupBoss.FirstChapter(BossKind.TimeBomb));
            Assert.AreEqual(8, CleanupBoss.FirstChapter(BossKind.Gravity));
            Assert.AreEqual(9, CleanupBoss.FirstChapter(BossKind.Sway));
        }

        [Test]
        public void BombsLandAroundTheRingAndExpireIntoHeavyPileThatHealsBoss()
        {
            var info = new StageInfo(Mars);
            CleanupGrid grid = CleanupStage.Build(Mars);
            var none = new HashSet<Vector2Int>();
            var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            var picks = CleanupBoss.PickVolley(info, grid, none, new System.Random(1));
            List<Vector2Int> landed = CleanupBoss.Land(BossKind.TimeBomb, grid, info, picks, none);
            Assert.AreEqual(CleanupBoss.BombsPerVolley, landed.Count);
            foreach (Vector2Int cell in landed)
            {
                Assert.AreEqual(DebrisSpecial.Bomb, grid.SpecialAt(cell));
                Assert.IsFalse(ring.Contains(cell), "폭탄은 공격 자리 밖에 떨어진다.");
                Assert.IsFalse(grid.TryGetDebris(cell, out CleanupGrid.Debris bomb) && bomb.IsFragment);
            }

            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            fight.ArmBombs(grid, landed, 2d);
            Assert.AreEqual(10d, fight.NextEvent, 1e-9);
            Damage(grid, grid.BossMaxHealth * 0.5d);
            double hurt = grid.BossHealth;
            int before = grid.Remaining;

            Assert.IsFalse(fight.Advance(grid, 9.9d, none).Any);
            CleanupBossFight.Changes changes = fight.Advance(grid, 10d, none);
            Assert.AreEqual(0, grid.BombCount);
            CollectionAssert.AreEquivalent(landed, changes.Removed);
            Assert.GreaterOrEqual(changes.Added.Count, landed.Count);
            Assert.LessOrEqual(changes.Added.Count, landed.Count * (1 + CleanupBoss.BombPileExtra));
            foreach (Vector2Int cell in changes.Added)
            {
                Assert.IsTrue(grid.TryGetDebris(cell, out CleanupGrid.Debris pile));
                Assert.AreEqual(CleanupBalance.DebrisKind.Heavy, pile.Kind);
                Assert.IsTrue(pile.IsFragment);
                Assert.IsFalse(ring.Contains(cell) && !landed.Contains(cell), "쌓이는 잔해는 공격 자리를 막지 않는다.");
            }
            Assert.AreEqual(before - landed.Count + changes.Added.Count, grid.Remaining);
            Assert.IsTrue(changes.Healed);
            Assert.AreEqual(hurt + grid.BossMaxHealth * landed.Count * CleanupBoss.BombHeal, grid.BossHealth, 1e-6);
            Assert.IsTrue(double.IsPositiveInfinity(fight.NextEvent));
        }

        [Test]
        public void FuseDelayResearchGivesMoreTime()
        {
            foreach ((int level, double seconds) in new[] { (0, 8d), (1, 10d), (2, 12d) })
            {
                var info = new StageInfo(Mars);
                CleanupGrid grid = CleanupStage.Build(Mars);
                var none = new HashSet<Vector2Int>();
                List<Vector2Int> landed = CleanupBoss.Land(BossKind.TimeBomb, grid, info,
                    CleanupBoss.PickVolley(info, grid, none, new System.Random(2)), none);
                var fight = new CleanupBossFight(info, Research(ResearchKind.FuseDelay, level), grid);
                fight.ArmBombs(grid, landed, 0d);
                Assert.AreEqual(seconds, fight.BombDeadline(landed[0]), 1e-9);
            }
        }

        [Test]
        public void DestroyedBombExplodesIntoTheBossAndNeverExpires()
        {
            var info = new StageInfo(Mars);
            var grid = new CleanupGrid(9, 9);
            grid.AddBoss(new Vector2Int(4, 4), 1e15d, 1d);
            var bomb = new Vector2Int(6, 6);
            grid.Add(bomb, CleanupBalance.DebrisKind.Light, 1d, 1d, special: DebrisSpecial.Bomb);
            var fight = new CleanupBossFight(info, new CleanupResearch(), grid);
            fight.ArmBombs(grid, new[] { bomb }, 0d);
            CleanupRun run = TestRuns.Run(Mars, upgrades: new[] { 1, 0, 0, 0 });
            var removed = new List<Vector2Int>();
            TestRuns.Fire(grid, run, removed, new Vector2Int(7, 7), bomb);
            Assert.IsFalse(grid.ContainsDebris(bomb));
            double heavy = CleanupStage.Stats(CleanupBalance.DebrisKind.Heavy, info).Health;
            Assert.AreEqual(1e15d - heavy * CleanupBoss.BombBlastRatio, grid.BossHealth, 1e15d * 1e-12);
            Assert.IsFalse(fight.Advance(grid, 30d, new HashSet<Vector2Int>()).Any, "터뜨린 폭탄은 시간이 다 돼도 무더기가 되지 않는다.");
        }

        [Test]
        public void GravityPullsNearestDebrisIntoTheRingAndKeepsAnAttackCell()
        {
            var info = new StageInfo(Belt);
            CleanupGrid grid = CleanupStage.Build(Belt);
            var none = new HashSet<Vector2Int>();
            var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
            int before = grid.Remaining;
            Vector2Int center = grid.BossCenter;
            int Distance(Vector2Int c) => Mathf.Max(Mathf.Abs(c.x - center.x), Mathf.Abs(c.y - center.y));
            int nearest = grid.DebrisCells.Where(e => !e.Value.IsBoss && !ring.Contains(e.Key)).Min(e => Distance(e.Key));

            var picks = CleanupBoss.PickVolley(info, grid, none, new System.Random(4));
            Assert.LessOrEqual(picks.Count, CleanupBoss.GravityPull);
            Assert.Greater(picks.Count, 0);
            Assert.IsEmpty(CleanupBoss.Land(BossKind.Gravity, grid, info, picks, none), "중력장은 Land가 아니라 Pull로 처리한다.");
            (List<(Vector2Int From, Vector2Int To)> moves, List<Vector2Int> added) = CleanupBoss.Pull(grid, info, picks, none);
            Assert.IsEmpty(added, "옮길 잔해가 충분하면 새 파편은 없다.");
            Assert.AreEqual(picks.Count, moves.Count);
            Assert.AreEqual(nearest, Distance(moves[0].From));
            foreach ((Vector2Int from, Vector2Int to) in moves)
            {
                Assert.IsTrue(ring.Contains(to));
                Assert.IsFalse(grid.ContainsDebris(from));
                Assert.IsTrue(grid.ContainsDebris(to));
            }
            Assert.AreEqual(before, grid.Remaining);
            Assert.IsTrue(ring.Any(grid.IsEmpty), "빈 공격 자리를 하나 남긴다.");
        }

        [Test]
        public void GravityBringsNewFragmentsWhenNothingIsLeft()
        {
            // AND-T32: 보스전은 로봇이 주변을 다 치운 뒤 시작하므로 끌어올 잔해가 없어도 보스가 가려져야 한다.
            var info = new StageInfo(Belt);
            var none = new HashSet<Vector2Int>();
            foreach (int left in new[] { 0, 1 })
            {
                var grid = new CleanupGrid(9, 9);
                grid.AddBoss(new Vector2Int(4, 4), 100d, 1d);
                if (left == 1)
                    grid.Add(new Vector2Int(0, 0), CleanupBalance.DebrisKind.Metal, 7d, 1d);
                var random = new System.Random(6);
                var pulled = CleanupBoss.Pull(grid, info, CleanupBoss.PickVolley(info, grid, none, random), none);
                Assert.AreEqual(left, pulled.Moves.Count);
                Assert.AreEqual(CleanupBoss.GravityPull - left, pulled.Added.Count);
                var ring = new HashSet<Vector2Int>(CleanupBoss.AttackRing(grid));
                foreach (Vector2Int cell in pulled.Added)
                {
                    Assert.IsTrue(ring.Contains(cell));
                    Assert.IsTrue(grid.TryGetDebris(cell, out CleanupGrid.Debris fragment) && fragment.IsFragment);
                }
                // 치우지 않으면 쌓이지만 파편 상한과 빈 공격 자리 한 칸은 지킨다.
                for (int i = 0; i < 6; i++)
                    CleanupBoss.Pull(grid, info, CleanupBoss.PickVolley(info, grid, none, random), none);
                Assert.LessOrEqual(grid.FragmentCount, CleanupBoss.MaxFragments);
                Assert.IsTrue(ring.Any(grid.IsEmpty));
            }
        }

        [Test]
        public void GravityAnchorResearchPullsFewer()
        {
            var info = new StageInfo(Belt);
            foreach ((int level, int count) in new[] { (0, 3), (1, 2), (2, 1) })
            {
                CleanupGrid grid = CleanupStage.Build(Belt);
                CleanupResearch research = Research(ResearchKind.GravityAnchor, level);
                var picks = CleanupBoss.PickVolley(info, grid, new HashSet<Vector2Int>(), new System.Random(5),
                    CleanupBoss.VolleyReduction(BossKind.Gravity, research));
                Assert.AreEqual(count, picks.Count, $"중력 안정기 Lv.{level}");
            }
            // 다른 보스는 기존 파편 방호 연구를 쓴다.
            Assert.AreEqual(0, CleanupBoss.VolleyReduction(BossKind.Satellite, Research(ResearchKind.GravityAnchor, 2)));
        }

        [Test]
        public void SwayMovesBossSideToSideAndReversesAtTheEdge()
        {
            var grid = new CleanupGrid(7, 9);
            grid.AddBoss(new Vector2Int(3, 4), 100d, 1d);
            var fight = new CleanupBossFight(new StageInfo(Jupiter), new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            Assert.AreEqual(CleanupBoss.SwayStep, fight.NextEvent, 1e-9);
            Assert.IsFalse(fight.Advance(grid, 1.4d, none).Any);
            var path = new List<int>();
            for (int step = 1; step <= 4; step++)
            {
                CleanupBossFight.Changes changes = fight.Advance(grid, step * CleanupBoss.SwayStep, none);
                Assert.IsTrue(changes.BossMoved);
                path.Add(grid.BossCenter.x);
            }
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 3 }, path);
            Assert.AreEqual(1, grid.Remaining, "보스는 하나로 남는다.");
            Assert.IsTrue(grid.IsBoss(new Vector2Int(4, 5)));
            Assert.IsFalse(grid.IsBoss(new Vector2Int(1, 4)));
        }

        [Test]
        public void SwayTurnsBackAtDebris()
        {
            var grid = new CleanupGrid(9, 9);
            grid.AddBoss(new Vector2Int(4, 4), 100d, 1d);
            grid.Add(new Vector2Int(6, 4), CleanupBalance.DebrisKind.Light, 1d, 1d);
            var fight = new CleanupBossFight(new StageInfo(Jupiter), new CleanupResearch(), grid);
            var none = new HashSet<Vector2Int>();
            fight.Advance(grid, CleanupBoss.SwayStep, none);
            Assert.AreEqual(new Vector2Int(3, 4), grid.BossCenter, "오른쪽이 막혀 왼쪽으로 간다.");
            // 양쪽 다 막히면 제자리.
            grid.Add(new Vector2Int(1, 4), CleanupBalance.DebrisKind.Light, 1d, 1d);
            grid.Add(new Vector2Int(5, 4), CleanupBalance.DebrisKind.Light, 1d, 1d);
            Assert.IsFalse(fight.Advance(grid, 2 * CleanupBoss.SwayStep, none).BossMoved);
            Assert.AreEqual(new Vector2Int(3, 4), grid.BossCenter);
        }

        [Test]
        public void SwayPushesTheRobotAndKeepsCrossingTheMap()
        {
            // AND-T33: 로봇이 늘 보스 옆에 따라붙어도 벽에서 멈추지 않고 양쪽 끝을 오간다.
            var grid = new CleanupGrid(9, 9);
            grid.AddBoss(new Vector2Int(4, 4), 100d, 1d);
            var fight = new CleanupBossFight(new StageInfo(Jupiter), new CleanupResearch(), grid);
            var robot = new Vector2Int(6, 3);
            var path = new List<int>();
            int pushes = 0;
            for (int step = 1; step <= 16; step++)
            {
                CleanupBossFight.Changes changes = fight.Advance(grid, step * CleanupBoss.SwayStep, new HashSet<Vector2Int> { robot }, robot);
                Assert.IsTrue(changes.BossMoved, $"{step}번째에 멈췄다.");
                if (changes.RobotMovedTo is Vector2Int moved)
                {
                    pushes++;
                    Assert.AreEqual(1, Mathf.Abs(moved.x - robot.x));
                    Assert.AreEqual(robot.y, moved.y);
                    robot = moved;
                }
                Assert.IsTrue(grid.IsEmpty(robot), "로봇이 보스와 겹치거나 맵 밖으로 밀렸다.");
                path.Add(grid.BossCenter.x);
                // 로봇은 보스 오른쪽 옆으로 다시 따라붙는다.
                robot = new Vector2Int(grid.BossCenter.x + 2, 3);
            }
            CollectionAssert.AreEqual(new[] { 5, 6, 5, 4, 3, 2, 3, 4, 5, 6, 5, 4, 3, 2, 3, 4 }, path);
            Assert.AreEqual(8, pushes, "오른쪽으로 갈 때마다 로봇을 민다.");
        }

        [Test]
        public void SwayTurnsBackWhenTheRobotCannotBePushed()
        {
            var grid = new CleanupGrid(9, 9);
            grid.AddBoss(new Vector2Int(4, 4), 100d, 1d);
            grid.Add(new Vector2Int(7, 4), CleanupBalance.DebrisKind.Light, 1d, 1d);
            var fight = new CleanupBossFight(new StageInfo(Jupiter), new CleanupResearch(), grid);
            var changes = fight.Advance(grid, CleanupBoss.SwayStep, new HashSet<Vector2Int>(), new Vector2Int(6, 4));
            Assert.IsNull(changes.RobotMovedTo);
            Assert.AreEqual(new Vector2Int(3, 4), grid.BossCenter);
        }

        [Test]
        public void TrackingAimResearchSlowsTheSway()
        {
            foreach ((int level, double interval) in new[] { (0, 1.5d), (1, 2d), (2, 3d) })
            {
                var grid = new CleanupGrid(9, 9);
                grid.AddBoss(new Vector2Int(4, 4), 100d, 1d);
                var fight = new CleanupBossFight(new StageInfo(Jupiter), Research(ResearchKind.TrackingAim, level), grid);
                Assert.AreEqual(interval, fight.NextEvent, 1e-9, $"추적 조준 Lv.{level}");
            }
        }

        [TestCase(Mars)]
        [TestCase(Belt)]
        [TestCase(Jupiter)]
        public void OfflineWeakFightFailsWithoutStalling(int stage)
        {
            // 약한 공격력으로 오래 정산해도 끝나고(시간 사건이 같은 시각에 멈추지 않는다), 보스 도전에 실패한다.
            CleanupSaveData data = TestRuns.Save(stage, upgrades: new[] { (int)(new StageInfo(stage).HealthMultiplier * 0.5d), 0, 0, 0 });
            CleanupGrid grid = CleanupStage.Build(stage, data.layoutVersion);
            var run = new CleanupRun(data, grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 300d);
            Assert.GreaterOrEqual(result.BossFails, 1, $"잡음 {result.BossKills}");
        }

        [Test]
        public void Stage2WeaknessResearchOpensByChapter()
        {
            Assert.IsFalse(TestRuns.Run(Mars - 1).ResearchUnlocked(ResearchKind.FuseDelay));
            Assert.IsTrue(TestRuns.Run(Mars).ResearchUnlocked(ResearchKind.FuseDelay));
            Assert.IsFalse(TestRuns.Run(Mars).ResearchUnlocked(ResearchKind.GravityAnchor));
            CleanupRun far = TestRuns.Run(Jupiter);
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.GravityAnchor));
            Assert.IsTrue(far.ResearchUnlocked(ResearchKind.TrackingAim));
            var research = new CleanupResearch();
            Assert.AreEqual(21, research.Cost(ResearchKind.FuseDelay));
            Assert.AreEqual(24, research.Cost(ResearchKind.GravityAnchor));
            Assert.AreEqual(27, research.Cost(ResearchKind.TrackingAim));
            research.Add(ResearchKind.FuseDelay);
            Assert.AreEqual(56, research.Cost(ResearchKind.FuseDelay));
            Assert.AreEqual("화성 폭탄 10 → 12초", research.EffectText(ResearchKind.FuseDelay));
        }
    }
}
