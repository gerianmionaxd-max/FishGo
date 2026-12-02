
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MobileApp.API.Models;

public class Order
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    public string BuyerId { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    public string SellerId { get; set; } = string.Empty;

    public List<OrderItem> Items { get; set; } = new();

    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TotalAmount { get; set; }

    public string DeliveryAddress { get; set; } = string.Empty;
    public string Barangay { get; set; } = string.Empty;

    public string PaymentMethod { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = "Pending";

    // Pending, Confirmed, Preparing,
    // ReadyForDelivery, Completed, Rejected
    public string Status { get; set; } = "Pending";

    // Seller completion proof
    public string SellerMessage { get; set; } = string.Empty;
    public string? CompletionImageUrl { get; set; }
    public bool ProofSubmitted { get; set; } = false;
    public DateTime? ProofSubmittedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class OrderItem
{
    [BsonRepresentation(BsonType.ObjectId)]
    public string ProductId { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }

    public decimal PricePerKg { get; set; }
    public decimal QuantityKg { get; set; }
    public decimal Subtotal { get; set; }
}
