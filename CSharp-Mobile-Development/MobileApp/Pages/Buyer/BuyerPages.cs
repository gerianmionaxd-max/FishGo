
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Dispatching;
using MobileApp.Controls;

namespace MobileApp.Pages.Buyer;

// =============================================================================
// BUYER HOME · discovery
//
// Layout, top to bottom:
//   navy hero (brand, greeting, delivery pin, search, category chips)
//   "Today's catch" list of single-column product cards
//   product sheet that slides up when a card is tapped
//
// Same endpoints as before: GET api/products?search=&category=
// =============================================================================

public class BuyerHomePage : ContentPage
{
    private static readonly string[] Categories =
    {
        "All", "Fish", "Shrimp & Prawns", "Crabs & Lobsters",
        "Squid & Octopus", "Shellfish", "Processed Seafood", "Other"
    };

    private readonly VerticalStackLayout results;
    private readonly VerticalStackLayout emptyState;
    private readonly Entry searchEntry;
    private readonly Label countLabel;
    private readonly Label flashLabel;
    private readonly Border flashBadge;
    private readonly ContentView cartHost;
    private readonly HorizontalStackLayout chipsRow;
    private readonly ActivityIndicator spinner;
    private readonly Grid overlay;
    private readonly Border sheet;
    private readonly VerticalStackLayout sheetBody;
    private readonly Label emptyTitle;
    private readonly Label emptyBody;

    private readonly VerticalStackLayout shopsRow =
        new() { Spacing = 10, Padding = new Thickness(18, 0, 18, 0) };

    private readonly Label shopFilterLabel = new()
    {
        Text = "All shops",
        FontSize = 11.5,
        FontFamily = "OpenSansSemibold",
        TextColor = Theme.Accent,
        IsVisible = false,
        VerticalOptions = LayoutOptions.Center
    };

    private readonly VerticalStackLayout shopsSection;
    private readonly List<BuyerProduct> loadedProducts = new();
    private readonly List<Shop> shops = new();

    private readonly Dictionary<string, Border> chipBorders = new();
    private string selectedCategory = "All";
    private string? selectedShopId;
    private string selectedShopName = "";
    private int pendingRequest;
    private BuyerProduct? sheetProduct;
    private decimal sheetKg = 1;

    public BuyerHomePage()
    {
        Title = "Discover";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        searchEntry = new Entry
        {
            Placeholder = "Search Maya-maya, shrimp, squid…",
            PlaceholderColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 14,
            HeightRequest = 44,
            BackgroundColor = Colors.Transparent
        };
        searchEntry.TextChanged += OnSearchTextChanged;

        countLabel = new Label
        {
            FontSize = 12,
            TextColor = Theme.InkMuted,
            VerticalOptions = LayoutOptions.Center
        };

        flashLabel = new Label
        {
            Text = string.Empty,
            FontSize = 11.5,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink,
            HorizontalTextAlignment = TextAlignment.Center
        };

        flashBadge = new Border
        {
            BackgroundColor = Theme.SandSoft,
            StrokeThickness = 0,
            Padding = new Thickness(14, 8),
            HorizontalOptions = LayoutOptions.Center,
            Opacity = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = flashLabel
        };

        cartHost = new ContentView { Content = BuyerChrome.CartButton(), VerticalOptions = LayoutOptions.Center };

        chipsRow = new HorizontalStackLayout { Spacing = 8, Padding = new Thickness(18, 0, 18, 0) };
        foreach (string category in Categories)
        {
            var chip = BuildChip(category);
            chipBorders[category] = chip;
            chipsRow.Children.Add(chip);
        }

        shopsSection = BuildShopsSection();

        spinner = new ActivityIndicator
        {
            IsVisible = false,
            IsRunning = false,
            Color = Theme.Accent,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 20)
        };

        emptyTitle = new Label
        {
            Text = "No catch matches that yet",
            FontSize = 15,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink,
            HorizontalTextAlignment = TextAlignment.Center
        };

        emptyBody = new Label
        {
            Text = "Try a different category, or clear your search to see everything landed today.",
            FontSize = 13,
            TextColor = Theme.InkMuted,
            HorizontalTextAlignment = TextAlignment.Center,
            LineHeight = 1.4
        };

        results = new VerticalStackLayout { Spacing = 10, Padding = new Thickness(18, 0, 18, 20) };

        emptyState = new VerticalStackLayout
        {
            Spacing = 10,
            Padding = new Thickness(30, 40),
            IsVisible = false,
            Children = { BuyerChrome.Icon(AppIcons.Fish, AppIcons.Muted, 44), emptyTitle, emptyBody }
        };

