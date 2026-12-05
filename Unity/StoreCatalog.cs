using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mwm.Purchases
{
    public sealed class StoreCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string productId;
            public ProductKind kind;
            public string bazaarSku;
            public string myketSku;
            public string[] entitlementIds = Array.Empty<string>();
        }

        public string bazaarPublicKey;
        public string myketPublicKey;
        public Entry[] products = Array.Empty<Entry>();

        public static StoreCatalog Load() => Resources.Load<StoreCatalog>("MwmStoreCatalog");

        public IReadOnlyList<string> EntitlementIds() => Array.AsReadOnly(
            (products ?? Array.Empty<Entry>()).Where(entry => entry != null && entry.kind != ProductKind.Consumable)
                .SelectMany(entry => entry.entitlementIds ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray());

        public string PublicKey(string store) => store switch
        {
            "bazaar" => bazaarPublicKey,
            "myket" => myketPublicKey,
            _ => throw new ArgumentException("Unsupported storefront.", nameof(store))
        };

        public IReadOnlyList<StoreProduct> Products(string store)
        {
            PublicKey(store);
            var result = new List<StoreProduct>();
            foreach (Entry entry in products)
            {
                string sku = store == "bazaar" ? entry.bazaarSku : entry.myketSku;
                if (!string.IsNullOrWhiteSpace(sku))
                    result.Add(new StoreProduct(entry.productId, entry.kind, sku, entry.entitlementIds));
            }
            return result;
        }

        public static string ValidationError(IEnumerable<Entry> entries)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var bazaar = new HashSet<string>(StringComparer.Ordinal);
            var myket = new HashSet<string>(StringComparer.Ordinal);
            foreach (Entry entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.productId) || !ids.Add(entry.productId))
                    return "Product IDs must be present and unique.";
                if (string.IsNullOrWhiteSpace(entry.bazaarSku) && string.IsNullOrWhiteSpace(entry.myketSku))
                    return "Enter a SKU for at least one store.";
                if ((!string.IsNullOrWhiteSpace(entry.bazaarSku) && !bazaar.Add(entry.bazaarSku)) ||
                    (!string.IsNullOrWhiteSpace(entry.myketSku) && !myket.Add(entry.myketSku)))
                    return "SKUs must be unique within each store.";
            }
            return null;
        }
    }
}
