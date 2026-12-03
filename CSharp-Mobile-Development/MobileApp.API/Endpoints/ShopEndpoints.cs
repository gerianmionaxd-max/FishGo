
using MobileApp.API.Data;
using MobileApp.API.Models;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

/// <summary>
/// Public, read-only view of the shops a buyer can order from.
///
/// Deliberately exposes only what a storefront shows: shop name, picture, how
/// many items are listed and when the newest listing landed. Seller email,
/// phone, status and password hash never leave the database here.
/// </summary>
public static class ShopEndpoints
{
    public static void MapShopEndpoints(this WebApplication app)
    {
        app.MapGet("/api/shops", async (MongoDbContext db) =>
        {
            var sellers = await db.Sellers
                .Find(Builders<Seller>.Filter.Empty)
                .ToListAsync();

            var products = await db.Products
                .Find(Builders<Product>.Filter.Eq(p => p.IsAvailable, true) &
                      Builders<Product>.Filter.Gt(p => p.StockKg, 0))
                .ToListAsync();

            var shops = sellers
                .Select(seller =>
                {
                    var listed = products
                        .Where(p => p.SellerId == seller.Id)
                        .ToList();

                    return new
                    {
                        id = seller.Id,
                        businessName = string.IsNullOrWhiteSpace(seller.BusinessName)
                            ? "FishGo seller"
                            : seller.BusinessName,
                        profileImageUrl = seller.ProfileImageUrl,
                        productCount = listed.Count,
                        newestProductAt = listed.Count == 0
                            ? (DateTime?)null
                            : listed.Max(p => p.CreatedAt)
                    };
                })
                // "Available shops" = shops that actually have something to sell.
                .Where(shop => shop.productCount > 0)
                .OrderByDescending(shop => shop.newestProductAt)
                .ToList();

            return Results.Ok(shops);
        });
    }
}