        // --- Product sheet (declared once, filled per product) ---
        sheetBody = new VerticalStackLayout { Spacing = 14 };
        sheet = new Border
        {
            BackgroundColor = Theme.Surface,
            StrokeThickness = 0,
            Padding = new Thickness(22, 10, 22, 24),
            VerticalOptions = LayoutOptions.End,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(26, 26, 0, 0) },
            Content = sheetBody
        };

        overlay = new Grid
        {
            IsVisible = false,
            Opacity = 0,
            BackgroundColor = Color.FromArgb("#66071218")
        };
        var swallow = new TapGestureRecognizer();
        sheet.GestureRecognizers.Add(swallow);
        overlay.Add(sheet);

        var dismiss = new TapGestureRecognizer();
        dismiss.Tapped += (_, _) => HideSheet();
        overlay.GestureRecognizers.Add(dismiss);

        // --- Assembly ---
        var hero = BuildHero();

        var content = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star)
            }
        };
        content.Add(hero, 0, 0);
        content.Add(BuildBody(), 0, 1);

        var page = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        page.Add(content, 0, 0);
        page.Add(BuyerChrome.BottomBar("BuyerHomePage"), 0, 1);

        // Overlay spans the whole page so it covers the tab bar too.
        var root = new Grid();
        root.Add(page);
        root.Add(overlay);

        Content = root;
        UpdateChipState();
    }

    // ---------- Hero ----------

    private View BuildHero()
    {
        var brandRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };

        brandRow.Add(new Image
        {
            Source = "brand_mark.png",
            HeightRequest = 30,
            WidthRequest = 38,
            Aspect = Aspect.AspectFit,
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);

        brandRow.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = "FishGo",
                    FontSize = 18,
                    CharacterSpacing = -0.2,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Colors.White
                },
                BuyerChrome.Micro("GENSAN FISH PORT", Color.FromArgb("#9FC3CD"))
            }
        }, 1, 0);

        brandRow.Add(cartHost, 2, 0);

        var location = new Border
        {
            BackgroundColor = Color.FromArgb("#1B4A61"),
            StrokeThickness = 0,
            Padding = new Thickness(10, 6),
            HorizontalOptions = LayoutOptions.Start,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Content = new HorizontalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    BuyerChrome.Icon(AppIcons.Pin, AppIcons.White, 13),
                    new Label
                    {
                        Text = "Lagao, General Santos",
                        FontSize = 11.5,
                        TextColor = Color.FromArgb("#D5E6EA"),
                        VerticalOptions = LayoutOptions.Center
                    },
                    BuyerChrome.Icon(AppIcons.ChevronDown, AppIcons.White, 12)
                }
            }
        };

        var searchShell = new Border
        {
            BackgroundColor = Theme.Surface,
            StrokeThickness = 0,
            Padding = new Thickness(13, 0),
            StrokeShape = new RoundRectangle { CornerRadius = 15 },
            Content = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star)
                },
                ColumnSpacing = 8,
                Children =
                {
                    BuyerChrome.Icon(AppIcons.Search, AppIcons.Muted, 18),
                    searchEntry
                }
            }
        };

        var hero = new Border
        {
            StrokeThickness = 0,
            Padding = new Thickness(18, 52, 18, 16),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(0, 0, 26, 26) }
        };

        var heroStack = new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                brandRow,
                new VerticalStackLayout
                {
                    Spacing = 3,
                    Children =
                    {
                        new Label
                        {
                            Text = $"Good day, {BuyerSession.FirstName}",
                            FontSize = 12.5,
                            TextColor = Color.FromArgb("#BCD5DC")
                        },
                        new Label
                        {
                            Text = "What's fresh today?",
                            FontSize = 24,
                            CharacterSpacing = -0.6,
                            FontFamily = "OpenSansSemibold",
                            TextColor = Colors.White
                        }
                    }
                },
                location,
                searchShell,
                flashBadge
            }
        };

        hero.Content = heroStack;
        hero.Background = GradientBrush();

        // Category chips ride on the bottom edge of the hero.
        var heroWithChips = new VerticalStackLayout
        {
            Spacing = 0,
            Children =
            {
                hero,
                new ScrollView
                {
                    Orientation = ScrollOrientation.Horizontal,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
                    BackgroundColor = Theme.Canvas,
                    Padding = new Thickness(0, 14, 0, 12),
                    Content = chipsRow
                }
            }
        };

        return heroWithChips;
    }

    private static Brush GradientBrush()
    {
        if (Application.Current?.Resources.TryGetValue("SeaGradient", out var value) == true &&
            value is Brush brush)
        {
            return brush;
        }

        return new LinearGradientBrush(
            new GradientStopCollection
            {
                new GradientStop(Color.FromArgb("#0B3B54"), 0f),
                new GradientStop(Color.FromArgb("#0E4A5C"), 1f)
            },
            new Point(0, 0),
            new Point(1, 1));
    }

    private Border BuildChip(string category)
    {
        var chip = new Border
        {
            StrokeThickness = 1,
            Padding = new Thickness(14, 8),
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = new Label
            {
                Text = category,
                FontSize = 12.5,
                FontFamily = "OpenSansSemibold"
            }
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            selectedCategory = category;
            UpdateChipState();
            await LoadAsync();
        };
        chip.GestureRecognizers.Add(tap);

        return chip;
    }

    private void UpdateChipState()
    {
        foreach (var pair in chipBorders)
        {
            bool selected = pair.Key == selectedCategory;

            pair.Value.BackgroundColor = selected ? Theme.Navy : Theme.Surface;
            pair.Value.Stroke = selected ? Theme.Navy : Theme.Line;

            if (pair.Value.Content is Label label)
            {
                label.TextColor = selected ? Colors.White : Theme.InkSoft;
            }
        }
    }

    // ---------- Shops carousel ----------

    private VerticalStackLayout BuildShopsSection()
    {
        var headingRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            Padding = new Thickness(18, 0, 18, 0)
        };

        headingRow.Add(new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                BuyerChrome.Micro("SHOPS", Theme.Accent),
                BuyerChrome.Heading("Fish stores online", 17)
            }
        }, 0, 0);

        // Tapping the label clears an active shop filter.
        var clearFilter = new TapGestureRecognizer();
        clearFilter.Tapped += (_, _) =>
        {
            if (selectedShopId == null)
            {
                return;
            }

            selectedShopId = null;
            selectedShopName = "";
            RenderShops();
            RenderProducts();
        };
        shopFilterLabel.GestureRecognizers.Add(clearFilter);

        headingRow.Add(shopFilterLabel, 1, 0);

        var carousel = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            Content = shopsRow
        };

        return new VerticalStackLayout
        {
            Spacing = 10,
            Margin = new Thickness(0, 2, 0, 16),
            Children = { headingRow, carousel }
        };
    }

    private void RenderShops()
    {
        shopsRow.Children.Clear();

        if (shops.Count == 0)
        {
            shopsSection.IsVisible = false;
            return;
        }

        shopsSection.IsVisible = true;

        foreach (var shop in shops)
        {
            shopsRow.Children.Add(BuildShopCard(shop));
        }

        bool filtered = selectedShopId != null;

        // The hint only makes sense while there is something to filter between.
        shopFilterLabel.IsVisible = filtered || shops.Count > 1;
        shopFilterLabel.Text = filtered ? $"✕ {selectedShopName}" : "Tap to filter";
        shopFilterLabel.TextColor = filtered ? Theme.Accent : Theme.InkMuted;
    }

    private View BuildShopCard(Shop shop)
    {
        bool selected = shop.Id != null && shop.Id == selectedShopId;

        var avatar = new Border
        {
            BackgroundColor = Theme.AccentSoft,
            StrokeThickness = 0,
            HeightRequest = 38,
            WidthRequest = 38,
            StrokeShape = new RoundRectangle { CornerRadius = 19 },
            Content = new Label
            {
                Text = shop.Initials,
                FontSize = 13,
                FontFamily = "OpenSansSemibold",
                TextColor = Theme.Accent,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalTextAlignment = TextAlignment.Center
            }
        };

        string? photo = BuyerSession.AbsoluteUrl(shop.ProfileImageUrl);

        if (photo != null && Uri.TryCreate(photo, UriKind.Absolute, out var photoUri))
        {
            avatar.Content = new Image { Source = ImageSource.FromUri(photoUri), Aspect = Aspect.AspectFill };
        }

        int count = shop.ProductCount;

        var card = new Border
        {
            WidthRequest = 150,
            BackgroundColor = selected ? Theme.AccentSoft : Theme.Surface,
            Stroke = selected ? Theme.Accent : Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(12, 12, 12, 12),
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    avatar,
                    new Label
                    {
                        Text = shop.BusinessName,
                        FontSize = 13,
                        FontFamily = "OpenSansSemibold",
                        TextColor = Theme.Ink,
                        MaxLines = 2,
                        LineBreakMode = LineBreakMode.TailTruncation
                    },
                    new Label
                    {
                        Text = count == 1 ? "1 listing" : $"{count} listings",
                        FontSize = 11,
                        TextColor = Theme.InkMuted
                    }
                }
            }
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            // Tapping the selected store again clears the filter.
            if (selected)
            {
                selectedShopId = null;
                selectedShopName = "";
            }
            else
            {
                selectedShopId = shop.Id;
                selectedShopName = shop.BusinessName;
            }

            RenderShops();
            RenderProducts();
        };
        card.GestureRecognizers.Add(tap);

        return card;
    }

    // ---------- Body ----------

    private View BuildBody()
    {
        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            Padding = new Thickness(18, 0, 18, 10)
        };

        header.Add(new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                BuyerChrome.Micro("LANDED TODAY", Theme.Accent),
                BuyerChrome.Heading("Today's catch", 19)
            }
        }, 0, 0);

        header.Add(countLabel, 1, 0);

        var body = new VerticalStackLayout
        {
            Spacing = 0,
            Children = { shopsSection, header, spinner, results, emptyState }
        };

        var scroll = new ScrollView { Content = body };

        return scroll;
    }

    // ---------- Data ----------

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        cartHost.Content = BuyerChrome.CartButton();

        if (results.Children.Count == 0)
        {
            await LoadAsync();
        }
    }

    private async void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        // Debounce so we do not fire a request per keystroke.
        int token = ++pendingRequest;
        await Task.Delay(320);

        if (token != pendingRequest)
        {
            return;
        }

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            spinner.IsVisible = true;
            spinner.IsRunning = true;

            string query = "api/products?search=" + Uri.EscapeDataString(searchEntry.Text ?? "");

            if (selectedCategory != "All")
            {
                query += "&category=" + Uri.EscapeDataString(selectedCategory);
            }

            var products = await BuyerSession.Api.GetFromJsonAsync<List<BuyerProduct>>(query)
                           ?? new List<BuyerProduct>();

            loadedProducts.Clear();
            loadedProducts.AddRange(products);

            await LoadShopsAsync();

            RenderShops();
            RenderProducts();
        }
        catch (HttpRequestException)
        {
            ShowLoadError("Cannot reach the FishGo server. Check that the API is running.");
        }
        catch (TaskCanceledException)
        {
            ShowLoadError("The server took too long to respond.");
        }
        catch (JsonException)
        {
            ShowLoadError("The product list could not be read.");
        }
        catch (Exception ex)
        {
            ShowLoadError(ex.Message);
        }
        finally
        {
            spinner.IsVisible = false;
            spinner.IsRunning = false;
        }
    }

    private async Task LoadShopsAsync()
    {
        try
        {
            var directory = await BuyerSession.Api.GetFromJsonAsync<List<Shop>>("api/shops")
                            ?? new List<Shop>();

            shops.Clear();
            shops.AddRange(directory);

            // Drop a filter that no longer exists in the directory.
            if (selectedShopId != null && shops.All(x => x.Id != selectedShopId))
            {
                selectedShopId = null;
                selectedShopName = "";
            }
        }
        catch (Exception)
        {
            // The directory is an enhancement on top of the feed: never block the
            // catch list because the shop list failed.
            shops.Clear();
            selectedShopId = null;
            selectedShopName = "";
        }
    }

    private void RenderProducts()
    {
        var visible = loadedProducts
            .Where(p => selectedShopId == null || p.SellerId == selectedShopId)
            .OrderByDescending(p => p.CreatedAt)
            .ToList();

        results.Children.Clear();

        countLabel.Text = visible.Count == 1
            ? "1 item"
            : $"{visible.Count} items";

        foreach (var product in visible)
        {
            results.Children.Add(BuildProductCard(product));
        }

        emptyTitle.Text = selectedShopId == null
            ? "No catch matches that yet"
            : $"Nothing from {selectedShopName} yet";

        emptyBody.Text = selectedShopId == null
            ? "Try a different category, or clear your search to see everything landed today."
            : "This store has no listing that matches your search right now.";

        emptyState.IsVisible = visible.Count == 0;
    }

    private void ShowLoadError(string message)
    {
        results.Children.Clear();
        countLabel.Text = "";

        shopsSection.IsVisible = false;
        emptyTitle.Text = "We couldn't load the catch";
        emptyBody.Text = message;
        emptyState.IsVisible = true;
    }

    private View BuildProductCard(BuyerProduct product)
    {
        var card = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(10),
            StrokeShape = new RoundRectangle { CornerRadius = 16 }
        };

        var name = new Label
        {
            Text = product.ProductName,
            FontSize = 15,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 2
        };

        var priceRow = new HorizontalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label
                {
                    Text = $"₱{product.PricePerKg:N2}",
                    FontSize = 16,
                    CharacterSpacing = -0.3,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink
                },
                new Label
                {
                    Text = "/ kg",
                    FontSize = 11.5,
                    TextColor = Theme.InkMuted,
                    VerticalOptions = LayoutOptions.End,
                    Margin = new Thickness(0, 0, 0, 2)
                }
            }
        };

        bool lowStock = product.StockKg > 0 && product.StockKg < 5;

        // Anything listed in the last 48 hours is flagged so fresh stock stands out
        // now that the feed is ordered newest-first.
        bool justListed = product.CreatedAt != default &&
                          DateTime.UtcNow - product.CreatedAt.ToUniversalTime() < TimeSpan.FromHours(48);

        var categoryRow = new HorizontalStackLayout
        {
            Spacing = 6,
            Children = { BuyerChrome.Micro(product.Category, Theme.Accent) }
        };

        if (justListed)
        {
            categoryRow.Children.Add(BuyerChrome.Pill("NEW", Theme.Accent, Theme.AccentSoft, 9));
        }

        var info = new VerticalStackLayout
        {
            Spacing = 4,
            Margin = new Thickness(11, 0, 6, 0),
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                categoryRow,
                name,
                priceRow,
                BuyerChrome.Pill(
                    lowStock ? $"Only {product.StockKg:N1} kg left" : $"{product.StockKg:N1} kg available",
                    lowStock ? Theme.Warning : Theme.Success,
                    lowStock ? Theme.WarningSoft : Theme.SuccessSoft)
            }
        };

        bool fav = BuyerSession.IsFavorite(product);

        var favouriteButton = BuyerChrome.CircleButton(
            AppIcons.Heart, fav ? AppIcons.Teal : AppIcons.Muted, Theme.SurfaceMuted, 32, null);

        var addButton = BuyerChrome.CircleButton(AppIcons.Plus, AppIcons.White, Theme.Accent, 34, null);

        addButton.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await QuickAdd(product))
        });

        var heartTap = new TapGestureRecognizer();
        heartTap.Tapped += (_, _) =>
        {
            BuyerSession.ToggleFavorite(product);
            bool nowFavourite = BuyerSession.IsFavorite(product);
            favouriteButton.Content = BuyerChrome.Icon(
                AppIcons.Heart,
                nowFavourite ? AppIcons.Teal : AppIcons.Muted,
                15);

            Flash(nowFavourite
                ? $"{product.ProductName} saved to your list"
                : $"{product.ProductName} removed from saved");
        };
        favouriteButton.GestureRecognizers.Add(heartTap);

        var actions = new VerticalStackLayout
        {
            Spacing = 10,
            VerticalOptions = LayoutOptions.Center,
            Children = { favouriteButton, addButton }
        };

        var layout = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };

        layout.Add(BuyerChrome.Photo(product, 88, 13), 0, 0);
        layout.Add(info, 1, 0);
        layout.Add(actions, 2, 0);

        card.Content = layout;

        var openTap = new TapGestureRecognizer();
        openTap.Tapped += (_, _) => ShowSheet(product);
        card.GestureRecognizers.Add(openTap);

        return card;
    }

    // ---------- Cart ----------

    private async Task QuickAdd(BuyerProduct product)
    {
        AddToCart(product, 1);
        cartHost.Content = BuyerChrome.CartButton();
        Flash($"{product.ProductName} added · 1 kg");
        await Task.Delay(10);
    }

    private static void AddToCart(BuyerProduct product, decimal kg)
    {
        var line = BuyerSession.Cart.FirstOrDefault(l => l.Product.Id == product.Id);

        if (line != null)
        {
            line.Kg += kg;
        }
        else
        {
            BuyerSession.Cart.Add(new CartLine { Product = product, Kg = kg });
        }
    }

    private async void Flash(string message)
    {
        flashLabel.Text = message;
        flashBadge.Opacity = 0;
        flashBadge.TranslationY = 6;

        await Task.WhenAll(
            flashBadge.FadeToAsync(1, 140),
            flashBadge.TranslateToAsync(0, 0, 140, Easing.CubicOut));

        await Task.Delay(1900);
        await flashBadge.FadeToAsync(0, 220);
    }

    // ---------- Product sheet ----------

    private void ShowSheet(BuyerProduct product)
    {
        sheetProduct = product;
        sheetKg = 1;

        RenderSheet();

        overlay.IsVisible = true;
        sheet.TranslationY = 240;

        _ = Task.WhenAll(
            overlay.FadeToAsync(1, 160),
            sheet.TranslateToAsync(0, 0, 220, Easing.CubicOut));
    }

    private void RenderSheet()
    {
        if (sheetProduct is not { } product)
        {
            return;
        }

        sheetBody.Children.Clear();

        sheetBody.Children.Add(new BoxView
        {
            HeightRequest = 4,
            WidthRequest = 42,
            CornerRadius = 2,
            Color = Theme.LineStrong,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 0, 0, 6)
        });

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 14
        };

        header.Add(BuyerChrome.Photo(product, 76, 14), 0, 0);

        header.Add(new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                BuyerChrome.Micro(product.Category, Theme.Accent),
                BuyerChrome.Heading(product.ProductName, 18),
                new HorizontalStackLayout
                {
                    Spacing = 4,
                    Children =
                    {
                        new Label
                        {
                            Text = $"₱{product.PricePerKg:N2}",
                            FontSize = 17,
                            FontFamily = "OpenSansSemibold",
                            TextColor = Theme.Ink
                        },
                        new Label
                        {
                            Text = "/ kg",
                            FontSize = 12,
                            TextColor = Theme.InkMuted,
                            VerticalOptions = LayoutOptions.End,
                            Margin = new Thickness(0, 0, 0, 2)
                        }
                    }
                }
            }
        }, 1, 0);

        header.Add(BuyerChrome.CircleButton(AppIcons.Close, AppIcons.Muted, Theme.SurfaceMuted, 30,
            (_, _) => HideSheet()), 2, 0);

        sheetBody.Children.Add(header);

        if (!string.IsNullOrWhiteSpace(product.Description))
        {
            sheetBody.Children.Add(new Label
            {
                Text = product.Description,
                FontSize = 13,
                LineHeight = 1.45,
                TextColor = Theme.InkSoft
            });
        }

        // Quantity stepper
        var kgLabel = new Label
        {
            Text = $"{sheetKg:N1} kg",
            FontSize = 15,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink,
            WidthRequest = 76,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center
        };

        var totalLabel = new Label
        {
            Text = $"₱{product.PricePerKg * sheetKg:N2}",
            FontSize = 18,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink
        };

        void RefreshTotal()
        {
            kgLabel.Text = $"{sheetKg:N1} kg";
            totalLabel.Text = $"₱{product.PricePerKg * sheetKg:N2}";
        }

        var minus = BuyerChrome.CircleButton(AppIcons.Minus, AppIcons.Navy, Theme.SurfaceMuted, 38, (_, _) =>
        {
            sheetKg = Math.Max(0.5m, sheetKg - 0.5m);
            RefreshTotal();
        });

        var plus = BuyerChrome.CircleButton(AppIcons.Plus, AppIcons.White, Theme.Accent, 38, (_, _) =>
        {
            sheetKg = Math.Min(Math.Max(0.5m, product.StockKg), sheetKg + 0.5m);
            RefreshTotal();
        });

        var stepper = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };

        stepper.Add(minus, 0, 0);
        stepper.Add(new VerticalStackLayout
        {
            Spacing = 0,
            HorizontalOptions = LayoutOptions.Center,
            Children =
            {
                kgLabel,
                new Label
                {
                    Text = $"{product.StockKg:N1} kg in stock",
                    FontSize = 10.5,
                    TextColor = Theme.InkMuted,
                    HorizontalTextAlignment = TextAlignment.Center
                }
            }
        }, 1, 0);
        stepper.Add(plus, 2, 0);

        sheetBody.Children.Add(new Border
        {
            BackgroundColor = Theme.SurfaceMuted,
            StrokeThickness = 0,
            Padding = new Thickness(10, 8),
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Content = stepper
        });

        var addButton = new Button
        {
            Text = "Add to cart",
            Style = (Style)Application.Current!.Resources["PrimaryButton"]
        };

        addButton.Clicked += (_, _) =>
        {
            AddToCart(product, sheetKg);
            cartHost.Content = BuyerChrome.CartButton();
            HideSheet();
            Flash($"{product.ProductName} · {sheetKg:N1} kg added");
        };

        var footer = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 14
        };

        footer.Add(new VerticalStackLayout
        {
            Spacing = 1,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = "Total", FontSize = 11.5, TextColor = Theme.InkMuted },
                totalLabel
            }
        }, 0, 0);

        footer.Add(addButton, 1, 0);

        sheetBody.Children.Add(footer);
    }

    private async void HideSheet()
    {
        if (!overlay.IsVisible)
        {
            return;
        }

        await Task.WhenAll(
            overlay.FadeToAsync(0, 140),
            sheet.TranslateToAsync(0, 240, 180, Easing.CubicIn));

        overlay.IsVisible = false;
        sheetProduct = null;
    }
}

