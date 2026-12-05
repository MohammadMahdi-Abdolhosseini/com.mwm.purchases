using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Mwm.Purchases
{
    /// <summary>Reads display prices and store inventory through a connected provider.</summary>
    public static class StoreQueries
    {
        public static async Task<IReadOnlyDictionary<string, string>> LoadPricesAsync(
            IPaymentProvider provider, IEnumerable<StoreProduct> products, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var prices = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var group in products.GroupBy(product => product.Kind))
            {
                var result = await provider.GetPricesAsync(group.Select(product => product.Sku).ToArray(),
                    group.Key, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                foreach (StorePrice price in result)
                    if (!string.IsNullOrEmpty(price.Sku) && !string.IsNullOrWhiteSpace(price.DisplayPrice))
                        prices[price.Sku] = price.DisplayPrice;
            }
            return new ReadOnlyDictionary<string, string>(prices);
        }

        /// <summary>Returns purchased inventory SKUs, including any unconsumed products.</summary>
        public static async Task<IReadOnlyList<string>> LoadPurchasedSkusAsync(
            IPaymentProvider provider, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var inventory = await provider.GetPurchasesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return Array.AsReadOnly(inventory.Where(transaction => transaction.Status == StorePurchaseStatus.Purchased &&
                !string.IsNullOrEmpty(transaction.Sku)).Select(transaction => transaction.Sku)
                .Distinct(StringComparer.Ordinal).ToArray());
        }
    }
}
