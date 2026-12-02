
using MobileApp.API.Data;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

public static class SellerProfileEndpoints
{
    public static void MapSellerProfileEndpoints(
        this WebApplication app)
    {
        // ==========================================
        // GET SELLER PROFILE
        // ==========================================

        app.MapGet("/api/sellers/{sellerId}/profile", async (
            string sellerId,
            MongoDbContext db) =>
        {
            if (!ObjectId.TryParse(sellerId, out _))
            {
                return Results.BadRequest(new
                {
                    message = "Invalid seller ID."
                });
            }

            var seller = await db.Sellers
                .Find(s => s.Id == sellerId)
                .FirstOrDefaultAsync();

            if (seller == null)
            {
                return Results.NotFound(new
                {
                    message = "Seller account not found."
                });
            }

           return Results.Ok(new
{
    seller.Id,
    seller.FullName,
    seller.BusinessName,
    seller.Email,
    seller.Phone,
    seller.Status,
    seller.CreatedAt,
    seller.ProfileImageUrl
});
        });

        // ==========================================
        // UPDATE SELLER PROFILE
        // ==========================================

        app.MapPut("/api/sellers/{sellerId}/profile", async (
            string sellerId,
            SellerProfileUpdateRequest request,
            MongoDbContext db) =>
        {
            if (!ObjectId.TryParse(sellerId, out _))
            {
                return Results.BadRequest(new
                {
                    message = "Invalid seller ID."
                });
            }

            if (string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.BusinessName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Phone))
            {
                return Results.BadRequest(new
                {
                    message = "Please complete all profile fields."
                });
            }

            string email = request.Email.Trim().ToLowerInvariant();

            if (!email.Contains('@') || !email.Contains('.'))
            {
                return Results.BadRequest(new
                {
                    message = "Please enter a valid email address."
                });
            }

            var seller = await db.Sellers
                .Find(s => s.Id == sellerId)
                .FirstOrDefaultAsync();

            if (seller == null)
            {
                return Results.NotFound(new
                {
                    message = "Seller account not found."
                });
            }

            var existingEmail = await db.Sellers
                .Find(s =>
                    s.Email == email &&
                    s.Id != sellerId)
                .FirstOrDefaultAsync();

            if (existingEmail != null)
            {
                return Results.Conflict(new
                {
                    message = "This email address is already used by another account."
                });
            }

            var update = Builders<MobileApp.API.Models.Seller>.Update
                .Set(s => s.FullName, request.FullName.Trim())
                .Set(s => s.BusinessName, request.BusinessName.Trim())
                .Set(s => s.Email, email)
                .Set(s => s.Phone, request.Phone.Trim());

            var updatedSeller = await db.Sellers.FindOneAndUpdateAsync(
                s => s.Id == sellerId,
                update,
                new FindOneAndUpdateOptions<MobileApp.API.Models.Seller>
                {
                    ReturnDocument = ReturnDocument.After
                });

           return Results.Ok(new
{
    message = "Profile updated successfully.",
    updatedSeller.Id,
    updatedSeller.FullName,
    updatedSeller.BusinessName,
    updatedSeller.Email,
    updatedSeller.Phone,
    updatedSeller.Status,
    updatedSeller.CreatedAt,
    updatedSeller.ProfileImageUrl
});
        });
    }
}

public record SellerProfileUpdateRequest(
    string FullName,
    string BusinessName,
    string Email,
    string Phone
);
