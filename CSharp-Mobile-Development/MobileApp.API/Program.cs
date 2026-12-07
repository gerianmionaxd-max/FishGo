using Microsoft.Extensions.DependencyInjection;
using MobileApp.API.Endpoints;
using MobileApp.API.Data;
using MobileApp.API.Models;
using MongoDB.Bson;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// SERVICES CONFIGURATION
// ==========================================

builder.Services.AddOpenApi();

builder.Services.AddSingleton<MongoDbContext>();

builder.Services.AddHealthChecks()
    .AddCheck<MongoDbHealthCheck>("mongodb");

var app = builder.Build();

// ==========================================
// DATABASE AVAILABILITY
//
// The driver connects lazily, so a running API proves nothing about MongoDB.
// Report the real state at startup, and answer "database is down" with a 503 and
// a readable message instead of a 500 after a 30 second hang.
// ==========================================

app.Lifetime.ApplicationStarted.Register(() =>
{
    string connectionString =
        app.Configuration["MongoDB:ConnectionString"] ?? "(not configured)";

    _ = Task.Run(async () =>
    {
        // Declared outside the try so the catch block can report how long it waited.
        TimeSpan waited = TimeSpan.Zero;

        try
        {
            var context = app.Services.GetRequiredService<MongoDbContext>();

            waited = context.ServerSelectionTimeout;

            // Give the client its own window plus a couple of seconds, so a slow
            // Atlas handshake is reported as slow rather than as unreachable.
            using var timeout = new CancellationTokenSource(
                waited + TimeSpan.FromSeconds(2));

            await context.Database.RunCommandAsync<BsonDocument>(
                new BsonDocument("ping", 1),
                cancellationToken: timeout.Token);

            app.Logger.LogInformation(
                "MongoDB reachable at {ConnectionString}.", connectionString);
        }
        catch (Exception ex)
        {
            string hint = connectionString.StartsWith(
                "mongodb+srv", StringComparison.OrdinalIgnoreCase)
                    ? "Atlas: add this machine's IP under Network Access " +
                      "(allow 0.0.0.0/0 while developing), make sure the cluster is " +
                      "not paused, and check the database user's password."
                    : "Start mongod, or point MongoDB__ConnectionString at a " +
                      "reachable server.";

            app.Logger.LogError(
                ex,
                "MongoDB is NOT reachable at {ConnectionString} after {Timeout}. " +
                "Sign-in and every data request will fail until this is fixed. {Hint}",
                connectionString,
                waited,
                hint);
        }
    });
});

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (
        ex is TimeoutException ||
        ex is MongoConnectionException ||
        ex.InnerException is MongoConnectionException)
    {
        string connectionString =
            context.RequestServices.GetRequiredService<IConfiguration>()
                ["MongoDB:ConnectionString"] ?? "(not configured)";

        app.Logger.LogError(ex, "Database unreachable while handling {Path}.",
            context.Request.Path);

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/json";

        await context.Response.WriteAsJsonAsync(new
        {
            message =
                $"FishGo cannot reach its database at {connectionString}. " +
                "Start MongoDB (mongod / the MongoDB service) and try again."
        });
    }
});

// ==========================================
// MIDDLEWARE
// ==========================================

app.UseStaticFiles();

app.MapHealthChecks("/health");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// HTTPS redirection intentionally omitted
// for local Android HTTP testing.


// ==========================================
// WEATHER FORECAST
// ==========================================

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild",
    "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast(
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();

    return forecast;
})
.WithName("GetWeatherForecast");


// ==========================================
// MONGODB CONNECTION TEST
// ==========================================

app.MapPost("/api/connection-test", async (MongoDbContext db) =>
{
    Console.WriteLine("Starting MongoDB connection test...");

    var test = new ConnectionTest
    {
        Message = "MongoDB write and read test successful!",
        CreatedAt = DateTime.UtcNow
    };

    await db.ConnectionTests.InsertOneAsync(test);

    var savedTest = await db.ConnectionTests
        .Find(x => x.Id == test.Id)
        .FirstOrDefaultAsync();

    Console.WriteLine("MongoDB connection test successful!");

    return Results.Ok(savedTest);
});


