using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>외형 부품 목록, 여정 보상 소유, 장착 저장, 출시·개발 빌드 구매 규칙(12-14).</summary>
    internal sealed class CosmeticTests
    {
        [TearDown]
        public void ResetOverride() => CleanupCosmetics.DevPurchaseOverride = null;

        private static int Count(CosmeticKind kind, CosmeticSource source) =>
            CleanupCosmetics.Of(kind).Count(item => item.Source == source);

        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        [Test]
        public void CatalogMatchesAgreedCounts()
        {
            Assert.AreEqual(54, CleanupCosmetics.All.Count);
            int[] totals = { 14, 18, 11, 11 };
            int[] journey = { 4, 3, 2, 2 };
            int[] paid = { 7, 6, 6, 6 };
            for (int kind = 0; kind < CleanupCosmetics.KindCount; kind++)
            {
                var k = (CosmeticKind)kind;
                Assert.AreEqual(totals[kind], CleanupCosmetics.Of(k).Count, k.ToString());
                Assert.AreEqual(1, Count(k, CosmeticSource.Base), k.ToString());
                Assert.AreEqual(journey[kind], Count(k, CosmeticSource.Journey), k.ToString());
                Assert.AreEqual(paid[kind], Count(k, CosmeticSource.Paid), k.ToString());
                Assert.AreEqual(2, Count(k, CosmeticSource.Fragment), k.ToString());
                Assert.AreEqual(k == CosmeticKind.Emblem ? 6 : 0, Count(k, CosmeticSource.Visitor), k.ToString());
                Assert.AreEqual(CosmeticSource.Base, CleanupCosmetics.Default(k).Source);
            }
            Assert.AreEqual(54, CleanupCosmetics.All.Select(item => item.Id).Distinct().Count(), "저장 이름은 겹치지 않는다.");
        }

        [Test]
        public void JourneyRewardsCoverEveryDestinationOnce()
        {
            var chapters = CleanupCosmetics.All.Where(item => item.BossChapter > 0).Select(item => item.BossChapter).OrderBy(c => c).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(CleanupJourney.FirstDestinationChapter, 10).ToArray(), chapters);
            Assert.AreEqual(1, CleanupCosmetics.All.Count(item => item.PatrolLaps == 1), "순찰 1바퀴 오라");
            Assert.AreEqual(CosmeticKind.Aura, CleanupCosmetics.Find("aura.orbit").Kind);
        }

        [Test]
        public void SixFullThemeSetsDoNotOverlapJourney()
        {
            Assert.AreEqual(8, CleanupCosmetics.Sets.Count);
            foreach (CosmeticSet set in CleanupCosmetics.Sets)
            {
                CollectionAssert.AreEquivalent(new[] { CosmeticKind.Color, CosmeticKind.Emblem, CosmeticKind.Pattern, CosmeticKind.Aura },
                    set.Items.Select(item => item.Kind), set.Name);
                CosmeticSource source = set.Items[0].Source;
                Assert.IsTrue(source is CosmeticSource.Paid or CosmeticSource.Fragment, set.Name);
                Assert.IsTrue(set.Items.All(item => item.Source == source), set.Name);
            }
            Assert.AreEqual(6, CleanupCosmetics.Sets.Count(set => set.Items[0].Source == CosmeticSource.Paid));
            var single = CleanupCosmetics.All.Where(item => item.Source == CosmeticSource.Paid && item.Set < 0).ToArray();
            Assert.AreEqual(1, single.Length);
            Assert.AreEqual("color.sky", single[0].Id);
        }

        [Test]
        public void EveryCosmeticHasArt()
        {
            foreach (CosmeticItem item in CleanupCosmetics.All)
            {
                bool none = item.Kind != CosmeticKind.Color && item.Source == CosmeticSource.Base;
                if (none)
                    Assert.IsNull(CleanupArt.Cosmetic(item), item.Id);
                else
                    Assert.IsNotNull(CleanupArt.Cosmetic(item), item.Id);
            }
            Assert.AreEqual(CleanupArt.RobotBody, CleanupArt.Cosmetic(CleanupCosmetics.Default(CosmeticKind.Color)));
        }

        [Test]
        public void BossFirstKillEarnsJourneyCosmetic()
        {
            CosmeticItem moon = CleanupCosmetics.Find("color.moon");
            Assert.IsFalse(CleanupCosmetics.JourneyEarned(moon, 20), "4-5 보스 스테이지에 머무르면 아직이다.");
            Assert.IsTrue(CleanupCosmetics.JourneyEarned(moon, 21));
            CollectionAssert.AreEqual(new[] { moon }, CleanupCosmetics.NewlyEarned(20, 21).ToArray());
            Assert.IsEmpty(CleanupCosmetics.NewlyEarned(21, 25).ToArray());

            CosmeticItem orbit = CleanupCosmetics.Find("aura.orbit");
            int lapEnd = CleanupJourney.FinalStage + CleanupJourney.PatrolLapStages;
            Assert.IsFalse(CleanupCosmetics.JourneyEarned(orbit, lapEnd), "1바퀴 마지막 스테이지에 있으면 아직이다.");
            Assert.IsTrue(CleanupCosmetics.JourneyEarned(orbit, lapEnd + 1));
            Assert.AreEqual("태양계 순찰 1바퀴 완주", CleanupCosmetics.HowToGet(orbit));
            Assert.AreEqual("달 보스 첫 격파", CleanupCosmetics.HowToGet(moon));
        }

        [Test]
        public void NewRunWearsDefaultsAndCannotEquipLocked()
        {
            var run = new CleanupRun(null, 10);
            for (int kind = 0; kind < CleanupCosmetics.KindCount; kind++)
                Assert.AreEqual(CleanupCosmetics.Default((CosmeticKind)kind), run.Wardrobe.Worn((CosmeticKind)kind, run.BestStage));
            Assert.IsFalse(run.Wardrobe.Equip(CleanupCosmetics.Find("color.moon"), run.BestStage));
            Assert.IsFalse(run.Wardrobe.Equip(CleanupCosmetics.Find("color.gold"), run.BestStage));
        }

        [Test]
        public void EquippedJourneyCosmeticsSurviveSave()
        {
            CleanupRun run = TestRuns.Run(36);
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Find("color.mars"), run.BestStage));
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Find("emblem.cloud"), run.BestStage));
            Assert.IsTrue(run.Wardrobe.Equip(CleanupCosmetics.Find("pattern.sunlight"), run.BestStage));
            CleanupRun again = RoundTrip(run);
            Assert.AreEqual("color.mars", again.Wardrobe.Worn(CosmeticKind.Color, again.BestStage).Id);
            Assert.AreEqual("emblem.cloud", again.Wardrobe.Worn(CosmeticKind.Emblem, again.BestStage).Id);
            Assert.AreEqual("pattern.sunlight", again.Wardrobe.Worn(CosmeticKind.Pattern, again.BestStage).Id);
            Assert.AreEqual("aura.none", again.Wardrobe.Worn(CosmeticKind.Aura, again.BestStage).Id);
        }

        [Test]
        public void ReleaseBuildKeepsPaidCosmeticsLocked()
        {
            CleanupCosmetics.DevPurchaseOverride = false;
            CleanupRun run = TestRuns.Run(3);
            CosmeticItem gold = CleanupCosmetics.Find("color.gold");
            Assert.IsFalse(run.Wardrobe.DevUnlock(gold));
            Assert.IsFalse(run.Wardrobe.Owns(gold, run.BestStage));

            // 개발 빌드에서 얻어 입은 저장을 출시 빌드가 읽으면 기본 외형을 입는다.
            CleanupSaveData data = TestRuns.Save(3);
            data.cosmetics = new[] { "color.gold", "emblem.crown", "pattern.none", "aura.none" };
            data.devCosmetics = new[] { "color.gold", "emblem.crown" };
            var restored = new CleanupRun(data, 10);
            Assert.AreEqual("color.white", restored.Wardrobe.Worn(CosmeticKind.Color, restored.BestStage).Id);
            Assert.AreEqual("emblem.none", restored.Wardrobe.Worn(CosmeticKind.Emblem, restored.BestStage).Id);
        }

        [Test]
        public void DevBuildUnlocksSetAndSavesIt()
        {
            CleanupCosmetics.DevPurchaseOverride = true;
            CleanupRun run = TestRuns.Run(3);
            CosmeticSet pirate = CleanupCosmetics.Sets.First(set => set.Id == "set.pirate");
            Assert.IsTrue(run.Wardrobe.DevUnlockSet(pirate));
            Assert.IsFalse(run.Wardrobe.DevUnlockSet(pirate), "이미 가진 세트는 다시 얻지 않는다.");
            foreach (CosmeticItem item in pirate.Items)
                Assert.IsTrue(run.Wardrobe.Equip(item, run.BestStage), item.Id);
            CleanupRun again = RoundTrip(run);
            foreach (CosmeticItem item in pirate.Items)
            {
                Assert.IsTrue(again.Wardrobe.Owns(item, again.BestStage), item.Id);
                Assert.AreEqual(item, again.Wardrobe.Worn(item.Kind, again.BestStage));
            }
            Assert.IsFalse(again.Wardrobe.DevUnlock(CleanupCosmetics.Find("color.moon")), "여정 보상은 살 수 없다.");
        }

        [Test]
        public void OldOrBrokenSavesWearDefaults()
        {
            CleanupSaveData data = TestRuns.Save(3);
            Assert.IsNull(data.cosmetics);
            var run = new CleanupRun(data, 10);
            Assert.AreEqual("color.white", run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage).Id);

            data.cosmetics = new[] { "emblem.cloud", "nothing" };
            data.devCosmetics = new[] { "unknown", "color.moon" };
            run = new CleanupRun(data, 10);
            Assert.AreEqual("color.white", run.Wardrobe.Worn(CosmeticKind.Color, run.BestStage).Id, "종류가 맞지 않으면 기본.");
            Assert.AreEqual("emblem.none", run.Wardrobe.Worn(CosmeticKind.Emblem, run.BestStage).Id);
            Assert.IsEmpty(run.Wardrobe.DevOwnedIds(), "모르는 이름과 유료가 아닌 외형은 버린다.");
        }

        [Test]
        public void SecondLapBannerNamesOrbitAura()
        {
            StringAssert.Contains("태양계 궤도", CleanupPrototype.LapLine(2, "달"));
        }
    }
}
