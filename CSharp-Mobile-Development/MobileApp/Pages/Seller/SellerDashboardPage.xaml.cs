
using System.Collections.Generic;
using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerDashboardPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    public string SellerId { get; private set; } = string.Empty;

    private readonly SellerBottomNavigation bottomNavigation = new("Home");

    private bool isLoadingOverview;

    public SellerDashboardPage()
    {
        InitializeComponent();
        BottomNavigationHost.Content = bottomNavigation;
    }

    // ==========================================
    // RECEIVE SELLER INFORMATION
    // ==========================================

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("SellerId", out var sellerId))
        {
            SellerId = sellerId?.ToString() ?? string.Empty;
            bottomNavigation.SellerId = SellerId;
        }

        if (query.TryGetValue("FullName", out var fullName))
            SellerNameLabel.Text = Greeting(fullName?.ToString());

        if (query.TryGetValue("BusinessName", out var businessName) &&
            !string.IsNullOrWhiteSpace(businessName?.ToString()))
            BusinessNameLabel.Text = businessName!.ToString()!;

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await LoadSellerProfileAsync();
            await LoadStoreOverviewAsync();
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadSellerProfileAsync();
        await LoadStoreOverviewAsync();
    }

    // ==========================================
    // GREETING + STORE NAME FROM THE SERVER
    //
    // The query dictionary is only populated on the navigation that follows
    // login, so the dashboard also reads its own profile: that keeps the
    // greeting and the store name correct after a refresh, a deep link or a
    // profile edit on another page.
    // ==========================================

    private static string Greeting(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "Welcome";

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        string first = parts.Length == 0 ? fullName.Trim() : parts[0];

        return $"Welcome, {first}";
    }

    private async Task LoadSellerProfileAsync()
    {
        if (string.IsNullOrWhiteSpace(SellerId))
            return;

        try
        {
            var response = await httpClient.GetAsync(
                $"api/sellers/{SellerId}/profile");

            if (!response.IsSuccessStatusCode)
                return;

            var profile = await response.Content
                .ReadFromJsonAsync<SellerProfileResponse>();

            if (profile == null)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                SellerNameLabel.Text = Greeting(profile.FullName);

                if (!string.IsNullOrWhiteSpace(profile.BusinessName))
                    BusinessNameLabel.Text = profile.BusinessName;
            });
        }
        catch (Exception ex)
        {
            // The greeting keeps whatever the navigation passed in.
            System.Diagnostics.Debug.WriteLine(
                $"Seller profile error: {ex.Message}");
        }
    }

    // ==========================================
    // LOAD STORE OVERVIEW FROM API
    // ==========================================

    private async Task LoadStoreOverviewAsync()
    {
        if (isLoadingOverview ||
            string.IsNullOrWhiteSpace(SellerId))
            return;

        try
        {
            isLoadingOverview = true;

            var response = await httpClient.GetAsync(
                $"api/sellers/{SellerId}/analytics");

            if (!response.IsSuccessStatusCode)
                return;

            var overview = await response.Content
                .ReadFromJsonAsync<StoreOverviewResponse>();

            if (overview == null)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                OverviewProductsLabel.Text =
                    overview.TotalProducts.ToString();

                OverviewOrdersLabel.Text =
                    overview.TotalOrders.ToString();

                OverviewSalesLabel.Text =
                    $"₱{overview.TotalRevenue:N2}";

                OverviewStockLabel.Text =
                    $"{overview.AvailableStockKg:N2} kg";
            });
        }
        catch (HttpRequestException)
        {
            // Keep the default values if the API is unavailable.
        }
        catch (TaskCanceledException)
        {
            // Keep the dashboard responsive if the request times out.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"Store overview error: {ex.Message}");
        }
        finally
        {
            isLoadingOverview = false;
        }
    }

    // ==========================================
    // PRODUCTS NAVIGATION
    // ==========================================

    private async void OnProductsClicked(
        object? sender,
        TappedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Seller Information Missing",
                "Please log in again.",
                "OK");

            return;
        }

        await Shell.Current.GoToAsync(
            nameof(ProductListPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId
            });
    }

    // ==========================================
    // ORDERS NAVIGATION
    // ==========================================

    private async void OnOrdersClicked(
        object? sender,
        TappedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Seller Information Missing",
                "Please log in again.",
                "OK");

            return;
        }

        await Shell.Current.GoToAsync(
            nameof(SellerOrderPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId
            });
    }

    // ==========================================
    // SALES ANALYTICS NAVIGATION
    // ==========================================

    private async void OnAnalyticsClicked(
        object? sender,
        TappedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Seller Information Missing",
                "Please log in again.",
                "OK");

            return;
        }

        await Shell.Current.GoToAsync(
            nameof(SellerAnalyticsPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId
            });
    }

    // ==========================================
    // PROFILE NAVIGATION
    // ==========================================

    
private async void OnProfileClicked(
    object? sender,
    TappedEventArgs e)
{
    if (string.IsNullOrWhiteSpace(SellerId))
    {
        await DisplayAlertAsync(
            "Seller Information Missing",
            "Please log in again.",
            "OK");

        return;
    }

    await Shell.Current.GoToAsync(
        nameof(SellerProfilePage),
        new Dictionary<string, object>
        {
            ["SellerId"] = SellerId
        });
}

}

// ==========================================
// STORE OVERVIEW RESPONSE
// ==========================================

public class SellerProfileResponse
{
    public string? Id { get; set; }

    public string? FullName { get; set; }

    public string? BusinessName { get; set; }

    public string? ProfileImageUrl { get; set; }
}

public class StoreOverviewResponse
{
    public decimal TotalRevenue { get; set; }

    public int TotalOrders { get; set; }

    public int TotalProducts { get; set; }

    public decimal AvailableStockKg { get; set; }
}