// ==========================================
// BUYER AUTHENTICATION AND MARKETPLACE
// ==========================================
app.MapPost("/api/buyers/register", async (BuyerRegisterRequest request, MongoDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrWhiteSpace(request.Phone) || string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest(new { message = "Please complete all required fields." });
    var email = request.Email.Trim().ToLowerInvariant();
    if (!email.Contains('@') || request.Password.Length < 8)
        return Results.BadRequest(new { message = "Enter a valid email and a password of at least 8 characters." });
    if (await db.Buyers.Find(x => x.Email == email).FirstOrDefaultAsync() != null)
        return Results.Conflict(new { message = "This email is already registered." });
    var buyer = new Buyer { FullName=request.FullName.Trim(), Email=email, Phone=request.Phone.Trim(),
        PasswordHash=BCrypt.Net.BCrypt.HashPassword(request.Password), CreatedAt=DateTime.UtcNow };
    await db.Buyers.InsertOneAsync(buyer);
    return Results.Created($"/api/buyers/{buyer.Id}", new { buyer.Id, buyer.FullName, buyer.Email, buyer.Phone });
});
app.MapPost("/api/buyers/login", async (BuyerLoginRequest request, MongoDbContext db) =>
{
    var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
    var buyer = await db.Buyers.Find(x => x.Email == email).FirstOrDefaultAsync();
    if (buyer == null || !VerifyPassword(request.Password, buyer.PasswordHash))
        return Results.Unauthorized();
    return Results.Ok(new { buyer.Id, buyer.FullName, buyer.Email, buyer.Phone, buyer.ProfileImageUrl });
});
app.MapGet("/api/products", async (string? search, string? category, MongoDbContext db) =>
{
    var filter = Builders<Product>.Filter.Eq(x => x.IsAvailable, true) & Builders<Product>.Filter.Gt(x => x.StockKg, 0);
    if (!string.IsNullOrWhiteSpace(search)) filter &= Builders<Product>.Filter.Regex(x => x.ProductName, new MongoDB.Bson.BsonRegularExpression(search, "i"));
    if (!string.IsNullOrWhiteSpace(category) && category != "All") filter &= Builders<Product>.Filter.Eq(x => x.Category, category);
    var products = await db.Products.Find(filter).SortByDescending(x => x.CreatedAt).ToListAsync();
    return Results.Ok(products);
});
app.MapGet("/api/buyers/{buyerId}/orders", async (string buyerId, MongoDbContext db) =>
{
    if (!ObjectId.TryParse(buyerId, out _)) return Results.BadRequest();
    var orders = await db.Orders.Find(x => x.BuyerId == buyerId).SortByDescending(x => x.CreatedAt).ToListAsync();
    return Results.Ok(orders);
});

// ==========================================
// SELLER LOGIN
// ==========================================

app.MapPost("/api/sellers/login", async (
    SellerLoginRequest request,
    MongoDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new
        {
            message = "Please enter your email and password."
        });
    }

    var email = request.Email.Trim().ToLowerInvariant();

    var seller = await db.Sellers
        .Find(s => s.Email == email)
        .FirstOrDefaultAsync();

    if (seller == null)
        return Results.Unauthorized();

    bool passwordIsValid = VerifyPassword(
        request.Password,
        seller.PasswordHash);

    if (!passwordIsValid)
        return Results.Unauthorized();

    if (!string.Equals(
        seller.Status,
        "Active",
        StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(
            new { message = "Your seller account is not active." },
            statusCode: StatusCodes.Status403Forbidden);
    }

    return Results.Ok(new
    {
        message = "Login successful.",
        seller.Id,
        seller.FullName,
        seller.BusinessName,
        seller.Email,
        seller.Status
    });
});


