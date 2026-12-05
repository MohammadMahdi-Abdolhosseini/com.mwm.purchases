---
name: mwm-purchases
description: Use when adding Unity in-app checkout, restore, shared entitlements, or consumable fulfillment across storefronts.
---

# MWM Purchases

## How to use

Install the purchase core and the adapter for each shipped storefront. In **Tools > MWM > Store Setup > Products**, map stable game product IDs to store SKUs and enter comma-separated **Entitlement IDs**. Configure the selected adapter with the billing public key. From one initializer, connect it on the Unity main thread, construct `PurchaseService` with that store's catalog and the game's `IPurchaseFulfillment`, and share it with presenters.

## Implementation

- For Unity events, give the billing owner an **Entitlement Source** and each paid view an **Entitlement Listener**. Seed `PurchaseService.Ownership` with cached permanent product IDs and bind the source at startup. Restore after connection. Select the catalog ID in the Inspector and wire **On Unknown**, **On Not Owned**, and **On Owned**. Keep the listener enabled so it can observe subsequent purchases.

- Await `PurchaseAsync` for the chosen game product ID. For an `Owned` result, add the product ID to the game's ownership set and call `ResolveEntitlements(ownedProductIds)`. For example, assign `tools` to both a standalone pack and a bundle to unlock it through either purchase. The resolved list contains each entitlement once. Consumables grant rewards through fulfillment.
- Await `RestoreAsync` and use `RestoreResult.Entitlements` and `OwnedProducts` to refresh content gates. Use the same resolver for cached product IDs. If a receipt verifier is supplied, ownership and fulfillment run through it.
- Reuse `StoreQueries.LoadPricesAsync` and `StoreQueries.LoadPurchasedSkusAsync` for price and inventory views. Prices are keyed by store SKU. Purchased SKUs can include unconsumed products. Use `PurchaseService` for verified ownership and rewards. `RialPrice.TryParse`, `FormatRial`, and `FormatToman` support normalized Iranian price display.

## Best practices

Persist the reward and its store/token identity in one operation before consumption. Return `PreviouslyApplied` for a recorded grant so consumption can be retried safely. Preserve existing token records and storefront-scoped ownership keys when migrating. Let one owner coordinate refreshes, keep cached permanent ownership on transient fetch errors, and apply a separate freshness policy for subscriptions. Disconnect at teardown. Keep reward quantities, content visibility, and fallback price policy in the game.

## Verify

Run `dotnet run --project Tests~/Purchases.Tests.csproj` with the .NET 10 SDK from the package root. Import the current **Store Debug Shop** for an Android test build. It checks pricing, checkout, inventory, and update status when Store Listings is installed. Use **Build Version UI** on a TextMeshPro label to display the app version. On each store test cancellation, overlapping grants, restore, and a restart between reward persistence and consumption.

For exact dependencies and supported versions, check the installed package's README and package.json and match them to the project's manifest and lockfile.
