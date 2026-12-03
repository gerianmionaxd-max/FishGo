
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace MobileApp.API.Models;

public class Seller
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string BusinessName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    // SELLER PROFILE PICTURE
    public string? ProfileImageUrl { get; set; }

    // Where buyers send GCash payments for this store's orders.
    public string? GCashNumber { get; set; }
    public string? GCashName { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string Status { get; set; } = "Pending";
}