// ==========================================
// SELLER REGISTRATION
// ==========================================

app.MapPost("/api/sellers/register", async (
    SellerRegisterRequest request,
    MongoDbContext db) =>
{
    Console.WriteLine();
    Console.WriteLine("========================================");
    Console.WriteLine("FISHGO SELLER REGISTRATION REQUEST");
    Console.WriteLine("========================================");

    try
    {
        Console.WriteLine($"Received email: {request.Email}");

        if (string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.BusinessName) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Phone) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new
            {
                message = "Please complete all required fields."
            });
        }

        var email = request.Email.Trim().ToLowerInvariant();

        if (!email.Contains('@') || !email.Contains('.'))
        {
            return Results.BadRequest(new
            {
                message = "Please provide a valid email address."
            });
        }

        if (request.Password.Length < 8)
        {
            return Results.BadRequest(new
            {
                message = "Password must contain at least 8 characters."
            });
        }

        var existingSeller = await db.Sellers
            .Find(s => s.Email == email)
            .FirstOrDefaultAsync();

        if (existingSeller != null)
        {
            return Results.Conflict(new
            {
                message = "This email address is already registered."
            });
        }

        var seller = new Seller
        {
            FullName = request.FullName.Trim(),
            BusinessName = request.BusinessName.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            CreatedAt = DateTime.UtcNow,
            Status = "Active"
        };

        await db.Sellers.InsertOneAsync(seller);

        Console.WriteLine("SUCCESS: Seller account saved!");
        Console.WriteLine($"Seller ID: {seller.Id}");

        return Results.Created(
            $"/api/sellers/{seller.Id}",
            new
            {
                message = "Seller registration successful.",
                seller.Id,
                seller.FullName,
                seller.BusinessName,
                seller.Email,
                seller.Phone,
                seller.Status,
                seller.CreatedAt
            });
    }
    catch (Exception ex)
    {
        Console.WriteLine("SELLER REGISTRATION ERROR:");
        Console.WriteLine(ex.ToString());

        return Results.Problem(
            title: "Seller registration failed.",
            detail: "An error occurred while processing registration.",
            statusCode: 500);
    }
});


// ==========================================
// UPLOAD PRODUCT IMAGE
// ==========================================

app.MapPost("/api/products/upload-image", async (
    HttpRequest request) =>
{
    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new
        {
            message = "Please upload an image file."
        });
    }

    var form = await request.ReadFormAsync();
    var file = form.Files.GetFile("file");

    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new
        {
            message = "No image was selected."
        });
    }

    if (file.Length > 5 * 1024 * 1024)
    {
        return Results.BadRequest(new
        {
            message = "Image size must not exceed 5 MB."
        });
    }

    var allowedExtensions = new[]
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    var extension = Path.GetExtension(file.FileName)
        .ToLowerInvariant();

    if (!allowedExtensions.Contains(extension) ||
        !file.ContentType.StartsWith(
            "image/",
            StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = "Only JPG, PNG, and WEBP images are allowed."
        });
    }

    try
    {
        var imageDirectory = Path.Combine(
            app.Environment.ContentRootPath,
            "wwwroot",
            "product-images");

        Directory.CreateDirectory(imageDirectory);

        var fileName = $"{Guid.NewGuid()}{extension}";

        var filePath = Path.Combine(imageDirectory, fileName);

        using (var stream = new FileStream(
            filePath,
            FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var imageUrl =
            $"{request.Scheme}://{request.Host}/product-images/{fileName}";

        Console.WriteLine("PRODUCT IMAGE UPLOADED:");
        Console.WriteLine(imageUrl);

        return Results.Ok(new
        {
            message = "Image uploaded successfully.",
            imageUrl = imageUrl
        });
    }
    catch (Exception ex)
    {
        Console.WriteLine("IMAGE UPLOAD ERROR:");
        Console.WriteLine(ex);

        return Results.Problem(
            title: "Image upload failed.",
            statusCode: 500);
    }
});


