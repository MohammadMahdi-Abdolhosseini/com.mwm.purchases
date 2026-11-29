# com.mwm.purchases

## Use in a game

Connect an `IPaymentProvider` on Unity's main thread, map product IDs to store SKUs with `StoreProduct`, and inject a durable `IPurchaseFulfillment` into `PurchaseService`. Call `PurchaseAsync` and `RestoreAsync`, apply returned ownership in the game, and disconnect on teardown. See [README.md](README.md) and [package.json](package.json) for installation and dependencies.

## Functional gaps and adoption work

The package owns grant-before-consume orchestration. Adoption still needs a durable grant ledger and migration of ownership or already-applied rewards; paywall, prices, reward quantities and subscription entitlement state remain game-owned. A verifier returning false produces `Failed`, while transient verification failures have no distinct typed outcome.

## Verify changes

Run the .NET purchase harness. In both games, exercise restoration and a restart after reward persistence and before consumption, using existing ownership data.