// =============================================================================
// BUYER CART · quantities, delivery details, cash on delivery checkout
// =============================================================================

public class BuyerCartPage : ContentPage
{
    private static readonly string[] Barangays =
    {
        "Lagao", "City Heights", "Dadiangas East", "Dadiangas North",
        "Dadiangas South", "Fatima", "Labangal", "San Isidro", "Apopong", "Calumpang"
    };

    private readonly VerticalStackLayout linesHost;
    private readonly Label emptyLabel;
    private readonly Label subtotalLabel;
    private readonly Label totalLabel;
    private readonly Label summaryCountLabel;
    private readonly Entry addressEntry;
    private readonly Picker barangayPicker;
    private readonly Picker paymentPicker;
    private readonly Border gcashNotice;
    private readonly Label gcashNoticeLabel;
    private readonly Button placeOrderButton;
    private readonly Label statusLabel;

    private bool isPlacing;

    public BuyerCartPage()
    {
        Title = "Your cart";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        linesHost = new VerticalStackLayout { Spacing = 10 };
        emptyLabel = new Label
        {
            Text = "Your cart is empty.\nBrowse today's catch and add something fresh.",
            FontSize = 13,
            LineHeight = 1.5,
            TextColor = Theme.InkMuted,
            HorizontalTextAlignment = TextAlignment.Center
        };

        addressEntry = new Entry
        {
            Placeholder = "House no., street, landmark",
            PlaceholderColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 14,
            HeightRequest = 46,
            BackgroundColor = Colors.Transparent
        };

        barangayPicker = new Picker
        {
            Title = "Select barangay",
            TitleColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 14,
            HeightRequest = 46,
            BackgroundColor = Colors.Transparent,
            ItemsSource = Barangays.ToList()
        };

        paymentPicker = new Picker
        {
            Title = "Payment method",
            TitleColor = Theme.InkMuted,
            TextColor = Theme.Ink,
            FontSize = 14,
            HeightRequest = 46,
            BackgroundColor = Colors.Transparent,
            ItemsSource = new List<string> { "Cash on Delivery", "GCash" }
        };
        paymentPicker.SelectedIndexChanged += (_, _) => UpdatePaymentState();

        gcashNoticeLabel = new Label
        {
            FontSize = 12,
            LineHeight = 1.4,
            TextColor = Theme.Accent
        };

        gcashNotice = new Border
        {
            IsVisible = false,
            BackgroundColor = Theme.AccentSoft,
            StrokeThickness = 0,
            Padding = new Thickness(13, 11),
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = gcashNoticeLabel
        };

        subtotalLabel = new Label { FontSize = 12.5, TextColor = Theme.InkMuted };
        totalLabel = new Label
        {
            FontSize = 21,
            CharacterSpacing = -0.4,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink
        };
        summaryCountLabel = new Label { FontSize = 12, TextColor = Theme.InkMuted };
        statusLabel = new Label { FontSize = 12, TextColor = Theme.Danger, IsVisible = false };

        placeOrderButton = new Button
        {
            Text = "Place order",
            Style = (Style)Application.Current!.Resources["PrimaryButton"]
        };
        placeOrderButton.Clicked += async (_, _) => await PlaceOrderAsync();

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 4, 18, 20),
                Spacing = 16,
                Children =
                {
                    linesHost,
                    emptyLabel,
                    BuildDeliveryCard(),
                    BuildSummaryCard()
                }
            }
        };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Your cart"), 0, 0);
        root.Add(scroll, 0, 1);
        root.Add(BuildCheckoutBar(), 0, 2);

        Content = root;
    }

    private View BuildDeliveryCard()
    {
        var card = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 }
        };

        var stack = new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                new VerticalStackLayout
                {
                    Spacing = 2,
                    Children =
                    {
                        BuyerChrome.Micro("DELIVERY DETAILS"),
                        BuyerChrome.Heading("Where should we bring it?", 16)
                    }
                },
                BuyerChrome.Field(addressEntry, AppIcons.Pin),
                BuyerChrome.Field(barangayPicker, AppIcons.Pin),
                new BoxView { Style = (Style)Application.Current!.Resources["Hairline"], Margin = new Thickness(0, 2) },
                new VerticalStackLayout
                {
                    Spacing = 2,
                    Children =
                    {
                        BuyerChrome.Micro("PAYMENT"),
                        BuyerChrome.Heading("How will you pay?", 16)
                    }
                },
                BuyerChrome.Field(paymentPicker, AppIcons.Wallet),
                gcashNotice
            }
        };

        card.Content = stack;
        return card;
    }

    private View BuildSummaryCard()
    {
        var card = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 }
        };

        var feesRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };
        feesRow.Add(new Label { Text = "Delivery fee", FontSize = 13, TextColor = Theme.InkSoft }, 0, 0);
        feesRow.Add(new Label
        {
            Text = "Set by barangay",
            FontSize = 13,
            TextColor = Theme.InkMuted
        }, 1, 0);

        var subtotalRow = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };
        subtotalRow.Add(new Label
        {
            Text = "Subtotal",
            FontSize = 13,
            TextColor = Theme.InkSoft
        }, 0, 0);
        subtotalRow.Add(subtotalLabel, 1, 0);

        card.Content = new VerticalStackLayout
        {
            Spacing = 9,
            Children =
            {
                BuyerChrome.Micro("SUMMARY"),
                summaryCountLabel,
                subtotalRow,
                feesRow,
                new BoxView { Style = (Style)Application.Current!.Resources["Hairline"] },
                new Label
                {
                    Text = "Delivery fees are not configured yet, so orders are currently charged for the seafood only.",
                    FontSize = 11.5,
                    LineHeight = 1.4,
                    TextColor = Theme.InkMuted
                }
            }
        };

        return card;
    }

    private View BuildCheckoutBar()
    {
        var bar = new Border
        {
            BackgroundColor = Theme.Surface,
            StrokeThickness = 0,
            Padding = new Thickness(18, 12, 18, 14)
        };

        var topHairline = new BoxView { HeightRequest = 1, Color = Theme.Line, VerticalOptions = LayoutOptions.Start };

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 14
        };

        row.Add(new VerticalStackLayout
        {
            Spacing = 0,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = "Total", FontSize = 11.5, TextColor = Theme.InkMuted },
                totalLabel,
                statusLabel
            }
        }, 0, 0);

        row.Add(placeOrderButton, 1, 0);

        var stack = new VerticalStackLayout { Spacing = 10, Children = { topHairline, row } };
        bar.Content = stack;
        return bar;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RenderCart();
    }

    private void RenderCart()
    {
        linesHost.Children.Clear();

        foreach (var line in BuyerSession.Cart.ToList())
        {
            linesHost.Children.Add(BuildLine(line));
        }

        bool empty = BuyerSession.Cart.Count == 0;
        emptyLabel.IsVisible = empty;
        placeOrderButton.IsEnabled = !empty && !isPlacing;

        UpdateTotals();
    }

    private View BuildLine(CartLine line)
    {
        var totalForLine = new Label
        {
            Text = $"₱{line.Product.PricePerKg * line.Kg:N2}",
            FontSize = 15,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink
        };

        var kgLabel = new Label
        {
            Text = $"{line.Kg:N1} kg",
            FontSize = 12.5,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink,
            WidthRequest = 54,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalOptions = LayoutOptions.Center
        };

        var minus = BuyerChrome.CircleButton(AppIcons.Minus, AppIcons.Navy, Theme.SurfaceMuted, 30, (_, _) =>
        {
            line.Kg = Math.Max(0.5m, line.Kg - 0.5m);
            kgLabel.Text = $"{line.Kg:N1} kg";
            totalForLine.Text = $"₱{line.Product.PricePerKg * line.Kg:N2}";
            UpdateTotals();
        });

        var plus = BuyerChrome.CircleButton(AppIcons.Plus, AppIcons.White, Theme.Accent, 30, (_, _) =>
        {
            line.Kg = Math.Min(Math.Max(0.5m, line.Product.StockKg), line.Kg + 0.5m);
            kgLabel.Text = $"{line.Kg:N1} kg";
            totalForLine.Text = $"₱{line.Product.PricePerKg * line.Kg:N2}";
            UpdateTotals();
        });

        var remove = BuyerChrome.CircleButton(AppIcons.Trash, AppIcons.Danger, Theme.SurfaceMuted, 30, (_, _) =>
        {
            BuyerSession.Cart.Remove(line);
            RenderCart();
        });

        var stepper = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 4,
            HorizontalOptions = LayoutOptions.Start,
            Children = { minus }
        };
        stepper.Add(kgLabel, 1, 0);
        stepper.Add(plus, 2, 0);

        var info = new VerticalStackLayout
        {
            Spacing = 4,
            Margin = new Thickness(11, 0, 0, 0),
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                BuyerChrome.Micro(line.Product.Category, Theme.Accent),
                new Label
                {
                    Text = line.Product.ProductName,
                    FontSize = 15,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink,
                    LineBreakMode = LineBreakMode.TailTruncation
                },
                new Label
                {
                    Text = $"₱{line.Product.PricePerKg:N2} / kg",
                    FontSize = 12,
                    TextColor = Theme.InkMuted
                },
                stepper
            }
        };

        var right = new VerticalStackLayout
        {
            Spacing = 10,
            HorizontalOptions = LayoutOptions.End,
            Children = { remove, totalForLine }
        };

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };

        grid.Add(BuyerChrome.Photo(line.Product, 74, 12), 0, 0);
        grid.Add(info, 1, 0);
        grid.Add(right, 2, 0);

        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(10),
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = grid
        };
    }

    private void UpdateTotals()
    {
        decimal subtotal = BuyerSession.CartSubtotal;
        int count = BuyerSession.Cart.Count;

        summaryCountLabel.Text = count == 1 ? "1 item" : $"{count} items";
        subtotalLabel.Text = $"₱{subtotal:N2}";
        totalLabel.Text = $"₱{subtotal:N2}";

        if (gcashNotice.IsVisible)
        {
            UpdatePaymentState();
        }
    }

    private void UpdatePaymentState()
    {
        bool isGcash = string.Equals(
            paymentPicker.SelectedItem?.ToString(), "GCash", StringComparison.OrdinalIgnoreCase);

        gcashNotice.IsVisible = isGcash;

        if (isGcash)
        {
            gcashNoticeLabel.Text =
                $"You will send ₱{BuyerSession.CartSubtotal:N2} to the seller's GCash after placing the order, then upload the reference so they can verify it.";
        }

        placeOrderButton.IsEnabled = BuyerSession.Cart.Count > 0 && !isPlacing;
    }

    private async Task PlaceOrderAsync()
    {
        if (isPlacing)
        {
            return;
        }

        statusLabel.IsVisible = false;

        if (BuyerSession.Cart.Count == 0)
        {
            ShowStatus("Add at least one item before placing an order.");
            return;
        }

        if (string.IsNullOrWhiteSpace(addressEntry.Text))
        {
            ShowStatus("Add your delivery address so the seller knows where to go.");
            return;
        }

        if (barangayPicker.SelectedItem == null)
        {
            ShowStatus("Choose your barangay for delivery.");
            return;
        }

        if (paymentPicker.SelectedItem == null)
        {
            ShowStatus("Choose how you will pay.");
            return;
        }

        string payment = paymentPicker.SelectedItem.ToString() ?? "Cash on Delivery";

        bool payWithGcash = string.Equals(
            payment, "GCash", StringComparison.OrdinalIgnoreCase);

        try
        {
            isPlacing = true;
            placeOrderButton.IsEnabled = false;
            placeOrderButton.Text = "Placing order…";

            var placedOrderIds = new List<string>();

            // One order per seller, same as before.
            foreach (var group in BuyerSession.Cart.GroupBy(x => x.Product.SellerId).ToList())
            {
                var request = new
                {
                    BuyerId = BuyerSession.BuyerId,
                    SellerId = group.Key,
                    Items = group.Select(x => new { ProductId = x.Product.Id, QuantityKg = x.Kg }).ToList(),
                    DeliveryFee = 0m,
                    DeliveryAddress = addressEntry.Text,
                    Barangay = barangayPicker.SelectedItem.ToString(),
                    PaymentMethod = payment
                };

                using var response = await BuyerSession.Api.PostAsJsonAsync("api/orders", request);

                if (!response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync();
                    ShowStatus(string.IsNullOrWhiteSpace(body)
                        ? "The order could not be placed. Please try again."
                        : body);
                    return;
                }

                string bodyText = await response.Content.ReadAsStringAsync();

                try
                {
                    using var document = JsonDocument.Parse(bodyText);

                    string? id = document.RootElement
                        .GetProperty("order")
                        .GetProperty("id")
                        .GetString();

                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        placedOrderIds.Add(id!);
                    }
                }
                catch (Exception)
                {
                    // The order exists; we just cannot deep-link to its payment.
                }
            }

            BuyerSession.Cart.Clear();
            RenderCart();

            if (payWithGcash && placedOrderIds.Count == 1)
            {
                // Straight into payment: the order is placed but unpaid.
                await Shell.Current.GoToAsync(
                    nameof(BuyerPaymentPage),
                    new Dictionary<string, object>
                    {
                        ["OrderId"] = placedOrderIds[0]
                    });

                return;
            }

            await DisplayAlertAsync(
                "Order placed",
                payWithGcash
                    ? $"{placedOrderIds.Count} orders are waiting for GCash payment. Tap Pay now on each one in Your orders."
                    : "Your order is with the seller. Pay in cash when it arrives.",
                "OK");

            await Shell.Current.GoToAsync(nameof(BuyerOrdersPage));
        }
        catch (HttpRequestException)
        {
            ShowStatus("Cannot reach the FishGo server. Check that the API is running.");
        }
        catch (TaskCanceledException)
        {
            ShowStatus("The server took too long to respond.");
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message);
        }
        finally
        {
            isPlacing = false;
            placeOrderButton.Text = "Place order";
            placeOrderButton.IsEnabled = BuyerSession.Cart.Count > 0;
        }
    }

    private void ShowStatus(string message)
    {
        statusLabel.Text = message;
        statusLabel.IsVisible = true;
    }
}