// ==========================================
// ADD PRODUCT
// ==========================================

app.MapPost("/api/products", async (
    ProductCreateRequest request,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(request.SellerId, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid seller ID."
        });
    }

    if (string.IsNullOrWhiteSpace(request.ProductName) ||
        string.IsNullOrWhiteSpace(request.Category))
    {
        return Results.BadRequest(new
        {
            message = "Product name and category are required."
        });
    }

    if (request.PricePerKg <= 0 || request.StockKg < 0)
    {
        return Results.BadRequest(new
        {
            message = "Price must be greater than zero and stock cannot be negative."
        });
    }

    var product = new Product
    {
        SellerId = request.SellerId,
        ProductName = request.ProductName.Trim(),
        Category = request.Category.Trim(),
        Description = request.Description?.Trim() ?? "",
        PricePerKg = request.PricePerKg,
        StockKg = request.StockKg,
        ImageUrl = request.ImageUrl,
        IsAvailable = request.StockKg > 0,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    await db.Products.InsertOneAsync(product);

    return Results.Created(
        $"/api/products/{product.SellerId}/{product.Id}",
        new
        {
            message = "Product added successfully.",
            product
        });
});


// ==========================================
// GET ALL PRODUCTS OF A SELLER
// ==========================================

app.MapGet("/api/products/seller/{sellerId}", async (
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

    var products = await db.Products
        .Find(p => p.SellerId == sellerId)
        .SortByDescending(p => p.CreatedAt)
        .ToListAsync();

    return Results.Ok(products);
});


// ==========================================
// UPDATE PRODUCT
// ==========================================

app.MapPut("/api/products/{sellerId}/{id}", async (
    string sellerId,
    string id,
    ProductUpdateRequest request,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(sellerId, out _) ||
        !ObjectId.TryParse(id, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid seller ID or product ID."
        });
    }

    if (string.IsNullOrWhiteSpace(request.ProductName) ||
        string.IsNullOrWhiteSpace(request.Category))
    {
        return Results.BadRequest(new
        {
            message = "Product name and category are required."
        });
    }

    if (request.PricePerKg <= 0 || request.StockKg < 0)
    {
        return Results.BadRequest(new
        {
            message = "Price must be greater than zero and stock cannot be negative."
        });
    }

    var filter = Builders<Product>.Filter.And(
        Builders<Product>.Filter.Eq(p => p.Id, id),
        Builders<Product>.Filter.Eq(p => p.SellerId, sellerId)
    );

    var update = Builders<Product>.Update
        .Set(p => p.ProductName, request.ProductName.Trim())
        .Set(p => p.Category, request.Category.Trim())
        .Set(p => p.Description, request.Description?.Trim() ?? "")
        .Set(p => p.PricePerKg, request.PricePerKg)
        .Set(p => p.StockKg, request.StockKg)
        .Set(p => p.ImageUrl, request.ImageUrl)
        .Set(p => p.IsAvailable, request.StockKg > 0)
        .Set(p => p.UpdatedAt, DateTime.UtcNow);

    var updatedProduct = await db.Products.FindOneAndUpdateAsync(
        filter,
        update,
        new FindOneAndUpdateOptions<Product>
        {
            ReturnDocument = ReturnDocument.After
        });

    if (updatedProduct == null)
    {
        return Results.NotFound(new
        {
            message = "Product not found or does not belong to this seller."
        });
    }

    return Results.Ok(new
    {
        message = "Product updated successfully.",
        product = updatedProduct
    });
});


// ==========================================
// DELETE PRODUCT
// ==========================================

