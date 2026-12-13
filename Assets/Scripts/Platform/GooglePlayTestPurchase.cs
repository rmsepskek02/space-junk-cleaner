using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace SpaceJunkCleaner
{
    internal enum TestPurchaseStatus
    {
        Idle,
        Loading,
        Ready,
        Unavailable,
        Purchasing,
        Deferred,
        Verifying,
        Confirming,
        Confirmed,
        Cancelled,
        Failed
    }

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
        private bool launching;
        private bool unresolvedOrder;

        public TestPurchaseStatus Status { get; private set; }
        public event Action StatusChanged;
        public string LocalizedPrice => product?.metadata?.localizedPriceString;

        public GooglePlayTestPurchase(string productId, Func<string> currentPlayer,
            Func<string, string, Task<PurchaseGrantResult>> verifyAndGrant)
        {
            this.productId = string.IsNullOrWhiteSpace(productId)
                ? throw new ArgumentException("A Play test product ID is required.", nameof(productId))
                : productId;
            this.currentPlayer = currentPlayer ?? throw new ArgumentNullException(nameof(currentPlayer));
            this.verifyAndGrant = verifyAndGrant ?? throw new ArgumentNullException(nameof(verifyAndGrant));
        }

        public bool Ready => !disposed && !launching && !unresolvedOrder && processing.Count == 0 &&
            Status != TestPurchaseStatus.Confirming && fetchedPurchases && product?.availableToPurchase == true &&
            !string.IsNullOrWhiteSpace(currentPlayer()) && store?.GooglePlayStoreExtendedService != null;

        public async Task Connect()
        {
            if (disposed || store != null || !TestPurchaseCloudCode.Enabled)
                return;

            var controller = UnityIAPServices.StoreController("GooglePlay");
            store = controller;
            controller.OnStoreDisconnected += OnDisconnected;
            controller.OnProductsFetched += OnProductsFetched;
            controller.OnProductsFetchFailed += OnProductsFetchFailed;
            controller.OnPurchasesFetched += OnPurchasesFetched;
            controller.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
            controller.OnPurchasePending += OnPending;
            controller.OnPurchaseFailed += OnPurchaseFailed;
            controller.OnPurchaseDeferred += OnPurchaseDeferred;
            controller.OnPurchaseConfirmed += OnConfirmed;
            controller.ProcessPendingOrdersOnPurchasesFetched(false);
            SetStatus(TestPurchaseStatus.Loading);

            try
            {
                await controller.Connect();
                if (store == controller)
                    FetchTestProduct(controller);
            }
            catch
            {
                Disconnect();
                SetStatus(TestPurchaseStatus.Unavailable);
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
            launching = true;
            SetStatus(TestPurchaseStatus.Purchasing);
            try
            {
                store.GooglePlayStoreExtendedService.SetObfuscatedAccountId(TestPurchaseCatalog.AccountTag(player));
                store.PurchaseProduct(product);
                return true;
            }
            catch (Exception error)
            {
                launching = false;
                SetStatus(TestPurchaseStatus.Failed);
                Debug.LogWarning($"Could not open Google Play checkout ({error.GetType().Name}).");
                return false;
            }
        }

        public Task Retry()
        {
            if (disposed)
                return Task.CompletedTask;
            if (store == null)
                return Connect();
            if (product?.availableToPurchase == true)
                RefreshPendingOrders();
            else
                FetchTestProduct(store);
            return Task.CompletedTask;
        }

        private void FetchTestProduct(StoreController controller)
        {
            SetStatus(TestPurchaseStatus.Loading);
            controller.FetchProductsWithNoRetries(new List<ProductDefinition>
            {
                new ProductDefinition(productId, TestPurchaseCatalog.IsConsumable ? ProductType.Consumable : ProductType.NonConsumable)
            });
        }

        public void RefreshPendingOrders()
        {
            if (!disposed && product != null)
                store?.FetchPurchases();
        }

        private void OnProductsFetched(List<Product> products)
        {
            product = products.Find(item => item.definition.id == productId);
            if (product?.availableToPurchase == true)
                RefreshPendingOrders();
            else
                SetStatus(TestPurchaseStatus.Unavailable);
        }

        private void OnProductsFetchFailed(ProductFetchFailed _) => SetStatus(TestPurchaseStatus.Unavailable);

        private void OnPurchasesFetched(Orders orders)
        {
            fetchedPurchases = true;
            unresolvedOrder = false;
            foreach (DeferredOrder deferred in orders.DeferredOrders)
                unresolvedOrder |= IsTestProductOrder(deferred);
            foreach (PendingOrder pending in orders.PendingOrders)
                unresolvedOrder |= IsTestProductOrder(pending);
            if (unresolvedOrder)
                SetStatus(TestPurchaseStatus.Deferred);
            else
                SetStatus(TestPurchaseStatus.Ready);
            foreach (PendingOrder order in orders.PendingOrders)
                OnPending(order);
        }

        private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription _)
        {
            fetchedPurchases = false;
            SetStatus(TestPurchaseStatus.Unavailable);
        }

        private async void OnPending(PendingOrder order)
        {
            var controller = store;
            string player = currentPlayer();
            string transaction = order.Info.TransactionID;
            if (disposed || controller == null || !IsTestProductOrder(order))
                return;

            launching = false;
            unresolvedOrder = true;
            if (string.IsNullOrWhiteSpace(player) ||
                string.IsNullOrWhiteSpace(transaction) || string.IsNullOrWhiteSpace(order.Info.Receipt) ||
                !TestPurchaseCatalog.MatchesAccount(player, order.Info.Google?.ObfuscatedAccountId))
            {
                SetStatus(TestPurchaseStatus.Deferred);
                return;
            }
            if (!processing.Add(transaction))
                return;

            SetStatus(TestPurchaseStatus.Verifying);

            try
            {
                var result = await PurchaseFulfillment.Finish(
                    () => verifyAndGrant(player, order.Info.Receipt),
                    () =>
                    {
                        if (!disposed && store == controller && currentPlayer() == player)
                        {
                            SetStatus(TestPurchaseStatus.Confirming);
                            controller.ConfirmPurchase(order);
                        }
                        else if (!disposed && store == controller)
                        {
                            SetStatus(TestPurchaseStatus.Deferred);
                        }
                        return Task.CompletedTask;
                    });
                if (!disposed && store == controller && (result is PurchaseGrantResult.Pending or PurchaseGrantResult.Rejected))
                    SetStatus(result == PurchaseGrantResult.Pending ? TestPurchaseStatus.Deferred : TestPurchaseStatus.Failed);
            }
            catch (Exception error)
            {
                if (!disposed && store == controller)
                    SetStatus(TestPurchaseStatus.Failed);
                Debug.LogWarning($"Test purchase fulfillment will need retry ({error.GetType().Name}).");
            }
            finally
            {
                processing.Remove(transaction);
                if (!disposed && store == controller)
                    StatusChanged?.Invoke();
            }
        }

        private bool IsTestProductOrder(Order order)
        {
            var items = order.CartOrdered.Items();
            return items.Count == 1 && items[0].Quantity == 1 && items[0].Product.definition.id == productId;
        }

        private void OnConfirmed(Order order)
        {
            if (!IsTestProductOrder(order))
                return;
            unresolvedOrder = order is FailedOrder;
            SetStatus(unresolvedOrder ? TestPurchaseStatus.Failed : TestPurchaseStatus.Confirmed);
        }

        private void OnPurchaseFailed(FailedOrder order)
        {
            if (!IsTestProductOrder(order) && !launching)
                return;
            launching = false;
            SetStatus(order.FailureReason == PurchaseFailureReason.UserCancelled ?
                TestPurchaseStatus.Cancelled : TestPurchaseStatus.Failed);
        }

        private void OnPurchaseDeferred(DeferredOrder order)
        {
            if (!IsTestProductOrder(order))
                return;
            launching = false;
            unresolvedOrder = true;
            SetStatus(TestPurchaseStatus.Deferred);
        }

        private void SetStatus(TestPurchaseStatus status)
        {
            Status = status;
            StatusChanged?.Invoke();
        }

        private void OnDisconnected(StoreConnectionFailureDescription _)
        {
            Disconnect();
            SetStatus(TestPurchaseStatus.Unavailable);
        }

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
            store.OnProductsFetchFailed -= OnProductsFetchFailed;
            store.OnPurchasesFetched -= OnPurchasesFetched;
            store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
            store.OnPurchasePending -= OnPending;
            store.OnPurchaseFailed -= OnPurchaseFailed;
            store.OnPurchaseDeferred -= OnPurchaseDeferred;
            store.OnPurchaseConfirmed -= OnConfirmed;
            store = null;
            product = null;
            fetchedPurchases = false;
            launching = false;
        }

    }
}
