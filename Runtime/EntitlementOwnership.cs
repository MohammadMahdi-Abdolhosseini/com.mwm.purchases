using System;
using System.Collections.Generic;
using System.Linq;

namespace Mwm.Purchases
{
    public enum EntitlementState { Unknown, NotOwned, Owned }

    /// <summary>Tracks entitlements for one purchase service and its storefront/account.</summary>
    public sealed class EntitlementOwnership
    {
        private readonly object gate = new();
        private readonly IReadOnlyDictionary<string, StoreProduct> products;
        private readonly Func<IEnumerable<string>, IReadOnlyList<string>> resolveEntitlements;
        private Dictionary<string, long> owned = new(StringComparer.Ordinal);
        private HashSet<string> entitlements = new(StringComparer.Ordinal);
        private long revision;
        private long lastRestore;

        internal EntitlementOwnership(IReadOnlyDictionary<string, StoreProduct> products,
            Func<IEnumerable<string>, IReadOnlyList<string>> resolveEntitlements)
        {
            this.products = products;
            this.resolveEntitlements = resolveEntitlements;
        }

        /// <summary>Raised after the ownership snapshot changes on the operation's calling context.</summary>
        public event Action Changed;

        public EntitlementState GetState(string entitlementId)
        {
            lock (gate)
            {
                if (entitlements.Contains(entitlementId))
                    return EntitlementState.Owned;
                return lastRestore == 0 ? EntitlementState.Unknown : EntitlementState.NotOwned;
            }
        }

        public IReadOnlyList<string> OwnedPermanentProductIds
        {
            get
            {
                lock (gate)
                    return Array.AsReadOnly(owned.Keys.Where(IsPermanent).ToArray());
            }
        }

        /// <summary>Returns durable ownership for a game product ID.</summary>
        public EntitlementState GetProductState(string productId)
        {
            lock (gate)
            {
                if (owned.ContainsKey(productId ?? string.Empty))
                    return EntitlementState.Owned;
                return lastRestore == 0 ? EntitlementState.Unknown : EntitlementState.NotOwned;
            }
        }

        /// <summary>Applies cached permanent purchases before the first successful restore.</summary>
        public void SeedPermanentOwnership(IEnumerable<string> productIds)
        {
            if (productIds == null)
                throw new ArgumentNullException(nameof(productIds));

            var cached = productIds.Where(IsPermanent).ToArray();
            bool changed = false;
            lock (gate)
            {
                if (lastRestore != 0)
                    return;
                foreach (string id in cached)
                    changed |= owned.TryAdd(id, 0);
                if (changed)
                    RebuildEntitlements();
            }
            if (changed)
                Changed?.Invoke();
        }

        internal long BeginRestore()
        {
            lock (gate)
                return ++revision;
        }

        internal List<string> CompleteRestore(long restoreRevision, IEnumerable<string> productIds,
            HashSet<string> unresolved)
        {
            bool changed;
            List<string> snapshot;
            lock (gate)
            {
                if (restoreRevision <= lastRestore)
                    return owned.Keys.ToList();

                var restored = productIds.ToDictionary(id => id, _ => restoreRevision, StringComparer.Ordinal);
                foreach (var item in owned)
                {
                    if (item.Value > restoreRevision)
                        restored[item.Key] = item.Value;
                    else if (unresolved.Contains(item.Key))
                        restored.TryAdd(item.Key, restoreRevision);
                }

                changed = lastRestore == 0 || restored.Count != owned.Count ||
                    restored.Keys.Any(id => !owned.ContainsKey(id));
                lastRestore = restoreRevision;
                owned = restored;
                snapshot = restored.Keys.ToList();
                if (changed)
                    RebuildEntitlements();
            }
            if (changed)
                Changed?.Invoke();
            return snapshot;
        }

        internal void ConfirmPurchase(string productId)
        {
            bool changed;
            lock (gate)
            {
                changed = !owned.ContainsKey(productId);
                owned[productId] = ++revision;
                if (changed)
                    RebuildEntitlements();
            }
            if (changed)
                Changed?.Invoke();
        }

        private bool IsPermanent(string id) =>
            id != null && products.TryGetValue(id, out StoreProduct item) && item.Kind == ProductKind.Permanent;

        private void RebuildEntitlements() =>
            entitlements = new HashSet<string>(resolveEntitlements(owned.Keys), StringComparer.Ordinal);
    }
}