// =============================================================================
// BUYER ORDERS · tracking
// =============================================================================

public class BuyerOrdersPage : ContentPage
{
    private readonly VerticalStackLayout list;
    private readonly ActivityIndicator spinner;
    private readonly VerticalStackLayout emptyState;
    private readonly RefreshView refresh;

    // Status text of the last successful load. Polling compares against it so
    // the list is only rebuilt when the seller actually changed something.
    private string lastSnapshot = string.Empty;

    private IDispatcherTimer? pollTimer;

    public BuyerOrdersPage()
    {
        Title = "Your orders";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        list = new VerticalStackLayout { Spacing = 10 };

        spinner = new ActivityIndicator
        {
            IsRunning = true,
            IsVisible = true,
            Color = Theme.Accent,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, 30)
        };

        emptyState = new VerticalStackLayout
        {
            Spacing = 10,
            Padding = new Thickness(30, 40),
            IsVisible = false,
            Children =
            {
                BuyerChrome.Icon(AppIcons.Orders, AppIcons.Muted, 44),
                new Label
                {
                    Text = "No orders yet",
                    FontSize = 16,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink,
                    HorizontalTextAlignment = TextAlignment.Center
                },
                new Label
                {
                    Text = "Once you order from a seller, tracking shows up here.",
                    FontSize = 13,
                    LineHeight = 1.4,
                    TextColor = Theme.InkMuted,
                    HorizontalTextAlignment = TextAlignment.Center
                }
            }
        };

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 6, 18, 20),
                Spacing = 14,
                Children =
                {
                    spinner,
                    list,
                    emptyState
                }
            }
        };

        refresh = new RefreshView
        {
            Content = scroll,
            RefreshColor = Theme.Accent
        };
        refresh.Refreshing += OnPullToRefresh;

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Your orders", showBack: false), 0, 0);
        root.Add(refresh, 0, 1);
        root.Add(BuyerChrome.BottomBar("BuyerOrdersPage"), 0, 2);

        Content = root;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
        StartPolling();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        pollTimer?.Stop();
    }

    private void StartPolling()
    {
        if (pollTimer == null)
        {
            pollTimer = Dispatcher.CreateTimer();
            pollTimer.Interval = TimeSpan.FromSeconds(10);
            pollTimer.Tick += async (_, _) => await LoadAsync(silent: true);
        }

        pollTimer.Start();
    }

    private async void OnPullToRefresh(object? sender, EventArgs e)
    {
        await LoadAsync();
        refresh.IsRefreshing = false;
    }

    private async Task LoadAsync(bool silent = false)
    {
        try
        {
            if (!silent)
            {
                spinner.IsVisible = true;
                spinner.IsRunning = true;
            }

            if (string.IsNullOrWhiteSpace(BuyerSession.BuyerId))
            {
                list.Children.Clear();
                emptyState.IsVisible = true;
                return;
            }

            var orders = await BuyerSession.Api
                .GetFromJsonAsync<List<BuyerOrder>>($"api/buyers/{BuyerSession.BuyerId}/orders")
                ?? new List<BuyerOrder>();

            string snapshot = string.Join(
                "|", orders.Select(o => $"{o.Id}:{o.Status}:{o.PaymentStatus}"));

            if (silent && snapshot == lastSnapshot)
            {
                return;
            }

            lastSnapshot = snapshot;

            list.Children.Clear();

            foreach (var order in orders)
            {
                list.Children.Add(BuildOrderCard(order));
            }

            emptyState.IsVisible = orders.Count == 0;
        }
        catch (Exception) when (silent)
        {
            // A background poll must not replace a good list with an error card.
        }
        catch (HttpRequestException)
        {
            ShowError("Cannot reach the FishGo server. Check that the API is running.");
        }
        catch (TaskCanceledException)
        {
            ShowError("The server took too long to respond.");
        }
        catch (JsonException)
        {
            ShowError("Your orders could not be read.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            spinner.IsVisible = false;
            spinner.IsRunning = false;
        }
    }

    private void ShowError(string message)
    {
        list.Children.Clear();
        emptyState.IsVisible = true;

        if (emptyState.Children[1] is Label title)
        {
            title.Text = "Orders unavailable";
        }

        if (emptyState.Children[2] is Label body)
        {
            body.Text = message;
        }
    }

    private static View BuildOrderCard(BuyerOrder order)
    {
        string shortId = order.Id is { Length: > 8 } id ? id[..8].ToUpperInvariant() : "ORDER";
        decimal kg = order.Items.Sum(i => i.QuantityKg);

        var header = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };

        header.Add(new VerticalStackLayout
        {
            Spacing = 2,
            Children =
            {
                BuyerChrome.Micro($"ORDER #{shortId}"),
                new Label
                {
                    Text = order.CreatedAt == default
                        ? "Just placed"
                        : order.CreatedAt.ToLocalTime().ToString("MMM d, yyyy · h:mm tt"),
                    FontSize = 12,
                    TextColor = Theme.InkMuted
                }
            }
        }, 0, 0);

        header.Add(BuyerChrome.Pill(
            Theme.StatusText(order.Status),
            Theme.StatusColor(order.Status),
            Theme.StatusTint(order.Status)), 1, 0);

        var itemsLabel = new Label
        {
            Text = order.Items.Count == 0
                ? "Seafood order"
                : string.Join(" · ", order.Items.Select(i => $"{i.ProductName} {i.QuantityKg:N1} kg")),
            FontSize = 12.5,
            LineHeight = 1.4,
            TextColor = Theme.InkSoft,
            MaxLines = 2,
            LineBreakMode = LineBreakMode.TailTruncation
        };

        var footer = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            }
        };

        footer.Add(new HorizontalStackLayout
        {
            Spacing = 6,
            Children =
            {
                BuyerChrome.Icon(AppIcons.Truck, AppIcons.Muted, 14),
                new Label
                {
                    Text = string.IsNullOrWhiteSpace(order.Barangay) ? order.PaymentMethod : order.Barangay,
                    FontSize = 12,
                    TextColor = Theme.InkMuted,
                    VerticalOptions = LayoutOptions.Center
                }
            }
        }, 0, 0);

        footer.Add(new Label
        {
            Text = $"₱{order.TotalAmount:N2}",
            FontSize = 16,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Ink
        }, 1, 0);

        var paymentBlock = BuildPaymentBlock(order);

        var card = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(16),
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = new VerticalStackLayout
            {
                Spacing = 11,
                Children =
                {
                    header,
                    itemsLabel,
                    new BoxView { HeightRequest = 1, Color = Theme.Line },
                    footer,
                    new Label
                    {
                        Text = $"{kg:N1} kg total · {order.PaymentMethod}",
                        FontSize = 11.5,
                        TextColor = Theme.InkMuted
                    },
                    paymentBlock
                }
            }
        };

        return card;
    }

    /// <summary>
    /// Payment state for one order: a coloured pill, the rejection reason when
    /// there is one, and a Pay now button while GCash money is still owed.
    /// </summary>
    private static View BuildPaymentBlock(BuyerOrder order)
    {
        string status = order.PaymentStatus ?? "Unpaid";
        bool paid = string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase);
        bool awaiting = string.Equals(status, "AwaitingVerification", StringComparison.OrdinalIgnoreCase);
        bool rejected = string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase);

        var foreground = paid ? Theme.Success
            : awaiting ? Theme.Warning
            : rejected ? Theme.Danger
            : Theme.InkMuted;

        var background = paid ? Theme.SuccessSoft
            : awaiting ? Theme.WarningSoft
            : rejected ? Theme.DangerSoft
            : Theme.SurfaceMuted;

        var stack = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 8,
                    Children =
                    {
                        BuyerChrome.Icon(AppIcons.Wallet, AppIcons.Muted, 15),
                        BuyerChrome.Pill(BuyerSession.PaymentLabel(order), foreground, background, 10)
                    }
                }
            }
        };

        if (rejected && !string.IsNullOrWhiteSpace(order.PaymentRejectionNote))
        {
            stack.Children.Add(new Label
            {
                Text = order.PaymentRejectionNote,
                FontSize = 11.5,
                LineHeight = 1.35,
                TextColor = Theme.Danger
            });
        }

        if (BuyerSession.NeedsGcashPayment(order) && order.Id != null)
        {
            var payButton = new Button
            {
                Text = rejected ? "Send payment again" : "Pay with GCash",
                Style = (Style)Application.Current!.Resources["SmallButton"],
                HorizontalOptions = LayoutOptions.Fill
            };

            payButton.Clicked += async (_, _) =>
            {
                if (order.Id == null)
                {
                    return;
                }

                await Shell.Current.GoToAsync(
                    nameof(BuyerPaymentPage),
                    new Dictionary<string, object>
                    {
                        ["OrderId"] = order.Id
                    });
            };

            stack.Children.Add(payButton);
        }
        else if (awaiting)
        {
            stack.Children.Add(new Label
            {
                Text = "The seller is checking your GCash reference.",
                FontSize = 11.5,
                TextColor = Theme.InkMuted
            });
        }
        else if (!paid && !string.Equals(order.PaymentMethod, "Cash on Delivery", StringComparison.OrdinalIgnoreCase))
        {
            stack.Children.Add(new Label
            {
                Text = "This store has not added a GCash number yet — contact the seller.",
                FontSize = 11.5,
                TextColor = Theme.Warning
            });
        }

        return stack;
    }
}

