
using MobileApp.API.Data;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

public static class SellerProfileImageEndpoints
{
    public static void MapSellerProfileImageEndpoints(
        this WebApplication app)
    {
        // ==========================================
        // UPLOAD SELLER PROFILE IMAGE
        // ==========================================

        app.MapPost(
            "/api/sellers/{sellerId}/profile/image",
            async (
                string sellerId,
                IFormFile file,
                MongoDbContext db,
                IWebHostEnvironment environment) =>
            {
                if (!ObjectId.TryParse(sellerId, out _))
                {
                    return Results.BadRequest(new
                    {
                        message = "Invalid seller ID."
                    });
                }

                if (file == null || file.Length == 0)
                {
                    return Results.BadRequest(new
                    {
                        message = "Please select an image."
                    });
                }

                const long maxFileSize = 5 * 1024 * 1024;

                if (file.Length > maxFileSize)
                {
                    return Results.BadRequest(new
                    {
                        message = "Image size must not exceed 5 MB."
                    });
                }

                string extension =
                    Path.GetExtension(file.FileName).ToLowerInvariant();

                string[] allowedExtensions =
                {
                    ".jpg", ".jpeg", ".png", ".webp"
                };

                if (!allowedExtensions.Contains(extension))
                {
                    return Results.BadRequest(new
                    {
                        message = "Only JPG, JPEG, PNG, and WEBP images are allowed."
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

                string uploadsFolder = Path.Combine(
                    environment.WebRootPath ?? Path.Combine(
                        environment.ContentRootPath, "wwwroot"),
                    "profile-images");

                Directory.CreateDirectory(uploadsFolder);

                string fileName =
                    $"{sellerId}_{Guid.NewGuid():N}{extension}";

                string filePath = Path.Combine(
                    uploadsFolder,
                    fileName);

                try
                {
                    await using (var stream = new FileStream(
                        filePath,
                        FileMode.Create,
                        FileAccess.Write))
                    {
                        await file.CopyToAsync(stream);
                    }

                    string imageUrl =
                        $"/profile-images/{fileName}";

                    var update = Builders<MobileApp.API.Models.Seller>
                        .Update
                        .Set(s => s.ProfileImageUrl, imageUrl);

                    await db.Sellers.UpdateOneAsync(
                        s => s.Id == sellerId,
                        update);

                    // Remove previous uploaded profile image.
                    if (!string.IsNullOrWhiteSpace(
                        seller.ProfileImageUrl))
                    {
                        string oldFileName =
                            Path.GetFileName(seller.ProfileImageUrl);

                        string oldFilePath = Path.Combine(
                            uploadsFolder,
                            oldFileName);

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

                    return Results.Problem(
                        "Unable to upload the profile picture.");
                }
            })
            .DisableAntiforgery();
    }
}
