using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Purchases;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

public sealed class StoreDebugShop : MonoBehaviour
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<string, string> prices = new();
    private readonly HashSet<string> unconsumedSkus = new();
    private readonly Dictionary<string, Text> entitlementLabels = new();
    private IPaymentProvider provider;
    private PurchaseService purchaseService;
    private EntitlementSource entitlementSource;
    private IReadOnlyList<StoreProduct> products = Array.Empty<StoreProduct>();
    private string store = "bazaar";
    private string status = "Connecting to the store…";
    private bool connected;
    private bool inventoryLoaded;
    private bool busy;
    private static readonly Color PanelColor = new(0.11f, 0.14f, 0.19f);
    private static readonly Color ButtonColor = new(0.18f, 0.34f, 0.50f);
    [SerializeField] private Canvas canvas;
    private RectTransform safeArea;
    private RectTransform productList;
    private RectTransform entitlementList;
    private Text statusLabel;
    private Button updateButton;
    private Text updateButtonLabel;
    private Text updateStatusLabel;
    private bool updateAvailable;
    private Button connectButton;
    private readonly List<(Button Button, bool CanPurchase)> productButtons = new();
    private Font font;

    private void Awake()
    {
#if STORE_MYKET
        store = "myket";
#endif
        CreateCanvas();
        Update();
        RefreshControls();
    }

    private void Start()
    {
        Run(RefreshStore);
        _ = CheckForUpdate();
    }

    private void CreateCanvas()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!canvas)
        {
            var root = new GameObject("Store Debug Canvas", typeof(RectTransform), typeof(Canvas));
            root.layer = LayerMask.NameToLayer("UI");
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
        }
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        if (!FindAnyObjectByType<EventSystem>())
        {
            var events = new GameObject("EventSystem", typeof(EventSystem));
            events.transform.SetParent(transform, false);
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }

        safeArea = CreateRect("Safe Area", canvas.transform);
        var panel = CreateRect("Shop Panel", safeArea);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = new Vector2(24, 24);
        panel.offsetMax = new Vector2(-24, -24);
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        var scroll = panel.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = CreateRect("Viewport", panel);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(16, 16);
        viewport.offsetMax = new Vector2(-16, -16);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        var layout = AddVerticalLayout(content);
        layout.spacing = 12;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;

        CreateLabel(content, $"Store Debug Shop / {store}", 32).fontStyle = FontStyle.Bold;
        if (TMP_Settings.instance && TMP_Settings.defaultFontAsset)
        {
            var version = CreateRect("Build Version", content).gameObject.AddComponent<TextMeshProUGUI>();
            version.font = TMP_Settings.defaultFontAsset;
            version.fontSize = 22;
            version.raycastTarget = false;
            version.gameObject.AddComponent<BuildVersionUI>();
        }
        else
        {
            CreateLabel(content, "v" + Application.version, 22);
        }
        statusLabel = CreateLabel(content, status, 24);
        updateStatusLabel = CreateLabel(content, "", 20);
        updateButton = CreateButton(content, "Check for updates", () =>
        {
            if (updateAvailable)
                OpenListing();
            else
                _ = CheckForUpdate();
        });
        updateButtonLabel = updateButton.GetComponentInChildren<Text>();
        connectButton = CreateButton(content, "Refresh prices and ownership", () => Run(RefreshStore));
        productList = CreateRect("Products", content);
        AddVerticalLayout(productList).spacing = 8;
        CreateLabel(content, "Entitlements", 26).fontStyle = FontStyle.Bold;
        entitlementList = CreateRect("Entitlement Ownership", content);
        AddVerticalLayout(entitlementList).spacing = 8;
        entitlementSource = gameObject.AddComponent<EntitlementSource>();
        entitlementSource.Changed += RefreshEntitlements;
    }

    private void Update()
    {
        if (!safeArea || Screen.width == 0 || Screen.height == 0)
            return;
        Rect area = Screen.safeArea;
        var min = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        var max = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        if (safeArea.anchorMin != min || safeArea.anchorMax != max)
        {
            safeArea.anchorMin = min;
            safeArea.anchorMax = max;
            safeArea.offsetMin = Vector2.zero;
            safeArea.offsetMax = Vector2.zero;
        }
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return rect;
    }

    private static VerticalLayoutGroup AddVerticalLayout(RectTransform rect)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    private Text CreateLabel(Transform parent, string value, int size)
    {
        var label = CreateRect("Label", parent).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction callback)
    {
        var rect = CreateRect(label, parent);
        rect.gameObject.AddComponent<LayoutElement>().minHeight = 64;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = ButtonColor;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(callback);

        var text = CreateLabel(rect, label, 24);
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 24;
        text.alignment = TextAnchor.MiddleCenter;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(12, 4);
        text.rectTransform.offsetMax = new Vector2(-12, -4);
        return button;
    }

    private void RefreshControls()
    {
        statusLabel.text = busy ? "Working..." : status;
        connectButton.interactable = !busy;
        foreach (var item in productButtons)
            item.Button.interactable = !busy && connected && item.CanPurchase;
    }

    private void RebuildProducts()
    {
        foreach (var item in productButtons)
        {
            item.Button.gameObject.SetActive(false);
            Destroy(item.Button.gameObject);
        }
        productButtons.Clear();
        foreach (var product in products)
        {
            bool hasPrice = prices.TryGetValue(product.Sku, out string price);
            bool consumable = product.Kind == ProductKind.Consumable;
            EntitlementState state = consumable
                ? (unconsumedSkus.Contains(product.Sku) ? EntitlementState.Owned :
                    inventoryLoaded ? EntitlementState.NotOwned : EntitlementState.Unknown)
                : purchaseService.Ownership.GetProductState(product.Id);
            string ownership = consumable && state == EntitlementState.Owned ? "Unconsumed" : OwnershipText(state);
            var button = CreateButton(productList, $"{product.Id} / {price ?? "Price unavailable"} / {ownership}",
                () => Run(() => Checkout(product)));
            productButtons.Add((button, hasPrice && state == EntitlementState.NotOwned));
        }
    }

    private async void Run(Func<Task> operation)
    {
        if (busy)
            return;
        busy = true;
        RefreshControls();
        try { await operation(); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception error) { status = error.GetBaseException().Message; }
        finally
        {
            busy = false;
            if (this)
                RefreshControls();
        }
    }

    private async Task RefreshStore()
    {
        var token = lifetime.Token;
        if (provider == null)
            InitializeProvider();
        connected = false;
        if (!await provider.ConnectAsync(token))
            throw new InvalidOperationException("Store connection failed. Use an Android device with the store installed.");
        connected = true;
        await RefreshInventoryAndPrices(token);
    }

    private void InitializeProvider()
    {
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
        products = catalog.Products(store);
        provider = store == "bazaar"
            ? (IPaymentProvider)Activator.CreateInstance(type, key)
            : (IPaymentProvider)type.GetMethod("Create", new[] { typeof(string) }).Invoke(null, new object[] { key });
        purchaseService = new PurchaseService(provider, new DeferredFulfillment(), products);
        entitlementSource.Bind(purchaseService);
        foreach (string id in catalog.EntitlementIds())
            entitlementLabels.Add(id, CreateLabel(entitlementList, "", 22));
        if (entitlementLabels.Count == 0)
            CreateLabel(entitlementList, "No entitlement IDs configured in Store Setup.", 22);
        RefreshEntitlements();
        RebuildProducts();
    }

    private async Task RefreshInventoryAndPrices(CancellationToken token)
    {
        string pricesStatus = await RefreshPrices(token);
        string inventoryStatus;
        try
        {
            RestoreResult restored = await purchaseService.RestoreAsync(token);
            unconsumedSkus.Clear();
            unconsumedSkus.UnionWith(restored.Fulfillment.Where(item => item.Outcome == PurchaseOutcome.Retryable &&
                item.Transaction.Status == StorePurchaseStatus.Purchased).Select(item => item.Transaction.Sku));
            inventoryLoaded = true;
            inventoryStatus = $"Restored {restored.OwnedProducts.Count} owned products. " +
                $"{unconsumedSkus.Count} products with unconsumed purchases.";
        }
        catch (Exception error) when (!token.IsCancellationRequested)
        {
            inventoryStatus = $"Restore failed. {error.GetBaseException().Message}";
        }

        token.ThrowIfCancellationRequested();
        RebuildProducts();
        status = $"{pricesStatus} {inventoryStatus}";
    }

    private async Task<string> RefreshPrices(CancellationToken token)
    {
        prices.Clear();
        try
        {
            var storePrices = await StoreQueries.LoadPricesAsync(provider, products, token);
            foreach (var price in storePrices)
            {
                prices[price.Key] = RialPrice.TryParse(price.Value, out long rials)
                    ? RialPrice.FormatRial(rials, currency: " IRR")
                    : price.Value;
            }
            return $"{prices.Count} prices loaded.";
        }
        catch (Exception error) when (!token.IsCancellationRequested)
        {
            return $"Price lookup failed. {error.GetBaseException().Message}";
        }
    }

    private void RefreshEntitlements()
    {
        foreach (var row in entitlementLabels)
            row.Value.text = $"{row.Key} / {OwnershipText(entitlementSource.Ownership.GetState(row.Key))}";
    }

    private static string OwnershipText(EntitlementState state) => state switch
    {
        EntitlementState.Owned => "Owned",
        EntitlementState.NotOwned => "Not owned",
        _ => "Ownership unknown"
    };

    private async Task Checkout(StoreProduct product)
    {
        var token = lifetime.Token;
        PurchaseOutcome result = await purchaseService.PurchaseAsync(product.Id, cancellationToken: token);
        string checkoutStatus = $"Checkout result · {result}.";
        if (product.Kind == ProductKind.Consumable && result == PurchaseOutcome.Retryable)
        {
            unconsumedSkus.Add(product.Sku);
            checkoutStatus = "Consumable purchased. Fulfillment is deferred by the debug shop.";
        }
        string pricesStatus = await RefreshPrices(token);
        token.ThrowIfCancellationRequested();
        RebuildProducts();
        status = $"{checkoutStatus} {pricesStatus}";
    }

    private sealed class DeferredFulfillment : IPurchaseFulfillment
    {
        public Task<GrantResult> GrantOnceAsync(PurchaseIdentity identity, StoreProduct product,
            CancellationToken cancellationToken) => Task.FromResult(GrantResult.RetryableFailure);
    }

    private async Task CheckForUpdate()
    {
        // Store Listings is optional for projects that import the sample.
        var serviceType = Type.GetType("Mwm.StoreListings.StoreUpdateService, Mwm.StoreListings");
        if (serviceType == null)
        {
            updateStatusLabel.text = "Install MWM Store Listings to check for updates.";
            updateButton.interactable = false;
            return;
        }

        var token = lifetime.Token;
        updateButton.interactable = false;
        updateStatusLabel.text = "Checking for updates…";
        try
        {
            var storefrontType = serviceType.Assembly.GetType("Mwm.StoreListings.Storefront", throwOnError: true);
            var storefront = Enum.Parse(storefrontType, store, ignoreCase: true);
            var service = Activator.CreateInstance(serviceType, storefront);
            var check = (Task)serviceType.GetMethod("CheckAsync").Invoke(service, new object[] { token });
            await check;
            token.ThrowIfCancellationRequested();
            string result = check.GetType().GetProperty("Result").GetValue(check).ToString();
            updateAvailable = result == "Available";
            updateStatusLabel.text = result switch
            {
                "Available" => "An update is available on the store.",
                "UpToDate" => "This build is up to date.",
                _ => "The store could not determine update availability."
            };
            if (updateAvailable)
            {
                updateButtonLabel.text = "Open store to update";
                updateButton.image.color = new Color(0.52f, 0.30f, 0.10f);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!token.IsCancellationRequested)
            {
                updateStatusLabel.text = "Update check failed. Check the Unity Console for details.";
                Debug.LogWarning($"Store update check failed. {error.GetBaseException().Message}", this);
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
                updateButton.interactable = true;
        }
    }

    private void OpenListing()
    {
        var navigation = Type.GetType("Mwm.StoreListings.StoreNavigation, Mwm.StoreListings");
        navigation?.GetMethod("OpenListing", Type.EmptyTypes)?.Invoke(null, null);
    }

    private void OnDestroy()
    {
        lifetime.Cancel();
        if (entitlementSource)
            entitlementSource.Changed -= RefreshEntitlements;
        provider?.Disconnect();
        if (provider is MonoBehaviour receiver && receiver)
            Destroy(receiver.gameObject);
        lifetime.Dispose();
    }
}