// =============================================================================
// BUYER SAVED · favourites kept on device for this session
// =============================================================================

public class BuyerFavoritesPage : ContentPage
{
    private readonly VerticalStackLayout list;
    private readonly VerticalStackLayout emptyState;

    public BuyerFavoritesPage()
    {
        Title = "Saved";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        list = new VerticalStackLayout { Spacing = 10 };

        emptyState = new VerticalStackLayout
        {
            Spacing = 10,
            Padding = new Thickness(30, 40),
            IsVisible = false,
            Children =
            {
                BuyerChrome.Icon(AppIcons.Heart, AppIcons.Muted, 44),
                new Label
                {
                    Text = "Nothing saved yet",
                    FontSize = 16,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink,
                    HorizontalTextAlignment = TextAlignment.Center
                },
                new Label
                {
                    Text = "Tap the heart on any catch to keep it here for your next order.",
                    FontSize = 13,
                    LineHeight = 1.4,
                    TextColor = Theme.InkMuted,
                    HorizontalTextAlignment = TextAlignment.Center
                }
            }
        };

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 6, 18, 20),
                Spacing = 14,
                Children =
                {
                    list,
                    emptyState
                }
            }
        };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Saved", showBack: false), 0, 0);
        root.Add(scroll, 0, 1);
        root.Add(BuyerChrome.BottomBar("BuyerFavoritesPage"), 0, 2);

        Content = root;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Render();
    }

    private void Render()
    {
        list.Children.Clear();

        foreach (var product in BuyerSession.Favorites.ToList())
        {
            list.Children.Add(BuildRow(product));
        }

        emptyState.IsVisible = BuyerSession.Favorites.Count == 0;
    }

    private View BuildRow(BuyerProduct product)
    {
        var add = new Button
        {
            Text = "Add",
            Style = (Style)Application.Current!.Resources["SmallButton"],
            VerticalOptions = LayoutOptions.Center
        };
        add.Clicked += (_, _) =>
        {
            var line = BuyerSession.Cart.FirstOrDefault(l => l.Product.Id == product.Id);

            if (line != null)
            {
                line.Kg += 1;
            }
            else
            {
                BuyerSession.Cart.Add(new CartLine { Product = product, Kg = 1 });
            }

            add.Text = "Added";
        };

        var info = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                BuyerChrome.Micro(product.Category, Theme.Accent),
                new Label
                {
                    Text = product.ProductName,
                    FontSize = 15,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink,
                    LineBreakMode = LineBreakMode.TailTruncation
                },
                new Label
                {
                    Text = $"₱{product.PricePerKg:N2} / kg",
                    FontSize = 12.5,
                    TextColor = Theme.InkMuted
                }
            }
        };

        var remove = BuyerChrome.CircleButton(AppIcons.Close, AppIcons.Muted, Theme.SurfaceMuted, 28, (_, _) =>
        {
            BuyerSession.ToggleFavorite(product);
            Render();
        });

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };

        grid.Add(BuyerChrome.Photo(product, 66, 12), 0, 0);
        grid.Add(info, 1, 0);
        grid.Add(remove, 2, 0);
        grid.Add(add, 3, 0);

        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(10),
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = grid
        };
    }
}

