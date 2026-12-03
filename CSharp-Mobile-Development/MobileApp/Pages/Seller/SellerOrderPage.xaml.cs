
using System.Collections.ObjectModel;
using System.Net.Http.Json;

namespace MobileApp.Pages.Seller;

public partial class SellerOrderPage : ContentPage, IQueryAttributable
{
    private static readonly HttpClient httpClient = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    public ObservableCollection<OrderDisplayItem> Orders { get; }
        = new();

    private string SellerId = string.Empty;
    private readonly SellerBottomNavigation bottomNavigation = new("Orders");
    private string currentFilter = "All";

    public SellerOrderPage()
    {
        InitializeComponent();
        BottomNavigationHost.Content = bottomNavigation;
        SellerAvatarHost.Content = new SellerAvatarView();

        BindingContext = this;

        UpdateFilterButtonStyles();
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
            await LoadOrdersAsync();
        });
    }

    // Reload whenever the page is shown again, so a status changed on the
    // details page (confirm / decline / preparing / completed) is reflected in
    // the list immediately instead of after a manual filter tap.
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!string.IsNullOrWhiteSpace(SellerId))
            await LoadOrdersAsync();
    }

    // LOAD SELLER ORDERS
    private async Task LoadOrdersAsync()
    {
        if (string.IsNullOrWhiteSpace(SellerId))
        {
            await DisplayAlertAsync(
                "Error",
                "Seller information is missing.",
                "OK");

            return;
        }

        try
        {
            LoadingIndicator.IsVisible = true;
            LoadingIndicator.IsRunning = true;

            var response = await httpClient.GetAsync(
                $"api/orders/seller/{SellerId}");

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlertAsync(
                    "Error",
                    "Unable to retrieve orders from the server.",
                    "OK");

                return;
            }

            var orders = await response.Content
                .ReadFromJsonAsync<List<OrderResponse>>();

            Orders.Clear();

            if (orders != null)
            {
                foreach (var order in orders)
                {
                    Orders.Add(new OrderDisplayItem
                    {
                        Id = order.Id ?? string.Empty,

                        OrderNumber = $"Order #{ShortId(order.Id)}",

                        Status = order.Status ?? "Pending",

                        OrderDate = order.CreatedAt.ToLocalTime()
                            .ToString("MMM dd, yyyy - hh:mm tt"),

                        ItemsSummary = order.Items == null
                            ? "No products"
                            : string.Join(", ",
                                order.Items.Select(i => i.ProductName)),

                        QuantitySummary = order.Items == null
                            ? "0 kg"
                            : $"{order.Items.Sum(i => i.QuantityKg):0.##} kg",

                        Barangay = order.Barangay ?? "Not specified",

                        TotalAmountText = $"₱{order.TotalAmount:N2}",

                        TotalAmount = order.TotalAmount,

                        Items = order.Items ?? new List<OrderItemResponse>()
                    });
                }
            }

            ApplyFilter();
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
                "Cannot connect to FishGo API. Please check if the API server is running.",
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
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }

    // FILTER BUTTON CLICK
    private void OnFilterClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        currentFilter = button.CommandParameter?.ToString() ?? "All";

        ApplyFilter();

        UpdateFilterButtonStyles();
    }

    // APPLY FILTER
    private void ApplyFilter()
    {
        var filteredOrders = currentFilter == "All"
            ? Orders.ToList()
            : Orders.Where(o =>
                string.Equals(
                    o.Status,
                    currentFilter,
                    StringComparison.OrdinalIgnoreCase))
                .ToList();

        OrdersCollectionView.ItemsSource = filteredOrders;
    }

    // UPDATE FILTER BUTTON APPEARANCE
    private void UpdateFilterButtonStyles()
    {
        var buttons = new Dictionary<string, Button>
        {
            ["All"] = AllFilterButton,
            ["Pending"] = PendingFilterButton,
            ["Confirmed"] = ConfirmedFilterButton,
            ["Preparing"] = PreparingFilterButton,
            ["ReadyForDelivery"] = ReadyFilterButton,
            ["Completed"] = CompletedFilterButton
        };

        foreach (var item in buttons)
        {
            bool isSelected = item.Key == currentFilter;

            item.Value.BackgroundColor = isSelected
                ? Color.FromArgb("#073B5C")
                : Colors.White;

            item.Value.TextColor = isSelected
                ? Colors.White
                : Color.FromArgb("#526875");
        }
    }

    // REFRESH ORDERS
    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        await LoadOrdersAsync();
    }

    // VIEW ORDER DETAILS
    private async void OnViewOrderClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button ||
            button.CommandParameter is not OrderDisplayItem order)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(order.Id))
        {
            await DisplayAlertAsync(
                "Error",
                "Order ID is missing.",
                "OK");

            return;
        }

        await Shell.Current.GoToAsync(
            nameof(SellerOrderDetailsPage),
            new Dictionary<string, object>
            {
                ["SellerId"] = SellerId,
                ["OrderId"] = order.Id
            });
    }

    // SHORT ORDER ID
    private static string ShortId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return "N/A";

        return id.Length > 8
            ? id[..8].ToUpperInvariant()
            : id.ToUpperInvariant();
    }
}

// ORDER DISPLAY MODEL
public class OrderDisplayItem
{
    public string Id { get; set; } = string.Empty;

    public string OrderNumber { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending";

    public string OrderDate { get; set; } = string.Empty;

    public string ItemsSummary { get; set; } = string.Empty;

    public string QuantitySummary { get; set; } = string.Empty;

    public string Barangay { get; set; } = string.Empty;

    public string TotalAmountText { get; set; } = string.Empty;

    public decimal TotalAmount { get; set; }

    public List<OrderItemResponse> Items { get; set; } = new();

    public Color StatusBackground => Status switch
    {
        "Pending" => Color.FromArgb("#FFF3D6"),
        "Confirmed" => Color.FromArgb("#DCEEFF"),
        "Preparing" => Color.FromArgb("#E9E1FF"),
        "ReadyForDelivery" => Color.FromArgb("#D9F5EF"),
        "Completed" => Color.FromArgb("#DDF4E2"),
        "Rejected" => Color.FromArgb("#FFE0E0"),
        _ => Color.FromArgb("#EEEEEE")
    };

    public Color StatusTextColor => Status switch
    {
        "Pending" => Color.FromArgb("#A66A00"),
        "Confirmed" => Color.FromArgb("#1769AA"),
        "Preparing" => Color.FromArgb("#6842A6"),
        "ReadyForDelivery" => Color.FromArgb("#087E8B"),
        "Completed" => Color.FromArgb("#238443"),
        "Rejected" => Color.FromArgb("#B42318"),
        _ => Colors.Gray
    };
}

// API RESPONSE MODELS
public class OrderResponse
{
    public string? Id { get; set; }

    public string? BuyerId { get; set; }

    public string? SellerId { get; set; }

    public List<OrderItemResponse>? Items { get; set; }

    public decimal Subtotal { get; set; }

    public decimal DeliveryFee { get; set; }

    public decimal TotalAmount { get; set; }

    public string? DeliveryAddress { get; set; }

    public string? Barangay { get; set; }

    public string? PaymentMethod { get; set; }

    public string? PaymentStatus { get; set; }

    public string? Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public class OrderItemResponse
{
    public string? ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public decimal PricePerKg { get; set; }

    public decimal QuantityKg { get; set; }

    public decimal Subtotal { get; set; }
}
