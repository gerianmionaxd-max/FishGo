
using System.Collections.ObjectModel;
using System.Net.Http.Json;
using System.Text.Json;

namespace MobileApp.Pages.Seller;

public partial class ProductListPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    private string SellerId = string.Empty;
    private readonly SellerBottomNavigation bottomNavigation = new("Products");

    private readonly ObservableCollection<ProductItem> products = new();

    public ProductListPage()
    {
        InitializeComponent();
        BottomNavigationHost.Content = bottomNavigation;

        ProductsCollection.ItemsSource = products;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("SellerId", out var sellerId))
        {
            SellerId = sellerId?.ToString() ?? string.Empty;
            bottomNavigation.SellerId = SellerId;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await LoadProductsAsync();
    }

    private async Task LoadProductsAsync()
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Seller Information Missing",
                "Please log in again to access your products.",
                "OK");

            return;
        }

        try
        {
            var response = await httpClient.GetAsync(
                $"api/products/seller/{SellerId}");

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Error",
                    "Unable to load your seafood products.",
                    "OK");

                return;
            }

            var result = await response.Content
                .ReadFromJsonAsync<List<ProductItem>>();

            products.Clear();

            if (result != null)
            {
                foreach (var product in result)
                {
                    products.Add(product);
                }
            }

            ProductCountLabel.Text =
                $"{products.Count} product(s)";
        }
        catch (HttpRequestException)
        {
            await DisplayAlertAsync(
                "Connection Error",
                "Cannot connect to the FishGo API. Please check that the server is running.",
                "OK");
        }
        catch (TaskCanceledException)
        {
            await DisplayAlertAsync(
                "Request Timeout",
                "The server took too long to respond.",
                "OK");
        }
        catch (JsonException)
        {
            await DisplayAlertAsync(
                "Data Error",
                "The product information could not be read.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }

    private async void OnAddProductClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Error",
                "Seller information is missing. Please log in again.",
                "OK");
            return;
        }

        await Shell.Current.GoToAsync(
            nameof(AddProductPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId
            });
    }

    private async void OnEditProductClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button ||
            button.BindingContext is not ProductItem product)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(product.Id) ||
            string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Error",
                "Product or seller information is missing.",
                "OK");
            return;
        }

        await Shell.Current.GoToAsync(
            nameof(EditProductPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId,
                ["ProductId"] = product.Id,
                ["ProductName"] = product.ProductName,
                ["Category"] = product.Category,
                ["Description"] = product.Description,
                ["PricePerKg"] = product.PricePerKg,
                ["StockKg"] = product.StockKg,
                ["ImageUrl"] = product.ImageUrl ?? ""
            });
    }
}

public class ProductItem
{
    public string? Id { get; set; }

    public string SellerId { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public decimal PricePerKg { get; set; }

    public decimal StockKg { get; set; }

    public string? ImageUrl { get; set; }

    public bool IsAvailable { get; set; }

    public string PriceDisplay => $"₱{PricePerKg:N2} / kg";

    public string StockDisplay => $"Stock: {StockKg:N2} kg";

    public string AvailabilityDisplay =>
        IsAvailable ? "AVAILABLE" : "UNAVAILABLE";
}
