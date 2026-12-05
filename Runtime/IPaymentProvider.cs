using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Mwm.Purchases
{
    public enum ProductKind { Consumable, Permanent, Subscription }
    public enum StorePurchaseStatus { Failed, Purchased, Canceled, Pending }

    public sealed class StorePrice
    {
        public StorePrice(string sku, string displayPrice)
        {
            Sku = sku;
            DisplayPrice = displayPrice;
        }

        public string Sku { get; }
        public string DisplayPrice { get; }
    }

    public sealed class StoreProduct
    {
        public StoreProduct(string id, ProductKind kind, string sku = null)
            : this(id, kind, sku, Array.Empty<string>())
        {
        }

        public StoreProduct(string id, ProductKind kind, string sku, IEnumerable<string> entitlementIds)
        {
            Id = id;
            Sku = sku ?? id;
            Kind = kind;
            EntitlementIds = Array.AsReadOnly((entitlementIds ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).ToArray());
        }

        public string Id { get; }
        public string Sku { get; }
        public ProductKind Kind { get; }
        public IReadOnlyList<string> EntitlementIds { get; }
    }

    public sealed class StoreTransaction
    {
        public StoreTransaction(string sku, string token, string orderId, StorePurchaseStatus status,
            string receipt = null)
            : this(sku, token, orderId, status, receipt, null)
        {
        }

        public StoreTransaction(string sku, string token, string orderId, StorePurchaseStatus status,
            string receipt, string receiptSignature)
        {
            Sku = sku;
            Token = token;
            OrderId = orderId;
            Status = status;
            Receipt = receipt;
            ReceiptSignature = receiptSignature;
        }

        public string Sku { get; }
        public string Token { get; }
        public string OrderId { get; }
        public StorePurchaseStatus Status { get; }
        public string Receipt { get; }
        public string ReceiptSignature { get; }
    }

    public interface IPaymentProvider
    {
        string StoreId { get; }
        bool SupportsDynamicPricing { get; }
        Task<bool> ConnectAsync(CancellationToken cancellationToken);
        void Disconnect();
        Task<IReadOnlyList<StorePrice>> GetPricesAsync(IReadOnlyList<string> skus, ProductKind kind,
            CancellationToken cancellationToken);
        Task<StoreTransaction> PurchaseAsync(string sku, ProductKind kind, string payload, string offerToken,
            CancellationToken cancellationToken);
        Task<IReadOnlyList<StoreTransaction>> GetPurchasesAsync(CancellationToken cancellationToken);
        Task<bool> ConsumeAsync(string token, CancellationToken cancellationToken);
    }
}
