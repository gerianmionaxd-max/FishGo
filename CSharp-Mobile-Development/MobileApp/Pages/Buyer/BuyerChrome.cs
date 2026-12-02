
using Microsoft.Maui.Controls.Shapes;
using MobileApp.Controls;

namespace MobileApp.Pages.Buyer;

/// <summary>
/// Shared building blocks for the buyer pages, which are composed in C#.
/// Keeping them here means the five screens share one visual language instead
/// of five slightly different sets of magic numbers.
/// </summary>
public static class BuyerChrome
{
    // ---------- Primitives ----------

    public static Image Icon(string icon, string tone, double size = 20)
    {
        return new Image
        {
            Source = AppIcons.Source(icon, tone),
            HeightRequest = size,
            WidthRequest = size,
            Aspect = Aspect.AspectFit,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center
        };
    }

    public static Label Micro(string text, Color? color = null)
    {
        return new Label
        {
            Text = text,
            FontSize = 10.5,
            CharacterSpacing = 1.4,
            FontFamily = "OpenSansSemibold",
            TextColor = color ?? Theme.InkMuted
        };
    }

    public static Label Heading(string text, double size = 21, Color? color = null)
    {
        return new Label
        {
            Text = text,
            FontSize = size,
            CharacterSpacing = -0.4,
            FontFamily = "OpenSansSemibold",
            TextColor = color ?? Theme.Ink
        };
    }

    /// <summary>Small rounded status/label chip.</summary>
    public static Border Pill(string text, Color foreground, Color background, double fontSize = 11)
    {
        return new Border
        {
            BackgroundColor = background,
            StrokeThickness = 0,
            Padding = new Thickness(9, 4),
            StrokeShape = new RoundRectangle { CornerRadius = 9 },
            HorizontalOptions = LayoutOptions.Start,
            Content = new Label
            {
                Text = text,
                FontSize = fontSize,
                FontFamily = "OpenSansSemibold",
                TextColor = foreground
            }
        };
    }

    /// <summary>Circular tappable button with an icon.</summary>
    public static Border CircleButton(string icon, string tone, Color background, double size = 36, EventHandler<TappedEventArgs>? tapped = null)
    {
        var border = new Border
        {
            BackgroundColor = background,
            StrokeThickness = 0,
            HeightRequest = size,
            WidthRequest = size,
            StrokeShape = new RoundRectangle { CornerRadius = size / 2 },
            Content = Icon(icon, tone, size * 0.45)
        };

        if (tapped != null)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += tapped;
            border.GestureRecognizers.Add(tap);
        }

