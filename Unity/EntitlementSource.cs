using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Mwm.Purchases
{
    [AddComponentMenu("MWM/Purchases/Entitlement Source")]
    [DisallowMultipleComponent]
    public sealed class EntitlementSource : MonoBehaviour
    {
        public EntitlementOwnership Ownership { get; private set; }
        public event Action Changed;

        public void Bind(PurchaseService service)
        {
            EntitlementOwnership next = service?.Ownership;
            if (ReferenceEquals(Ownership, next))
                return;

            if (Ownership != null)
                Ownership.Changed -= NotifyChanged;
            Ownership = next;
            if (Ownership != null)
                Ownership.Changed += NotifyChanged;
            NotifyChanged();
        }

        /// <summary>Apply cached access and start a restore with an already connected service.</summary>
        public Task<RestoreResult> InitializeAsync(PurchaseService service,
            IEnumerable<string> cachedPermanentProductIds, CancellationToken cancellationToken = default)
        {
            if (service == null)
                throw new ArgumentNullException(nameof(service));

            cancellationToken.ThrowIfCancellationRequested();
            if (cachedPermanentProductIds != null)
                service.Ownership.SeedPermanentOwnership(cachedPermanentProductIds);
            Bind(service);
            return service.RestoreAsync(cancellationToken);
        }

        private void NotifyChanged() => Changed?.Invoke();

        private void OnDestroy()
        {
            if (Ownership != null)
                Ownership.Changed -= NotifyChanged;
        }
    }
}
