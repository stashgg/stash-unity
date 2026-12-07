using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using Stash.Native;

/// <summary>
/// Sample Shop tab: a mock in-game store that sells four products through Stash Pay. Tapping a price asks the
/// instance selected on the Instances tab for a checkout link for that product and opens it in the checkout card
/// with the same card options as the Test tab (Settings tab). A successful payment grants the product's rewards to
/// a local inventory shown in the top bar.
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
        new ShopProduct { id = "adventurer_pouch", name = "Adventurer's Pouch", description = "500 gems + 3 boosters", price = 4.99m, platform = "IOS", icon = "gem_icon_128px", color = ShopColor.Purple },
        new ShopProduct { id = "shadow_chest", name = "Shadow Chest", description = "2,500 gems + epic skin", price = 19.99m, platform = "IOS", icon = "chestRuby_icon_128px", color = ShopColor.Yellow },
        new ShopProduct { id = "warrior_pass", name = "Warrior's Pass", description = "Season XII access", price = 9.99m, platform = "ANDROID", icon = "adventure_icon_128px", color = ShopColor.Green },
        new ShopProduct { id = "dragons_hoard", name = "Dragon's Hoard", description = "10,000 gems + legendary set", price = 49.99m, platform = "ANDROID", icon = "store_icon_128px", color = ShopColor.Red },
    };

    #region Inventory (PlayerPrefs)

    [Serializable]
    private class ShopInventory
    {
        public int gems, boosters, legendarySets;
        public bool battlePassActive;
        public List<string> ownedSkins = new List<string>();
    }

    private const string ShopInventoryKey = "stash.sample.shop.inventory";
    private ShopInventory inventory = new ShopInventory();

    private void LoadShop()
    {
        var json = PlayerPrefs.GetString(ShopInventoryKey, "");
        if (!string.IsNullOrEmpty(json)) inventory = JsonUtility.FromJson<ShopInventory>(json) ?? new ShopInventory();
    }

    private void SaveShop()
    {
        PlayerPrefs.SetString(ShopInventoryKey, JsonUtility.ToJson(inventory));
        PlayerPrefs.Save();
    }

    /// <summary>Applies a product's rewards and returns what was delivered, for the result dialog.</summary>
    private List<(string label, string icon)> GrantProduct(ShopProduct product)
    {
        var granted = new List<(string, string)>();
        switch (product.id)
        {
            case "adventurer_pouch":
                inventory.gems += 500; inventory.boosters += 3;
                granted.Add(("500 Gems", "gem_icon_128px")); granted.Add(("3 Boosters", "coin_icon_128px"));
                break;
            case "shadow_chest":
                inventory.gems += 2500; inventory.ownedSkins.Add("Epic Skin");
                granted.Add(("2,500 Gems", "gem_icon_128px")); granted.Add(("Epic Skin", "armor_icon_128px"));
                break;
            case "warrior_pass":
                inventory.battlePassActive = true;
                granted.Add(("Season XII Access", "adventure_icon_128px"));
                break;
            case "dragons_hoard":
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
    private ShopProduct shopInCheckout; // the card is open for this product

    private void Buy(ShopProduct product)
    {
        if (shopBuying != null || shopInCheckout != null) return;
        if (!ApplySelectedInstance()) return;
        shopBuying = product;
        RenderShopGrid();
        linkGenerator.RequestCheckoutUrl(product.id, product.name, product.description,
            product.price.ToString("0.00", CultureInfo.InvariantCulture), product.platform, null,
            url =>
            {
                shopBuying = null;
                shopInCheckout = product;
                RenderShopGrid();
                OpenCard(url); // same card options as the Test tab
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
        shopModal.RegisterCallback<ClickEvent>(e => { if (e.target == shopModal) CloseShopModal(); });
        var version = StashNative.Instance.SdkVersion;
        root.Q<Label>("shop-sdk").text = string.IsNullOrEmpty(version) ? "Stash Native SDK (Editor)" : "Stash Native SDK " + version;
        if (shopSky == null) shopSky = MakeSky();
        var screen = root.Q("screen-shop");
        screen.style.backgroundImage = new StyleBackground(shopSky);
        root.Q("shop-hills").generateVisualContent += DrawHills;
        // Lay the shop out from its real size whenever it changes: rotation, resizing, a foldable unfolding.
        screen.RegisterCallback<GeometryChangedEvent>(_ => LayoutShop());
        root.Q<ScrollView>("shop-scroll").RegisterCallback<GeometryChangedEvent>(_ => LayoutShop());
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

    // Layout. Cards keep the demo's 0.72 aspect and one scale factor (card width / 160 units, the demo's phone
    // card) sizes the cards' contents, the top bar and the footnote, so the shop reads the same on every screen.
    //   landscape: the four cards in one centered row, 47% of the screen height tall, the row at most 70% wide
    //   portrait:  a 2x2 grid that fits the width; on squarer screens it shrinks to fit the height first,
    //              and it scrolls only when even that does not fit
    private const float CardAspect = 0.72f;
    private const float ReferenceCardWidth = 160f;
    private float shopScale = 1f;

    private void LayoutShop()
    {
        if (shopGrid == null || panelSettings == null || root == null) return;
        var screen = root.Q("screen-shop");
        var scroll = root.Q<ScrollView>("shop-scroll");
        var area = screen.contentRect;
        if (float.IsNaN(area.width) || area.width <= 0f || area.height <= 0f) return;

        float scale = panelSettings.scale;
        float screenW = UnityEngine.Screen.width / scale, screenH = UnityEngine.Screen.height / scale;
        var safe = UnityEngine.Screen.safeArea;
        float safeTop = (UnityEngine.Screen.height - safe.yMax) / scale;
        float width = area.width;
        bool landscape = UnityEngine.Screen.width > UnityEngine.Screen.height;

        float cardW, gap, side;
        int columns;
        if (landscape)
        {
            columns = ShopProducts.Length;
            float cardH = 0.47f * screenH;
            cardW = cardH * CardAspect;
            gap = 0.11f * cardW;
            float maxRow = 0.70f * screenW;
            if (columns * cardW + (columns - 1) * gap > maxRow)
            {
                cardW = maxRow / (columns + (columns - 1) * 0.11f);
                gap = 0.11f * cardW;
            }
            side = (width - (columns * cardW + (columns - 1) * gap)) / 2f;
        }
        else
        {
            columns = 2;
            side = 0.072f * width;
            gap = 0.041f * width;
            cardW = (width - 2f * side - gap) / 2f;
            // Fit both rows under the top bar when the screen is squarer than a phone, down to 75% of the width fit.
            float barGuess = 66f * cardW / ReferenceCardWidth + safeTop;
            float available = area.height - barGuess - 2f * gap - 48f * cardW / ReferenceCardWidth;
            float fitH = (available - gap) / 2f;
            if (fitH > 0f && cardW / CardAspect > fitH)
                cardW = Mathf.Max(fitH * CardAspect, 0.75f * cardW);
        }
        cardW = Mathf.Floor(cardW);
        float cardHeight = Mathf.Floor(cardW / CardAspect);
        float s = shopScale = Mathf.Clamp(cardW / ReferenceCardWidth, 0.5f, 2.5f);

        // Grid: exactly `columns` cards per row, centered in the scroll area.
        // One unit of slack so rounding never wraps the last card of a row onto the next line.
        shopGrid.style.width = columns * cardW + (columns - 1) * gap + 1f;
        shopGrid.style.paddingLeft = shopGrid.style.paddingRight = 0;
        shopGrid.style.paddingTop = gap;
        shopGrid.style.paddingBottom = 48f * s; // clear the SDK footnote
        var content = scroll.contentContainer;
        content.style.alignItems = Align.Center;
        // Landscape centers the row vertically; portrait starts the grid right under the top bar.
        content.style.justifyContent = landscape ? Justify.Center : Justify.FlexStart;
        float viewport = scroll.contentViewport.layout.height;
        content.style.minHeight = float.IsNaN(viewport) ? 0f : viewport;

        float slot = Mathf.Floor(Mathf.Min((cardHeight - 34f * s - 6f * s) * 48f / 104f, cardW - 40f * s));
        int i = 0;
        foreach (var card in shopGrid.Children())
        {
            card.style.width = cardW;
            card.style.height = cardHeight;
            card.style.marginRight = (i % columns == columns - 1) ? 0 : gap;
            card.style.marginBottom = i < ShopProducts.Length - columns ? gap : 0;
            card.style.paddingTop = 18f * s; card.style.paddingBottom = 16f * s;
            card.style.paddingLeft = card.style.paddingRight = 14f * s;
            var name = card.Q<Label>(className: "shop-card-name");
            if (name != null)
            {
                // Long names ("Adventurer's Pouch") get a smaller size so they fit the card without an ellipsis.
                int len = name.text.Length;
                name.style.fontSize = (len > 16 ? 12f : len > 13 ? 13.5f : 15f) * s;
                name.style.letterSpacing = len > 13 ? 0f : 0.3f;
                name.style.marginBottom = 6f * s;
            }
            var sub = card.Q<Label>(className: "shop-card-subhead");
            if (sub != null) sub.style.fontSize = 11f * s;
            var buy = card.Q<Button>(className: "shop-button");
            if (buy != null) { buy.style.fontSize = 16f * s; buy.style.minHeight = 36f * s; }
            var slotEl = card.Q(className: "shop-card-slot");
            if (slotEl != null)
            {
                // Fixed square: flex layout must not stretch or squeeze the slot frame.
                slotEl.style.width = slotEl.style.minWidth = slotEl.style.maxWidth = slot;
                slotEl.style.height = slotEl.style.minHeight = slotEl.style.maxHeight = slot;
            }
            i++;
        }

        // Top bar: runs up under the status bar like the game's own chrome; sized by the same scale factor.
        var bar = root.Q("shop-bar");
        bar.style.marginTop = -safeTop;
        bar.style.paddingTop = safeTop + 8f * s;
        bar.style.paddingBottom = 12f * s;
        bar.style.paddingLeft = bar.style.paddingRight = 16f * s;
        bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 28f * s;
        var wordmark = root.Q(className: "shop-wordmark");
        wordmark.style.height = 28f * s; wordmark.style.width = 111f * s;
        root.Query(className: "shop-chip").ForEach(chip =>
        {
            chip.style.height = 46f * s; chip.style.marginLeft = 8f * s;
            chip.style.paddingLeft = chip.style.paddingRight = 10f * s;
            chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 12f * s;
        });
        root.Query(className: "shop-chip-icon").ForEach(e => { e.style.width = 22f * s; e.style.height = 22f * s; });
        root.Query<Label>(className: "shop-chip-text").ForEach(l => { l.style.fontSize = 15f * s; l.style.marginLeft = 6f * s; });
        var sdk = root.Q<Label>("shop-sdk");
        sdk.style.fontSize = 11f * s;
        sdk.style.paddingLeft = sdk.style.paddingRight = 12f * s;
        sdk.style.paddingTop = sdk.style.paddingBottom = 5f * s;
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

    #region Purchase result dialog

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
