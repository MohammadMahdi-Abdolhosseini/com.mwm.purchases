using System;
using UnityEngine;
using UnityEngine.Events;

namespace Mwm.Purchases
{
    [AddComponentMenu("MWM/Purchases/Entitlement Listener")]
    public sealed class EntitlementListener : MonoBehaviour
    {
        [SerializeField] private EntitlementSource source;
        [SerializeField] private string entitlementId = string.Empty;
        [SerializeField] private UnityEvent onUnknown = new();
        [SerializeField] private UnityEvent onNotOwned = new();
        [SerializeField] private UnityEvent onOwned = new();

        private EntitlementState? reportedState;

        public void Bind(EntitlementSource entitlementSource)
        {
            if (source == entitlementSource)
                return;
            if (isActiveAndEnabled && source)
                source.Changed -= Refresh;
            source = entitlementSource;
            if (isActiveAndEnabled)
                SubscribeAndRefresh();
        }

        private void OnEnable() => SubscribeAndRefresh();

        private void SubscribeAndRefresh()
        {
            if (source)
                source.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (source)
                source.Changed -= Refresh;
            reportedState = null;
        }

        private void Refresh()
        {
            EntitlementState state = source && !string.IsNullOrEmpty(entitlementId)
                ? source.Ownership?.GetState(entitlementId) ?? EntitlementState.Unknown
                : EntitlementState.Unknown;
            if (reportedState == state)
                return;
            reportedState = state;
            UnityEvent notification = state switch
            {
                EntitlementState.Owned => onOwned,
                EntitlementState.NotOwned => onNotOwned,
                _ => onUnknown
            };
            try
            {
                notification.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }
}
