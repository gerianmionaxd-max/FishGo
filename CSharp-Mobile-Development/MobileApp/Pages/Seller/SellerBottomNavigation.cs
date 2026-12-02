using Microsoft.Maui.Controls;

namespace MobileApp.Pages.Seller;

/// <summary>Shared navigation bar used by every Seller section.</summary>
public sealed class SellerBottomNavigation : ContentView
{
    private readonly Grid navigationGrid;
    private string sellerId = string.Empty;
    private readonly string activeTab;

    public string SellerId
    {
        get => sellerId;
        set => sellerId = value ?? string.Empty;
    }

    public SellerBottomNavigation(string activeTab)
    {
        this.activeTab = activeTab;

        navigationGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            Padding = new Thickness(8, 8),
            BackgroundColor = Application.Current?.Resources.TryGetValue("CardBackground", out var bg) == true
                ? (Color)bg : Colors.White
        };

        AddItem("⌂", "Home", 0, "Home");
        AddItem("🐟", "Products", 1, "Products");
        AddItem("▤", "Orders", 2, "Orders");
        AddItem("●", "Profile", 3, "Profile");

        Content = new Border
        {
            StrokeThickness = 0,
            BackgroundColor = navigationGrid.BackgroundColor,
            Content = navigationGrid
        };
    }

    private void AddItem(string icon, string title, int column, string tab)
    {
        bool selected = string.Equals(activeTab, tab, StringComparison.OrdinalIgnoreCase);
        Color accent = GetColor("Secondary", Color.FromArgb("#087E8B"));
        Color normal = GetColor("MutedText", Color.FromArgb("#91A4AE"));

        var item = new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            Spacing = 2,
            Padding = new Thickness(2, 1)
        };

        item.Children.Add(new Label
        {
            Text = icon,
            FontSize = 22,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = selected ? accent : normal
        });

        item.Children.Add(new Label
        {
            Text = title,
            FontSize = 11,
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = selected ? accent : normal,
            FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None
        });

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await NavigateAsync(tab);
        item.GestureRecognizers.Add(tap);
        navigationGrid.Add(item, column, 0);
    }

    private async Task NavigateAsync(string tab)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await Shell.Current.CurrentPage.DisplayAlertAsync(
                "Seller Information Missing", "Please log in again.", "OK");
            return;
        }

        string route = tab switch
        {
            "Home" => nameof(SellerDashboardPage),
            "Products" => nameof(ProductListPage),
            "Orders" => nameof(SellerOrderPage),
            "Profile" => nameof(SellerProfilePage),
            _ => nameof(SellerDashboardPage)
        };

        await Shell.Current.GoToAsync(route, new Dictionary<string, object>
        {
            ["SellerId"] = SellerId
        });
    }

    private static Color GetColor(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color)
            return color;
        return fallback;
    }
}
