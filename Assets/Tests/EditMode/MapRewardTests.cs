using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>데이터 칩 보관함과 반복 청소 게이지, 오프라인 2배(12-14 3단계).</summary>
    public sealed class MapRewardTests
    {
        private static int Count(CleanupGrid grid, DebrisSpecial special) =>
            grid.DebrisCells.Count(e => e.Key == e.Value.Origin && grid.SpecialAt(e.Key) == special);

        [Test]
        public void StagesWithTwoCratesTurnOneIntoDataChip()
        {
            int withChip = 0;
            for (int stage = 1; stage <= 150; stage++)
            {
                if (new StageInfo(stage).IsBossStage)
                    continue;
                CleanupGrid grid = CleanupStage.Build(stage);
                int chips = Count(grid, DebrisSpecial.DataChip);
                Assert.LessOrEqual(chips, 1, $"{stage}");
                if (chips == 1)
                {
                    withChip++;
                    Assert.GreaterOrEqual(Count(grid, DebrisSpecial.Crate), 1, $"{stage}: 보관함이 있으면 상자도 남는다.");
                }
            }
            Assert.Greater(withChip, 10, "보관함이 나오는 스테이지가 충분하다.");
        }

        [Test]
        public void FirstClearPaysAtOnce()
        {
            CleanupRun run = TestRuns.Run(3);
            int parts = run.Parts;
            int chips = run.RunChips;
            SpecialPayout crate = run.OpenSpecial(DebrisSpecial.Crate);
            SpecialPayout vault = run.OpenSpecial(DebrisSpecial.DataChip);
            Assert.IsTrue(crate.FirstClear);
            Assert.AreEqual(parts + 1, run.Parts);
            Assert.AreEqual(chips + vault.Chips, run.RunChips);
            Assert.AreEqual(System.Math.Max(1, run.Info.Chapter), vault.Chips);
        }

        [Test]
        public void RepeatClearingFillsGaugeEveryFourOpens()
        {
            CleanupRun run = TestRuns.Run(3, runCleared: 3);
            int parts = run.Parts;
            for (int i = 1; i < CleanupRun.RepeatChargeSteps; i++)
            {
                SpecialPayout payout = run.OpenSpecial(DebrisSpecial.Crate);
                Assert.IsFalse(payout.FirstClear);
                Assert.AreEqual(i, payout.Charge);
                Assert.AreEqual(parts, run.Parts);
            }
            SpecialPayout full = run.OpenSpecial(DebrisSpecial.Crate);
            Assert.AreEqual(1, full.Parts);
            Assert.AreEqual(parts + 1, run.Parts);
            Assert.AreEqual(0, run.CrateCharge);

            int chips = run.RunChips;
            run.OpenSpecial(DebrisSpecial.DataChip);
            Assert.AreEqual(1, run.ChipCharge, "상자와 보관함 게이지는 따로다.");
            Assert.AreEqual(chips, run.RunChips);
        }

        [Test]
        public void GaugeSurvivesSave()
        {
            CleanupRun run = TestRuns.Run(3, runCleared: 3);
            run.OpenSpecial(DebrisSpecial.Crate);
            run.OpenSpecial(DebrisSpecial.Crate);
            run.OpenSpecial(DebrisSpecial.DataChip);
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            var again = new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
            Assert.AreEqual(2, again.CrateCharge);
            Assert.AreEqual(1, again.ChipCharge);
        }

        [Test]
        public void OfflineBonusDoublesPartsAndChipsToo()
        {
            var offer = OfflineBonusOffer.Merge(null, 0d, 3, 0);
            Assert.IsTrue(offer.CanClaim, "고철이 0이어도 부품이 있으면 받는다.");
            var merged = OfflineBonusOffer.Merge(new OfflineBonusOffer(10d, 2, 5), 4d, 1, 1);
            Assert.AreEqual(14d, merged.Scrap);
            Assert.AreEqual(3, merged.Parts);
            Assert.AreEqual(6, merged.Chips);
            OfflineBonusOffer applied = null;
            Assert.IsTrue(merged.TryClaim(o => (applied = o) != null));
            Assert.AreSame(merged, applied);
            Assert.IsFalse(merged.TryClaim(_ => true), "한 번만");
        }

        [Test]
        public void OfflineSettlementCountsVaultChips()
        {
            int stage = Enumerable.Range(3, 40).First(s => !new StageInfo(s).IsBossStage && Count(CleanupStage.Build(s), DebrisSpecial.DataChip) == 1);
            CleanupGrid grid = CleanupStage.Build(stage);
            int attack = (int)System.Math.Round(new StageInfo(stage).HealthMultiplier) + 5;
            var run = new CleanupRun(TestRuns.Save(stage, upgrades: new[] { attack, 10, 5, 0 }), grid.Remaining);
            var removed = new List<Vector2Int>();
            Vector2Int cell = run.Info.StartCell;
            CleanupOffline.Result result = CleanupOffline.Advance(ref grid, run, removed, ref cell, 600d);
            Assert.Greater(result.StagesCleared, 0);
            Assert.Greater(result.CrateChips, 0, "정산에서도 보관함 칩을 받는다.");
        }
    }
}
