# MWM Purchases

Install `package.json` through Unity Package Manager. This Unity 6 package provides the purchase and entitlement rules and the interface for a store adapter.

Connect the selected `IPaymentProvider`, supply a catalog of game product IDs mapped to that store's SKUs, and construct `PurchaseService` with the game's `IPurchaseFulfillment`. Use `PurchaseAsync` from the paywall and `RestoreAsync` during account recovery. Disconnect the provider when its owner shuts down. A game that validates receipts on a server can pass its verifier to the constructor. The adapters preserve the store's original signed text and signature in `Receipt` and `ReceiptSignature`.

The constructor that takes `PurchaseVerification` also takes the owning game's lifetime token. Return `Inconclusive` when the service should preserve cached ownership during restore and retry later. Return `Rejected` only for an authoritative rejection. The original Boolean verifier still returns a failed checkout when false and preserves cached ownership during an inconclusive restore. Caller cancellation ends that caller's wait. Shared fulfillment uses the owner token so another checkout observer can still receive the result.

The game must atomically persist the reward and its purchase identity in `GrantOnceAsync`. A restoration or retry may deliver the same purchase after a process restart. Return `PreviouslyApplied` when the reward is already committed so the service can finish consumption. Treat a failed save as `RetryableFailure`. Keep quantity and reward decisions in the game. Permanent and subscription products are surfaced as ownership and are never consumed.

Use `RialPrice.TryParse(storePrice.DisplayPrice, out long rials)` for whole store prices in Iranian rials or tomans. An unlabeled amount is treated as rials. Use `RialPrice.FormatRial(rials)` or `RialPrice.FormatToman(rials)` for grouped display amounts. Toman display truncates any rial remainder.

## Entitlement mapping

In **Store Setup > Products**, enter comma-separated **Entitlement IDs** for each SKU entry. For example, give both `tools_pack` and `all_in_one` the `tools` entitlement, and give `all_in_one` additional entitlements. Owning either product unlocks `tools`. Existing catalog entries start with no mappings. Code-built catalogs can pass entitlement IDs to the four-argument `StoreProduct` constructor.

Use `RestoreResult.Entitlements` for restored ownership. After `PurchaseAsync` returns `Owned`, add the purchased game product ID to the game's ownership set and call `ResolveEntitlements(ownedProductIds)`. You can also resolve IDs from the game's offline cache. Entitlements are deduplicated and consumables do not grant them. The game still owns its saved ownership and unlock behavior.

Presenters and initializers can share `StoreQueries.LoadPricesAsync` and `StoreQueries.LoadPurchasedSkusAsync` with a connected provider. The latter is a diagnostic inventory query that includes unconsumed products. Use `PurchaseService.RestoreAsync` for verified entitlement and fulfillment decisions.

### React to entitlement changes in Unity

1. Assign entitlement IDs in **Store Setup > Products**. Give a standalone product and a bundle the same ID when either should unlock the same content.
2. Place one **Entitlement Source** on the billing owner. In your startup code, call `service.Ownership.SeedPermanentOwnership(cachedPermanentProductIds)` and `source.Bind(service)` before awaiting the store connection. Use a cache scoped to the current storefront and account. Once connected, call `RestoreAsync` on that same service. Alternatively, `source.InitializeAsync` applies the cache and restores when the provider is already connected.
3. Add **Entitlement Listener** to a button or view, assign the source, and select an ID in the **Entitlement** dropdown. Wire **On Unknown**, **On Not Owned**, or **On Owned** to your actions. For a button use `Button.interactable` or change a child object so the listener stays enabled. A view created in another scene can receive the shared source through `listener.Bind(source)`.

The listener applies the current state when enabled and raises the corresponding event again only when that entitlement changes. Checkout updates ownership after verification, and a successful restore reconciles the inventory. Failed restores keep the last known state. Consumable fulfillment remains independent of durable entitlement access. Subscriptions require a verified store result in the current session. Refresh on startup and as needed during a long session or after the app returns to the foreground.

Use the service on Unity's main thread when it is bound to scene UI. Save `service.Ownership.OwnedPermanentProductIds` from your ownership observer, or after successful checkout and restore. The package handles the ownership state and events, and the game chooses where to persist its account-scoped cache. On account or store change, use a fresh service and bind the source to it.

## Existing save data

- Keep the `economy` save and its `fulfilledPurchases` history. The existing Bazaar history uses the raw purchase token and Myket uses `myket:` plus the token. Resolve those identities in the game's fulfillment adapter before issuing a new reward.
- Keep the `owned_products` and `owned_products_myket` PlayerPrefs keys if the game uses cached ownership. Keep editor preview ownership separate. Treat fresh provider results as authoritative for the selected store.

## Verification

Run `dotnet run --project Tests~/Purchases.Tests.csproj` with the .NET 10 SDK from the package root. The harness covers recovery, concurrent delivery, cancellation, unknown products, and restored ownership.

## Store Setup and debug shop

The debug shop uses uGUI and shows the app version. Install `com.unity.ugui` in the game before importing the sample. Myket checkout blocks underlying pointer input until checkout resolves or the shop is destroyed. **Check for updates** displays the store's status and opens the store when a newer version is available.

The existing TextMeshPro **Build Version UI** component moved to `com.mwm.ui.ugui` with its script GUID preserved. Upgrade both packages together for scenes or prefabs using this component. Reimport the Store Debug Shop if it is already installed.

Install MWM Android Store Builds for the combined setup window and install the store adapters you use. Open **Tools > MWM > Store Setup**, create the catalog, and enter each store's billing public key. In **Products**, use **Add SKU** to map a game product ID to one or both stores. Keep the game catalog in `Assets/Resources/MwmStoreCatalog.asset`. Game code can load it with `StoreCatalog.Load()` in the `Mwm.Purchases.Unity` assembly.

In **Products**, click **Open Store Debug Shop** and confirm the import if prompted. Reimport the sample to pick up changes in a project that already imported it. Include the scene in a dedicated Android test build. The preset selects the adapter. The shop connects on startup and refreshes prices and per-product ownership on demand and after checkout. With MWM Store Listings installed, an available update shows an **Open store** button. The shop opens live checkout for configured products. Use a permitted test account and product. The sample uses `PurchaseService` for checkout and restore and lists entitlement IDs and their ownership below the products. Consumable fulfillment is deferred so the debug shop leaves unconsumed transactions for the game. The sample uses Unity UI (com.unity.ugui) and builds a safe-area Canvas in Play mode. Its scroll layout adapts to both portrait and landscape within the player orientations enabled by the game.

## Adoption guide

Use `ResolveEntitlements` with game product IDs after checkout or an offline cache load. `StoreQueries` keeps price and inventory reads reusable across screens. Reimport the current Debug Shop sample to pick up updated diagnostics.

See the [package skill](.agents/skills/mwm-purchases/SKILL.md) for implementation, migration, and verification guidance.
