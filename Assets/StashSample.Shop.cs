using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using Stash.Native;

/// <summary>
/// Shop tab: a mock in-game store that sells four products through Stash Pay. Tapping a price asks the
/// selected instance for a checkout link for that product and opens it in the checkout card (portrait
/// preference) or, if chosen in the shop settings, in the in-game browser. A successful payment grants the
/// product's rewards to a local inventory shown in the top bar.
///
/// Checkout links are signed on the device with the instance's ingress secret, like the rest of the sample.
/// A real game asks its backend for the link instead; never ship the secret in a build.
/// </summary>
public partial class StashSample
{
    private enum ShopColor { Purple, Yellow, Green, Red }

    private class ShopProduct
    {
        public string id, name, description, platform, icon;
        public decimal price;
        public ShopColor color;
        public string PriceText => "$" + price.ToString("0.00", CultureInfo.InvariantCulture);
        public string Subhead => platform == "IOS" ? "Stripe-like UI" : "Galleon-like UI";
    }

    private static readonly ShopProduct[] ShopProducts =
    {
        new ShopProduct { id = "starter_pack", name = "Starter Pack", description = "500 gems + 3 boosters", price = 4.99m, platform = "IOS", icon = "gem_icon_128px", color = ShopColor.Purple },
        new ShopProduct { id = "gold_chest", name = "Gold Chest", description = "2,500 gems + epic skin", price = 19.99m, platform = "IOS", icon = "chestRuby_icon_128px", color = ShopColor.Yellow },
        new ShopProduct { id = "battle_pass", name = "Battle Pass", description = "Season XII access", price = 9.99m, platform = "ANDROID", icon = "adventure_icon_128px", color = ShopColor.Green },
        new ShopProduct { id = "mega_bundle", name = "Mega Bundle", description = "10,000 gems + legendary set", price = 49.99m, platform = "ANDROID", icon = "store_icon_128px", color = ShopColor.Red },
    };

    // Test player ids: the normal one, and the account Stripe Link checkout tests use.
    private const string ShopPlayerId = "sample_user_001";
    private const string ShopLinkTestPlayerId = "test_link";

    #region Inventory (PlayerPrefs)

    [Serializable]
    private class ShopInventory
    {
        public int gems, boosters, legendarySets;
        public bool battlePassActive;
        public List<string> ownedSkins = new List<string>();
    }

    private const string ShopInventoryKey = "stash.sample.shop.inventory";
    private const string ShopBrowserModeKey = "stash.sample.shop.browserCheckout";
    private const string ShopLinkTestKey = "stash.sample.shop.linkTest";

    private ShopInventory inventory = new ShopInventory();
    private bool shopBrowserCheckout;
    private bool shopLinkTest;

    private void LoadShop()
    {
        var json = PlayerPrefs.GetString(ShopInventoryKey, "");
        if (!string.IsNullOrEmpty(json)) inventory = JsonUtility.FromJson<ShopInventory>(json) ?? new ShopInventory();
        shopBrowserCheckout = PlayerPrefs.GetInt(ShopBrowserModeKey, 0) == 1;
        shopLinkTest = PlayerPrefs.GetInt(ShopLinkTestKey, 0) == 1;
    }

