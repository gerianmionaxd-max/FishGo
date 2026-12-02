using Microsoft.Maui.Controls.Shapes;
using MobileApp.Controls;

namespace MobileApp.Pages.Seller;

/// <summary>
/// Shared tab bar for every Seller section.
///
/// Deliberately quiet: a white bar, one hairline, real SVG icons and a small
/// teal rule marking the active tab. The previous version drew the tabs with
/// text glyphs (⌂ 🐟 ▤ ●) which rendered inconsistently across devices.
/// </summary>
public sealed class SellerBottomNavigation : ContentView
{
    private readonly string activeTab;

    public string SellerId { get; set; } = string.Empty;

    public SellerBottomNavigation(string activeTab)
    {
        this.activeTab = activeTab ?? "Home";

        var grid = new Grid
        {
            ColumnSpacing = 0,
            Padding = new Thickness(10, 0, 10, 8),
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            }
        };

        grid.Add(BuildTab(AppIcons.Home, "Home", 0), 0, 0);
        grid.Add(BuildTab(AppIcons.Fish, "Products", 1), 1, 0);
        grid.Add(BuildTab(AppIcons.Orders, "Orders", 2), 2, 0);
        grid.Add(BuildTab(AppIcons.User, "Profile", 3), 3, 0);

        var hairline = new BoxView
        {
            HeightRequest = 1,
            Color = Theme.Line,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Start
        };

        var root = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) } };
        root.Add(hairline, 0, 0);
        root.Add(grid, 0, 1);

        Content = new Border
        {
            StrokeThickness = 0,
            Stroke = Colors.Transparent,
            BackgroundColor = Theme.Surface,
            Padding = new Thickness(0),
            Content = root
        };
    }

    private View BuildTab(string icon, string title, int column)
    {
        bool selected = string.Equals(activeTab, title, StringComparison.OrdinalIgnoreCase);

        var stack = new VerticalStackLayout
        {
            Spacing = 5,
            Padding = new Thickness(0, 9, 0, 0),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center
        };

        // Active marker: a short rule sitting just under the hairline.
        stack.Children.Add(new BoxView
        {
            HeightRequest = 2,
            WidthRequest = 20,
            CornerRadius = 1,
            Color = selected ? Theme.Accent : Colors.Transparent,
            HorizontalOptions = LayoutOptions.Center,
            Margin = new Thickness(0, -9, 0, 4)
        });

        stack.Children.Add(new Image
        {
            Source = AppIcons.Source(icon, selected ? AppIcons.Teal : AppIcons.Muted),
            HeightRequest = 23,
            WidthRequest = 23,
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center
        });

        stack.Children.Add(new Label
        {
            Text = title,
            FontSize = 11,
            CharacterSpacing = 0.2,
            FontFamily = selected ? "OpenSansSemibold" : "OpenSansRegular",
            HorizontalTextAlignment = TextAlignment.Center,
            TextColor = selected ? Theme.Accent : Theme.InkMuted
        });

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await NavigateAsync(title);
        stack.GestureRecognizers.Add(tap);

        return stack;
    }

    private async Task NavigateAsync(string tab)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await Shell.Current.CurrentPage.DisplayAlertAsync(
                "Seller information missing", "Please sign in again.", "OK");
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
}
