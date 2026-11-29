---
name: mwm-purchases
description: Use when using com.mwm.purchases for Unity in-app product purchase, restore, or consumable fulfillment across storefronts.
---

# MWM purchases

## Implementations

Select and connect one `IPaymentProvider`, map game product IDs to store SKUs and inject `IPurchaseFulfillment` into `PurchaseService`. Await purchase or restore and apply returned ownership in the game.

## Best practices

Atomically record the reward with its store/token identity before consumption. Preserve already-applied tokens and existing ownership when migrating. Keep pricing, UI and entitlement rules game-owned. Use a storefront-specific skill for the SDK adapter.

## Verify the integration

Run the purchase harness and test a restart after the grant commits and before consumption completes.

## Use cases

Grant consumables using a durable token ledger. Restore nonconsumable entitlements after sign-in or reinstall.

For complete setup and dependency details, read README.md and package.json from the installed package or its matching Git tag. Check the project manifest and lockfile for the revision actually in use.

Use Store Setup to create the store catalog and add SKUs. Import the Store Debug Shop sample for Android price, checkout cancellation and inventory checks with an authorized test product.
