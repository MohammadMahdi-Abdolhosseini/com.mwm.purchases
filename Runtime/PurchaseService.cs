using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Mwm.Purchases
{
    public enum PurchaseOutcome { Failed, Canceled, Pending, Owned, Fulfilled, Retryable, UnknownProduct }
    public enum PurchaseVerification { Inconclusive, Verified, Rejected }

    public sealed class RestoreResult
    {
        internal RestoreResult(List<string> ownedProducts, IReadOnlyList<string> entitlements,
            List<(StoreTransaction Transaction, PurchaseOutcome Outcome)> fulfillment)
        {
            OwnedProducts = ownedProducts.AsReadOnly();
            Entitlements = entitlements;
            Fulfillment = fulfillment.AsReadOnly();
        }

        public IReadOnlyList<string> OwnedProducts { get; }
        public IReadOnlyList<string> Entitlements { get; }
        public IReadOnlyList<(StoreTransaction Transaction, PurchaseOutcome Outcome)> Fulfillment { get; }
    }

    public sealed class PurchaseService
    {
        private readonly IPaymentProvider provider;
        private readonly IPurchaseFulfillment fulfillment;
        private readonly Func<StoreTransaction, CancellationToken, Task<PurchaseVerification>> verify;
        private readonly CancellationToken lifetime;
        private readonly PurchaseOutcome inconclusiveOutcome;
        private readonly Dictionary<string, StoreProduct> products;
        private readonly Dictionary<string, StoreProduct> skus;
        private readonly Dictionary<PurchaseIdentity, Task<PurchaseOutcome>> pending = new();

        public PurchaseService(IPaymentProvider provider, IPurchaseFulfillment fulfillment,
            IEnumerable<StoreProduct> products, Func<StoreTransaction, CancellationToken, Task<bool>> verify = null)
            : this(provider, fulfillment, products, verify == null ? null : async (transaction, token) =>
                await verify(transaction, token) ? PurchaseVerification.Verified : PurchaseVerification.Inconclusive,
                CancellationToken.None)
        {
            inconclusiveOutcome = PurchaseOutcome.Failed;
        }

        public PurchaseService(IPaymentProvider provider, IPurchaseFulfillment fulfillment,
            IEnumerable<StoreProduct> products, Func<StoreTransaction, CancellationToken, Task<PurchaseVerification>> verify,
            CancellationToken lifetime)
        {
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));
            this.fulfillment = fulfillment ?? throw new ArgumentNullException(nameof(fulfillment));
            this.verify = verify;
            this.lifetime = lifetime;
            inconclusiveOutcome = PurchaseOutcome.Retryable;
            this.products = (products ?? throw new ArgumentNullException(nameof(products))).ToDictionary(p => p.Id);
            skus = this.products.Values.ToDictionary(p => p.Sku);
            if (string.IsNullOrWhiteSpace(provider.StoreId) || skus.Keys.Any(string.IsNullOrWhiteSpace) ||
                this.products.Keys.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Store ID, product IDs, and SKUs must be nonempty.");
            Ownership = new EntitlementOwnership(this.products, ResolveEntitlements);
        }

        public EntitlementOwnership Ownership { get; }

        public async Task<PurchaseOutcome> PurchaseAsync(string productId, string payload = null,
            string offerToken = null, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetime.ThrowIfCancellationRequested();
            if (productId == null || !products.TryGetValue(productId, out StoreProduct product))
                return PurchaseOutcome.UnknownProduct;

            StoreTransaction transaction = await provider.PurchaseAsync(product.Sku, product.Kind, payload,
                offerToken, cancellationToken);
            if (transaction.Status == StorePurchaseStatus.Purchased && transaction.Sku != product.Sku)
                return PurchaseOutcome.Failed;

            return await FulfillAsync(transaction, cancellationToken);
        }

        public async Task<RestoreResult> RestoreAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetime.ThrowIfCancellationRequested();
            long restoreRevision = Ownership.BeginRestore();
            var owned = new List<string>();
            var ownedSet = new HashSet<string>();
            var processed = new List<(StoreTransaction, PurchaseOutcome)>();
            var seen = new HashSet<string>();
            var unresolved = new HashSet<string>();
            foreach (StoreTransaction transaction in await provider.GetPurchasesAsync(cancellationToken))
            {
                if (transaction.Status == StorePurchaseStatus.Purchased &&
                    !string.IsNullOrEmpty(transaction.Token) && !seen.Add(transaction.Token))
                    continue;

                PurchaseOutcome outcome = await FulfillCoreAsync(transaction, cancellationToken, unresolved);
                if (outcome == PurchaseOutcome.Owned)
                {
                    string id = skus[transaction.Sku].Id;
                    if (ownedSet.Add(id))
                        owned.Add(id);
                }
                else
                {
                    processed.Add((transaction, outcome));
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            lifetime.ThrowIfCancellationRequested();
            var effectiveOwnership = Ownership.CompleteRestore(restoreRevision, owned, unresolved);
            return new RestoreResult(effectiveOwnership, ResolveEntitlements(effectiveOwnership), processed);
        }

        /// <summary>Resolves entitlement IDs from verified or previously cached game product ownership.</summary>
        public IReadOnlyList<string> ResolveEntitlements(IEnumerable<string> ownedProductIds)
        {
            if (ownedProductIds == null)
                throw new ArgumentNullException(nameof(ownedProductIds));

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var entitlements = new List<string>();
            foreach (string id in ownedProductIds)
            {
                if (id == null || !products.TryGetValue(id, out StoreProduct product) ||
                    product.Kind == ProductKind.Consumable)
                    continue;

                foreach (string entitlement in product.EntitlementIds)
                    if (seen.Add(entitlement))
                        entitlements.Add(entitlement);
            }
            return entitlements.AsReadOnly();
        }

        public async Task<PurchaseOutcome> FulfillAsync(StoreTransaction transaction, CancellationToken cancellationToken = default)
        {
            PurchaseOutcome result = await FulfillCoreAsync(transaction, cancellationToken);
            if (result == PurchaseOutcome.Owned)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lifetime.ThrowIfCancellationRequested();
                Ownership.ConfirmPurchase(skus[transaction.Sku].Id);
            }
            return result;
        }

        private async Task<PurchaseOutcome> FulfillCoreAsync(StoreTransaction transaction, CancellationToken cancellationToken,
            HashSet<string> unresolved = null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lifetime.ThrowIfCancellationRequested();
            if (unresolved != null && (transaction.Status == StorePurchaseStatus.Pending ||
                transaction.Status == StorePurchaseStatus.Failed) && transaction.Sku != null &&
                skus.TryGetValue(transaction.Sku, out StoreProduct unresolvedProduct) &&
                unresolvedProduct.Kind != ProductKind.Consumable)
                unresolved.Add(unresolvedProduct.Id);
            switch (transaction.Status)
            {
                case StorePurchaseStatus.Canceled: return PurchaseOutcome.Canceled;
                case StorePurchaseStatus.Pending: return PurchaseOutcome.Pending;
                case StorePurchaseStatus.Purchased: break;
                default: return PurchaseOutcome.Failed;
            }

            if (transaction.Sku == null || !skus.TryGetValue(transaction.Sku, out StoreProduct product))
                return PurchaseOutcome.UnknownProduct;
            if (verify != null)
            {
                PurchaseVerification verification = await verify(transaction, cancellationToken);
                if (verification == PurchaseVerification.Rejected)
                    return PurchaseOutcome.Failed;
                if (verification != PurchaseVerification.Verified)
                {
                    if (product.Kind != ProductKind.Consumable)
                        unresolved?.Add(product.Id);
                    return inconclusiveOutcome;
                }
            }
            if (product.Kind != ProductKind.Consumable)
                return PurchaseOutcome.Owned;
            if (string.IsNullOrWhiteSpace(transaction.Token))
                return PurchaseOutcome.Failed;

            var identity = new PurchaseIdentity(provider.StoreId, transaction.Token);
            Task<PurchaseOutcome> operation;
            TaskCompletionSource<PurchaseOutcome> started = null;
            lock (pending)
            {
                if (!pending.TryGetValue(identity, out operation))
                {
                    started = new TaskCompletionSource<PurchaseOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
                    operation = started.Task;
                    pending.Add(identity, operation);
                }
            }

            if (started != null)
                _ = GrantAndConsumeAsync(identity, product, started, lifetime);
            if (!cancellationToken.CanBeCanceled || operation.IsCompleted)
                return await operation;

            var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = cancellationToken.Register(() => canceled.TrySetResult(true));
            if (await Task.WhenAny(operation, canceled.Task) != operation)
                cancellationToken.ThrowIfCancellationRequested();
            return await operation;
        }

        private async Task GrantAndConsumeAsync(PurchaseIdentity identity, StoreProduct product,
            TaskCompletionSource<PurchaseOutcome> completion, CancellationToken cancellationToken)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                GrantResult result = await fulfillment.GrantOnceAsync(identity, product, cancellationToken);
                bool recorded = result == GrantResult.Applied || result == GrantResult.PreviouslyApplied;
                bool consumed = recorded && await provider.ConsumeAsync(identity.Token, cancellationToken);
                completion.SetResult(consumed ? PurchaseOutcome.Fulfilled : PurchaseOutcome.Retryable);
            }
            catch (OperationCanceledException)
            {
                completion.SetCanceled();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
                _ = completion.Task.Exception;
            }
            finally
            {
                lock (pending)
                    pending.Remove(identity);
            }
        }
    }
}
