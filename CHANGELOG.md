# Changelog

## [0.1.14] - 2026-12-06

- Preserve cached ownership during inconclusive restore, separate caller cancellation from shared fulfillment, and block pointer input during Myket checkout in the debug sample. Move Build Version UI to MWM uGUI.

## [0.1.13] - 2026-12-05

- Correct the StoreQueries script GUID so Unity imports it and the Debug Shop compiles.

## [0.1.12] - 2026-12-05

- Use PurchaseService and Entitlement Source in the Store Debug Shop and list entitlement ownership below the products.

## [0.1.11] - 2026-12-05

- Track entitlement changes after checkout and restore, with immediate access from cached permanent purchases.
- Add an Entitlement Listener with Unity events and a catalog-backed entitlement picker.

## [0.1.10] - 2026-12-05

- Update the README and package adoption skill.

## [0.1.9] - 2026-12-05

- Map owned products to shared entitlements and include them in restore results.
- Extract reusable price and inventory queries from the Store Debug Shop.

## [0.1.8] - 2026-12-01

- Add a TextMeshPro build version label and show update check results in the Store Debug Shop.
- Open the current package version's debug shop sample from Store Setup.

## [0.1.7] - 2026-12-01

- Add a rial and toman price parser and formatter that handles Persian and Arabic-Indic store digits.
- Connect the Store Debug Shop on startup, refresh prices and ownership, and surface store updates when Store Listings is installed.

## [0.1.6] - 2026-11-30

- Add a camera and a responsive, safe-area Canvas to the Store Debug Shop sample.

## [0.1.5] - 2026-11-30

- Use the shared Store Setup window provided by MWM Android Store Builds.
Use with MWM Android Store Builds 0.1.5 to open the combined Store Setup window.

## [0.1.4] - 2026-11-30

- Give Store Setup its own window and let Products import and open the Store Debug Shop sample.

## [0.1.3]

- Add the MIT license for MWM-owned code and documentation.

## [0.1.2] - 2026-11-29

- Add a Unity SKU catalog, its Store Setup editor, and an importable storefront debug shop.

## [0.1.1] - 2026-11-29

- Add the package adoption skill and update the integration guidance.

## 0.1.0

- Add the provider contract and purchase and restore orchestration.
- Persist consumable fulfillment through the game's atomic ledger before consuming the store token.
