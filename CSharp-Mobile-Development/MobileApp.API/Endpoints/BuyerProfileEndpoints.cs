
using MobileApp.API.Data;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

/// <summary>
/// Buyer profile read/update plus profile picture upload. Mirrors the seller
/// endpoints so the app uses one pattern for both account types.
/// </summary>
public static class BuyerProfileEndpoints
{
    public static void MapBuyerProfileEndpoints(this WebApplication app)
    {
        // ==========================================
        // GET BUYER PROFILE
        // ==========================================

        app.MapGet("/api/buyers/{buyerId}/profile", async (
            string buyerId,
            MongoDbContext db) =>
        {
            if (!ObjectId.TryParse(buyerId, out _))
            {
                return Results.BadRequest(new { message = "Invalid buyer ID." });
            }

            var buyer = await db.Buyers
                .Find(b => b.Id == buyerId)
                .FirstOrDefaultAsync();

            if (buyer == null)
            {
                return Results.NotFound(new { message = "Buyer account not found." });
            }

            return Results.Ok(new
            {
                buyer.Id,
                buyer.FullName,
                buyer.Email,
                buyer.Phone,
                buyer.ProfileImageUrl,
                buyer.CreatedAt
            });
        });

        // ==========================================
        // UPDATE BUYER PROFILE
        // ==========================================

        app.MapPut("/api/buyers/{buyerId}/profile", async (
            string buyerId,
            BuyerProfileUpdateRequest request,
            MongoDbContext db) =>
        {
            if (!ObjectId.TryParse(buyerId, out _))
            {
                return Results.BadRequest(new { message = "Invalid buyer ID." });
            }

            if (string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.Phone))
            {
                return Results.BadRequest(new
                {
                    message = "Please provide your name and mobile number."
                });
            }

            var update = Builders<MobileApp.API.Models.Buyer>
                .Update
                .Set(b => b.FullName, request.FullName.Trim())
                .Set(b => b.Phone, request.Phone.Trim());

            var result = await db.Buyers.UpdateOneAsync(b => b.Id == buyerId, update);

            if (result.MatchedCount == 0)
            {
                return Results.NotFound(new { message = "Buyer account not found." });
            }

            var buyer = await db.Buyers
                .Find(b => b.Id == buyerId)
                .FirstOrDefaultAsync();

            return Results.Ok(new
            {
                message = "Profile updated.",
                buyer!.Id,
                buyer.FullName,
                buyer.Email,
                buyer.Phone,
                buyer.ProfileImageUrl,
                buyer.CreatedAt
            });
        });

        // ==========================================
        // UPLOAD BUYER PROFILE PICTURE
        // ==========================================

        app.MapPost("/api/buyers/{buyerId}/profile/image", async (
            string buyerId,
            IFormFile file,
            MongoDbContext db,
            IWebHostEnvironment environment) =>
        {
            if (!ObjectId.TryParse(buyerId, out _))
            {
                return Results.BadRequest(new { message = "Invalid buyer ID." });
            }

            if (file == null || file.Length == 0)
            {
                return Results.BadRequest(new { message = "Please select an image." });
            }

            const long maxFileSize = 5 * 1024 * 1024;

            if (file.Length > maxFileSize)
            {
                return Results.BadRequest(new { message = "Image size must not exceed 5 MB." });
            }

            string extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            string[] allowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

            if (!allowedExtensions.Contains(extension))
            {
                return Results.BadRequest(new
                {
                    message = "Only JPG, JPEG, PNG, and WEBP images are allowed."
                });
            }

            var buyer = await db.Buyers
                .Find(b => b.Id == buyerId)
                .FirstOrDefaultAsync();

            if (buyer == null)
            {
                return Results.NotFound(new { message = "Buyer account not found." });
            }

            string uploadsFolder = Path.Combine(
                environment.WebRootPath ?? Path.Combine(
                    environment.ContentRootPath, "wwwroot"),
                "buyer-images");

            Directory.CreateDirectory(uploadsFolder);

            string fileName = $"{buyerId}_{Guid.NewGuid():N}{extension}";
            string filePath = Path.Combine(uploadsFolder, fileName);

            try
            {
                await using (var stream = new FileStream(
                    filePath, FileMode.Create, FileAccess.Write))
                {
                    await file.CopyToAsync(stream);
                }

                string imageUrl = $"/buyer-images/{fileName}";

                var update = Builders<MobileApp.API.Models.Buyer>
                    .Update
                    .Set(b => b.ProfileImageUrl, imageUrl);

                await db.Buyers.UpdateOneAsync(b => b.Id == buyerId, update);

                // Remove the previous upload so the folder does not grow forever.
                if (!string.IsNullOrWhiteSpace(buyer.ProfileImageUrl))
                {
                    string oldFilePath = Path.Combine(
                        uploadsFolder,
                        Path.GetFileName(buyer.ProfileImageUrl));

                    if (File.Exists(oldFilePath))
                    {
                        File.Delete(oldFilePath);
                    }
                }

                return Results.Ok(new
                {
                    message = "Profile picture uploaded successfully.",
                    profileImageUrl = imageUrl
                });
            }
            catch
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }

                return Results.Problem("Unable to upload the profile picture.");
            }
        })
        .DisableAntiforgery();
    }
}

public record BuyerProfileUpdateRequest(
    string FullName,
    string Phone
);
