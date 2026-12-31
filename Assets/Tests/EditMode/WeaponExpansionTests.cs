using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>보조 무기 4종 추가와 뽑기 확률 개편(12-14).</summary>
    internal sealed class WeaponExpansionTests
    {
        private static CleanupRun Owning(int parts, params CleanupWeapon[] owned)
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.parts = parts;
            save.autoDraw = false;
            save.autoMerge = false;
            save.auxiliary = new[] { CleanupWeapon.Laser, CleanupWeapon.Laser };
            save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            foreach (CleanupWeapon weapon in owned)
            {
                save.ownedWeapons |= 1 << (int)weapon;
                save.weaponCopies[((int)weapon - 1) * CleanupCombat.LevelCount] = 1;
            }
            return new CleanupRun(save, 10);
        }

        [Test]
        public void TwelveAuxiliaryWeaponsHaveNamesIconsOrderAndTraits()
        {
            Assert.AreEqual(12, CleanupCombat.AuxiliaryCount);
            var names = new HashSet<string>();
            for (int value = 1; value <= CleanupCombat.AuxiliaryCount; value++)
            {
                var weapon = (CleanupWeapon)value;
                Assert.IsTrue(names.Add(CleanupCombat.Name(weapon)), $"{weapon} 이름이 겹친다.");
                Assert.AreNotEqual("기본 레이저", CleanupCombat.Name(weapon));
                Assert.Greater(CleanupCombat.BaseDamage(weapon), 0d);
                for (int tier = 1; tier <= 3; tier++)
                    Assert.IsNotEmpty(CleanupCombat.TraitText(weapon, tier), $"{weapon} Lv 특성 {tier} 설명이 없다.");
            }
        }

        [Test]
        public void FirstThreeDrawsCostOneAndAlwaysGiveNewWeapons()
        {
            CleanupRun run = Owning(3);
            var drawn = new List<CleanupWeapon>();
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(CleanupCombat.StarterDrawCost, run.DrawCost);
                drawn.Add(run.TryDraw());
            }
            Assert.AreEqual(3, drawn.Distinct().Count(), "처음 세 번에 서로 다른 새 무기가 나오지 않았다.");
            CollectionAssert.DoesNotContain(drawn, CleanupWeapon.Laser);
            Assert.AreEqual(0, run.Parts);
            Assert.AreEqual(3, run.UnlockedCount);
            Assert.AreEqual(drawn[0], run.WeaponAt(1), "첫 무기를 빈 슬롯에 장착하지 않았다.");
            Assert.AreEqual(drawn[1], run.WeaponAt(2));
            Assert.AreEqual(CleanupCombat.RegularDrawCost, run.DrawCost, "세 종 뒤에는 부품 5개다.");
            Assert.IsFalse(run.CanDraw);
        }

        [Test]
        public void OddsSumToOneForEveryOwnedCount()
        {
            for (int owned = 0; owned <= CleanupCombat.AuxiliaryCount; owned++)
            {
                double total = owned * CleanupCombat.DrawOdds(owned, true) +
                    (CleanupCombat.AuxiliaryCount - owned) * CleanupCombat.DrawOdds(owned, false);
                Assert.AreEqual(1d, total, 1e-9, $"보유 {owned}종일 때 확률 합이 1이 아니다.");
            }
            Assert.AreEqual(1d, CleanupCombat.NewWeaponOdds(2));
            Assert.AreEqual(0.25d, CleanupCombat.NewWeaponOdds(3));
            Assert.AreEqual(0.25d, CleanupCombat.NewWeaponOdds(8));
            Assert.AreEqual(0.25d, CleanupCombat.NewWeaponOdds(9), "9종을 다 모은 사람도 새 무기가 다시 나온다(12-26).");
            Assert.AreEqual(0d, CleanupCombat.NewWeaponOdds(12));
            Assert.AreEqual(0.25d, CleanupCombat.DrawOdds(3, true), 1e-9, "가진 3종은 75%를 나눠 25%씩.");
            Assert.AreEqual(0.25d / 9d, CleanupCombat.DrawOdds(3, false), 1e-9);
        }

        [Test]
        public void RegularDrawsGiveNewWeaponAboutAQuarterOfTheTime()
        {
            int fresh = 0;
            const int trials = 4000;
            for (int seed = 1; seed <= trials; seed++)
            {
                CleanupSaveData save = TestRuns.Save(1);
                save.drawSeed = seed * 7919;
                save.parts = CleanupCombat.RegularDrawCost;
                save.auxiliary = new[] { CleanupWeapon.Pulse, CleanupWeapon.Twin };
                save.ownedWeapons = (1 << (int)CleanupWeapon.Pulse) | (1 << (int)CleanupWeapon.Twin) | (1 << (int)CleanupWeapon.Chain);
                save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
                var run = new CleanupRun(save, 10);
                CleanupWeapon drawn = run.TryDraw();
                Assert.AreNotEqual(CleanupWeapon.Laser, drawn);
                Assert.AreEqual(0, run.Parts);
                if (drawn is not (CleanupWeapon.Pulse or CleanupWeapon.Twin or CleanupWeapon.Chain))
                {
                    fresh++;
                    Assert.IsTrue(run.IsUnlocked(drawn));
                    Assert.AreEqual(CleanupWeapon.Pulse, run.WeaponAt(1), "슬롯이 차 있으면 새 무기를 바꿔 끼우지 않는다.");
                }
            }
            Assert.That(fresh / (double)trials, Is.InRange(0.22d, 0.28d));
        }

        [Test]
        public void AllOwnedDrawsAreCopiesAndSameSeedRepeats()
        {
            var all = Enumerable.Range(1, CleanupCombat.AuxiliaryCount).Select(v => (CleanupWeapon)v).ToArray();
            List<CleanupWeapon> Draw()
            {
                CleanupRun run = Owning(CleanupCombat.RegularDrawCost * 20, all);
                var drawn = new List<CleanupWeapon>();
                CleanupWeapon weapon;
                while ((weapon = run.TryDraw()) != CleanupWeapon.Laser)
                    drawn.Add(weapon);
                Assert.AreEqual(CleanupCombat.AuxiliaryCount, run.UnlockedCount);
                return drawn;
            }
            List<CleanupWeapon> first = Draw();
            Assert.AreEqual(20, first.Count);
            CollectionAssert.AreEqual(first, Draw(), "같은 시드에서 뽑기 결과가 다르다.");
        }

        [Test]
        public void ShortWeaponArrayFromBeforeExpansionIsPadded()
        {
            CleanupRun run = Owning(4, CleanupWeapon.Chain);
            CleanupGrid grid = CleanupStage.Build(1);
            CleanupSaveData data = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            data.weaponCopies = data.weaponCopies.Take(5 * CleanupCombat.LevelCount).ToArray();
            data.weaponCopies[((int)CleanupWeapon.Chain - 1) * CleanupCombat.LevelCount + 2] = 1;
            CleanupSaveData loaded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(loaded, "무기 4종 추가 전 저장을 읽지 못했다.");
            Assert.AreEqual(CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount, loaded.weaponCopies.Length);
            Assert.AreEqual(2, new CleanupRun(loaded, 10).LevelOf(CleanupWeapon.Chain));
        }

        private static (CleanupGrid Grid, CleanupRun Run, List<Vector2Int> Removed) Field(CleanupWeapon weapon, int level = 0)
        {
            var grid = new CleanupGrid(15, 15);
            CleanupRun run = Owning(0, weapon);
            if (level > 0)
            {
                CleanupSaveData save = TestRuns.Save(1);
                save.ownedWeapons = 1 << (int)weapon;
                save.auxiliary = new[] { weapon, CleanupWeapon.Laser };
                save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
                save.weaponCopies[((int)weapon - 1) * CleanupCombat.LevelCount + level] = 1;
                run = new CleanupRun(save, 10);
            }
            return (grid, run, new List<Vector2Int>());
        }

        private static void Fire(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon, Vector2Int origin) =>
            CleanupCombat.Fire(grid, run, removed, weapon, origin, origin + Vector2Int.up, null, null, null);

        [Test]
        public void MissileHitsToughestDebrisAndBlastsAround()
        {
            (CleanupGrid grid, CleanupRun run, List<Vector2Int> removed) = Field(CleanupWeapon.Missile);
            var origin = new Vector2Int(7, 2);
            var tough = new Vector2Int(7, 6);
            grid.Add(tough, CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            grid.Add(tough + Vector2Int.left, CleanupBalance.DebrisKind.Light, 0.5d, 1d);
            grid.Add(new Vector2Int(8, 3), CleanupBalance.DebrisKind.Light, 50d, 1d);
            Fire(grid, run, removed, CleanupWeapon.Missile, origin);
            Assert.AreEqual(100d - run.DamageFor(CleanupWeapon.Missile), grid.HealthAt(tough), 1e-9, "가장 튼튼한 잔해를 노리지 않았다.");
            CollectionAssert.Contains(removed, tough + Vector2Int.left, "폭발이 옆 잔해를 치우지 않았다.");
            Assert.AreEqual(50d, grid.HealthAt(new Vector2Int(8, 3)), 1e-9);
        }

        [Test]
        public void RailgunPiercesAStraightLineWithFalloff()
        {
            (CleanupGrid grid, CleanupRun run, List<Vector2Int> removed) = Field(CleanupWeapon.Railgun);
            var origin = new Vector2Int(7, 1);
            for (int y = 3; y <= 6; y++)
                grid.Add(new Vector2Int(7, y), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            grid.Add(new Vector2Int(7, 9), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            Fire(grid, run, removed, CleanupWeapon.Railgun, origin);
            double damage = run.DamageFor(CleanupWeapon.Railgun);
            for (int y = 3; y <= 6; y++)
                Assert.AreEqual(100d - damage * System.Math.Pow(CleanupCombat.RailFalloff, y - 3), grid.HealthAt(new Vector2Int(7, y)), 1e-9);
            Assert.AreEqual(100d, grid.HealthAt(new Vector2Int(7, 9)), 1e-9, "기본 길이 6칸 밖까지 꿰뚫었다.");
        }

        [Test]
        public void RailgunSurvivesHitEffectsThatReuseRailCells()
        {
            // 화면 연출(ShowHit)이 맞힐 때마다 RailCells를 다시 불러도 사격 목록이 바뀌지 않는다(12-14 PlayMode에서 찾은 문제).
            (CleanupGrid grid, CleanupRun run, List<Vector2Int> removed) = Field(CleanupWeapon.Railgun);
            var origin = new Vector2Int(7, 1);
            for (int y = 3; y <= 6; y++)
                grid.Add(new Vector2Int(7, y), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            int hits = 0;
            Assert.DoesNotThrow(() => CleanupCombat.Fire(grid, run, removed, CleanupWeapon.Railgun, origin, origin + Vector2Int.up,
                (weapon, from, target) =>
                {
                    hits++;
                    CleanupCombat.RailCells(grid, from, new Vector2Int(0, 0), 3);
                }, null, null));
            Assert.AreEqual(4, hits);
        }

        [Test]
        public void DronesFinishTheWeakestDebris()
        {
            (CleanupGrid grid, CleanupRun run, List<Vector2Int> removed) = Field(CleanupWeapon.Drone);
            var origin = new Vector2Int(7, 2);
            grid.Add(new Vector2Int(6, 4), CleanupBalance.DebrisKind.Light, 0.2d, 1d);
            grid.Add(new Vector2Int(8, 4), CleanupBalance.DebrisKind.Light, 0.3d, 1d);
            grid.Add(new Vector2Int(7, 5), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            Fire(grid, run, removed, CleanupWeapon.Drone, origin);
            CollectionAssert.AreEquivalent(new[] { new Vector2Int(6, 4), new Vector2Int(8, 4) }, removed);
            Assert.AreEqual(100d, grid.HealthAt(new Vector2Int(7, 5)), 1e-9, "기본 드론 2대인데 세 곳을 맞혔다.");
        }

        [Test]
        public void PlasmaCoversTheDensestSpot()
        {
            (CleanupGrid grid, CleanupRun run, List<Vector2Int> removed) = Field(CleanupWeapon.Plasma);
            var origin = new Vector2Int(7, 2);
            var center = new Vector2Int(7, 5);
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                grid.Add(center + new Vector2Int(x, y), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            grid.Add(new Vector2Int(4, 3), CleanupBalance.DebrisKind.Heavy, 100d, 1d);
            Fire(grid, run, removed, CleanupWeapon.Plasma, origin);
            double damage = run.DamageFor(CleanupWeapon.Plasma);
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                Assert.AreEqual(100d - damage, grid.HealthAt(center + new Vector2Int(x, y)), 1e-9, "3×3 장판이 고르게 닿지 않았다.");
            Assert.AreEqual(100d, grid.HealthAt(new Vector2Int(4, 3)), 1e-9);
        }

        [Test]
        public void PlasmaAreaGrowsWithTraits()
        {
            Assert.AreEqual(9, CleanupCombat.PlasmaArea(0).Count);
            Assert.AreEqual(13, CleanupCombat.PlasmaArea(1).Count);
            Assert.AreEqual(25, CleanupCombat.PlasmaArea(2).Count);
            Assert.AreEqual(6, CleanupCombat.RailLength(0));
            Assert.AreEqual(8, CleanupCombat.RailLength(1));
            Assert.AreEqual(12, CleanupCombat.RailLength(3));
        }
    }
}