// =============================================================================
// BUYER PROFILE
// =============================================================================

public class BuyerProfilePage : ContentPage
{
    private readonly Border avatarBorder;
    private readonly Label avatarInitials;
    private readonly Label nameLabel;
    private readonly Label emailLabel;

    public BuyerProfilePage()
    {
        Title = "Profile";
        Shell.SetNavBarIsVisible(this, false);
        BackgroundColor = Theme.Canvas;

        avatarInitials = new Label
        {
            Text = BuyerSession.Initials,
            FontSize = 22,
            FontFamily = "OpenSansSemibold",
            TextColor = Theme.Accent,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        avatarBorder = new Border
        {
            BackgroundColor = Theme.AccentSoft,
            StrokeThickness = 0,
            HeightRequest = 64,
            WidthRequest = 64,
            StrokeShape = new RoundRectangle { CornerRadius = 32 },
            Content = avatarInitials
        };

        nameLabel = BuyerChrome.Heading(BuyerSession.FullName, 20);

        emailLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(BuyerSession.Email) ? "FishGo buyer" : BuyerSession.Email,
            FontSize = 12.5,
            TextColor = Theme.InkMuted,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1
        };

        var identity = new VerticalStackLayout
        {
            Spacing = 3,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Start,
            Children =
            {
                nameLabel,
                emailLabel,
                BuyerChrome.Pill("BUYER ACCOUNT", Theme.Accent, Theme.AccentSoft, 10)
            }
        };

        // The avatar and the text used to be added to the same auto-positioned cell,
        // which painted the "G" and the hatch pattern on top of the name. Place each
        // child in its own column instead.
        var identityGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 14
        };