app.MapDelete("/api/products/{sellerId}/{id}", async (
    string sellerId,
    string id,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(sellerId, out _) ||
        !ObjectId.TryParse(id, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid seller ID or product ID."
        });
    }

    var result = await db.Products.DeleteOneAsync(
        p => p.Id == id && p.SellerId == sellerId);

    if (result.DeletedCount == 0)
    {
        return Results.NotFound(new
        {
            message = "Product not found or does not belong to this seller."
        });
    }

    return Results.Ok(new
    {
        message = "Product deleted successfully."
    });
});


// ==========================================
// CREATE ORDER
// ==========================================

app.MapPost("/api/orders", async (
    OrderCreateRequest request,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(request.BuyerId, out _) ||
        !ObjectId.TryParse(request.SellerId, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid buyer ID or seller ID."
        });
    }

    if (request.Items == null || request.Items.Count == 0)
    {
        return Results.BadRequest(new
        {
            message = "An order must contain at least one product."
        });
    }

    if (string.IsNullOrWhiteSpace(request.DeliveryAddress) ||
        string.IsNullOrWhiteSpace(request.Barangay) ||
        string.IsNullOrWhiteSpace(request.PaymentMethod))
    {
        return Results.BadRequest(new
        {
            message = "Please complete the delivery and payment information."
        });
    }

    if (request.DeliveryFee < 0)
    {
        return Results.BadRequest(new
        {
            message = "Delivery fee cannot be negative."
        });
    }

    var seller = await db.Sellers
        .Find(s => s.Id == request.SellerId)
        .FirstOrDefaultAsync();

    if (seller == null)
    {
        return Results.NotFound(new
        {
            message = "Seller not found."
        });
    }

    var orderItems = new List<OrderItem>();
    decimal subtotal = 0;

    foreach (var item in request.Items)
    {
        if (!ObjectId.TryParse(item.ProductId, out _) ||
            item.QuantityKg <= 0)
        {
            return Results.BadRequest(new
            {
                message = "Invalid product ID or quantity."
            });
        }

        var product = await db.Products
            .Find(p =>
                p.Id == item.ProductId &&
                p.SellerId == request.SellerId)
            .FirstOrDefaultAsync();

        if (product == null)
        {
            return Results.BadRequest(new
            {
                message = "A product was not found in this seller's inventory."
            });
        }

        if (!product.IsAvailable ||
            product.StockKg < item.QuantityKg)
        {
            return Results.Conflict(new
            {
                message = $"Insufficient stock for {product.ProductName}."
            });
        }

        decimal itemSubtotal =
            product.PricePerKg * item.QuantityKg;

        orderItems.Add(new OrderItem
        {
            ProductId = product.Id!,
            ProductName = product.ProductName,
            ImageUrl = product.ImageUrl,
            PricePerKg = product.PricePerKg,
            QuantityKg = item.QuantityKg,
            Subtotal = itemSubtotal
        });

        subtotal += itemSubtotal;
    }

    // Stock was only ever read above, never taken, so the same kilos could be
    // sold over and over. Reserve it now: the conditional $inc only succeeds while
    // the kilos are still there, which makes two simultaneous checkouts safe.
    var reservedItems = new List<OrderItem>();

    foreach (var line in orderItems)
    {
        var reservation = await db.Products.UpdateOneAsync(
            p => p.Id == line.ProductId &&
                 p.SellerId == request.SellerId &&
                 p.IsAvailable &&
                 p.StockKg >= line.QuantityKg,
            Builders<Product>.Update.Inc(p => p.StockKg, -line.QuantityKg));

        if (reservation.ModifiedCount == 0)
        {
            await ReleaseStockAsync(db, reservedItems);

            return Results.Conflict(new
            {
                message = $"Insufficient stock for {line.ProductName}."
            });
        }

        reservedItems.Add(line);

        // A product with nothing left should drop out of the marketplace.
        await db.Products.UpdateOneAsync(
            p => p.Id == line.ProductId && p.StockKg <= 0,
            Builders<Product>.Update.Set(p => p.IsAvailable, false));
    }

    var order = new Order
    {
        BuyerId = request.BuyerId,
        SellerId = request.SellerId,
        Items = orderItems,
        Subtotal = subtotal,
        DeliveryFee = request.DeliveryFee,
        TotalAmount = subtotal + request.DeliveryFee,
        DeliveryAddress = request.DeliveryAddress.Trim(),
        Barangay = request.Barangay.Trim(),
        PaymentMethod = request.PaymentMethod.Trim(),
        PaymentStatus = "Unpaid",
        PayeeGCashNumber = seller.GCashNumber,
        PayeeGCashName = seller.GCashName,
        Status = "Pending",
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    try
    {
        await db.Orders.InsertOneAsync(order);
    }
    catch
    {
        await ReleaseStockAsync(db, reservedItems);
        throw;
    }

    return Results.Created(
        $"/api/orders/{order.Id}/{order.SellerId}",
        new
        {
            message = "Order placed successfully.",
            order
        });
});


