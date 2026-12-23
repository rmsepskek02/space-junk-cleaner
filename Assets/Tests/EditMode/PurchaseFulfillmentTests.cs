using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace SpaceJunkCleaner.Tests
{
    internal sealed class PurchaseFulfillmentTests
    {
        [TestCase(PurchaseGrantResult.Pending, 0)]
        [TestCase(PurchaseGrantResult.Rejected, 0)]
        [TestCase(PurchaseGrantResult.Granted, 1)]
        [TestCase(PurchaseGrantResult.AlreadyGranted, 1)]
        public async Task ConfirmsOnlyServerGrantedOrders(PurchaseGrantResult serverResult, int expectedConfirmations)
        {
            int confirmations = 0;
            var result = await PurchaseFulfillment.Finish(() => Task.FromResult(serverResult), () =>
            {
                confirmations++;
                return Task.CompletedTask;
            });

            Assert.AreEqual(serverResult, result);
            Assert.AreEqual(expectedConfirmations, confirmations);
        }

        [Test]
        public async Task ConfirmationWaitsForServerGrant()
        {
            var verification = new TaskCompletionSource<PurchaseGrantResult>();
            bool confirmed = false;
            Task<PurchaseGrantResult> completion = PurchaseFulfillment.Finish(() => verification.Task, () =>
            {
                confirmed = true;
                return Task.CompletedTask;
            });

            Assert.IsFalse(confirmed);
            verification.SetResult(PurchaseGrantResult.Granted);
            Assert.AreEqual(PurchaseGrantResult.Granted, await completion);
            Assert.IsTrue(confirmed);
        }

        [Test]
        public void ServerErrorLeavesOrderUnconfirmed()
        {
            int confirmations = 0;
            Assert.ThrowsAsync<InvalidOperationException>(() => PurchaseFulfillment.Finish(
                () => Task.FromException<PurchaseGrantResult>(new InvalidOperationException()),
                () =>
                {
                    confirmations++;
                    return Task.CompletedTask;
                }));
            Assert.AreEqual(0, confirmations);
        }

        [Test]
        public async Task StoreFailureCanRetryAfterServerHasGranted()
        {
            int deliveries = 0;
            Task<PurchaseGrantResult> Grant()
            {
                if (deliveries > 0)
                    return Task.FromResult(PurchaseGrantResult.AlreadyGranted);
                deliveries++;
                return Task.FromResult(PurchaseGrantResult.Granted);
            }

            Assert.ThrowsAsync<InvalidOperationException>(() => PurchaseFulfillment.Finish(Grant,
                () => Task.FromException(new InvalidOperationException())));
            var result = await PurchaseFulfillment.Finish(Grant, () => Task.CompletedTask);

            Assert.AreEqual(PurchaseGrantResult.AlreadyGranted, result);
            Assert.AreEqual(1, deliveries);
        }
    }
}
