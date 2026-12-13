using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;

namespace SpaceJunkCleaner
{
    internal sealed partial class CleanupPrototype
    {
        private GooglePlayTestPurchase testPurchase;
        private string testPurchasePlayer;
        private int testCredits;
        private bool testCreditsReady;
        private bool connectingTestPurchase;

        private void TickTestPurchase()
        {
            if (!TestPurchaseCloudCode.Enabled)
                return;

            string player = CurrentTestPurchasePlayer();
            if (testPurchasePlayer == player)
                return;

            testPurchase?.Dispose();
            testPurchase = null;
            testPurchasePlayer = player;
            testCredits = 0;
            testCreditsReady = false;
            connectingTestPurchase = false;

            if (player != null)
            {
                testPurchase = new GooglePlayTestPurchase(TestPurchaseCatalog.ProductId, CurrentTestPurchasePlayer, VerifyTestPurchase);
                testPurchase.StatusChanged += UpdateTestPurchaseHud;
                ConnectTestPurchase();
            }
            UpdateTestPurchaseHud();
        }

        private string CurrentTestPurchasePlayer()
        {
            if (!verifiedPlayGamesAccount || cloudSyncInProgress || hud.IsAccountChoicePending)
                return null;
            var auth = AuthenticationService.Instance;
            return auth.IsAuthorized && MatchesActiveSave(auth.PlayerId) ? auth.PlayerId : null;
        }

        private async void ConnectTestPurchase()
        {
            var store = testPurchase;
            string player = testPurchasePlayer;
            if (connectingTestPurchase || store == null || CurrentTestPurchasePlayer() != player)
                return;
            connectingTestPurchase = true;
            try
            {
                // Until the development endpoint and its ledger respond, checkout remains closed.
                int credits = await TestPurchaseCloudCode.ReadCredits(player);
                if (!this || testPurchase != store || CurrentTestPurchasePlayer() != player)
                    return;
                testCredits = Math.Max(testCredits, credits);
                testCreditsReady = true;
                await store.Retry();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Test purchases are unavailable ({error.GetType().Name}).");
            }
            finally
            {
                if (this && testPurchase == store)
                {
                    connectingTestPurchase = false;
                    UpdateTestPurchaseHud();
                }
            }
        }

        private async Task<PurchaseGrantResult> VerifyTestPurchase(string player, string receipt)
        {
            var (status, credits) = await TestPurchaseCloudCode.Verify(player, receipt);
            if (this && testPurchasePlayer == player)
            {
                testCredits = Math.Max(testCredits, credits);
                UpdateTestPurchaseHud();
            }
            return status;
        }

        private void BuyTestCredit()
        {
            if (testCreditsReady && CurrentTestPurchasePlayer() == testPurchasePlayer)
                testPurchase?.TryPurchase();
        }

        private void RetryTestPurchase()
        {
            if (testPurchase == null || CurrentTestPurchasePlayer() != testPurchasePlayer)
                return;
            ConnectTestPurchase();
        }

        private void UpdateTestPurchaseHud() => hud.UpdateTestPurchase(
            testPurchase?.Status ?? TestPurchaseStatus.Idle, testPurchase?.LocalizedPrice,
            testCreditsReady ? testCredits : null, testCreditsReady && testPurchase?.Ready == true);
    }
}
