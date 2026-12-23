using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class TestPurchaseCatalogTests
    {
        [Test]
        public void TestSkuGrantsOneCredit()
        {
            Assert.AreEqual("test_purchase_credit", TestPurchaseCatalog.ProductId);
            Assert.AreEqual(1, TestPurchaseCatalog.CreditsPerPurchase);
        }

        [Test]
        public void OnlyTheOriginalPlayerMatchesTheOrderTag()
        {
            string tag = TestPurchaseCatalog.AccountTag("player-a");
            Assert.AreEqual(64, tag.Length);
            Assert.IsTrue(TestPurchaseCatalog.MatchesAccount("player-a", tag));
            Assert.IsFalse(TestPurchaseCatalog.MatchesAccount("player-b", tag));
            Assert.IsFalse(TestPurchaseCatalog.MatchesAccount("player-a", null));
            Assert.IsFalse(TestPurchaseCatalog.MatchesAccount(null, tag));
        }

        [Test]
        public void CheckoutIsDisabledInEditor()
        {
            Assert.IsFalse(TestPurchaseCloudCode.Enabled);
        }
    }
}
