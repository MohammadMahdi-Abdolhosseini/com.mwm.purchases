using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Purchases;

var provider = new Provider();
var ledger = new Ledger();
var product = new StoreProduct("coins", ProductKind.Consumable);
var durable = new StoreProduct("premium", ProductKind.Permanent, "premium", new[] { "tools" });
var bundle = new StoreProduct("all-in-one", ProductKind.Permanent, "bundle-sku", new[] { "tools", "levels" });
var service = new PurchaseService(provider, ledger, new[] { product, durable, bundle });

var prices = await StoreQueries.LoadPricesAsync(provider, new[] { product, durable, bundle });
Equal("1200 IRR", prices["bundle-sku"]);
var purchasedSkus = await StoreQueries.LoadPurchasedSkusAsync(provider);
Equal(true, purchasedSkus.Contains("premium"));
Equal(false, purchasedSkus.Contains("bundle-sku"));
Equal("tools", string.Join(",", service.ResolveEntitlements(new[] { "premium" })));
Equal("tools,levels", string.Join(",", service.ResolveEntitlements(new[] { "all-in-one" })));
Equal("tools,levels", string.Join(",", service.ResolveEntitlements(new[] { "premium", "all-in-one", "unknown", "coins" })));
Equal(0, service.ResolveEntitlements(Array.Empty<string>()).Count);

Equal(PurchaseOutcome.Retryable, await service.PurchaseAsync("coins"));
Equal(0, provider.Consumes);
ledger.AllowSave = true;
Equal(PurchaseOutcome.Retryable, await service.PurchaseAsync("coins"));
Equal(1, ledger.Rewards);
Equal(1, provider.Consumes);

service = new PurchaseService(provider, ledger, new[] { product, durable });
provider.AllowConsume = true;
var restored = await service.RestoreAsync();
Equal(PurchaseOutcome.Fulfilled, restored.Fulfillment[0].Outcome);
Equal("premium", restored.OwnedProducts[0]);
Equal("tools", restored.Entitlements[0]);
Equal(1, ledger.Rewards);
Equal(2, provider.Consumes);

var duplicate = new StoreTransaction("coins", "second", "second-order", StorePurchaseStatus.Purchased);
provider.ConsumeGate = new TaskCompletionSource<bool>();
Task<PurchaseOutcome> first = service.FulfillAsync(duplicate);
Task<PurchaseOutcome> second = service.FulfillAsync(duplicate);
provider.ConsumeGate.SetResult(true);
Equal(PurchaseOutcome.Fulfilled, await first);
Equal(PurchaseOutcome.Fulfilled, await second);
Equal(2, ledger.Rewards);
Equal(3, provider.Consumes);
Equal(PurchaseOutcome.UnknownProduct, await service.PurchaseAsync("missing"));
provider.NextStatus = StorePurchaseStatus.Canceled;
Equal(PurchaseOutcome.Canceled, await service.PurchaseAsync("coins"));
Equal(2, ledger.Rewards);

var verified = new PurchaseService(provider, ledger, new[] { durable }, (transaction, _) =>
    Task.FromResult(transaction.Receipt == "original" && transaction.ReceiptSignature == "signature"));
Equal(PurchaseOutcome.Owned, await verified.FulfillAsync(
    new StoreTransaction("premium", "permanent", "order", StorePurchaseStatus.Purchased, "original", "signature")));
Equal(PurchaseOutcome.Failed, await verified.FulfillAsync(
    new StoreTransaction("premium", "permanent", "order", StorePurchaseStatus.Purchased, "original")));

Equal(true, RialPrice.TryParse("۱٬۲۳۴ تومان", out long tomanPrice));
Equal(12340L, tomanPrice);
Equal(true, RialPrice.TryParse("IRR ١٢٬٣٤٥", out long rialPrice));
Equal(12345L, rialPrice);
Equal(false, RialPrice.TryParse("$1.99", out _));
Equal(false, RialPrice.TryParse("9223372036854775807 toman", out _));
Equal("12,345 rial", RialPrice.FormatRial(rialPrice, currency: " rial"));
Equal("1,234 تومان", RialPrice.FormatToman(rialPrice));

await VerifyOwnershipEvents();
await VerifyInconclusiveRestore();
await VerifyCallerCancellation();

Console.WriteLine("Purchase and rial price checks passed.");

