using System;
using System.Threading;
using System.Threading.Tasks;

namespace Mwm.Purchases
{
    public enum GrantResult { RetryableFailure, Applied, PreviouslyApplied }

    public readonly struct PurchaseIdentity : IEquatable<PurchaseIdentity>
    {
        public PurchaseIdentity(string storeId, string token)
        {
            StoreId = storeId;
            Token = token;
        }

        public string StoreId { get; }
        public string Token { get; }

        public bool Equals(PurchaseIdentity other) => StoreId == other.StoreId && Token == other.Token;
        public override bool Equals(object obj) => obj is PurchaseIdentity other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StoreId, Token);
    }

    public interface IPurchaseFulfillment
    {
        /// <summary>Persists the reward and transaction identity in the same atomic operation.</summary>
        Task<GrantResult> GrantOnceAsync(PurchaseIdentity identity, StoreProduct product,
            CancellationToken cancellationToken);
    }
}
