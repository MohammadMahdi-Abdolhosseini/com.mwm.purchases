# MWM Purchases

Install `package.json` through Unity Package Manager. This Unity 6 package provides the purchase and entitlement rules and the interface for a store adapter.

Connect the selected `IPaymentProvider`, supply a catalog of game product IDs mapped to that store's SKUs, and construct `PurchaseService` with the game's `IPurchaseFulfillment`. Use `PurchaseAsync` from the paywall and `RestoreAsync` during account recovery. Disconnect the provider when its owner shuts down. A game that validates receipts on a server can pass its verifier to the constructor. The adapters preserve the store's original signed text and signature in `Receipt` and `ReceiptSignature`.

The game must atomically persist the reward and its purchase identity in `GrantOnceAsync`. A restoration or retry may deliver the same purchase after a process restart. Return `PreviouslyApplied` when the reward is already committed so the service can finish consumption. Treat a failed save as `RetryableFailure`. Keep quantity and reward decisions in the game. Permanent and subscription products are surfaced as ownership and are never consumed.

Use `RialPrice.TryParse(storePrice.DisplayPrice, out long rials)` for whole store prices in Iranian rials or tomans. An unlabeled amount is treated as rials. Use `RialPrice.FormatRial(rials)` or `RialPrice.FormatToman(rials)` for grouped display amounts. Toman display truncates any rial remainder.

## Entitlement mapping

In **Store Setup > Products**, enter comma-separated **Entitlement IDs** for each SKU entry. For example, give both `tools_pack` and `all_in_one` the `tools` entitlement, and give `all_in_one` additional entitlements. Owning either product unlocks `tools`. Existing catalog entries start with no mappings. Code-built catalogs can pass entitlement IDs to the four-argument `StoreProduct` constructor.

Use `RestoreResult.Entitlements` for restored ownership. After `PurchaseAsync` returns `Owned`, add the purchased game product ID to the game's ownership set and call `ResolveEntitlements(ownedProductIds)`. You can also resolve IDs from the game's offline cache. Entitlements are deduplicated and consumables do not grant them. The game still owns its saved ownership and unlock behavior.

Presenters and initializers can share `StoreQueries.LoadPricesAsync` and `StoreQueries.LoadPurchasedSkusAsync` with a connected provider. The latter is a diagnostic inventory query that includes unconsumed products. Use `PurchaseService.RestoreAsync` for verified entitlement and fulfillment decisions.

## Existing save data

- Keep the `economy` save and its `fulfilledPurchases` history. The existing Bazaar history uses the raw purchase token and Myket uses `myket:` plus the token. Resolve those identities in the game's fulfillment adapter before issuing a new reward.
- Keep the `owned_products` and `owned_products_myket` PlayerPrefs keys if the game uses cached ownership. Keep editor preview ownership separate. Treat fresh provider results as authoritative for the selected store.

## Verification

Run `dotnet run --project Tests~/Purchases.Tests.csproj` with the .NET 10 SDK from the package root. The harness covers recovery, concurrent delivery, cancellation, unknown products, and restored ownership.

## Store Setup and debug shop

The debug shop shows the app version (for example, `v1.2.3`). It uses the included **Build Version UI** component with TextMeshPro when TMP Essential Resources are installed. To use the component in another scene, add it to a TextMeshPro UI label. The **Check for updates** button displays the store's status and opens the store when a newer version is available.

Install MWM Android Store Builds for the combined setup window and install the store adapters you use. Open **Tools > MWM > Store Setup**, create the catalog, and enter each store's billing public key. In **Products**, use **Add SKU** to map a game product ID to one or both stores. Keep the game catalog in `Assets/Resources/MwmStoreCatalog.asset`. Game code can load it with `StoreCatalog.Load()` in the `Mwm.Purchases.Unity` assembly.

In **Products**, click **Open Store Debug Shop** and confirm the import if prompted. Reimport the sample to pick up changes in a project that already imported it. Include the scene in a dedicated Android test build. The preset selects the adapter. The shop connects on startup and refreshes prices and per-product ownership on demand and after checkout. With MWM Store Listings installed, an available update shows an **Open store** button. The shop opens live checkout for configured products. Use a permitted test account and product. The sample queries the provider directly and contains no game entitlement or consumable fulfillment code. The sample uses Unity UI (com.unity.ugui) and builds a safe-area Canvas in Play mode. Its scroll layout adapts to both portrait and landscape within the player orientations enabled by the game.

## Adoption guide

Use `ResolveEntitlements` with game product IDs after checkout or an offline cache load. `StoreQueries` keeps price and inventory reads reusable across screens. Reimport the current Debug Shop sample to pick up updated diagnostics.

See the [package skill](.agents/skills/mwm-purchases/SKILL.md) for implementation, migration, and verification guidance.