static async Task VerifyInconclusiveRestore()
{
    var provider = new Provider();
    var product = new StoreProduct("premium", ProductKind.Permanent);
    var service = new PurchaseService(provider, new Ledger(), new[] { product }, (_, _) => Task.FromResult(false));
    service.Ownership.SeedPermanentOwnership(new[] { product.Id });
    await service.RestoreAsync();
    Equal(EntitlementState.Owned, service.Ownership.GetProductState(product.Id));
    provider.Inventory = Task.FromResult<IReadOnlyList<StoreTransaction>>(Array.Empty<StoreTransaction>());
    await service.RestoreAsync();
    Equal(EntitlementState.NotOwned, service.Ownership.GetProductState(product.Id));

    provider.Inventory = Task.FromResult<IReadOnlyList<StoreTransaction>>(new[]
    {
        new StoreTransaction(product.Sku, "token", "order", StorePurchaseStatus.Purchased)
    });
    var verdict = PurchaseVerification.Inconclusive;
    var typedService = new PurchaseService(provider, new Ledger(), new[] { product },
        (_, _) => Task.FromResult(verdict), CancellationToken.None);
    typedService.Ownership.SeedPermanentOwnership(new[] { product.Id });
    Equal(PurchaseOutcome.Retryable, (await typedService.RestoreAsync()).Fulfillment.Single().Outcome);
    Equal(EntitlementState.Owned, typedService.Ownership.GetProductState(product.Id));
    verdict = PurchaseVerification.Rejected;
    Equal(PurchaseOutcome.Failed, (await typedService.RestoreAsync()).Fulfillment.Single().Outcome);
    Equal(EntitlementState.NotOwned, typedService.Ownership.GetProductState(product.Id));
}

static async Task VerifyCallerCancellation()
{
    var provider = new Provider { ConsumeGate = new TaskCompletionSource<bool>() };
    var ledger = new Ledger { AllowSave = true };
    var service = new PurchaseService(provider, ledger, new[] { new StoreProduct("coins", ProductKind.Consumable) });
    using var firstCaller = new CancellationTokenSource();
    using var secondCaller = new CancellationTokenSource();
    Task<PurchaseOutcome> first = service.FulfillAsync(provider.Consumable, firstCaller.Token);
    Task<PurchaseOutcome> second = service.FulfillAsync(provider.Consumable, secondCaller.Token);
    Task<PurchaseOutcome> remaining = service.FulfillAsync(provider.Consumable);
    firstCaller.Cancel();
    secondCaller.Cancel();
    foreach (var task in new[] { first, second })
    {
        try { await task.WaitAsync(TimeSpan.FromSeconds(2)); throw new Exception("Expected caller cancellation."); }
        catch (OperationCanceledException) { }
    }
    provider.ConsumeGate.SetResult(true);
    Equal(PurchaseOutcome.Fulfilled, await remaining);
    Equal(1, ledger.Rewards);
    Equal(1, provider.Consumes);
}

