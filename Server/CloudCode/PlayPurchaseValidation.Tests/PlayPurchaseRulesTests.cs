using NUnit.Framework;
using SpaceJunkCleaner.Purchases;
using System.Text.Json;

namespace SpaceJunkCleaner.Tests;

public sealed class PlayPurchaseRulesTests
{
    [TestCase("PURCHASED", "TEST", "KR", "test_purchase_credit", 1, "player-a", "Granted")]
    [TestCase("PENDING", "TEST", "KR", "test_purchase_credit", 1, "player-a", "Pending")]
    [TestCase("CANCELLED", "TEST", "KR", "test_purchase_credit", 1, "player-a", "Rejected")]
    [TestCase("PURCHASED", "FOP_TYPE_UNSPECIFIED", "KR", "test_purchase_credit", 1, "player-a", "Rejected")]
    [TestCase("PURCHASED", "TEST", "US", "test_purchase_credit", 1, "player-a", "Rejected")]
    [TestCase("PURCHASED", "TEST", "KR", "other_product", 1, "player-a", "Rejected")]
    [TestCase("PURCHASED", "TEST", "KR", "test_purchase_credit", 2, "player-a", "Rejected")]
    [TestCase("PURCHASED", "TEST", "KR", "test_purchase_credit", 1, "player-b", "Rejected")]
    public void ValidatesGoogleResponse(string state, string funding, string region, string sku, int quantity,
        string orderPlayer, string expected)
    {
        var google = JsonSerializer.SerializeToElement(new
        {
            obfuscatedExternalAccountId = TestPurchaseCatalog.AccountTag(orderPlayer),
            regionCode = region,
            testPurchaseContext = new { fopType = funding },
            purchaseStateContext = new { purchaseState = state },
            productLineItem = new[] { new { productId = sku, productOfferDetails = new
                { quantity, consumptionState = "CONSUMPTION_STATE_YET_TO_BE_CONSUMED" } } }
        });
        Assert.That(PlayPurchaseRules.Verify(google, "player-a"), Is.EqualTo(expected));
    }

    [Test]
    public void ParsesUnityReceiptAndChecksPackage()
    {
        string Fixture(string package) => JsonSerializer.Serialize(new
        {
            Store = "GooglePlay",
            Payload = JsonSerializer.Serialize(new
            {
                json = JsonSerializer.Serialize(new { packageName = package, purchaseToken = "fixture-order" })
            })
        });

        Assert.That(PlayPurchaseRules.PurchaseToken(Fixture(TestPurchaseCatalog.PackageName)), Is.EqualTo("fixture-order"));
        Assert.That(PlayPurchaseRules.PurchaseToken(Fixture("example.other")), Is.Null);
        Assert.That(PlayPurchaseRules.PurchaseToken("broken"), Is.Null);
    }

    [Test]
    public void ProvisionedLedgerPreservesAwardsAfterReload()
    {
        var ledger = JsonSerializer.Deserialize<TestPurchaseLedger>("""{"Owners":{}}""")!;
        Assert.That(ledger.Credits("player-a"), Is.Zero);
        var hash = PlayPurchaseRules.Digest("fixture-order");
        ledger.Owners.Add(hash, "player-a");
        var restored = JsonSerializer.Deserialize<TestPurchaseLedger>(JsonSerializer.Serialize(ledger))!;
        Assert.That(restored.Existing(hash, "player-a"), Is.EqualTo("AlreadyGranted"));
        Assert.That(restored.Credits("player-a"), Is.EqualTo(1));
        Assert.That(restored.Existing(hash, "player-b"), Is.EqualTo("Rejected"));
    }

    [Test]
    public void OneRecordedTokenBelongsToOnlyOnePlayer()
    {
        string hash = PlayPurchaseRules.Digest("fixture-order");
        var ledger = new TestPurchaseLedger();
        Assert.That(ledger.Existing(hash, "player-a"), Is.Null);
        ledger.Owners.Add(hash, "player-a");
        Assert.Multiple(() =>
        {
            Assert.That(ledger.Existing(hash, "player-a"), Is.EqualTo("AlreadyGranted"));
            Assert.That(ledger.Existing(hash, "player-b"), Is.EqualTo("Rejected"));
            Assert.That(ledger.Credits("player-a"), Is.EqualTo(1));
            Assert.That(ledger.Credits("player-b"), Is.Zero);
        });
    }
}
