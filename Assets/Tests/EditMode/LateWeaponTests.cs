using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보조 무기 3종(12-26): 냉각 빔, 부메랑 톱날, 낙뢰 폭풍.</summary>
    internal sealed class LateWeaponTests
    {
        private const int Lv3 = 2, Lv6 = 5, Lv9 = 8;
        private static readonly Vector2Int Origin = new(7, 2);

        private static CleanupSaveData Save(CleanupWeapon weapon, int level = 0, int trait = 0)
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.autoDraw = save.autoMerge = false;
            save.ownedWeapons = 1 << (int)weapon;
            save.auxiliary = new[] { weapon, CleanupWeapon.Laser };
            save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            save.weaponCopies[((int)weapon - 1) * CleanupCombat.LevelCount + level] = 1;
            save.research = new int[CleanupResearch.Count];
            save.research[(int)CleanupResearch.TraitOf(weapon)] = trait;
            return save;
        }

        private static CleanupRun Run(CleanupWeapon weapon, int level = 0, int trait = 0) => new(Save(weapon, level, trait), 10);

        private static CleanupGrid Field(params (int X, int Y, double Health)[] cells)
        {
            var grid = new CleanupGrid(15, 15);
            foreach ((int x, int y, double health) in cells)
                grid.Add(new Vector2Int(x, y), CleanupBalance.DebrisKind.Heavy, health, 1d);
            return grid;
        }

        private static List<Vector2Int> Fire(CleanupGrid grid, CleanupRun run, CleanupWeapon weapon)
        {
            var hits = new List<Vector2Int>();
            CleanupCombat.Fire(grid, run, new List<Vector2Int>(), weapon, Origin, Origin + Vector2Int.up, (_, _, cell) => hits.Add(cell), null, null);
            return hits;
        }

        private static double Lost(CleanupGrid grid, int x, int y, double full = 1000d) => full - grid.HealthAt(new Vector2Int(x, y));

        [Test]
        public void CryoFreezesToughestAndNextHitHurtsMoreOnce()
        {
            CleanupRun run = Run(CleanupWeapon.Cryo);
            CleanupGrid grid = Field((7, 5, 1000d), (7, 3, 10d));
            var tough = new Vector2Int(7, 5);
            Fire(grid, run, CleanupWeapon.Cryo);
            double cryo = run.DamageFor(CleanupWeapon.Cryo);
            Assert.AreEqual(cryo, Lost(grid, 7, 5), 1e-9, "얼리는 첫 발은 본 피해만 준다.");
            Assert.IsTrue(grid.IsChilled(tough));
            Assert.IsFalse(grid.IsChilled(new Vector2Int(7, 3)));
            grid.TryHit(tough, 10d, out _, out _, out _);
            Assert.AreEqual(cryo + 15d, Lost(grid, 7, 5), 1e-9, "얼린 잔해가 50% 더 받지 않았다.");
            Assert.IsFalse(grid.IsChilled(tough), "한 번 맞으면 녹는다.");
            grid.TryHit(tough, 10d, out _, out _, out _);
            Assert.AreEqual(cryo + 25d, Lost(grid, 7, 5), 1e-9);
        }

        [Test]
        public void CryoTraitsAddRangeBonusAndSpread()
        {
            Assert.IsEmpty(Fire(Field((7, 7, 1000d)), Run(CleanupWeapon.Cryo), CleanupWeapon.Cryo), "기본 사거리는 4칸이다.");
            Assert.AreEqual(1, Fire(Field((7, 7, 1000d)), Run(CleanupWeapon.Cryo, Lv3), CleanupWeapon.Cryo).Count);
            Assert.AreEqual(0.75d, CleanupCombat.ChillBonus(2));
            Assert.AreEqual(1d, CleanupCombat.ChillBonus(4));

            bool[] Chilled(int level, int trait)
            {
                CleanupGrid grid = Field((7, 5, 1000d), (8, 5, 500d), (8, 6, 500d));
                Fire(grid, Run(CleanupWeapon.Cryo, level, trait), CleanupWeapon.Cryo);
                Assert.AreEqual(0d, Lost(grid, 8, 5, 500d), "옆 잔해는 얼기만 한다.");
                return new[] { grid.IsChilled(new Vector2Int(8, 5)), grid.IsChilled(new Vector2Int(8, 6)) };
            }
            CollectionAssert.AreEqual(new[] { false, false }, Chilled(Lv6, 0));
            CollectionAssert.AreEqual(new[] { true, false }, Chilled(Lv9, 0));
            CollectionAssert.AreEqual(new[] { true, true }, Chilled(Lv9, 2));
        }

        [Test]
        public void ChilledBossTakesHalfTheBonusAndResetThaws()
        {
            var grid = new CleanupGrid(15, 15);
            var boss = new Vector2Int(7, 6);
            grid.AddBoss(boss, 1000d, 1d);
            grid.Chill(boss + Vector2Int.down, 0.5d);
            Assert.IsTrue(grid.IsChilled(boss + Vector2Int.up), "보스 9칸은 함께 언다.");
            grid.TryHit(boss, 100d, out _, out _, out _);
            Assert.AreEqual(125d, 1000d - grid.HealthAt(boss), 1e-9);
            grid.Chill(boss, 0.5d);
            grid.ResetDamage();
            Assert.IsFalse(grid.IsChilled(boss), "체력을 되돌리면 녹는다.");
        }

        [Test]
        public void BoomerangCutsOutAndBackWithinReach()
        {
            CleanupRun run = Run(CleanupWeapon.Boomerang);
            CleanupGrid grid = Field((7, 4, 1000d), (7, 6, 1000d), (7, 7, 1000d));
            List<Vector2Int> hits = Fire(grid, run, CleanupWeapon.Boomerang);
            double damage = run.DamageFor(CleanupWeapon.Boomerang);
            Assert.AreEqual(damage * 2d, Lost(grid, 7, 4), 1e-9);
            Assert.AreEqual(damage * 2d, Lost(grid, 7, 6), 1e-9);
            Assert.AreEqual(0d, Lost(grid, 7, 7), 1e-9, "기본 거리는 4칸이다.");
            Assert.AreEqual(2, hits.Count, "연출은 나갈 때만 알린다.");
        }

        [Test]
        public void BoomerangTraitsReachReturnAndExtraSaws()
        {
            CleanupRun six = Run(CleanupWeapon.Boomerang, Lv6);
            CleanupGrid grid = Field((7, 4, 1000d), (7, 8, 1000d), (10, 2, 1000d));
            Fire(grid, six, CleanupWeapon.Boomerang);
            double damage = six.DamageFor(CleanupWeapon.Boomerang);
            Assert.AreEqual(damage * 2.5d, Lost(grid, 7, 8), 1e-9, "Lv.6은 6칸, 돌아올 때 1.5배.");
            Assert.AreEqual(0d, Lost(grid, 10, 2), 1e-9);

            grid = Field((7, 4, 1000d), (9, 2, 1000d), (4, 2, 1000d));
            Fire(grid, Run(CleanupWeapon.Boomerang, Lv9), CleanupWeapon.Boomerang);
            Assert.AreEqual(2, new[] { Lost(grid, 7, 4), Lost(grid, 9, 2), Lost(grid, 4, 2) }.Count(lost => lost > 0d));
            Fire(grid = Field((7, 4, 1000d), (9, 2, 1000d), (4, 2, 1000d)), Run(CleanupWeapon.Boomerang, Lv9, 2), CleanupWeapon.Boomerang);
            Assert.AreEqual(3, new[] { Lost(grid, 7, 4), Lost(grid, 9, 2), Lost(grid, 4, 2) }.Count(lost => lost > 0d));
        }

        [Test]
        public void BossTakesOneCutEachWayEvenWithMoreSaws()
        {
            foreach (int trait in new[] { 0, 2 })
            {
                CleanupRun run = Run(CleanupWeapon.Boomerang, Lv9, trait);
                var grid = new CleanupGrid(15, 15);
                grid.AddBoss(new Vector2Int(7, 5), 1000d, 1d);
                Fire(grid, run, CleanupWeapon.Boomerang);
                Assert.AreEqual(run.DamageFor(CleanupWeapon.Boomerang) * 2.5d, 1000d - grid.HealthAt(new Vector2Int(7, 5)), 1e-9);
            }
        }

        private static CleanupGrid Crowd()
        {
            var grid = new CleanupGrid(15, 15);
            for (int y = 3; y <= 6; y++)
            for (int x = 5; x <= 9; x++)
                grid.Add(new Vector2Int(x, y), CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
            return grid;
        }

        [Test]
        public void StormStrikesDistinctTargetsAndRepeatsForSameSeed()
        {
            foreach ((int level, int trait, int bolts) in new[] { (0, 0, 4), (Lv3, 0, 5), (Lv6, 0, 6), (Lv9, 1, 8) })
            {
                List<Vector2Int> hits = Fire(Crowd(), Run(CleanupWeapon.Storm, level, trait), CleanupWeapon.Storm);
                Assert.AreEqual(bolts, hits.Count);
                Assert.AreEqual(bolts, hits.Distinct().Count(), "한 번에 같은 곳을 두 번 쳤다.");
                Assert.IsTrue(hits.All(cell => (cell - Origin).sqrMagnitude <= 16));
            }
            List<Vector2Int> Sequence()
            {
                CleanupRun run = Run(CleanupWeapon.Storm);
                CleanupGrid grid = Crowd();
                return Enumerable.Range(0, 5).SelectMany(_ => Fire(grid, run, CleanupWeapon.Storm)).ToList();
            }
            List<Vector2Int> first = Sequence();
            CollectionAssert.AreEqual(first, Sequence(), "같은 시드에서 번개 자리가 다르다.");
            Assert.Greater(first.Distinct().Count(), 6, "번개가 늘 같은 자리만 친다.");
        }

        [Test]
        public void StormPrefersDebrisAndHitsBossOnce()
        {
            CleanupRun run = Run(CleanupWeapon.Storm);
            var grid = new CleanupGrid(15, 15);
            grid.AddBoss(new Vector2Int(7, 5), 1000d, 1d);
            for (int x = 5; x <= 8; x++)
                grid.Add(new Vector2Int(x, 3), CleanupBalance.DebrisKind.Light, 1000d, 1d);
            Fire(grid, run, CleanupWeapon.Storm);
            Assert.AreEqual(1000d, grid.HealthAt(new Vector2Int(7, 5)), "주변 잔해가 넉넉한데 보스를 쳤다.");
            grid = new CleanupGrid(15, 15);
            grid.AddBoss(new Vector2Int(7, 5), 1000d, 1d);
            Assert.AreEqual(1, Fire(grid, run, CleanupWeapon.Storm).Count);
            Assert.AreEqual(run.DamageFor(CleanupWeapon.Storm), 1000d - grid.HealthAt(new Vector2Int(7, 5)), 1e-9);
        }

        [Test]
        public void StormSplashReachesNeighboursFromLevelNine()
        {
            (double Side, double Corner) Splash(int level, int trait)
            {
                // 직접 맞을 자리는 (7,6) 하나뿐이고 옆 칸은 사거리(4칸) 밖이다.
                CleanupGrid grid = Field((7, 6, 1000d), (8, 6, 1000d), (8, 7, 1000d));
                Fire(grid, Run(CleanupWeapon.Storm, level, trait), CleanupWeapon.Storm);
                return (Lost(grid, 8, 6), Lost(grid, 8, 7));
            }
            double half = Run(CleanupWeapon.Storm, Lv9).DamageFor(CleanupWeapon.Storm) * 0.5d;
            Assert.AreEqual((0d, 0d), Splash(Lv6, 0));
            Assert.AreEqual(half, Splash(Lv9, 0).Side, 1e-9);
            Assert.AreEqual(0d, Splash(Lv9, 0).Corner, 1e-9);
            Assert.AreEqual(half, Splash(Lv9, 2).Corner, 1e-9);
        }

        [Test]
        public void SaveFromBeforeTheseWeaponsOpensWithEverythingKept()
        {
            CleanupSaveData save = Save(CleanupWeapon.Plasma, Lv9, 1);
            save.research[(int)ResearchKind.TwinCut] = 1;
            var run = new CleanupRun(save, 10);
            CleanupSaveData data = CleanupSave.Capture(run, CleanupStage.Build(1), new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            data.weaponCopies = data.weaponCopies.Take(9 * CleanupCombat.LevelCount).ToArray();
            data.research = data.research.Take(45).ToArray();
            CleanupSaveData loaded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(loaded, "무기 3종 추가 전 저장을 읽지 못했다.");
            var opened = new CleanupRun(loaded, 10);
            Assert.AreEqual(Lv9, opened.LevelOf(CleanupWeapon.Plasma));
            Assert.AreEqual(1, opened.Research.TraitResearch(CleanupWeapon.Plasma));
            Assert.AreEqual(1, opened.Research.Levels[(int)ResearchKind.TwinCut]);
            Assert.IsFalse(opened.IsUnlocked(CleanupWeapon.Cryo));
            Assert.AreEqual(0, opened.Research.TraitResearch(CleanupWeapon.Storm));
        }

        [Test]
        public void MasteryRaisesOnlyItsOwnWeapon()
        {
            foreach (CleanupWeapon weapon in new[] { CleanupWeapon.Cryo, CleanupWeapon.Boomerang, CleanupWeapon.Storm })
            {
                CleanupSaveData save = Save(weapon);
                double before = new CleanupRun(save, 10).DamageFor(weapon);
                double plasma = new CleanupRun(save, 10).DamageFor(CleanupWeapon.Plasma);
                save.research[(int)CleanupResearch.MasteryOf(weapon)] = 1;
                var run = new CleanupRun(save, 10);
                Assert.AreEqual(before * CleanupResearch.MasteryPerLevel, run.DamageFor(weapon), 1e-9);
                Assert.AreEqual(plasma, run.DamageFor(CleanupWeapon.Plasma), 1e-9);
            }
        }
    }
}