// ==========================================
// GET SELLER ORDERS
// ==========================================

app.MapGet("/api/orders/seller/{sellerId}", async (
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

    var orders = await db.Orders
        .Find(o => o.SellerId == sellerId)
        .SortByDescending(o => o.CreatedAt)
        .ToListAsync();

    return Results.Ok(orders);
});


// ==========================================
// GET ORDER DETAILS
// ==========================================

app.MapGet("/api/orders/{id}/{sellerId}", async (
    string id,
    string sellerId,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(id, out _) ||
        !ObjectId.TryParse(sellerId, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid order ID or seller ID."
        });
    }

    var order = await db.Orders
        .Find(o => o.Id == id && o.SellerId == sellerId)
        .FirstOrDefaultAsync();

    if (order == null)
    {
        return Results.NotFound(new
        {
            message = "Order not found."
        });
    }

    return Results.Ok(order);
});


// ==========================================
// UPDATE ORDER STATUS
// ==========================================

app.MapPut("/api/orders/{id}/status", async (
    string id,
    OrderStatusUpdateRequest request,
    MongoDbContext db) =>
{
    if (!ObjectId.TryParse(id, out _) ||
        !ObjectId.TryParse(request.SellerId, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid order ID or seller ID."
        });
    }

    var allowedStatuses = new[]
    {
        "Confirmed",
        "Rejected",
        "Preparing",
        "ReadyForDelivery",
        "Completed"
    };

    var newStatus = request.Status?.Trim();

    if (string.IsNullOrWhiteSpace(newStatus) ||
        !allowedStatuses.Contains(
            newStatus,
            StringComparer.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = "Invalid order status."
        });
    }

    // Only the next step is accepted, so an order cannot jump from Pending to
    // Completed and skip preparation, the completion photo and the delivery.
    var nextStatuses = new Dictionary<string, string[]>(
        StringComparer.OrdinalIgnoreCase)
    {
        ["Pending"] = new[] { "Confirmed", "Rejected" },
        ["Confirmed"] = new[] { "Preparing", "Rejected" },
        ["Preparing"] = new[] { "ReadyForDelivery", "Rejected" },
        ["ReadyForDelivery"] = new[] { "Completed", "Rejected" }
    };

    var order = await db.Orders
        .Find(o => o.Id == id && o.SellerId == request.SellerId)
        .FirstOrDefaultAsync();

    if (order == null)
    {
        return Results.NotFound(new
        {
            message = "Order not found."
        });
    }

    if (order.Status == "Rejected" ||
        order.Status == "Completed")
    {
        return Results.BadRequest(new
        {
            message = "This order can no longer be updated."
        });
    }

    if (!nextStatuses.TryGetValue(order.Status ?? string.Empty, out var allowedNext) ||
        !allowedNext.Contains(newStatus, StringComparer.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = $"An order that is {order.Status} cannot be moved to {newStatus}."
        });
    }

    // Cash on Delivery is settled at the door, so only e-wallet orders are held
    // back. Declining an unpaid order stays allowed.
    bool isCash = string.Equals(
        order.PaymentMethod,
        "Cash on Delivery",
        StringComparison.OrdinalIgnoreCase);

    if (!isCash &&
        !string.Equals(newStatus, "Rejected", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = "The buyer has not paid for this order yet. Approve the GCash payment first."
        });
    }

    if (newStatus.Equals(
        "ReadyForDelivery",
        StringComparison.OrdinalIgnoreCase) &&
        !order.ProofSubmitted)
    {
        return Results.BadRequest(new
        {
            message = "Submit the completion message and photo before marking the order ready for delivery."
        });
    }

    await db.Orders.UpdateOneAsync(
        o => o.Id == id && o.SellerId == request.SellerId,
        Builders<Order>.Update
            .Set(o => o.Status, newStatus)
            .Set(o => o.UpdatedAt, DateTime.UtcNow));

    // A declined order puts its kilos back on the shelf.
    if (newStatus.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
    {
        await ReleaseStockAsync(db, order.Items ?? new List<OrderItem>());
    }

    return Results.Ok(new
    {
        message = "Order status updated successfully.",
        status = newStatus
    });
});


