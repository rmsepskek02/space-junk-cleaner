using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace SpaceJunkCleaner
{
    internal sealed class GooglePlayTestPurchase : IDisposable
    {
        private readonly string productId;
        private readonly Func<string> currentPlayer;
        private readonly Func<string, string, Task<PurchaseGrantResult>> verifyAndGrant;
        private readonly HashSet<string> processing = new();
        private StoreController store;
        private Product product;
        private bool fetchedPurchases;
        private bool disposed;

        public GooglePlayTestPurchase(string productId, Func<string> currentPlayer,
            Func<string, string, Task<PurchaseGrantResult>> verifyAndGrant)
        {
            this.productId = string.IsNullOrWhiteSpace(productId)
                ? throw new ArgumentException("A Play test product ID is required.", nameof(productId))
                : productId;
            this.currentPlayer = currentPlayer ?? throw new ArgumentNullException(nameof(currentPlayer));
            this.verifyAndGrant = verifyAndGrant ?? throw new ArgumentNullException(nameof(verifyAndGrant));
        }

        public bool Ready => !disposed && fetchedPurchases && product?.availableToPurchase == true &&
            !string.IsNullOrWhiteSpace(currentPlayer()) && store?.GooglePlayStoreExtendedService != null;

        public async Task Connect()
        {
            if (disposed || store != null || Application.platform != RuntimePlatform.Android || !Debug.isDebugBuild)
                return;

            var controller = UnityIAPServices.StoreController("GooglePlay");
            store = controller;
            controller.OnStoreDisconnected += OnDisconnected;
            controller.OnProductsFetched += OnProductsFetched;
            controller.OnPurchasesFetched += OnPurchasesFetched;
            controller.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
            controller.OnPurchasePending += OnPending;
            controller.OnPurchaseConfirmed += OnConfirmed;
            controller.ProcessPendingOrdersOnPurchasesFetched(false);

            try
            {
                await controller.Connect();
                if (store == controller)
                    controller.FetchProductsWithNoRetries(new List<ProductDefinition>
                    {
                        new ProductDefinition(productId, ProductType.Consumable)
                    });
            }
            catch
            {
                Disconnect();
                throw;
            }
        }

        public bool TryPurchase()
        {
            if (!Ready)
                return false;
            string player = currentPlayer();
            if (string.IsNullOrWhiteSpace(player))
                return false;
            store.GooglePlayStoreExtendedService.SetObfuscatedAccountId(AccountTag(player));
            store.PurchaseProduct(product);
            return true;
        }

        public void RefreshPendingOrders()
        {
            if (!disposed && product != null)
                store?.FetchPurchases();
        }

        private void OnProductsFetched(List<Product> products)
        {
            product = products.Find(item => item.definition.id == productId);
            RefreshPendingOrders();
        }

        private void OnPurchasesFetched(Orders orders)
        {
            fetchedPurchases = true;
            foreach (PendingOrder order in orders.PendingOrders)
                OnPending(order);
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription _) => fetchedPurchases = false;

        private async void OnPending(PendingOrder order)
        {
            var controller = store;
            string player = currentPlayer();
            string transaction = order.Info.TransactionID;
            if (disposed || controller == null || string.IsNullOrWhiteSpace(player) ||
                string.IsNullOrWhiteSpace(transaction) || string.IsNullOrWhiteSpace(order.Info.Receipt) ||
                order.Info.Google?.ObfuscatedAccountId != AccountTag(player) ||
                !IsTestProductOrder(order) ||
                !processing.Add(transaction))
                return;

            try
            {
                await PurchaseFulfillment.Finish(
                    () => verifyAndGrant(player, order.Info.Receipt),
                    () =>
                    {
                        if (!disposed && store == controller && currentPlayer() == player)
                            controller.ConfirmPurchase(order);
                        return Task.CompletedTask;
                    });
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Test purchase fulfillment will need retry ({error.GetType().Name}).");
            }
            finally
            {
                processing.Remove(transaction);
            }
        }

        private bool IsTestProductOrder(PendingOrder order)
        {
            var items = order.CartOrdered.Items();
            return items.Count == 1 && items[0].Quantity == 1 && items[0].Product.definition.id == productId;
        }

        private static void OnConfirmed(Order order)
        {
            if (order is FailedOrder)
                Debug.LogWarning("Google Play purchase confirmation failed. The pending order can be fetched again.");
        }

        private void OnDisconnected(StoreConnectionFailureDescription _) => Disconnect();

        public void Dispose()
        {
            disposed = true;
            Disconnect();
        }

        private void Disconnect()
        {
            if (store == null)
                return;
            store.OnStoreDisconnected -= OnDisconnected;
            store.OnProductsFetched -= OnProductsFetched;
            store.OnPurchasesFetched -= OnPurchasesFetched;
            store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
            store.OnPurchasePending -= OnPending;
            store.OnPurchaseConfirmed -= OnConfirmed;
            store = null;
            product = null;
            fetchedPurchases = false;
        }

        internal static string AccountTag(string player)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(player))).Replace("-", "").ToLowerInvariant();
        }
    }
}
