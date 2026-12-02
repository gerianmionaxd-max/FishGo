
using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerAnalyticsPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private string SellerId = string.Empty;
    private readonly SellerBottomNavigation bottomNavigation = new("Analytics");
    private bool isLoading;

    public SellerAnalyticsPage()
    {
        InitializeComponent();
        BottomNavigationHost.Content = bottomNavigation;
        SellerAvatarHost.Content = new SellerAvatarView();
    }

    // RECEIVE SELLER ID
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("SellerId", out var sellerId))
        {
            SellerId = sellerId?.ToString() ?? string.Empty;
            bottomNavigation.SellerId = SellerId;
            _ = ((SellerAvatarView)SellerAvatarHost.Content).LoadAsync(SellerId);
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await LoadAnalyticsAsync();
        });
    }

    // LOAD ANALYTICS FROM API
    private async Task LoadAnalyticsAsync()
    {
        if (isLoading)
            return;

        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Missing Information",
                "Seller information is missing. Please log in again.",
                "OK");

            return;
        }

        try
        {
            isLoading = true;

            ChartLoadingIndicator.IsVisible = true;
            ChartLoadingIndicator.IsRunning = true;

            var response = await httpClient.GetAsync(
                $"api/sellers/{SellerId}/analytics");

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Analytics Error",
                    "Unable to retrieve sales analytics.",
                    "OK");

                return;
            }

            var analytics = await response.Content
                .ReadFromJsonAsync<SellerAnalyticsResponse>();

            if (analytics == null)
            {
                await DisplayAlertAsync(
                    "Error",
                    "The server returned no analytics data.",
                    "OK");

                return;
            }

            DisplayAnalytics(analytics);
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Timeout",
                "The server took too long to respond.",
                "OK");
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to FishGo API. Make sure the API server is running.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync(
                "Error",
                ex.Message,
                "OK");
        }
        finally
        {
            isLoading = false;

            ChartLoadingIndicator.IsRunning = false;
            ChartLoadingIndicator.IsVisible = false;
        }
    }

    // DISPLAY ANALYTICS
    private void DisplayAnalytics(SellerAnalyticsResponse analytics)
    {
        // REVENUE
        TotalRevenueLabel.Text =
            $"₱{analytics.TotalRevenue:N2}";

        // ORDER SUMMARY
        TotalOrdersLabel.Text =
            analytics.TotalOrders.ToString();

        CompletedOrdersLabel.Text =
            analytics.CompletedOrders.ToString();

        PendingOrdersLabel.Text =
            analytics.PendingOrders.ToString();

        // PRODUCTS
        TotalProductsLabel.Text =
            analytics.TotalProducts.ToString();

        AvailableStockLabel.Text =
            $"{analytics.AvailableStockKg:N2} kg";

        // CHART
        DisplayDailySales(analytics.DailySales);

        // BEST SELLING PRODUCTS
        DisplayBestSellingProducts(
            analytics.BestSellingProducts);
    }

    // DISPLAY SEVEN-DAY SALES CHART
    private void DisplayDailySales(List<DailySalesItem>? dailySales)
    {
        DailySalesChart.Children.Clear();

        if (dailySales == null || dailySales.Count == 0)
        {
            DailySalesChart.Children.Add(new Label
            {
                Text = "No sales data available yet.",
                FontSize = 13,
                TextColor = Color.FromArgb("#8DA2A8"),
                HorizontalTextAlignment = TextAlignment.Center
            });

            return;
        }

        decimal maximumRevenue = dailySales.Max(x => x.Revenue);

        if (maximumRevenue <= 0)
            maximumRevenue = 1;

        foreach (var item in dailySales)
        {
            var dateLabel = new Label
            {
                Text = item.Date,
                FontSize = 11,
                TextColor = Color.FromArgb("#4F6B75"),
                VerticalOptions = LayoutOptions.Center,
                WidthRequest = 55
            };

            var progressBar = new ProgressBar
            {
                Progress = (double)(item.Revenue / maximumRevenue),
                ProgressColor = Color.FromArgb("#0E7C86"),
                BackgroundColor = Color.FromArgb("#EEF2F1"),
                VerticalOptions = LayoutOptions.Center
            };

            var revenueLabel = new Label
            {
                Text = $"₱{item.Revenue:N0}",
                FontSize = 11,
                FontAttributes = FontAttributes.Bold,
                TextColor = Color.FromArgb("#0C2E3C"),
                VerticalOptions = LayoutOptions.Center,
                HorizontalTextAlignment = TextAlignment.End,
                WidthRequest = 65
            };

            var chartRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = 55 },
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = 65 }
                },
                ColumnSpacing = 8,
                HeightRequest = 25
            };

            chartRow.Add(dateLabel);
            chartRow.Add(progressBar, 1);
            chartRow.Add(revenueLabel, 2);

            DailySalesChart.Children.Add(chartRow);
        }
    }

    // DISPLAY BEST SELLING PRODUCTS
    private void DisplayBestSellingProducts(
        List<BestSellingProductItem>? products)
    {
        BestSellingList.Children.Clear();

        if (products == null || products.Count == 0)
        {
            BestSellingList.Children.Add(new Label
            {
                Text = "No completed sales available yet.",
                FontSize = 13,
                TextColor = Color.FromArgb("#8DA2A8"),
                HorizontalTextAlignment = TextAlignment.Center
            });

            return;
        }

        int rank = 1;

        foreach (var product in products)
        {
            var rankLabel = new Label
            {
                Text = rank.ToString("00"),
                FontSize = 12,
                CharacterSpacing = 0.5,
                FontFamily = "OpenSansSemibold",
                TextColor = Color.FromArgb("#8DA2A8"),
                WidthRequest = 26,
                VerticalOptions = LayoutOptions.Center
            };

            var nameLabel = new Label
            {
                Text = product.ProductName,
                FontSize = 14,
                FontFamily = "OpenSansSemibold",
                TextColor = Color.FromArgb("#0C2E3C")
            };

            var quantityLabel = new Label
            {
                Text = $"{product.QuantitySoldKg:N2} kg sold",
                FontSize = 11,
                TextColor = Color.FromArgb("#8DA2A8")
            };

            var productInfo = new VerticalStackLayout
            {
                Spacing = 3,
                Children =
                {
                    nameLabel,
                    quantityLabel
                }
            };

            var revenueLabel = new Label
            {
                Text = $"₱{product.Revenue:N2}",
                FontSize = 13,
                FontFamily = "OpenSansSemibold",
                TextColor = Color.FromArgb("#0C2E3C"),
                VerticalOptions = LayoutOptions.Center,
                HorizontalTextAlignment = TextAlignment.End
            };

            var productRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition { Width = 26 },
                    new ColumnDefinition { Width = GridLength.Star },
                    new ColumnDefinition { Width = GridLength.Auto }
                },
                ColumnSpacing = 8
            };

            productRow.Add(rankLabel);
            productRow.Add(productInfo, 1);
            productRow.Add(revenueLabel, 2);

            BestSellingList.Children.Add(productRow);

            if (rank < products.Count)
            {
                BestSellingList.Children.Add(new BoxView
                {
                    HeightRequest = 1,
                    Color = Color.FromArgb("#EEF2F1")
                });
            }

            rank++;
        }
    }

    // REFRESH BUTTON
    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        await LoadAnalyticsAsync();
    }
}

// ==========================================
// ANALYTICS RESPONSE MODELS
// ==========================================

public class SellerAnalyticsResponse
{
    public decimal TotalRevenue { get; set; }

    public int TotalOrders { get; set; }

    public int CompletedOrders { get; set; }

    public int PendingOrders { get; set; }

    public int TotalProducts { get; set; }

    public decimal AvailableStockKg { get; set; }

    public List<DailySalesItem> DailySales { get; set; } = new();

    public List<BestSellingProductItem> BestSellingProducts { get; set; } = new();
}

public class DailySalesItem
{
    public string Date { get; set; } = string.Empty;

    public decimal Revenue { get; set; }
}

public class BestSellingProductItem
{
    public string ProductName { get; set; } = string.Empty;

    public decimal QuantitySoldKg { get; set; }

    public decimal Revenue { get; set; }
}