// ==========================================
// SUBMIT ORDER COMPLETION PROOF
// ==========================================

app.MapPost("/api/orders/{id}/completion-proof", async (
    string id,
    HttpRequest request,
    MongoDbContext db,
    IWebHostEnvironment environment) =>
{
    if (!ObjectId.TryParse(id, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid order ID."
        });
    }

    if (!request.HasFormContentType)
    {
        return Results.BadRequest(new
        {
            message = "Please submit a completion message and photo."
        });
    }

    var form = await request.ReadFormAsync();

    var sellerId = form["sellerId"].ToString();
    var message = form["message"].ToString().Trim();
    var file = form.Files.GetFile("file");

    if (!ObjectId.TryParse(sellerId, out _))
    {
        return Results.BadRequest(new
        {
            message = "Invalid seller ID."
        });
    }

    if (string.IsNullOrWhiteSpace(message))
    {
        return Results.BadRequest(new
        {
            message = "Please enter a completion message."
        });
    }

    if (file == null || file.Length == 0)
    {
        return Results.BadRequest(new
        {
            message = "A completion photo is required."
        });
    }

    if (file.Length > 5 * 1024 * 1024)
    {
        return Results.BadRequest(new
        {
            message = "Photo size must not exceed 5 MB."
        });
    }

    var allowedExtensions = new[]
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    var extension = Path.GetExtension(file.FileName)
        .ToLowerInvariant();

    if (!allowedExtensions.Contains(extension) ||
        !file.ContentType.StartsWith(
            "image/",
            StringComparison.OrdinalIgnoreCase))
    {
        return Results.BadRequest(new
        {
            message = "Only JPG, PNG, and WEBP images are allowed."
        });
    }

    var order = await db.Orders
        .Find(o => o.Id == id && o.SellerId == sellerId)
        .FirstOrDefaultAsync();

    if (order == null)
    {
        return Results.NotFound(new
        {
            message = "Order not found."
        });
    }

    if (order.Status != "Confirmed" &&
        order.Status != "Preparing")
    {
        return Results.BadRequest(new
        {
            message = "Completion proof can only be submitted for confirmed or preparing orders."
        });
    }

    try
    {
        var imageDirectory = Path.Combine(
            environment.ContentRootPath,
            "wwwroot",
            "order-completion-images");

        Directory.CreateDirectory(imageDirectory);

        var fileName = $"{Guid.NewGuid()}{extension}";
        var filePath = Path.Combine(imageDirectory, fileName);

        using (var stream = new FileStream(
            filePath,
            FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var imageUrl =
            $"{request.Scheme}://{request.Host}/order-completion-images/{fileName}";

        var result = await db.Orders.UpdateOneAsync(
            o => o.Id == id && o.SellerId == sellerId,
            Builders<Order>.Update
                .Set(o => o.SellerMessage, message)
                .Set(o => o.CompletionImageUrl, imageUrl)
                .Set(o => o.ProofSubmitted, true)
                .Set(o => o.ProofSubmittedAt, DateTime.UtcNow)
                .Set(o => o.Status, "ReadyForDelivery")
                .Set(o => o.UpdatedAt, DateTime.UtcNow));

        if (result.MatchedCount == 0)
        {
            return Results.NotFound(new
            {
                message = "Order not found."
            });
        }

        return Results.Ok(new
        {
            message = "Completion proof submitted successfully.",
            sellerMessage = message,
            completionImageUrl = imageUrl,
            proofSubmitted = true,
            status = "ReadyForDelivery"
        });
    }
    catch (Exception ex)
    {
        Console.WriteLine("COMPLETION PROOF ERROR:");
        Console.WriteLine(ex);

        return Results.Problem(
            title: "Unable to submit completion proof.",
            statusCode: 500);
    }
});

// ==========================================
// SELLER ANALYTICS ENDPOINTS
// ==========================================

app.MapSellerAnalyticsEndpoints();
app.MapSellerProfileEndpoints();
app.MapSellerProfileImageEndpoints();

// ==========================================
// BUYER PROFILE + PUBLIC SHOP DIRECTORY
// ==========================================

app.MapBuyerProfileEndpoints();
app.MapShopEndpoints();
app.MapPaymentEndpoints();

// ==========================================
// RUN APPLICATION
// ==========================================

app.Run();


// ==========================================
// HELPERS
// ==========================================

// A stored hash can be empty or corrupt (accounts created before passwords were
// hashed, or hand-edited documents). BCrypt.Verify throws on those instead of
// returning false, which turned a wrong password into a 500 error.
static bool VerifyPassword(string? password, string? passwordHash)
{
    if (string.IsNullOrWhiteSpace(password) ||
        string.IsNullOrWhiteSpace(passwordHash))
    {
        return false;
    }

    try
    {
        return BCrypt.Net.BCrypt.Verify(password, passwordHash);
    }
    catch (Exception)
    {
        return false;
    }
}

// Puts reserved kilos back on the shelf, e.g. when a checkout fails halfway or the
// seller declines the order.
static async Task ReleaseStockAsync(MongoDbContext db, List<OrderItem> items)
{
    foreach (OrderItem item in items)
    {
        await db.Products.UpdateOneAsync(
            p => p.Id == item.ProductId,
            Builders<Product>.Update.Inc(p => p.StockKg, item.QuantityKg));

        // Stock is back, so a listing that was hidden for being empty reappears.
        await db.Products.UpdateOneAsync(
            p => p.Id == item.ProductId && p.StockKg > 0,
            Builders<Product>.Update.Set(p => p.IsAvailable, true));
    }
}


// ==========================================
// REQUEST MODELS
// ==========================================

public record ProductCreateRequest(
    string SellerId,
    string ProductName,
    string Category,
    string? Description,
    decimal PricePerKg,
    decimal StockKg,
    string? ImageUrl
);

public record ProductUpdateRequest(
    string ProductName,
    string Category,
    string? Description,
    decimal PricePerKg,
    decimal StockKg,
    string? ImageUrl
);

public record OrderCreateRequest(
    string BuyerId,
    string SellerId,
    List<OrderItemRequest> Items,
    decimal DeliveryFee,
    string DeliveryAddress,
    string Barangay,
    string PaymentMethod
);

public record OrderItemRequest(
    string ProductId,
    decimal QuantityKg
);

public record OrderStatusUpdateRequest(
    string SellerId,
    string Status
);

record WeatherForecast(
    DateOnly Date,
    int TemperatureC,
    string? Summary)
{
    public int TemperatureF =>
        32 + (int)(TemperatureC / 0.5556);
}

public record BuyerLoginRequest(string Email, string Password);
public record BuyerRegisterRequest(string FullName, string Email, string Phone, string Password);
