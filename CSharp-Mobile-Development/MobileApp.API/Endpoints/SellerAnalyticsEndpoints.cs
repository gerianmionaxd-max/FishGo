
using MobileApp.API.Data;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MobileApp.API.Endpoints;

public static class SellerAnalyticsEndpoints
{
    public static void MapSellerAnalyticsEndpoints(
        this WebApplication app)
    {
        app.MapGet(
            "/api/sellers/{sellerId}/analytics",
            async (string sellerId, MongoDbContext db) =>
            {
                if (!ObjectId.TryParse(sellerId, out _))
                {
                    return Results.BadRequest(new
                    {
                        message = "Invalid seller ID."
                    });
                }

                var orderFilter =
                    Builders<MobileApp.API.Models.Order>.Filter
                        .Eq(order => order.SellerId, sellerId);

                var productFilter =
                    Builders<MobileApp.API.Models.Product>.Filter
                        .Eq(product => product.SellerId, sellerId);

                var orders = await db.Orders
                    .Find(orderFilter)
                    .ToListAsync();

                var products = await db.Products
                    .Find(productFilter)
                    .ToListAsync();

                // ORDER SUMMARY
                int totalOrders = orders.Count;

                int completedOrders = orders.Count(order =>
                    order.Status.Equals(
                        "Completed",
                        StringComparison.OrdinalIgnoreCase));

                int pendingOrders = orders.Count(order =>
                    order.Status.Equals(
                        "Pending",
                        StringComparison.OrdinalIgnoreCase));

                // REVENUE FROM COMPLETED ORDERS ONLY
                decimal totalRevenue = orders
                    .Where(order => order.Status.Equals(
                        "Completed",
                        StringComparison.OrdinalIgnoreCase))
                    .Sum(order => order.Subtotal);

                // PRODUCT INVENTORY
                int totalProducts = products.Count;

                decimal availableStockKg = products
                    .Where(product => product.IsAvailable)
                    .Sum(product => product.StockKg);

                // LAST 7 DAYS SALES
                DateTime today = DateTime.UtcNow.Date;
                DateTime startDate = today.AddDays(-6);
                DateTime endDate = today.AddDays(1);

                var completed = orders
                    .Where(order =>
                        order.Status.Equals(
                            "Completed",
                            StringComparison.OrdinalIgnoreCase));

                var dailySales = Enumerable.Range(0, 7)
                    .Select(index =>
                    {
                        DateTime date = startDate.AddDays(index);

                        decimal revenue = completed
                            .Where(order =>
                                order.CreatedAt.Date == date)
                            .Sum(order => order.Subtotal);

                        return new
                        {
                            Date = date.ToString("MMM dd"),
                            Revenue = revenue
                        };
                    })
                    .ToList();

                // BEST-SELLING SEAFOOD
                var bestSellingProducts = completed
                    .SelectMany(order => order.Items)
                    .GroupBy(item => item.ProductName)
                    .Select(group => new
                    {
                        ProductName = group.Key,
                        QuantitySoldKg = group.Sum(
                            item => item.QuantityKg),
                        Revenue = group.Sum(
                            item => item.Subtotal)
                    })
                    .OrderByDescending(item => item.QuantitySoldKg)
                    .Take(5)
                    .ToList();

                return Results.Ok(new
                {
                    TotalRevenue = totalRevenue,
                    TotalOrders = totalOrders,
                    CompletedOrders = completedOrders,
                    PendingOrders = pendingOrders,
                    TotalProducts = totalProducts,
                    AvailableStockKg = availableStockKg,
                    DailySales = dailySales,
                    BestSellingProducts = bestSellingProducts
                });
            });
    }
}
