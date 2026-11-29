# MWM Purchases

Install `package.json` through Unity Package Manager. This Unity 6 package provides the purchase and entitlement rules and the interface for a store adapter.

Connect the selected `IPaymentProvider`, supply a catalog of game product IDs mapped to that store's SKUs, and construct `PurchaseService` with the game's `IPurchaseFulfillment`. Use `PurchaseAsync` from the paywall and `RestoreAsync` during account recovery. Disconnect the provider when its owner shuts down. A game that validates receipts on a server can pass its verifier to the constructor. The adapters preserve the store's original signed text and signature in `Receipt` and `ReceiptSignature`.

The game must atomically persist the reward and its purchase identity in `GrantOnceAsync`. A restoration or retry may deliver the same purchase after a process restart. Return `PreviouslyApplied` when the reward is already committed so the service can finish consumption. Treat a failed save as `RetryableFailure`. Keep quantity and reward decisions in the game. Permanent and subscription products are surfaced as ownership and are never consumed.

## Porrang compatibility

- Keep the `economy` save and its `fulfilledPurchases` history. The existing Bazaar history uses the raw purchase token and Myket uses `myket:` plus the token. Resolve those identities in the game's fulfillment adapter before issuing a new reward.
- Keep the `owned_products` and `owned_products_myket` PlayerPrefs keys if the game uses cached ownership. Keep editor preview ownership separate. Treat fresh provider results as authoritative for the selected store.

## Verification

Run `dotnet run --project Tests~/Purchases.Tests.csproj` with the .NET 10 SDK from the package root. The harness covers recovery, concurrent delivery, cancellation, unknown products, and restored ownership.
