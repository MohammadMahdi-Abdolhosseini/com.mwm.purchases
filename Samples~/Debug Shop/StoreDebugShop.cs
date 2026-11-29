using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Purchases;
using UnityEngine;

public sealed class StoreDebugShop : MonoBehaviour
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<string, string> prices = new();
    private IPaymentProvider provider;
    private IReadOnlyList<StoreProduct> products = Array.Empty<StoreProduct>();
    private string store = "bazaar";
    private string status = "Connect to load store prices.";
    private bool connected;
    private bool busy;
    private Vector2 scroll;

    private void Awake()
    {
#if STORE_MYKET
        store = "myket";
#endif
    }

    private void OnGUI()
    {
        using var area = new GUILayout.AreaScope(new Rect(20, 20, Screen.width - 40, Screen.height - 40));
        EditorLabels();
        using var list = new GUILayout.ScrollViewScope(scroll);
        scroll = list.scrollPosition;
        bool wasEnabled = GUI.enabled;
        GUI.enabled = !busy;
        if (GUILayout.Button("Connect and load prices", GUILayout.Height(45)))
            Run(Connect);
        GUI.enabled = !busy && connected;
        if (GUILayout.Button("Restore inventory", GUILayout.Height(45)))
            Run(Restore);
        foreach (StoreProduct product in products)
        {
            bool hasPrice = prices.TryGetValue(product.Sku, out string price);
            GUI.enabled = !busy && connected && hasPrice;
            if (GUILayout.Button($"{product.Id} · {price ?? "Price unavailable"}", GUILayout.Height(45)) &&
                hasPrice)
                Run(() => Checkout(product));
        }
        GUI.enabled = wasEnabled;
    }

    private void EditorLabels()
    {
        GUILayout.Label($"Store test shop · {store}");
        GUILayout.Label(status);
    }

    private async void Run(Func<Task> operation)
    {
        if (busy)
            return;
        busy = true;
        try { await operation(); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception error) { status = error.GetBaseException().Message; }
        finally { busy = false; }
    }

    private async Task Connect()
    {
        connected = false;
        prices.Clear();
        var catalog = StoreCatalog.Load();
        if (!catalog)
            throw new InvalidOperationException("Create the Store Catalog in Store Setup.");
        string key = catalog.PublicKey(store);
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException($"Enter the {store} billing public key in Store Setup.");
        string adapter = store == "bazaar" ? "Bazaar" : "Myket";
        Type type = Type.GetType($"Mwm.Purchases.{adapter}.{adapter}PaymentProvider, Mwm.Purchases.{adapter}");
        if (type == null)
            throw new InvalidOperationException($"Install the {adapter} billing adapter.");
        provider?.Disconnect();
        provider = store == "bazaar"
            ? (IPaymentProvider)Activator.CreateInstance(type, key)
            : (IPaymentProvider)type.GetMethod("Create", new[] { typeof(string) }).Invoke(null, new object[] { key });
        products = catalog.Products(store);
        if (!await provider.ConnectAsync(lifetime.Token))
            throw new InvalidOperationException("Store connection failed. Use an Android device with the store installed.");
        connected = true;
        foreach (var group in products.GroupBy(product => product.Kind))
        {
            var result = await provider.GetPricesAsync(group.Select(product => product.Sku).ToArray(),
                group.Key, lifetime.Token);
            foreach (var price in result)
                prices[price.Sku] = price.DisplayPrice;
        }
        status = $"Connected. Loaded {prices.Count} prices.";
    }

    private async Task Restore()
    {
        var owned = await provider.GetPurchasesAsync(lifetime.Token);
        status = $"Store returned {owned.Count} inventory entries.";
    }

    private async Task Checkout(StoreProduct product)
    {
        var result = await provider.PurchaseAsync(product.Sku, product.Kind, "", null, lifetime.Token);
        status = $"Checkout result · {result.Status}";
    }

    private void OnDestroy()
    {
        lifetime.Cancel();
        provider?.Disconnect();
        lifetime.Dispose();
    }
}