        identityGrid.Add(avatarBorder, 0, 0);
        identityGrid.Add(identity, 1, 0);

        var card = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(18),
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Content = identityGrid
        };

        // Whole card is the button into profile details / photo editing.
        var openDetails = new TapGestureRecognizer();
        openDetails.Tapped += async (_, _) => await Shell.Current.GoToAsync(nameof(BuyerProfileDetailsPage));
        card.GestureRecognizers.Add(openDetails);

        UpdateIdentity();

        var stats = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            }
        };

        stats.Add(StatTile("In cart", BuyerSession.Cart.Count.ToString(), AppIcons.Cart), 0, 0);
        stats.Add(StatTile("Saved", BuyerSession.Favorites.Count.ToString(), AppIcons.Heart), 1, 0);

        var links = new VerticalStackLayout
        {
            Spacing = 0,
            Children =
            {
                LinkRow(AppIcons.Orders, "My orders", "Track every seafood order", nameof(BuyerOrdersPage)),
                BuyerChrome.Hairline(),
                LinkRow(AppIcons.Heart, "Saved items", "Your shortlist of the day's catch", nameof(BuyerFavoritesPage)),
                BuyerChrome.Hairline(),
                LinkRow(AppIcons.Cart, "Your cart", "Review before checkout", nameof(BuyerCartPage))
            }
        };

        var linksCard = new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(6, 4),
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            Content = links
        };

        var signOut = new Button
        {
            Text = "Sign out",
            Style = (Style)Application.Current!.Resources["GhostButton"]
        };
        signOut.Clicked += async (_, _) =>
        {
            bool confirm = await DisplayAlertAsync(
                "Sign out", "Leave your FishGo buyer account?", "Sign out", "Stay");

            if (!confirm)
            {
                return;
            }

            BuyerSession.SignOut();
            await Shell.Current.GoToAsync("//auth");
        };

        var sw = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };

        var sellerLink = new Button
        {
            Text = "Sell on FishGo",
            Style = (Style)Application.Current!.Resources["QuietButton"]
        };
        sellerLink.Clicked += async (_, _) => await Shell.Current.GoToAsync("//auth");

        sw.Add(new Label
        {
            Text = "FishGo · v1.0",
            FontSize = 11.5,
            TextColor = Theme.InkMuted,
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);
        sw.Add(sellerLink, 1, 0);

        var scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(18, 6, 18, 20),
                Spacing = 14,
                Children =
                {
                    card,
                    stats,
                    linksCard,
                    signOut,
                    sw
                }
            }
        };

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };

        root.Add(BuyerChrome.TopBar("Profile", showBack: false), 0, 0);
        root.Add(scroll, 0, 1);
        root.Add(BuyerChrome.BottomBar("BuyerProfilePage"), 0, 2);

        Content = root;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        UpdateIdentity();
    }

    private void UpdateIdentity()
    {
        nameLabel.Text = BuyerSession.FullName;
        emailLabel.Text = string.IsNullOrWhiteSpace(BuyerSession.Email)
            ? "FishGo buyer"
            : BuyerSession.Email;

        avatarInitials.Text = BuyerSession.Initials;

        string? photo = BuyerSession.AbsoluteUrl(BuyerSession.ProfileImageUrl);

        if (photo != null && Uri.TryCreate(photo, UriKind.Absolute, out var photoUri))
        {
            avatarBorder.Content = new Image
            {
                Source = ImageSource.FromUri(photoUri),
                Aspect = Aspect.AspectFill
            };
        }
        else
        {
            avatarBorder.Content = avatarInitials;
        }
    }

    private static View StatTile(string label, string value, string icon)
    {
        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(14),
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            Content = new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    BuyerChrome.Icon(icon, AppIcons.Muted, 18),
                    new Label
                    {
                        Text = value,
                        FontSize = 22,
                        FontFamily = "OpenSansSemibold",
                        TextColor = Theme.Ink
                    },
                    new Label { Text = label, FontSize = 11.5, TextColor = Theme.InkMuted }
                }
            }
        };
    }

    private static View LinkRow(string icon, string title, string subtitle, string route)
    {
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 12,
            Padding = new Thickness(12, 12)
        };

        row.Add(new Border
        {
            BackgroundColor = Theme.SurfaceMuted,
            StrokeThickness = 0,
            HeightRequest = 38,
            WidthRequest = 38,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = BuyerChrome.Icon(icon, AppIcons.Navy, 18)
        }, 0, 0);

        row.Add(new VerticalStackLayout
        {
            Spacing = 1,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = title,
                    FontSize = 14.5,
                    FontFamily = "OpenSansSemibold",
                    TextColor = Theme.Ink
                },
                new Label { Text = subtitle, FontSize = 11.5, TextColor = Theme.InkMuted }
            }
        }, 1, 0);

        row.Add(BuyerChrome.Icon(AppIcons.ChevronRight, AppIcons.Muted, 16), 2, 0);

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Shell.Current.GoToAsync(route);
        row.GestureRecognizers.Add(tap);

        return row;
    }
}
