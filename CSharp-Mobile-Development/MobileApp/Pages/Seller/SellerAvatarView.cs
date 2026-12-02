using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

/// <summary>Small reusable seller avatar loaded from the existing profile API.</summary>
public sealed class SellerAvatarView : ContentView
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(20)
    };

    private readonly Image avatarImage;
    private readonly Label initialsLabel;

    public SellerAvatarView()
    {
        initialsLabel = new Label
        {
            Text = "S",
            FontSize = 17,
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#0E7C86"),
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };

        avatarImage = new Image { Aspect = Aspect.AspectFill, IsVisible = false };
        Content = new Border
        {
            WidthRequest = 46,
            HeightRequest = 46,
            StrokeThickness = 0,
            BackgroundColor = Color.FromArgb("#E2F1F1"),
            Stroke = Color.FromArgb("#E4E9E7"),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 23 },
            Content = new Grid
            {
                Children = { avatarImage, initialsLabel }
            }
        };
    }

    public async Task LoadAsync(string sellerId)
    {
        if (string.IsNullOrWhiteSpace(sellerId)) return;

        try
        {
            var profile = await Http.GetFromJsonAsync<SellerAvatarResponse>(
                $"api/sellers/{sellerId}/profile");
            if (profile == null) return;

            initialsLabel.Text = GetInitials(profile.FullName);
            if (string.IsNullOrWhiteSpace(profile.ProfileImageUrl))
            {
                avatarImage.IsVisible = false;
                initialsLabel.IsVisible = true;
                return;
            }

            string url = profile.ProfileImageUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? profile.ProfileImageUrl
                : new Uri(Http.BaseAddress!, profile.ProfileImageUrl.TrimStart('/')).ToString();
            url += (url.Contains('?') ? "&" : "?") + "v=" + DateTime.UtcNow.Ticks;

            avatarImage.Source = ImageSource.FromUri(new Uri(url));
            avatarImage.IsVisible = true;
            initialsLabel.IsVisible = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Seller avatar load failed: {ex.Message}");
            avatarImage.IsVisible = false;
            initialsLabel.IsVisible = true;
        }
    }

    private static string GetInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "S";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1
            ? parts[0][0].ToString().ToUpperInvariant()
            : string.Concat(parts[0][0], parts[^1][0]).ToUpperInvariant();
    }

    private sealed class SellerAvatarResponse
    {
        public string? FullName { get; set; }
        public string? ProfileImageUrl { get; set; }
    }
}