static async Task VerifyOwnershipEvents()
{
    var provider = new Provider();
    var products = new[]
    {
        new StoreProduct("single", ProductKind.Permanent, "single-sku", new[] { "tools" }),
        new StoreProduct("bundle", ProductKind.Permanent, "bundle-sku", new[] { "tools", "levels" }),
        new StoreProduct("pass", ProductKind.Subscription, "pass-sku", new[] { "weekly" }),
        new StoreProduct("coins", ProductKind.Consumable, "coins", new[] { "wallet" })
    };
    var service = new PurchaseService(provider, new Ledger { AllowSave = true }, products);
    var ownership = service.Ownership;
    int updates = 0;
    ownership.Changed += () => updates++;
    Equal(EntitlementState.Unknown, ownership.GetState("tools"));
    ownership.SeedPermanentOwnership(new[] { "single", "pass", "coins", "missing" });
    Equal(EntitlementState.Owned, ownership.GetState("tools"));
    Equal(EntitlementState.Owned, ownership.GetProductState("single"));
    Equal(EntitlementState.Unknown, ownership.GetProductState("bundle"));
    Equal(EntitlementState.Unknown, ownership.GetState("weekly"));
    Equal("single", ownership.OwnedPermanentProductIds.Single());

    provider.Inventory = Task.FromException<IReadOnlyList<StoreTransaction>>(new InvalidOperationException("offline"));
    try { await service.RestoreAsync(); throw new Exception("Restore should fail offline."); }
    catch (InvalidOperationException failure) when (failure.Message == "offline") { }
    Equal(EntitlementState.Owned, ownership.GetState("tools"));
    Equal(1, updates);

    var inventory = new TaskCompletionSource<IReadOnlyList<StoreTransaction>>();
    provider.Inventory = inventory.Task;
    Task<RestoreResult> restore = service.RestoreAsync();
    Equal(PurchaseOutcome.Owned, await service.PurchaseAsync("bundle"));
    inventory.SetResult(Array.Empty<StoreTransaction>());
    await restore;
    Equal(EntitlementState.Owned, ownership.GetState("tools"));
    Equal(EntitlementState.Owned, ownership.GetState("levels"));
    Equal(EntitlementState.NotOwned, ownership.GetState("weekly"));
    Equal("bundle", ownership.OwnedPermanentProductIds.Single());

    provider.Inventory = Task.FromResult<IReadOnlyList<StoreTransaction>>(new[]
    {
        new StoreTransaction("single-sku", "permanent", "", StorePurchaseStatus.Purchased),
        new StoreTransaction("pass-sku", "subscription", "", StorePurchaseStatus.Purchased)
    });
    await service.RestoreAsync();
    Equal(EntitlementState.Owned, ownership.GetState("tools"));
    Equal(EntitlementState.NotOwned, ownership.GetState("levels"));
    Equal(EntitlementState.NotOwned, ownership.GetProductState("bundle"));
    Equal(EntitlementState.Owned, ownership.GetProductState("single"));
    Equal(EntitlementState.Owned, ownership.GetState("weekly"));
    Equal("single", ownership.OwnedPermanentProductIds.Single());

    int beforeConsumable = updates;
    provider.AllowConsume = true;
    Equal(PurchaseOutcome.Fulfilled, await service.PurchaseAsync("coins"));
    Equal(EntitlementState.NotOwned, ownership.GetState("wallet"));
    Equal(beforeConsumable, updates);

    var earlierInventory = new TaskCompletionSource<IReadOnlyList<StoreTransaction>>();
    provider.Inventory = earlierInventory.Task;
    Task<RestoreResult> earlierRestore = service.RestoreAsync();
    provider.Inventory = Task.FromResult<IReadOnlyList<StoreTransaction>>(Array.Empty<StoreTransaction>());
    await service.RestoreAsync();
    earlierInventory.SetResult(new[] { new StoreTransaction("single-sku", "old", "", StorePurchaseStatus.Purchased) });
    await earlierRestore;
    Equal(EntitlementState.NotOwned, ownership.GetState("tools"));
    ownership.SeedPermanentOwnership(new[] { "single" });
    Equal(EntitlementState.NotOwned, ownership.GetState("tools"));
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected {expected}, got {actual}");
}

sealed class Ledger : IPurchaseFulfillment
{
    private readonly HashSet<PurchaseIdentity> transactions = new();
    public bool AllowSave { get; set; }
    public int Rewards => transactions.Count;

    public Task<GrantResult> GrantOnceAsync(PurchaseIdentity identity, StoreProduct product, CancellationToken cancellationToken)
    {
        return Task.FromResult(!AllowSave ? GrantResult.RetryableFailure :
            transactions.Add(identity) ? GrantResult.Applied : GrantResult.PreviouslyApplied);
    }
}

sealed class Provider : IPaymentProvider
{
    public string StoreId => "bazaar";
    public bool SupportsDynamicPricing => true;
    public Task<bool> ConnectAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    public void Disconnect() { }
    public Task<IReadOnlyList<StorePrice>> GetPricesAsync(IReadOnlyList<string> skus, ProductKind kind,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<StorePrice>>(skus.Select(sku =>
            new StorePrice(sku, "1200 IRR")).ToArray());
    public StoreTransaction Consumable { get; } = new("coins", "token", "order", StorePurchaseStatus.Purchased);
    public StorePurchaseStatus NextStatus { get; set; } = StorePurchaseStatus.Purchased;
    public int Consumes { get; private set; }
    public bool AllowConsume { get; set; }
    public TaskCompletionSource<bool> ConsumeGate { get; set; }
    public Task<IReadOnlyList<StoreTransaction>> Inventory { get; set; }

    public Task<StoreTransaction> PurchaseAsync(string sku, ProductKind kind, string payload, string offerToken, CancellationToken cancellationToken)
        => Task.FromResult(new StoreTransaction(sku, Consumable.Token, Consumable.OrderId, NextStatus));

    public Task<IReadOnlyList<StoreTransaction>> GetPurchasesAsync(CancellationToken cancellationToken)
        => Inventory ?? Task.FromResult<IReadOnlyList<StoreTransaction>>(new[] { Consumable, new StoreTransaction("premium", "other", "", StorePurchaseStatus.Purchased) });

    public Task<bool> ConsumeAsync(string token, CancellationToken cancellationToken)
    {
        Consumes++;
        return ConsumeGate?.Task ?? Task.FromResult(AllowConsume);
    }
}
