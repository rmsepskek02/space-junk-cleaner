using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>에너지 셀·외형 조각 지갑과 상점 규칙(12-14 재화 단계).</summary>
    public sealed class WalletShopTests
    {
        [TearDown]
        public void ResetOverride()
        {
            CleanupShop.DevChargeOverride = null;
            CleanupCosmetics.DevPurchaseOverride = null;
        }

        private static CleanupRun RoundTrip(CleanupRun run)
        {
            CleanupGrid grid = CleanupStage.Build(run.Stage, run.LayoutVersion);
            CleanupSaveData saved = CleanupSave.Capture(run, grid, new List<Vector2Int>(), run.Info.StartCell, 1_700_000_000_000L);
            return new CleanupRun(CleanupSave.Decode(JsonUtility.ToJson(saved)), grid.Remaining);
        }

        private static CleanupRun RunWith(int cells, int fragments)
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.energyCells = cells;
            data.cosmeticFragments = fragments;
            return new CleanupRun(data, 10);
        }

        private static ShopOffer Offer(ShopTab tab, ShopOfferKind kind) =>
            CleanupShop.Offers(tab).First(offer => offer.Kind == kind);

        [Test]
        public void WalletNeverGoesNegative()
        {
            var wallet = new CleanupWallet(10, 5);
            Assert.IsFalse(wallet.TrySpendCells(11));
            Assert.IsTrue(wallet.TrySpendCells(10));
            Assert.AreEqual(0, wallet.Cells);
            Assert.IsFalse(wallet.TrySpendFragments(6));
            Assert.AreEqual(5, wallet.Fragments);
        }

        [Test]
        public void WalletAndBoughtCosmeticsSurviveSave()
        {
            CleanupRun run = RunWith(CleanupPrices.PaidSetCells + 7, CleanupPrices.FragmentItemFragments + 3);
            ShopOffer set = CleanupShop.Offers(ShopTab.Cosmetics).First(offer => offer.Set != null);
            Assert.IsTrue(CleanupShop.Buy(set, run));
            CosmeticItem fragmentItem = CleanupCosmetics.All.First(item => item.Source == CosmeticSource.Fragment);
            Assert.IsTrue(run.Wardrobe.Exchange(fragmentItem, run.Wallet, run.BestStage));
            Assert.IsTrue(run.AddBoost(CleanupPrices.BoosterSeconds));

            CleanupRun again = RoundTrip(run);
            Assert.AreEqual(7, again.Wallet.Cells);
            Assert.AreEqual(3, again.Wallet.Fragments);
            Assert.AreEqual(CleanupPrices.BoosterSeconds, again.BoostSeconds, 1e-6);
            foreach (CosmeticItem item in set.Items)
                Assert.IsTrue(again.Wardrobe.Owns(item, again.BestStage), item.Id);
            Assert.IsTrue(again.Wardrobe.Owns(fragmentItem, again.BestStage));
        }

        [Test]
        public void BoughtPaidCosmeticsStayOwnedInReleaseBuild()
        {
            CleanupCosmetics.DevPurchaseOverride = false;
            CleanupRun run = RunWith(CleanupPrices.PaidItemCells, 0);
            CosmeticItem sky = CleanupCosmetics.Find("color.sky");
            ShopOffer offer = CleanupShop.Offers(ShopTab.Cosmetics).First(o => o.Set == null && o.Items.Length == 1 && o.Items[0] == sky);
            Assert.IsTrue(CleanupShop.Buy(offer, run));
            Assert.AreEqual(0, run.Wallet.Cells);
            Assert.IsTrue(RoundTrip(run).Wardrobe.Owns(sky, run.BestStage));
            Assert.IsFalse(CleanupShop.CanBuy(offer, run), "가진 외형은 다시 사지 않는다.");
        }

        [Test]
        public void ShortWalletBuysNothing()
        {
            CleanupRun run = RunWith(CleanupPrices.PaidSetCells - 1, 0);
            ShopOffer set = CleanupShop.Offers(ShopTab.Cosmetics).First(offer => offer.Set != null);
            Assert.IsFalse(CleanupShop.CanBuy(set, run));
            Assert.IsFalse(CleanupShop.Buy(set, run));
            Assert.AreEqual(CleanupPrices.PaidSetCells - 1, run.Wallet.Cells);
            Assert.IsFalse(set.Items.Any(item => run.Wardrobe.Owns(item, run.BestStage)));
        }

        [Test]
        public void FragmentSetPriceCountsOnlyMissingItems()
        {
            CleanupRun run = RunWith(0, 1000);
            ShopOffer set = CleanupShop.Offers(ShopTab.Fragments).First(offer => offer.Set != null);
            int full = CleanupShop.FragmentPrice(set, run);
            Assert.AreEqual(set.Items.Sum(CleanupCosmetics.FragmentPrice), full);
            Assert.IsTrue(run.Wardrobe.Exchange(set.Items[0], run.Wallet, run.BestStage));
            Assert.AreEqual(full - CleanupCosmetics.FragmentPrice(set.Items[0]), CleanupShop.FragmentPrice(set, run));
            Assert.IsTrue(CleanupShop.Buy(set, run));
            Assert.AreEqual(1000 - full, run.Wallet.Fragments);
            Assert.IsTrue(CleanupShop.OwnsAll(set, run));
        }

        [Test]
        public void JourneyCosmeticsCannotBeBoughtOrExchanged()
        {
            CleanupRun run = RunWith(10_000, 10_000);
            CosmeticItem moon = CleanupCosmetics.Find("color.moon");
            Assert.AreEqual(0, CleanupCosmetics.CellPrice(moon));
            Assert.IsFalse(run.Wardrobe.Exchange(moon, run.Wallet, run.BestStage));
            Assert.IsFalse(run.Wardrobe.BuyWithCells(new[] { moon }, 300, run.Wallet, run.BestStage));
            Assert.AreEqual(10_000, run.Wallet.Cells);
        }

        [Test]
        public void BoosterDoublesScrapAndStopsAtCap()
        {
            CleanupRun run = RunWith(10_000, 0);
            ShopOffer booster = Offer(ShopTab.Convenience, ShopOfferKind.Booster);
            int max = (int)(CleanupPrices.BoosterMaxSeconds / CleanupPrices.BoosterSeconds);
            for (int i = 0; i < max; i++)
                Assert.IsTrue(CleanupShop.Buy(booster, run), $"{i + 1}번째");
            Assert.IsFalse(CleanupShop.CanBuy(booster, run), "상한을 넘으면 살 수 없다.");
            Assert.IsFalse(CleanupShop.Buy(booster, run));
            Assert.AreEqual(10_000 - max * CleanupPrices.BoosterCells, run.Wallet.Cells, "상한에서 셀을 쓰지 않는다.");

            run.ConsumeBoost(CleanupPrices.BoosterMaxSeconds + 10d);
            Assert.IsFalse(run.Boosted);
            Assert.AreEqual(0d, run.BoostSeconds);
        }

        [Test]
        public void InstantScrapGrantsTwoHoursOfCurrentStage()
        {
            CleanupRun run = RunWith(CleanupPrices.InstantScrapCells, 0);
            double before = run.Scrap;
            double expected = run.ScrapForMinutes(CleanupPrices.InstantScrapMinutes);
            Assert.Greater(expected, 0d);
            Assert.IsTrue(CleanupShop.Buy(Offer(ShopTab.Convenience, ShopOfferKind.InstantScrap), run));
            Assert.AreEqual(before + expected, run.Scrap, 1e-6);
            Assert.AreEqual(0, run.Wallet.Cells);
        }

        [Test]
        public void CashOffersAndPlaceholdersCannotBeBought()
        {
            CleanupRun run = RunWith(100_000, 100_000);
            foreach (ShopTab tab in new[] { ShopTab.Convenience, ShopTab.Packages })
                foreach (ShopOffer offer in CleanupShop.Offers(tab).Where(o => o.Kind == ShopOfferKind.Placeholder))
                    Assert.IsFalse(CleanupShop.Buy(offer, run), offer.Name);
            Assert.AreEqual(100_000, run.Wallet.Cells);
        }

        [Test]
        public void DevChargeOnlyInDevBuild()
        {
            CleanupRun run = RunWith(0, 0);
            ShopOffer charge = Offer(ShopTab.Packages, ShopOfferKind.DevCharge);
            CleanupShop.DevChargeOverride = false;
            Assert.IsFalse(CleanupShop.Buy(charge, run));
            CleanupShop.DevChargeOverride = true;
            Assert.IsTrue(CleanupShop.Buy(charge, run));
            Assert.AreEqual(CleanupPrices.DevCharge, run.Wallet.Cells);
        }

        [Test]
        public void BrokenWalletSaveIsRejected()
        {
            CleanupSaveData data = TestRuns.Save(3);
            data.energyCells = -1;
            Assert.IsNull(CleanupSave.Decode(JsonUtility.ToJson(data)));
        }
    }
}