    private void SaveShop()
    {
        PlayerPrefs.SetString(ShopInventoryKey, JsonUtility.ToJson(inventory));
        PlayerPrefs.SetInt(ShopBrowserModeKey, shopBrowserCheckout ? 1 : 0);
        PlayerPrefs.SetInt(ShopLinkTestKey, shopLinkTest ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>Applies a product's rewards and returns what was delivered, for the result dialog.</summary>
    private List<(string label, string icon)> GrantProduct(ShopProduct product)
    {
        var granted = new List<(string, string)>();
        switch (product.id)
        {
            case "starter_pack":
                inventory.gems += 500; inventory.boosters += 3;
                granted.Add(("500 Gems", "gem_icon_128px")); granted.Add(("3 Boosters", "coin_icon_128px"));
                break;
            case "gold_chest":
                inventory.gems += 2500; inventory.ownedSkins.Add("Epic Skin");
                granted.Add(("2,500 Gems", "gem_icon_128px")); granted.Add(("Epic Skin", "armor_icon_128px"));
                break;
            case "battle_pass":
                inventory.battlePassActive = true;
                granted.Add(("Season XII Access", "adventure_icon_128px"));
                break;
            case "mega_bundle":
                inventory.gems += 10000; inventory.legendarySets += 1;
                granted.Add(("10,000 Gems", "gem_icon_128px")); granted.Add(("Legendary Set", "store_icon_128px"));
                break;
            default:
                granted.Add((product.name, product.icon));
                break;
        }
        SaveShop();
        RenderShopBar();
        return granted;
    }

    #endregion

    #region Checkout

    private ShopProduct shopBuying;     // waiting for a checkout link
    private ShopProduct shopInCheckout; // the card or browser is open for this product

    private void Buy(ShopProduct product)
    {
        if (shopBuying != null || shopInCheckout != null) return;
        if (!ApplySelectedInstance()) return;
        shopBuying = product;
        RenderShopGrid();
        linkGenerator.RequestCheckoutUrl(product.id, product.name, product.description,
            product.price.ToString("0.00", CultureInfo.InvariantCulture), product.platform,
            shopLinkTest ? ShopLinkTestPlayerId : ShopPlayerId,
            url =>
            {
                shopBuying = null;
                shopInCheckout = product;
                RenderShopGrid();
                if (shopBrowserCheckout)
                    StashNative.Instance.OpenBrowser(url);
                else
                    StashNative.Instance.OpenCard(url, config: new StashNativeCardConfig { orientationPreference = StashNativeOrientationPreference.Portrait });
            },
            err =>
            {
                shopBuying = null;
                RenderShopGrid();
                ShowResult(false, product, null, "Could not create the checkout link. " + Shorten(err));
            });
    }

    /// <summary>Global SDK events; only the ones for a shop checkout matter here. Dismissals stay quiet.</summary>
    private void SubscribeShopCallbacks()
    {
        var s = StashNative.Instance;
        s.OnPaymentSuccess += _ => { var p = EndShopCheckout(); if (p != null) ShowResult(true, p, GrantProduct(p), null); };
        s.OnPaymentFailure += () => { var p = EndShopCheckout(); if (p != null) ShowResult(false, p, null, null); };
        s.OnNetworkError += () => { var p = EndShopCheckout(); if (p != null) ShowResult(false, p, null, "Network error reaching the checkout page."); };
        s.OnCardDismissed += () => EndShopCheckout();
        s.OnBrowserDismissed += () => EndShopCheckout();
        s.OnExternalPayment += _ => EndShopCheckout();
    }

    private ShopProduct EndShopCheckout()
    {
        var p = shopInCheckout;
        shopInCheckout = null;
        if (p != null) RenderShopGrid();
        return p;
    }

    #endregion

    #region UI

    private VisualElement shopGrid, shopModal;
    private Texture2D shopSky;

    private void BuildShop()
    {
        shopGrid = root.Q("shop-grid");
        shopModal = root.Q("shop-modal");
        root.Q<Button>("shop-settings").clicked += ShowShopSettings;
        shopModal.RegisterCallback<ClickEvent>(e => { if (e.target == shopModal) CloseShopModal(); });
        var version = StashNative.Instance.SdkVersion;
        root.Q<Label>("shop-sdk").text = string.IsNullOrEmpty(version) ? "Stash Native SDK (Editor)" : "Stash Native SDK " + version;
        if (shopSky == null) shopSky = MakeSky();
        root.Q("screen-shop").style.backgroundImage = new StyleBackground(shopSky);
        root.Q("shop-hills").generateVisualContent += DrawHills;
        RenderShopBar();
        RenderShopGrid();
    }

    private void RenderShopBar()
    {
        if (root == null) return;
        root.Q<Label>("shop-gems").text = Compact(inventory.gems);
        root.Q<Label>("shop-boosters").text = Compact(inventory.boosters);
        root.Q("shop-gems-chip").EnableInClassList("hidden", inventory.gems == 0);
        root.Q("shop-boosters-chip").EnableInClassList("hidden", inventory.boosters == 0);
    }

    private static string Compact(int n) =>
        n < 1000 ? n.ToString(CultureInfo.InvariantCulture)
        : n % 1000 == 0 ? (n / 1000) + "K"
        : (n / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + "K";

    private void RenderShopGrid()
    {
        if (shopGrid == null) return;
        shopGrid.Clear();
        foreach (var product in ShopProducts)
        {
            var color = product.color.ToString().ToLowerInvariant();
            var card = new VisualElement(); card.AddToClassList("shop-card"); card.AddToClassList("shop-card--" + color);
            bool busy = shopBuying == product;
            card.EnableInClassList("disabled", (shopBuying != null || shopInCheckout != null) && !busy);

            var name = new Label(product.name); name.AddToClassList("shop-card-name");
            var slot = new VisualElement(); slot.AddToClassList("shop-card-slot"); slot.AddToClassList("shop-slot--" + color);
            var icon = new VisualElement(); icon.AddToClassList("shop-card-icon");
            icon.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>("Shop/" + product.icon));
            slot.Add(icon);
            var slotRow = new VisualElement(); slotRow.AddToClassList("shop-card-slot-row"); slotRow.Add(slot);
            var subhead = new Label(product.Subhead); subhead.AddToClassList("shop-card-subhead");
            var buy = new Button(() => Buy(product)) { text = busy ? "..." : product.PriceText };
            buy.AddToClassList("shop-button"); buy.AddToClassList("shop-button--yellow");
            buy.SetEnabled(shopBuying == null && shopInCheckout == null);

            card.Add(name); card.Add(slotRow); card.Add(subhead); card.Add(buy);
            shopGrid.Add(card);
        }
        LayoutShop();
    }

    // Grid: 2 columns in portrait, all 4 in a row in landscape. Card size follows the demo's 0.72 aspect.
    private void LayoutShop()
    {
        if (shopGrid == null || panelSettings == null) return;
        float scale = panelSettings.scale;
        bool landscape = UnityEngine.Screen.width > UnityEngine.Screen.height;
        var safe = UnityEngine.Screen.safeArea;
        // The app already pads the safe area on the sides, so the grid works inside it.
        float width = (safe.xMax - safe.xMin) / scale;
        int columns = landscape ? ShopProducts.Length : 2;
        float spacing = landscape ? 12f : 16f;
        float side = landscape ? width * 0.10f : 28f;
        float cardWidth = Mathf.Floor((width - 2f * side - spacing * (columns - 1)) / columns);
        float cardHeight = Mathf.Floor(cardWidth / 0.72f);
        shopGrid.style.paddingLeft = side;
        shopGrid.style.paddingRight = side;
        // The item slot is square: as tall as its share of the card (48 of 104 parts), at most the inner width.
        float slot = Mathf.Floor(Mathf.Min((cardHeight - 18f - 16f - 6f) * 48f / 104f, cardWidth - 28f - 12f));
        int i = 0;
        foreach (var card in shopGrid.Children())
        {
            card.style.width = cardWidth;
            card.style.height = cardHeight;
            var s = card.Q(className: "shop-card-slot");
            if (s != null)
            {
                // Fixed square: flex layout must not stretch or squeeze the slot frame.
                s.style.width = s.style.minWidth = s.style.maxWidth = slot;
                s.style.height = s.style.minHeight = s.style.maxHeight = slot;
            }
            card.style.marginRight = (i % columns == columns - 1) ? 0 : spacing;
            card.style.marginBottom = spacing;
            i++;
        }

        // The top bar runs up under the status bar like the game's own chrome.
        float safeTop = (UnityEngine.Screen.height - safe.yMax) / scale;
        var bar = root.Q("shop-bar");
        bar.style.marginTop = -safeTop;
        bar.style.paddingTop = safeTop + 8f;
    }

    /// <summary>Sky gradient, stretched over the whole screen (USS has no gradients).</summary>
    private static Texture2D MakeSky()
    {
        const int h = 256;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color top = Hex(0x7CC6FF), mid = Hex(0xB7E2FF), bottom = Hex(0xFFD3A8);
        for (int y = 0; y < h; y++)
        {
            float t = 1f - y / (float)(h - 1); // 0 at the top
            tex.SetPixel(0, y, t < 0.55f ? Color.Lerp(top, mid, t / 0.55f) : Color.Lerp(mid, bottom, (t - 0.55f) / 0.45f));
        }
        tex.Apply();
        return tex;
    }

    /// <summary>Three rolling hill bands across the bottom of the screen, drawn as smooth vector shapes.</summary>
    private static void DrawHills(MeshGenerationContext ctx)
    {
        var rect = ctx.visualElement.contentRect;
        if (rect.width <= 0f || rect.height <= 0f) return;
        var p = ctx.painter2D;
        DrawHill(p, rect, Hex(0x6FB8B1), 0.55f, 0.12f, 6.3f, 0.5f);
        DrawHill(p, rect, Hex(0x7ACB6A), 0.38f, 0.12f, 5.0f, 2.1f);
        DrawHill(p, rect, Hex(0x55A848), 0.20f, 0.10f, 7.0f, 4.0f);
    }

    /// <summary>One hill band: a sine ridge at <paramref name="top"/> (fraction of the height from the bottom), filled
    /// down to the bottom edge. The ridge is stroked too, so its edge is anti-aliased.</summary>
    private static void DrawHill(Painter2D p, Rect rect, Color color, float top, float amplitude, float frequency, float phase)
    {
        const int steps = 64;
        var ridge = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps;
            float v = top + amplitude * Mathf.Sin(u * frequency + phase);
            ridge[i] = new Vector2(rect.xMin + u * rect.width, rect.yMax - v * rect.height);
        }
        p.fillColor = color;
        p.BeginPath();
        p.MoveTo(new Vector2(rect.xMin, rect.yMax));
        foreach (var point in ridge) p.LineTo(point);
        p.LineTo(new Vector2(rect.xMax, rect.yMax));
        p.ClosePath();
        p.Fill();
        p.strokeColor = color;
        p.lineWidth = 1.5f;
        p.BeginPath();
        p.MoveTo(ridge[0]);
        for (int i = 1; i <= steps; i++) p.LineTo(ridge[i]);
        p.Stroke();
    }

    private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

    #endregion

    #region Modals (settings, purchase result)

    private VisualElement OpenShopModal(string title, float aspect)
    {
        shopModal.Clear();
        var frame = new VisualElement(); frame.AddToClassList("shop-modal-frame");
        float scale = panelSettings.scale;
        float w = UnityEngine.Screen.width / scale, h = UnityEngine.Screen.height / scale;
        float width = Mathf.Min(w - 48f, 420f);
        float height = Mathf.Min(width / aspect, h - 56f);
        frame.style.width = width;
        frame.style.height = height;
        // Measured from modal_base.png (919 x 949): title band, then the body inside the frame's border.
        var header = new VisualElement(); header.AddToClassList("shop-modal-header");
        header.style.height = height * 112f / 949f;
        var titleLabel = new Label(title); titleLabel.AddToClassList("shop-modal-title");
        header.Add(titleLabel);
        var body = new VisualElement(); body.AddToClassList("shop-modal-body");
        body.style.paddingLeft = body.style.paddingRight = width * 28f / 919f + 14f;
        body.style.paddingTop = height * (158f - 112f) / 949f + 8f;
        body.style.paddingBottom = height * 29f / 949f + 14f;
        frame.Add(header); frame.Add(body);
        shopModal.Add(frame);
        shopModal.RemoveFromClassList("hidden");
        return body;
    }

    private void CloseShopModal()
    {
        shopModal.AddToClassList("hidden");
        shopModal.Clear();
    }

    private void ShowShopSettings()
    {
        bool browser = shopBrowserCheckout, linkTest = shopLinkTest;
        var body = OpenShopModal("SETTINGS", 0.86f);
        var content = new VisualElement(); content.AddToClassList("shop-modal-content");
        body.Add(content);

        content.Add(SectionLabel("CHECKOUT MODE"));
        var inApp = OptionRow("In-App Checkout", "Show checkout dialog directly in game.");
        var inBrowser = OptionRow("Browser Checkout", "Use in-app browser to show checkout.");
        content.Add(inApp); content.Add(inBrowser);
        content.Add(SectionLabel("STRIPE LINK"));
        var link = OptionRow("Link test mode", "Use test_link external account id for Link checkout.");
        content.Add(link);

        void Refresh()
        {
            inApp.EnableInClassList("selected", !browser);
            inBrowser.EnableInClassList("selected", browser);
            link.EnableInClassList("selected", linkTest);
        }
        inApp.RegisterCallback<ClickEvent>(_ => { browser = false; Refresh(); });
        inBrowser.RegisterCallback<ClickEvent>(_ => { browser = true; Refresh(); });
        link.RegisterCallback<ClickEvent>(_ => { linkTest = !linkTest; Refresh(); });
        Refresh();

        var buttons = new VisualElement(); buttons.AddToClassList("shop-modal-buttons");
        var cancel = new Button(CloseShopModal) { text = "CANCEL" };
        cancel.AddToClassList("shop-button"); cancel.AddToClassList("shop-button--red");
        var save = new Button { text = "SAVE" };
        save.clicked += () =>
        {
            shopBrowserCheckout = browser; shopLinkTest = linkTest;
            SaveShop();
            CloseShopModal();
        };
        save.AddToClassList("shop-button"); save.AddToClassList("shop-button--green");
        buttons.Add(cancel); buttons.Add(save);
        body.Add(buttons);
    }

    private static Label SectionLabel(string text)
    {
        var l = new Label(text); l.AddToClassList("shop-section-label");
        return l;
    }

    private static VisualElement OptionRow(string title, string description)
    {
        var row = new VisualElement(); row.AddToClassList("shop-option");
        var check = new VisualElement(); check.AddToClassList("shop-option-check");
        var texts = new VisualElement(); texts.AddToClassList("shop-option-texts");
        var t = new Label(title); t.AddToClassList("shop-option-title");
        var d = new Label(description); d.AddToClassList("shop-option-description");
        texts.Add(t); texts.Add(d);
        row.Add(check); row.Add(texts);
        return row;
    }

    private void ShowResult(bool success, ShopProduct product, List<(string label, string icon)> granted, string message)
    {
        var body = OpenShopModal(success ? "PURCHASE COMPLETE!" : "PAYMENT FAILED", 0.92f);
        var content = new VisualElement(); content.AddToClassList("shop-modal-content"); content.AddToClassList("shop-result");
        body.Add(content);

        var hero = new VisualElement(); hero.AddToClassList("shop-result-hero"); hero.EnableInClassList("failed", !success);
        var heroIcon = new VisualElement(); heroIcon.AddToClassList("shop-result-hero-icon");
        heroIcon.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>("Shop/" + (success && product != null ? product.icon : "close_icon_128px")));
        hero.Add(heroIcon);
        if (success)
        {
            var tick = new VisualElement(); tick.AddToClassList("shop-result-tick");
            hero.Add(tick);
        }
        content.Add(hero);

        if (product != null)
        {
            var name = new Label(product.name); name.AddToClassList("shop-result-name");
            content.Add(name);
        }
        if (success && granted != null && granted.Count > 0)
        {
            var list = new VisualElement(); list.AddToClassList("shop-result-items");
            foreach (var (label, icon) in granted)
            {
                var item = new VisualElement(); item.AddToClassList("shop-result-item");
                var i = new VisualElement(); i.AddToClassList("shop-result-item-icon");
                i.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>("Shop/" + icon));
                var l = new Label(label); l.AddToClassList("shop-result-item-label");
                item.Add(i); item.Add(l);
                list.Add(item);
            }
            content.Add(list);
        }
        string subtitle = success
            ? (granted == null || granted.Count == 0 ? "Items added to your inventory"
               : granted.Count == 1 ? granted[0].label + " delivered to your inventory"
               : granted.Count + " items delivered to your inventory")
            : (message ?? "Something went wrong, please try again.");
        var sub = new Label(subtitle); sub.AddToClassList("shop-result-subtitle");
        content.Add(sub);

        var button = new Button(CloseShopModal) { text = success ? "AWESOME!" : "TRY AGAIN" };
        button.AddToClassList("shop-button"); button.AddToClassList("shop-modal-action");
        button.AddToClassList(success ? "shop-button--green" : "shop-button--yellow");
        body.Add(button);
    }

    #endregion
}
