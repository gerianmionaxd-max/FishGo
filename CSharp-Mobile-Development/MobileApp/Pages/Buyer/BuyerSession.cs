
namespace MobileApp.Pages.Buyer;

/// <summary>
/// In-memory buyer state. Authentication is still the API's buyer id (no JWT in
/// this build), so this is deliberately simple and lives only for the session.
/// </summary>
public static class BuyerSession
{
    public static string BuyerId { get; set; } = "";
    public static string FullName { get; set; } = "Buyer";
    public static string Email { get; set; } = "";
    public static string Phone { get; set; } = "";
    public static string? ProfileImageUrl { get; set; }

    public static readonly List<CartLine> Cart = new();
    public static readonly List<BuyerProduct> Favorites = new();

    public static HttpClient Api { get; } = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:5120/"),
        Timeout = TimeSpan.FromSeconds(30)
    };

    public static decimal CartSubtotal => Cart.Sum(x => x.Product.PricePerKg * x.Kg);

    public static int CartCount => Cart.Count;

    public static string FirstName
    {
        get
        {
            string name = string.IsNullOrWhiteSpace(FullName) ? "there" : FullName.Trim();
            return name.Split(' ')[0];
        }
    }

    public static string Initials
    {
        get
        {
            var parts = (FullName ?? "").Trim()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0)
            {
                return "F";
            }

            return parts.Length == 1
                ? parts[0][..1].ToUpperInvariant()
                : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
        }
    }

    public static void SignOut()
    {
        BuyerId = "";
        FullName = "Buyer";
        Email = "";
        Phone = "";
        ProfileImageUrl = null;
        Cart.Clear();
        Favorites.Clear();
    }

    /// <summary>
    /// Turns a relative server path ("/buyer-images/x.jpg") into an absolute URL
    /// the Image control can load, leaving absolute URLs untouched.
    /// </summary>
    public static string? AbsoluteUrl(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        return new Uri(Api.BaseAddress!, path.TrimStart('/')).ToString();
    }

    /// <summary>True while the buyer still has to send GCash money.</summary>
    public static bool NeedsGcashPayment(BuyerOrder order)
    {
        if (order.PaymentMethod?.Contains("GCash", StringComparison.OrdinalIgnoreCase) != true)
        {
            return false;
        }

        string status = order.PaymentStatus ?? "Unpaid";

        return !string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase)
               && !string.Equals(status, "AwaitingVerification", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Buyer-facing wording for the payment state.</summary>
    public static string PaymentLabel(BuyerOrder order)
    {
        string status = order.PaymentStatus ?? "Unpaid";

        if (string.Equals(status, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            status = "Unpaid";
        }

        return status switch
        {
            "AwaitingVerification" => "Payment under review",
            "Paid" => "Paid",
            "Rejected" => "Payment rejected",
            _ => string.Equals(order.PaymentMethod, "Cash on Delivery", StringComparison.OrdinalIgnoreCase)
                ? "Cash on delivery"
                : "Payment due"
        };
    }

    public static bool IsFavorite(BuyerProduct product)
    {
        return Favorites.Any(f => f.Id == product.Id);
    }

    public static void ToggleFavorite(BuyerProduct product)
    {
        var existing = Favorites.FirstOrDefault(f => f.Id == product.Id);

        if (existing != null)
        {
            Favorites.Remove(existing);
        }
        else
        {
            Favorites.Add(product);
        }
    }
}

public class BuyerProduct
{
    public string? Id { get; set; }
    public string SellerId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Description { get; set; }
    public decimal PricePerKg { get; set; }
    public decimal StockKg { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>A storefront in the public shop directory (GET /api/shops).</summary>
public class Shop
{
    public string? Id { get; set; }
    public string BusinessName { get; set; } = "";
    public string? ProfileImageUrl { get; set; }
    public int ProductCount { get; set; }
    public DateTime? NewestProductAt { get; set; }

    public string Initials
    {
        get
        {
            var words = (BusinessName ?? "").Split(
                ' ', StringSplitOptions.RemoveEmptyEntries);

            if (words.Length == 0)
            {
                return "F";
            }

            return words.Length == 1
                ? words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant()
                : (words[0][..1] + words[1][..1]).ToUpperInvariant();
        }
    }
}

public class BuyerOrder
{
    public string? Id { get; set; }
    public string Status { get; set; } = "Pending";
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = "";

    // Unpaid | AwaitingVerification | Paid | Rejected (legacy: Pending)
    public string PaymentStatus { get; set; } = "Unpaid";
    public string? PaymentReference { get; set; }
    public string? PaymentProofUrl { get; set; }
    public string? PaymentRejectionNote { get; set; }
    public string? PayeeGCashNumber { get; set; }
    public string? PayeeGCashName { get; set; }

    public string Barangay { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<BuyerOrderItem> Items { get; set; } = new();
}

public class BuyerOrderItem
{
    public string ProductName { get; set; } = "";
    public decimal QuantityKg { get; set; }
    public decimal Subtotal { get; set; }
}

public class CartLine
{
    public BuyerProduct Product { get; set; } = new();
    public decimal Kg { get; set; } = 1;
}
