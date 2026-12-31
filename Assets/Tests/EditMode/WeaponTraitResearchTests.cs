using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>무기 고유 특성 연구(12-15): Lv.9 뒤 4·5단계를 연구로 연다.</summary>
    internal sealed class WeaponTraitResearchTests
    {
        private const int Lv9 = 8;

        private static CleanupSaveData SaveWith(CleanupWeapon weapon, int level, int research, int chips = 0, bool owned = true)
        {
            CleanupSaveData save = TestRuns.Save(1);
            save.chips = chips;
            save.autoDraw = false;
            save.autoMerge = false;
            save.auxiliary = new[] { owned ? weapon : CleanupWeapon.Laser, CleanupWeapon.Laser };
            save.weaponCopies = new int[CleanupCombat.AuxiliaryCount * CleanupCombat.LevelCount];
            if (owned)
            {
                save.ownedWeapons = 1 << (int)weapon;
                save.weaponCopies[((int)weapon - 1) * CleanupCombat.LevelCount + level] = 1;
            }
            save.research[(int)CleanupResearch.TraitOf(weapon)] = research;
            return save;
        }

        private static CleanupRun Run(CleanupWeapon weapon, int level, int research, int chips = 0, bool owned = true) =>
            new(SaveWith(weapon, level, research, chips, owned), 10);

        private static void Fire(CleanupGrid grid, CleanupRun run, List<Vector2Int> removed, CleanupWeapon weapon, Vector2Int origin) =>
            CleanupCombat.Fire(grid, run, removed, weapon, origin, origin + Vector2Int.up, null, null, null);

        private static IEnumerable<CleanupWeapon> Auxiliaries =>
            Enumerable.Range(1, CleanupCombat.AuxiliaryCount).Select(value => (CleanupWeapon)value);

        [Test]
        public void EveryAuxiliaryWeaponHasTwoTraitResearchTiers()
        {
            Assert.AreEqual(32, (int)ResearchKind.PlasmaTrait, "저장 배열 순서가 바뀌었다.");
            Assert.AreEqual(50, (int)ResearchKind.StormTrait);
            foreach (CleanupWeapon weapon in Auxiliaries)
            {
                ResearchKind kind = CleanupResearch.TraitOf(weapon);
                Assert.IsTrue(CleanupResearch.IsTrait(kind));
                Assert.AreEqual(weapon, CleanupResearch.TraitWeapon(kind));
                Assert.AreEqual(2, CleanupResearch.MaxLevel(kind));
                CollectionAssert.Contains(CleanupResearch.All, kind, $"{weapon} 특성 연구가 연구 목록에 없다.");
                Assert.IsNotEmpty(CleanupResearch.Name(kind));
                for (int tier = 4; tier <= 5; tier++)
                    Assert.IsNotEmpty(CleanupCombat.TraitText(weapon, tier), $"{weapon} 특성 {tier}단계 설명이 없다.");
            }
            Assert.IsFalse(CleanupResearch.IsTrait(ResearchKind.PulseMastery));
        }

        [Test]
        public void TraitResearchIsHiddenLockedThenBuyableAtLevelNine()
        {
            ResearchKind kind = CleanupResearch.TraitOf(CleanupWeapon.Drone);
            CleanupRun missing = Run(CleanupWeapon.Drone, 0, 0, 1000, owned: false);
            Assert.IsFalse(missing.ResearchVisible(kind), "갖지 않은 무기의 특성 연구가 보인다.");

            CleanupRun low = Run(CleanupWeapon.Drone, Lv9 - 1, 0, 1000);
            Assert.IsTrue(low.ResearchVisible(kind), "가진 무기의 특성 연구 줄이 잠김으로 보여야 한다.");
            Assert.IsFalse(low.ResearchUnlocked(kind));
            Assert.IsFalse(low.TryBuyResearch(kind), "Lv.9 전에 특성 연구를 샀다.");

            CleanupRun ready = Run(CleanupWeapon.Drone, Lv9, 0, 1000);
            Assert.IsTrue(ready.ResearchUnlocked(kind));
            int before = ready.Chips;
            int cost = ready.Research.Cost(kind);
            Assert.IsTrue(ready.TryBuyResearch(kind));
            Assert.AreEqual(before - cost, ready.Chips);
            Assert.AreEqual(1, ready.Research.TraitResearch(CleanupWeapon.Drone));
            Assert.IsTrue(ready.TryBuyResearch(kind));
            Assert.AreEqual(2, ready.Research.TraitResearch(CleanupWeapon.Drone));
            Assert.IsFalse(ready.TryBuyResearch(kind), "최대 단계 뒤에도 샀다.");
        }

        [Test]
        public void TraitTierAddsResearchOnlyFromLevelNine()
        {
            Assert.AreEqual(3, Run(CleanupWeapon.Drone, Lv9, 0).TraitTier(CleanupWeapon.Drone));
            Assert.AreEqual(4, Run(CleanupWeapon.Drone, Lv9, 1).TraitTier(CleanupWeapon.Drone));
            Assert.AreEqual(5, Run(CleanupWeapon.Drone, Lv9, 2).TraitTier(CleanupWeapon.Drone));
            // 저장이 어긋나 Lv.9 전 연구가 남아 있어도 더하지 않는다.
            Assert.AreEqual(2, Run(CleanupWeapon.Drone, Lv9 - 1, 2).TraitTier(CleanupWeapon.Drone));
        }

        [Test]
        public void TraitResearchSurvivesSaveRoundTrip()
        {
            CleanupRun run = Run(CleanupWeapon.Plasma, Lv9, 2);
            CleanupGrid grid = CleanupStage.Build(1);
            CleanupSaveData data = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            CleanupSaveData loaded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(loaded);
            Assert.AreEqual(CleanupResearch.Count, loaded.research.Length);
            Assert.AreEqual(2, new CleanupRun(loaded, 10).Research.TraitResearch(CleanupWeapon.Plasma));
        }

        [Test]
        public void ShortResearchArrayIsPaddedWithTraitSlots()
        {
            CleanupRun run = Run(CleanupWeapon.Plasma, Lv9, 0);
            CleanupGrid grid = CleanupStage.Build(1);
            CleanupSaveData data = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1700000000000);
            data.research = data.research.Take(CleanupResearch.TraitOffset + 1).ToArray();
            CleanupSaveData loaded = CleanupSave.Decode(JsonUtility.ToJson(data));
            Assert.IsNotNull(loaded, "특성 연구 전 저장을 읽지 못했다.");
            Assert.AreEqual(CleanupResearch.Count, loaded.research.Length);
        }

        /// <summary>
        /// 15×15 판을 체력 0.5 잔해로 채우고 한 번 쏜 뒤 치운 수를 센다. 원점도 채워 바로 위 칸(primary)이
        /// 사방이 막힌 칸이 되게 한다(펄스가 그 칸을 고른다).
        /// </summary>
        private static int ClearedByOneShot(CleanupWeapon weapon, int research, int radius = 7)
        {
            CleanupRun run = Run(weapon, Lv9, research);
            var grid = new CleanupGrid(15, 15);
            var origin = new Vector2Int(7, 7);
            for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                var cell = origin + new Vector2Int(x, y);
                if (grid.IsOpen(cell))
                    grid.Add(cell, CleanupBalance.DebrisKind.Light, 0.5d, 1d);
            }
            var removed = new List<Vector2Int>();
            Fire(grid, run, removed, weapon, origin);
            return removed.Count;
        }

        [Test]
        public void DronesGrowToFiveThenSix()
        {
            Assert.AreEqual(4, ClearedByOneShot(CleanupWeapon.Drone, 0));
            Assert.AreEqual(5, ClearedByOneShot(CleanupWeapon.Drone, 1));
            Assert.AreEqual(6, ClearedByOneShot(CleanupWeapon.Drone, 2));
        }

        [Test]
        public void TwinFiresSixThenSevenLines()
        {
            Assert.AreEqual(5, ClearedByOneShot(CleanupWeapon.Twin, 0));
            Assert.AreEqual(6, ClearedByOneShot(CleanupWeapon.Twin, 1));
            Assert.AreEqual(7, ClearedByOneShot(CleanupWeapon.Twin, 2));
        }

        [Test]
        public void PulseReachesFiveByFive()
        {
            // Lv.9: 3×3 + 두 칸 십자 4칸 = 13. 5단계: 5×5 = 25.
            Assert.AreEqual(13, ClearedByOneShot(CleanupWeapon.Pulse, 1));
            Assert.AreEqual(25, ClearedByOneShot(CleanupWeapon.Pulse, 2));
        }

        [Test]
        public void PulseTierFourCrossDealsFullDamage()
        {
            foreach ((int research, double expected) in new[] { (0, 0.5d), (1, 1d) })
            {
                CleanupRun run = Run(CleanupWeapon.Pulse, Lv9, research);
                var grid = new CleanupGrid(15, 15);
                var origin = new Vector2Int(7, 2);
                var target = new Vector2Int(7, 4);
                grid.Add(target, CleanupBalance.DebrisKind.Light, 0.5d, 1d);
                var far = target + Vector2Int.right * 2;
                grid.Add(far, CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
                Fire(grid, run, new List<Vector2Int>(), CleanupWeapon.Pulse, origin);
                Assert.AreEqual(1000d - run.DamageFor(CleanupWeapon.Pulse) * expected, grid.HealthAt(far), 1e-9);
            }
        }

        [Test]
        public void PlasmaPoolGrowsToSevenBySevenThenDoubles()
        {
            Assert.AreEqual(49, CleanupCombat.PlasmaArea(4).Count);
            Assert.AreEqual(25, CleanupCombat.PlasmaArea(3).Count);
            foreach ((int research, double multiplier) in new[] { (1, 1.5d), (2, 2d) })
            {
                CleanupRun run = Run(CleanupWeapon.Plasma, Lv9, research);
                var grid = new CleanupGrid(15, 15);
                var cell = new Vector2Int(7, 5);
                grid.Add(cell, CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
                Fire(grid, run, new List<Vector2Int>(), CleanupWeapon.Plasma, new Vector2Int(7, 3));
                Assert.AreEqual(1000d - run.DamageFor(CleanupWeapon.Plasma) * multiplier, grid.HealthAt(cell), 1e-9);
            }
        }

        [Test]
        public void RailgunGrowsToSixteenAndFiresSecondLine()
        {
            Assert.AreEqual(12, CleanupCombat.RailLength(3));
            Assert.AreEqual(16, CleanupCombat.RailLength(4));
            foreach ((int research, bool second) in new[] { (1, false), (2, true) })
            {
                CleanupRun run = Run(CleanupWeapon.Railgun, Lv9, research);
                var grid = new CleanupGrid(15, 15);
                var origin = new Vector2Int(7, 2);
                grid.Add(new Vector2Int(7, 4), CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
                var aside = new Vector2Int(5, 3);
                grid.Add(aside, CleanupBalance.DebrisKind.Heavy, 500d, 1d);
                Fire(grid, run, new List<Vector2Int>(), CleanupWeapon.Railgun, origin);
                Assert.AreEqual(second, grid.HealthAt(aside) < 500d, second ? "두 번째 줄을 쏘지 않았다." : "4단계에서 두 번째 줄을 쐈다.");
            }
        }

        [Test]
        public void MissileFiresThirdShotThenWideBlast()
        {
            for (int research = 0; research <= 1; research++)
            {
                CleanupRun run = Run(CleanupWeapon.Missile, Lv9, research);
                var grid = new CleanupGrid(15, 15);
                var origin = new Vector2Int(7, 2);
                var targets = new[] { new Vector2Int(3, 5), new Vector2Int(7, 6), new Vector2Int(11, 5) };
                foreach (Vector2Int target in targets)
                    grid.Add(target, CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
                Fire(grid, run, new List<Vector2Int>(), CleanupWeapon.Missile, origin);
                int hit = targets.Count(target => grid.HealthAt(target) < 1000d);
                Assert.AreEqual(research == 0 ? 2 : 3, hit, $"특성 연구 {research}단계 미사일 수가 다르다.");
            }

            // 5단계: 두 칸 떨어진 잔해까지 폭발한다.
            CleanupRun wide = Run(CleanupWeapon.Missile, Lv9, 2);
            var field = new CleanupGrid(15, 15);
            var tough = new Vector2Int(7, 6);
            field.Add(tough, CleanupBalance.DebrisKind.Heavy, 1000d, 1d);
            var edge = tough + new Vector2Int(2, 2);
            field.Add(edge, CleanupBalance.DebrisKind.Light, 0.1d, 1d);
            var removed = new List<Vector2Int>();
            Fire(field, wide, removed, CleanupWeapon.Missile, new Vector2Int(7, 2));
            CollectionAssert.Contains(removed, edge, "5×5 폭발이 두 칸 떨어진 잔해를 치우지 않았다.");
        }

        [Test]
        public void FocusedReachesSixAndPiercesTwo()
        {
            CleanupRun run = Run(CleanupWeapon.Focused, Lv9, 1);
            var grid = new CleanupGrid(15, 15);
            var origin = new Vector2Int(7, 1);
            var far = new Vector2Int(7, 7);
            grid.Add(far, CleanupBalance.DebrisKind.Light, 0.5d, 1d);
            var removed = new List<Vector2Int>();
            Fire(grid, run, removed, CleanupWeapon.Focused, origin);
            CollectionAssert.Contains(removed, far, "4단계 사거리 6칸이 닿지 않았다.");

            foreach ((int research, int pierced) in new[] { (1, 1), (2, 2) })
            {
                CleanupRun shooter = Run(CleanupWeapon.Focused, Lv9, research);
                var line = new CleanupGrid(15, 15);
                var start = new Vector2Int(7, 2);
                for (int y = 4; y <= 7; y++)
                    line.Add(new Vector2Int(7, y), CleanupBalance.DebrisKind.Light, 0.5d, 1d);
                var cleared = new List<Vector2Int>();
                Fire(line, shooter, cleared, CleanupWeapon.Focused, start);
                Assert.AreEqual(1 + pierced, cleared.Count, $"특성 연구 {research}단계 관통 수가 다르다.");
            }
        }

        [Test]
        public void CutterGrowsToRadiusFiveThenFullCircle()
        {
            int lv9 = ClearedByOneShot(CleanupWeapon.Cutter, 0);
            int tier4 = ClearedByOneShot(CleanupWeapon.Cutter, 1);
            int tier5 = ClearedByOneShot(CleanupWeapon.Cutter, 2);
            Assert.Greater(tier4, lv9, "반지름 5칸이 더 넓지 않다.");
            Assert.Greater(tier5, tier4, "둘레 전체가 반원보다 넓지 않다.");

            CleanupRun run = Run(CleanupWeapon.Cutter, Lv9, 2);
            var grid = new CleanupGrid(15, 15);
            var origin = new Vector2Int(7, 7);
            var behind = origin + Vector2Int.down * 3;
            grid.Add(behind, CleanupBalance.DebrisKind.Light, 0.5d, 1d);
            var removed = new List<Vector2Int>();
            Fire(grid, run, removed, CleanupWeapon.Cutter, origin);
            CollectionAssert.Contains(removed, behind, "5단계가 뒤쪽을 베지 않았다.");
        }

        [Test]
        public void ChainHopsOnceMoreThenReachesFour()
        {
            // 첫 대상에서 위로 두 칸마다 잔해. Lv.9 기본 네 번 튐 → 5개, 4단계 6개.
            foreach ((int research, int expected) in new[] { (0, 5), (1, 6) })
            {
                CleanupRun run = Run(CleanupWeapon.Chain, Lv9, research);
                var grid = new CleanupGrid(15, 30);
                var origin = new Vector2Int(7, 0);
                for (int y = 2; y < 30; y += 3)
                    grid.Add(new Vector2Int(7, y), CleanupBalance.DebrisKind.Light, 0.5d, 1d);
                var removed = new List<Vector2Int>();
                Fire(grid, run, removed, CleanupWeapon.Chain, origin);
                Assert.AreEqual(expected, removed.Count, $"특성 연구 {research}단계 튀는 수가 다르다.");
            }

            // 5단계: 4칸 떨어진 잔해에도 튄다.
            CleanupRun far = Run(CleanupWeapon.Chain, Lv9, 2);
            var spaced = new CleanupGrid(15, 30);
            for (int y = 2; y < 30; y += 4)
                spaced.Add(new Vector2Int(7, y), CleanupBalance.DebrisKind.Light, 0.5d, 1d);
            var hops = new List<Vector2Int>();
            Fire(spaced, far, hops, CleanupWeapon.Chain, new Vector2Int(7, 0));
            Assert.AreEqual(7, hops.Count, "5단계가 4칸 거리로 튀지 않았다.");
        }

        [Test]
        public void ResearchEffectTextShowsNextTier()
        {
            ResearchKind kind = CleanupResearch.TraitOf(CleanupWeapon.Drone);
            Assert.IsTrue(Run(CleanupWeapon.Drone, Lv9, 0).Research.EffectText(kind).Contains("드론 5대"));
            Assert.IsTrue(Run(CleanupWeapon.Drone, Lv9, 1).Research.EffectText(kind).Contains("드론 6대"));
            Assert.IsTrue(Run(CleanupWeapon.Drone, Lv9, 2).Research.EffectText(kind).Contains("최대"));
        }
    }
}
