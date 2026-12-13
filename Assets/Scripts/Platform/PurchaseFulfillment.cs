using System;
using System.Threading.Tasks;

namespace SpaceJunkCleaner
{
    internal enum PurchaseGrantResult
    {
        Pending,
        Rejected,
        Granted,
        AlreadyGranted
    }

    internal static class PurchaseFulfillment
    {
        // The server owns verification and idempotent delivery. A successful local call
        // may be retried if the store acknowledgement fails or the app closes.
        public static async Task<PurchaseGrantResult> Finish(
            Func<Task<PurchaseGrantResult>> verifyAndGrant, Func<Task> confirmOrder)
        {
            PurchaseGrantResult result = await verifyAndGrant();
            if (result is PurchaseGrantResult.Granted or PurchaseGrantResult.AlreadyGranted)
                await confirmOrder();
            return result;
        }
    }
}