        return border;
    }

    /// <summary>Input field: icon + input inside a bordered shell.</summary>
    public static Border Field(View input, string iconName, string tone = AppIcons.Muted, double corner = 14)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 9
        };

        grid.Add(Icon(iconName, tone, 18), 0, 0);
        grid.Add(input, 1, 0);

        switch (input)
        {
            case Entry entry:
                entry.BackgroundColor = Colors.Transparent;
                entry.TextColor = Theme.Ink;
                entry.PlaceholderColor = Theme.InkMuted;
                entry.FontSize = 14;
                entry.HeightRequest = 46;
                break;

            case Picker picker:
                picker.BackgroundColor = Colors.Transparent;
                picker.TextColor = Theme.Ink;
                picker.TitleColor = Theme.InkMuted;
                picker.FontSize = 14;
                picker.HeightRequest = 46;
                break;

            case Editor editor:
                editor.BackgroundColor = Colors.Transparent;
                editor.TextColor = Theme.Ink;
                editor.PlaceholderColor = Theme.InkMuted;
                editor.FontSize = 14;
                break;
        }

        return new Border
        {
            BackgroundColor = Theme.Surface,
            Stroke = Theme.Line,
            StrokeThickness = 1,
            Padding = new Thickness(12, 1),
            StrokeShape = new RoundRectangle { CornerRadius = corner },
            Content = grid
        };
    }

    /// <summary>Product photo (or a fish placeholder when the seller has no image).</summary>
    public static Border Photo(BuyerProduct product, double size, double radius = 14)
    {
        var frame = new Border
        {
            BackgroundColor = Theme.SurfaceMuted,
            StrokeThickness = 0,
            HeightRequest = size,
            WidthRequest = size,
            StrokeShape = new RoundRectangle { CornerRadius = radius },
            Content = Icon(AppIcons.Fish, AppIcons.Muted, size * 0.34)
        };

        if (!string.IsNullOrWhiteSpace(product.ImageUrl) &&
            Uri.TryCreate(product.ImageUrl, UriKind.Absolute, out var uri))
        {
            frame.Content = new Image
            {
                Source = ImageSource.FromUri(uri),
                Aspect = Aspect.AspectFill
            };

            // Rounded clipping on Android is handled by the Border itself.
        }

        return frame;
    }

    public static BoxView Hairline()
    {
        return new BoxView { HeightRequest = 1, Color = Theme.Line };
    }

    // ---------- Page furniture ----------

    /// <summary>
    /// Compact top bar for inner pages: back arrow, title, optional trailing view.
    /// </summary>
    public static Grid TopBar(string title, View? trailing = null, bool showBack = true, double topInset = 48)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 8,
            Padding = new Thickness(14, topInset, 16, 10)
        };

        if (showBack)
        {
            grid.Add(CircleButton(AppIcons.ChevronLeft, AppIcons.Navy, Theme.SurfaceMuted, 38,
                async (_, _) => await Shell.Current.GoToAsync("..")), 0, 0);
        }

        var titleLabel = Heading(title, 17);
        titleLabel.VerticalOptions = LayoutOptions.Center;
        titleLabel.Margin = new Thickness(4, 0, 0, 0);
        grid.Add(titleLabel, 1, 0);

        if (trailing != null)
        {
            grid.Add(trailing, 2, 0);
        }

        return grid;
    }

    /// <summary>Four-tab bar shared by every buyer screen.</summary>
    public static View BottomBar(string active)
    {
        var grid = new Grid
        {
            ColumnSpacing = 0,
            Padding = new Thickness(8, 6, 8, 10),
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            }
        };

        grid.Add(Tab(AppIcons.Home, "Home", "BuyerHomePage", active), 0, 0);
        grid.Add(Tab(AppIcons.Orders, "Orders", "BuyerOrdersPage", active), 1, 0);
        grid.Add(Tab(AppIcons.Heart, "Saved", "BuyerFavoritesPage", active), 2, 0);
        grid.Add(Tab(AppIcons.User, "Profile", "BuyerProfilePage", active), 3, 0);

        var root = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) }
        };

        root.Add(new BoxView
        {
            HeightRequest = 1,
            Color = Theme.Line,
            VerticalOptions = LayoutOptions.Start
        }, 0, 0);

        root.Add(grid, 0, 1);

        return new Border
        {
            BackgroundColor = Theme.Surface,
            StrokeThickness = 0,
            Content = root
        };
    }

    private static View Tab(string icon, string title, string route, string active)
    {
        bool selected = string.Equals(active, route, StringComparison.Ordinal);

        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Padding = new Thickness(0, 8, 0, 0),
            Children =
            {
                new BoxView
                {
                    HeightRequest = 2,
                    WidthRequest = 18,
                    CornerRadius = 1,
                    Color = selected ? Theme.Accent : Colors.Transparent,
                    HorizontalOptions = LayoutOptions.Center,
                    Margin = new Thickness(0, -8, 0, 4)
                },
                Icon(icon, selected ? AppIcons.Teal : AppIcons.Muted, 22),
                new Label
                {
                    Text = title,
                    FontSize = 10.5,
                    FontFamily = selected ? "OpenSansSemibold" : "OpenSansRegular",
                    HorizontalTextAlignment = TextAlignment.Center,
                    TextColor = selected ? Theme.Accent : Theme.InkMuted
                }
            }
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await NavigateAsync(route);
        stack.GestureRecognizers.Add(tap);

        return stack;
    }

    private static async Task NavigateAsync(string route)
    {
        if (string.Equals(Shell.Current.CurrentPage?.GetType().Name, route, StringComparison.Ordinal))
        {
            return;
        }

        await Shell.Current.GoToAsync(route);
    }

    // ---------- Cart badge ----------

    public static View CartButton()
    {
        var badge = new Border
        {
            BackgroundColor = Theme.Sand,
            StrokeThickness = 0,
            Padding = new Thickness(5, 1),
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            IsVisible = BuyerSession.CartCount > 0,
            Content = new Label
            {
                Text = BuyerSession.CartCount.ToString(),
                FontSize = 9.5,
                FontFamily = "OpenSansSemibold",
                TextColor = Colors.White
            }
        };

        var grid = new Grid
        {
            HeightRequest = 40,
            WidthRequest = 40,
            Children =
            {
                new Border
                {
                    BackgroundColor = Color.FromArgb("#1B4A61"),
                    StrokeThickness = 0,
                    StrokeShape = new RoundRectangle { CornerRadius = 20 },
                    Content = Icon(AppIcons.Cart, AppIcons.White, 19)
                },
                badge
            }
        };

        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Shell.Current.GoToAsync(nameof(BuyerCartPage));
        grid.GestureRecognizers.Add(tap);

        return grid;
    }
}
